"""Unit tests for the release 16 KB page-alignment gate (issue #866).

Google Play requires apps that target Android 15 or newer to support devices
with 16 KB memory pages. Every native library (`.so`) must be built with 16 KB
ELF alignment, and an APK that stores a library uncompressed must place its
data on a 16 KB boundary, or Play rejects the upload. Unity 6 builds its own
libraries this way; a plugin added later might not.

**Invariant — no release ships a native library that is not 16 KB aligned.**
These tests pin the halves that enforce it:

* the ELF reader — every `PT_LOAD` segment's `p_align` is read straight out of
  the ELF64 program headers, with no external tool, and anything it cannot
  read fails closed;
* the zip check — a *stored* `.so` in an APK must start its data at a 16384
  byte offset (what `zipalign -c -P 16` checks); a compressed entry, and any
  entry in an `.aab` bundle, carries no zip-alignment requirement;
* the fixtures — real program-header bytes from this repository's own v0.18.0
  release APK, and the gate's own report from its first PR run;
* the workflow wiring — both release workflows unit-test the gate and run it
  on all three assets before anything is uploaded, and `pr-build.yml` proves
  it against the CI-built debug APK and bundle on every PR.
"""

import io
import os
import struct
import sys
import tempfile
import unittest
import zipfile
from contextlib import redirect_stdout

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import verify_16kb_alignment  # noqa: E402
from verify_16kb_alignment import (  # noqa: E402
    REQUIRED_ALIGNMENT,
    AssetError,
    MalformedElf,
    format_report,
    inspect_asset,
    read_load_alignments,
)

FIXTURES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fixtures")
REAL_LIBRARIES = ("libunity.so", "libil2cpp.so", "libmain.so")
PR_REPORT = os.path.join(FIXTURES, "verify-16kb-alignment-pr-build-report.txt")

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(
    os.path.dirname(os.path.abspath(__file__)))))
WORKFLOWS = os.path.join(REPO_ROOT, ".github", "workflows")

# Play's requirement, spelled out here rather than read back from the gate's
# constant, so loosening the constant fails a test instead of lowering the bar.
SIXTEEN_KB = 16384

RELEASE_WORKFLOWS = ("release-please.yml", "release-build.yml")
GATE_SCRIPT = ".github/scripts/verify_16kb_alignment.py"
GATE_TESTS = "test_verify_16kb_alignment.py"
UPLOAD_STEP = "Attach the release assets"
PR_UPLOAD_STEP = "Upload APK artifact"

# ELF64 constants used to build synthetic libraries.
ELF_HEADER_SIZE = 64
PROGRAM_HEADER_SIZE = 56
PT_LOAD = 1
PT_DYNAMIC = 2
ELFCLASS32 = 1
ELFCLASS64 = 2
ELFDATA2LSB = 1
EM_AARCH64 = 183
ET_DYN = 3
ZIP_LOCAL_HEADER_SIZE = 30


def _elf(load_alignments, elf_class=ELFCLASS64, extra_segments=()):
    """A minimal ELF64 little-endian shared object: header + program headers."""
    segments = [(PT_LOAD, align) for align in load_alignments]
    segments.extend(extra_segments)
    ident = b"\x7fELF" + bytes([elf_class, ELFDATA2LSB, 1]) + bytes(9)
    header = ident + struct.pack(
        "<HHIQQQIHHHHHH",
        ET_DYN, EM_AARCH64, 1,
        0,                      # e_entry
        ELF_HEADER_SIZE,        # e_phoff
        0,                      # e_shoff
        0,                      # e_flags
        ELF_HEADER_SIZE,        # e_ehsize
        PROGRAM_HEADER_SIZE,    # e_phentsize
        len(segments),          # e_phnum
        0, 0, 0)                # e_shentsize, e_shnum, e_shstrndx
    program_headers = b"".join(
        struct.pack("<IIQQQQQQ", kind, 0, 0, 0, 0, 0, 0, align)
        for kind, align in segments)
    return header + program_headers


ALIGNED = _elf([SIXTEEN_KB, SIXTEEN_KB])
FOUR_KB = _elf([0x1000, 0x1000])


def _write_zip(path, entries):
    """entries: (name, data, compress_type). Written in order."""
    with zipfile.ZipFile(path, "w") as archive:
        for name, data, compression in entries:
            archive.writestr(zipfile.ZipInfo(name), data, compress_type=compression)


def _stored_at_16kb(name, data):
    """A filler entry sized so `name`'s stored data begins at exactly 16384."""
    filler_name = "assets/pad"
    filler_size = (SIXTEEN_KB - 2 * ZIP_LOCAL_HEADER_SIZE
                   - len(filler_name) - len(name))
    return [(filler_name, bytes(filler_size), zipfile.ZIP_STORED),
            (name, data, zipfile.ZIP_STORED)]


def _real_fixture(library):
    path = os.path.join(FIXTURES, "elf-program-headers-v0.18.0-arm64-v8a-{0}.bin".format(library))
    with open(path, "rb") as handle:
        return handle.read()


class PinnedRequirementTests(unittest.TestCase):
    def test_the_gate_pins_16_kb(self):
        self.assertEqual(REQUIRED_ALIGNMENT, SIXTEEN_KB)


class ReadLoadAlignmentsTests(unittest.TestCase):
    def test_reads_every_load_segment_alignment(self):
        self.assertEqual(read_load_alignments(_elf([0x4000, 0x10000])), [0x4000, 0x10000])

    def test_ignores_segments_that_are_not_load(self):
        data = _elf([0x4000], extra_segments=[(PT_DYNAMIC, 8)])
        self.assertEqual(read_load_alignments(data), [0x4000])

    def test_reads_real_program_headers_from_a_shipped_release(self):
        for library in REAL_LIBRARIES:
            with self.subTest(library=library):
                alignments = read_load_alignments(_real_fixture(library))
                self.assertTrue(alignments)
                self.assertTrue(all(align == SIXTEEN_KB for align in alignments), alignments)

    def test_rejects_bytes_that_are_not_elf(self):
        with self.assertRaises(MalformedElf):
            read_load_alignments(b"PK\x03\x04" + bytes(100))

    def test_rejects_a_header_shorter_than_an_elf64_header(self):
        with self.assertRaises(MalformedElf):
            read_load_alignments(ALIGNED[:40])

    def test_rejects_program_headers_cut_short(self):
        with self.assertRaises(MalformedElf):
            read_load_alignments(ALIGNED[:-10])

    def test_rejects_a_truncated_real_library(self):
        with self.assertRaises(MalformedElf):
            read_load_alignments(_real_fixture("libunity.so")[:300])

    def test_rejects_a_32_bit_elf(self):
        with self.assertRaises(MalformedElf):
            read_load_alignments(_elf([0x4000], elf_class=ELFCLASS32))

    def test_rejects_a_library_with_no_load_segment(self):
        with self.assertRaises(MalformedElf):
            read_load_alignments(_elf([], extra_segments=[(PT_DYNAMIC, 8)]))


class InspectAssetElfTests(unittest.TestCase):
    def _apk(self, directory, entries, name="app.apk"):
        path = os.path.join(directory, name)
        _write_zip(path, entries)
        return path

    def test_a_16_kb_aligned_library_passes(self):
        with tempfile.TemporaryDirectory() as directory:
            path = self._apk(directory, [
                ("lib/arm64-v8a/libgood.so", ALIGNED, zipfile.ZIP_DEFLATED)])
            [report] = inspect_asset(path)
            self.assertTrue(report.ok, report)
            self.assertEqual(report.align, SIXTEEN_KB)

    def test_a_4_kb_aligned_library_fails(self):
        with tempfile.TemporaryDirectory() as directory:
            path = self._apk(directory, [
                ("lib/arm64-v8a/libbad.so", FOUR_KB, zipfile.ZIP_DEFLATED)])
            [report] = inspect_asset(path)
            self.assertFalse(report.ok)
            self.assertEqual(report.align, 0x1000)

    def test_one_under_aligned_segment_fails_the_library(self):
        with tempfile.TemporaryDirectory() as directory:
            path = self._apk(directory, [
                ("lib/arm64-v8a/libmixed.so", _elf([0x4000, 0x1000]), zipfile.ZIP_DEFLATED)])
            [report] = inspect_asset(path)
            self.assertFalse(report.ok)
            self.assertEqual(report.align, 0x1000)

    def test_every_library_is_reported(self):
        with tempfile.TemporaryDirectory() as directory:
            path = self._apk(directory, [
                ("lib/arm64-v8a/liba.so", ALIGNED, zipfile.ZIP_DEFLATED),
                ("lib/arm64-v8a/libb.so", FOUR_KB, zipfile.ZIP_DEFLATED),
                ("lib/x86_64/liba.so", ALIGNED, zipfile.ZIP_DEFLATED)])
            reports = inspect_asset(path)
            self.assertEqual([r.path for r in reports], [
                "lib/arm64-v8a/liba.so", "lib/arm64-v8a/libb.so", "lib/x86_64/liba.so"])
            self.assertEqual([r.ok for r in reports], [True, False, True])

    def test_a_corrupt_library_fails_closed_without_raising(self):
        with tempfile.TemporaryDirectory() as directory:
            path = self._apk(directory, [
                ("lib/arm64-v8a/libbroken.so", ALIGNED[:70], zipfile.ZIP_DEFLATED)])
            [report] = inspect_asset(path)
            self.assertFalse(report.ok)
            self.assertIsNone(report.align)
            self.assertTrue(report.reason)

    def test_bundle_libraries_are_found_under_their_module(self):
        with tempfile.TemporaryDirectory() as directory:
            path = self._apk(directory, [
                ("base/lib/arm64-v8a/libgood.so", ALIGNED, zipfile.ZIP_DEFLATED),
                ("base/manifest/AndroidManifest.xml", b"stub", zipfile.ZIP_DEFLATED)],
                name="app.aab")
            [report] = inspect_asset(path)
            self.assertEqual(report.path, "base/lib/arm64-v8a/libgood.so")
            self.assertTrue(report.ok)


class InspectAssetZipAlignmentTests(unittest.TestCase):
    def test_a_stored_library_at_a_16_kb_offset_passes(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "app.apk")
            _write_zip(path, _stored_at_16kb("lib/arm64-v8a/libgood.so", ALIGNED))
            [report] = inspect_asset(path)
            self.assertEqual(report.zip_offset, SIXTEEN_KB)
            self.assertTrue(report.ok, report)

    def test_a_stored_library_off_a_16_kb_offset_fails(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "app.apk")
            _write_zip(path, [("lib/arm64-v8a/libgood.so", ALIGNED, zipfile.ZIP_STORED)])
            [report] = inspect_asset(path)
            self.assertNotEqual(report.zip_offset % SIXTEEN_KB, 0)
            self.assertFalse(report.ok)
            self.assertIn("zip", report.reason)

    def test_a_stored_library_on_a_4_kb_offset_fails(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "app.apk")
            filler = 0x1000 - 2 * ZIP_LOCAL_HEADER_SIZE - len("pad") - len("lib/x86_64/liba.so")
            _write_zip(path, [("pad", bytes(filler), zipfile.ZIP_STORED),
                              ("lib/x86_64/liba.so", ALIGNED, zipfile.ZIP_STORED)])
            [report] = inspect_asset(path)
            self.assertEqual(report.zip_offset, 0x1000)
            self.assertFalse(report.ok)

    def test_a_compressed_library_has_no_zip_requirement(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "app.apk")
            _write_zip(path, [("lib/arm64-v8a/libgood.so", ALIGNED, zipfile.ZIP_DEFLATED)])
            [report] = inspect_asset(path)
            self.assertEqual(report.zip_offset, "compressed")
            self.assertTrue(report.ok)

    def test_a_bundle_has_no_zip_requirement(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "app.aab")
            _write_zip(path, [("base/lib/arm64-v8a/libgood.so", ALIGNED, zipfile.ZIP_STORED)])
            [report] = inspect_asset(path)
            self.assertEqual(report.zip_offset, "n/a")
            self.assertTrue(report.ok)

    def test_a_bundle_still_fails_a_4_kb_elf(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "app.aab")
            _write_zip(path, [("base/lib/arm64-v8a/libbad.so", FOUR_KB, zipfile.ZIP_STORED)])
            [report] = inspect_asset(path)
            self.assertFalse(report.ok)


class FailClosedAssetTests(unittest.TestCase):
    def test_an_asset_with_no_native_libraries_fails_closed(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "app.apk")
            _write_zip(path, [("classes.dex", b"stub", zipfile.ZIP_DEFLATED),
                              ("assets/libnot-native.so", ALIGNED, zipfile.ZIP_DEFLATED)])
            with self.assertRaises(AssetError):
                inspect_asset(path)

    def test_a_file_that_is_not_a_zip_fails_closed(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "app.apk")
            with open(path, "wb") as handle:
                handle.write(b"not a zip")
            with self.assertRaises(AssetError):
                inspect_asset(path)

    def test_an_unknown_asset_type_fails_closed(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "app.zip")
            _write_zip(path, [("lib/arm64-v8a/libgood.so", ALIGNED, zipfile.ZIP_DEFLATED)])
            with self.assertRaises(AssetError):
                inspect_asset(path)


class ReportFormatTests(unittest.TestCase):
    def test_a_passing_line_names_asset_path_alignment_and_offset(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "app.apk")
            _write_zip(path, _stored_at_16kb("lib/arm64-v8a/libgood.so", ALIGNED))
            [report] = inspect_asset(path)
        self.assertEqual(format_report(report),
                         "app.apk lib/arm64-v8a/libgood.so align=0x4000 zip-offset=16384 OK")

    def test_a_failing_line_says_fail_and_why(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "app.apk")
            _write_zip(path, [("lib/arm64-v8a/libbad.so", FOUR_KB, zipfile.ZIP_DEFLATED)])
            [report] = inspect_asset(path)
        line = format_report(report)
        self.assertTrue(line.startswith(
            "app.apk lib/arm64-v8a/libbad.so align=0x1000 zip-offset=compressed FAIL"), line)
        self.assertIn("0x4000", line)

    def test_an_unreadable_library_line_says_fail(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "app.apk")
            _write_zip(path, [("lib/arm64-v8a/libbroken.so", b"junk", zipfile.ZIP_DEFLATED)])
            [report] = inspect_asset(path)
        self.assertIn("align=unreadable", format_report(report))
        self.assertIn("FAIL", format_report(report))


class MainTests(unittest.TestCase):
    def _run(self, paths):
        out = io.StringIO()
        with redirect_stdout(out):
            code = verify_16kb_alignment.main(paths)
        return code, out.getvalue()

    def test_exit_zero_and_one_line_per_library_when_everything_is_aligned(self):
        with tempfile.TemporaryDirectory() as directory:
            apk = os.path.join(directory, "app.apk")
            aab = os.path.join(directory, "app.aab")
            _write_zip(apk, [("lib/arm64-v8a/liba.so", ALIGNED, zipfile.ZIP_DEFLATED),
                             ("lib/arm64-v8a/libb.so", ALIGNED, zipfile.ZIP_DEFLATED)])
            _write_zip(aab, [("base/lib/arm64-v8a/liba.so", ALIGNED, zipfile.ZIP_DEFLATED)])
            code, output = self._run([apk, aab])
        self.assertEqual(code, 0, output)
        self.assertEqual(output.count(" OK\n"), 3, output)
        self.assertIn("OK:", output)

    def test_exit_nonzero_with_a_summary_when_any_library_fails(self):
        with tempfile.TemporaryDirectory() as directory:
            apk = os.path.join(directory, "app.apk")
            _write_zip(apk, [("lib/arm64-v8a/liba.so", ALIGNED, zipfile.ZIP_DEFLATED),
                             ("lib/arm64-v8a/libb.so", FOUR_KB, zipfile.ZIP_DEFLATED)])
            code, output = self._run([apk])
        self.assertEqual(code, 1)
        self.assertIn("::error title=", output)
        self.assertIn("lib/arm64-v8a/libb.so", output)
        self.assertIn("1 of 2", output)

    def test_exit_nonzero_when_an_asset_has_no_native_libraries(self):
        with tempfile.TemporaryDirectory() as directory:
            good = os.path.join(directory, "good.apk")
            empty = os.path.join(directory, "empty.apk")
            _write_zip(good, [("lib/arm64-v8a/liba.so", ALIGNED, zipfile.ZIP_DEFLATED)])
            _write_zip(empty, [("classes.dex", b"stub", zipfile.ZIP_DEFLATED)])
            code, output = self._run([good, empty])
        self.assertEqual(code, 1)
        self.assertIn("empty.apk", output)
        self.assertIn("::error title=", output)


class PrBuildReportFixtureTests(unittest.TestCase):
    """The gate's report from its first run on this repository's CI-built debug
    APK and bundle, committed verbatim. Pinned so the report format a release
    log will show is the one a real build produced, and so the libraries Unity
    ships today are on record as aligned."""

    def _lines(self):
        with open(PR_REPORT, encoding="utf-8") as handle:
            return [line for line in handle.read().splitlines()
                    if " align=" in line]

    def test_the_real_report_covers_an_apk_and_a_bundle(self):
        lines = self._lines()
        self.assertTrue(any(line.split()[0].endswith(".apk") for line in lines), lines)
        self.assertTrue(any(line.split()[0].endswith(".aab") for line in lines), lines)

    def test_every_library_in_the_real_report_passed(self):
        for line in self._lines():
            with self.subTest(line=line):
                self.assertTrue(line.endswith(" OK"), line)
                self.assertIn("align=0x4000", line)

    def test_the_real_report_lists_the_libraries_the_release_fixtures_come_from(self):
        paths = {line.split()[1] for line in self._lines()}
        for library in REAL_LIBRARIES:
            with self.subTest(library=library):
                self.assertIn("lib/arm64-v8a/{0}".format(library), paths)
                self.assertIn("base/lib/arm64-v8a/{0}".format(library), paths)


def _workflow_text(name):
    with open(os.path.join(WORKFLOWS, name), encoding="utf-8") as handle:
        return handle.read()


def _code_lines(text):
    return [line for line in text.splitlines() if not line.strip().startswith("#")]


def _step_index(lines, step):
    matches = [i for i, line in enumerate(lines) if line.strip() == "- name: {0}".format(step)]
    return matches[0] if matches else None


class ReleaseWorkflowWiringTests(unittest.TestCase):
    def test_every_release_workflow_unit_tests_the_gate(self):
        for workflow in RELEASE_WORKFLOWS:
            with self.subTest(workflow=workflow):
                self.assertIn('-p "{0}"'.format(GATE_TESTS), _workflow_text(workflow))

    def test_every_release_workflow_gates_all_three_assets_before_uploading(self):
        for workflow in RELEASE_WORKFLOWS:
            with self.subTest(workflow=workflow):
                lines = _code_lines(_workflow_text(workflow))
                gate = [i for i, line in enumerate(lines) if GATE_SCRIPT in line]
                self.assertTrue(gate, "{0} never runs {1}".format(workflow, GATE_SCRIPT))
                upload = _step_index(lines, UPLOAD_STEP)
                self.assertIsNotNone(upload, "{0} has no '{1}' step".format(workflow, UPLOAD_STEP))
                self.assertLess(gate[0], upload, "the gate must run before any upload")

                invocation = " ".join(lines[gate[0]:gate[0] + 2])
                self.assertIn('"doggiehood-${TAG}.apk"', invocation)
                self.assertIn('"doggiehood-${TAG}-emulator.apk"', invocation)
                self.assertIn('"doggiehood-${TAG}.aab"', invocation)

    def test_ci_tests_runs_the_gate_tests_on_every_pr(self):
        self.assertIn('-p "{0}"'.format(GATE_TESTS), _workflow_text("ci-tests.yml"))


class PrBuildProofTests(unittest.TestCase):
    """The gate is proven against the real thing (#764): on every PR, over the
    debug APK and debug bundle this repository's CI just built."""

    def test_pr_build_runs_the_gate_on_the_apk_and_bundle_after_the_upload(self):
        lines = _code_lines(_workflow_text("pr-build.yml"))
        upload = _step_index(lines, PR_UPLOAD_STEP)
        self.assertIsNotNone(upload)
        gate = [i for i, line in enumerate(lines) if GATE_SCRIPT in line]
        self.assertTrue(gate, "pr-build.yml never runs {0}".format(GATE_SCRIPT))
        self.assertGreater(gate[0], upload, "the proof runs after the APK is kept")
        bundle_build = _step_index(lines, "Build Android debug app bundle")
        self.assertIsNotNone(bundle_build)
        self.assertGreater(gate[0], bundle_build, "the proof needs the bundle built first")
        block = " ".join(lines[gate[0] - 12:gate[0] + 1])
        self.assertIn("build/Android", block)
        self.assertIn("build-bundle/Android", block)

    def test_pr_build_unit_tests_the_gate(self):
        self.assertIn('-p "{0}"'.format(GATE_TESTS), _workflow_text("pr-build.yml"))


if __name__ == "__main__":
    unittest.main()
