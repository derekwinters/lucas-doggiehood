"""Unit tests for the release versionCode gate (issue #864).

A release build's versionCode must be exactly `major * 10000 + minor * 100 +
patch` applied to `/VERSION` (the formula `AndroidVersionCode` implements in
Core and `ReleaseVersionCodeBuildProcessor` applies). Before #864 every release
carried the commit count instead — the shipped v0.14.0 manifest in `fixtures/`
says versionCode 279 — and nothing checked the value a built artifact actually
carried.

These tests pin:

* the formula mirror (`expected_version_code`) against the same vectors and
  rejections as the Core tests, so the gate and the build agree;
* the two readers — binary AndroidManifest.xml for an APK, aapt2's protobuf
  manifest for an app bundle — including the real v0.14.0 manifest;
* the verdict and `main`, which fail with a clear message on a mismatch or an
  unreadable artifact;
* the workflow wiring — both release workflows pass the formula code to every
  build and run this gate on all three assets before upload, while the debug
  PR/RC workflows stay on the commit count.
"""

import io
import os
import re
import sys
import tempfile
import unittest
import zipfile
from contextlib import redirect_stdout

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import verify_release_version_code  # noqa: E402
from verify_release_version_code import (  # noqa: E402
    BUNDLE_MANIFEST_ENTRY,
    PLAY_MAXIMUM,
    UnreadableVersionCode,
    assess,
    expected_version_code,
    read_bundle_manifest_version_code,
    read_manifest_version_code,
    read_version_code,
)

FIXTURES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fixtures")
V0_14_0_MANIFEST = os.path.join(FIXTURES, "doggiehood-v0.14.0-emulator-AndroidManifest.axml")

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(
    os.path.dirname(os.path.abspath(__file__)))))
WORKFLOWS = os.path.join(REPO_ROOT, ".github", "workflows")
RELEASE_WORKFLOWS = ("release-please.yml", "release-build.yml")
DEBUG_WORKFLOWS = ("pr-build.yml", "rc-build.yml")

ANDROID_NS = "http://schemas.android.com/apk/res/android"


# --- A minimal protobuf encoder for aapt2's XmlNode, test-side only ---------


def _varint(value):
    out = bytearray()
    while True:
        byte = value & 0x7F
        value >>= 7
        if value:
            out.append(byte | 0x80)
        else:
            out.append(byte)
            return bytes(out)


def _field_bytes(number, payload):
    if isinstance(payload, str):
        payload = payload.encode("utf-8")
    return _varint((number << 3) | 2) + _varint(len(payload)) + payload


def _field_varint(number, value):
    return _varint(number << 3) + _varint(value)


def _proto_attribute(name, value=None, int_decimal=None, namespace=ANDROID_NS):
    body = _field_bytes(1, namespace) + _field_bytes(2, name)
    if value is not None:
        body += _field_bytes(3, value)
    if int_decimal is not None:
        primitive = _field_varint(6, int_decimal)       # Primitive.int_decimal_value
        item = _field_bytes(7, primitive)               # Item.prim
        body += _field_bytes(6, item)                   # XmlAttribute.compiled_item
    return body


def _proto_manifest(attributes, element_name="manifest"):
    element = _field_bytes(3, element_name)
    for attribute in attributes:
        element += _field_bytes(4, attribute)
    element += _field_bytes(5, _field_bytes(1, _field_bytes(3, "application")))  # a child
    return _field_bytes(1, element)                     # XmlNode.element


def _write_zip(directory, name, entries):
    path = os.path.join(directory, name)
    with zipfile.ZipFile(path, "w") as archive:
        for entry, data in entries.items():
            archive.writestr(entry, data)
    return path


def _v0_14_0_manifest_bytes():
    with open(V0_14_0_MANIFEST, "rb") as handle:
        return handle.read()


class ExpectedVersionCodeTests(unittest.TestCase):
    def test_matches_the_core_formula_vectors(self):
        self.assertEqual(expected_version_code("0.18.0 # x-release-please-version\n"), 1800)
        self.assertEqual(expected_version_code("1.2.3\n"), 10203)
        self.assertEqual(expected_version_code("0.19.0"), 1900)

    def test_reaches_plays_ceiling_exactly(self):
        self.assertEqual(expected_version_code("210000.0.0"), PLAY_MAXIMUM)

    def test_rises_strictly_across_ordered_releases(self):
        ordered = ["0.0.1", "0.0.99", "0.1.0", "0.18.0", "0.18.99", "0.19.0", "0.99.99", "1.0.0", "2.0.0"]
        codes = [expected_version_code(v) for v in ordered]
        self.assertEqual(codes, sorted(set(codes)))

    def test_rejects_what_the_formula_cannot_encode(self):
        for bad in ("", "# x-release-please-version", "0.18", "v0.18.0", "0.19.0-rc1",
                    "0.100.0", "0.1.100", "210000.0.1", "210001.0.0"):
            with self.subTest(version=bad):
                with self.assertRaises(ValueError):
                    expected_version_code(bad)

    def test_reads_the_real_version_file(self):
        with open(os.path.join(REPO_ROOT, "VERSION")) as handle:
            self.assertGreater(expected_version_code(handle.read()), 0)


class ApkManifestReaderTests(unittest.TestCase):
    def test_reads_the_versioncode_of_the_shipped_v0_14_0_manifest(self):
        # v0.14.0 shipped with the commit count, 279 — not the formula's 1400.
        self.assertEqual(read_manifest_version_code(_v0_14_0_manifest_bytes()), 279)

    def test_rejects_bytes_that_are_not_binary_xml(self):
        with self.assertRaises(UnreadableVersionCode):
            read_manifest_version_code(b"<manifest/>")

    def test_rejects_truncated_binary_xml(self):
        with self.assertRaises(UnreadableVersionCode):
            read_manifest_version_code(_v0_14_0_manifest_bytes()[:200])


class BundleManifestReaderTests(unittest.TestCase):
    def test_reads_the_compiled_integer(self):
        manifest = _proto_manifest([
            _proto_attribute("versionName", value="0.18.0"),
            _proto_attribute("versionCode", value="1800", int_decimal=1800),
        ])
        self.assertEqual(read_bundle_manifest_version_code(manifest), 1800)

    def test_falls_back_to_the_raw_string_value(self):
        manifest = _proto_manifest([_proto_attribute("versionCode", value="1900")])
        self.assertEqual(read_bundle_manifest_version_code(manifest), 1900)

    def test_rejects_a_manifest_whose_two_values_disagree(self):
        manifest = _proto_manifest([_proto_attribute("versionCode", value="1800", int_decimal=444)])
        with self.assertRaises(UnreadableVersionCode):
            read_bundle_manifest_version_code(manifest)

    def test_rejects_a_manifest_with_no_versioncode(self):
        manifest = _proto_manifest([_proto_attribute("versionName", value="0.18.0")])
        with self.assertRaises(UnreadableVersionCode):
            read_bundle_manifest_version_code(manifest)

    def test_rejects_a_versioncode_outside_the_android_namespace(self):
        manifest = _proto_manifest([_proto_attribute("versionCode", value="1800", namespace="")])
        with self.assertRaises(UnreadableVersionCode):
            read_bundle_manifest_version_code(manifest)

    def test_rejects_a_root_element_that_is_not_manifest(self):
        manifest = _proto_manifest([_proto_attribute("versionCode", value="1800")], element_name="application")
        with self.assertRaises(UnreadableVersionCode):
            read_bundle_manifest_version_code(manifest)

    def test_rejects_garbage(self):
        with self.assertRaises(UnreadableVersionCode):
            read_bundle_manifest_version_code(b"\xff\xff\xff\xff")


class ReadVersionCodeTests(unittest.TestCase):
    def test_reads_an_apk_and_a_bundle_by_extension(self):
        with tempfile.TemporaryDirectory() as tmp:
            apk = _write_zip(tmp, "a.apk", {"AndroidManifest.xml": _v0_14_0_manifest_bytes()})
            aab = _write_zip(tmp, "a.aab", {BUNDLE_MANIFEST_ENTRY: _proto_manifest(
                [_proto_attribute("versionCode", value="1800", int_decimal=1800)])})
            self.assertEqual(read_version_code(apk), 279)
            self.assertEqual(read_version_code(aab), 1800)

    def test_an_archive_without_a_manifest_is_unreadable(self):
        with tempfile.TemporaryDirectory() as tmp:
            apk = _write_zip(tmp, "a.apk", {"classes.dex": b""})
            aab = _write_zip(tmp, "a.aab", {"base/dex/classes.dex": b""})
            for path in (apk, aab):
                with self.subTest(path=path):
                    with self.assertRaises(UnreadableVersionCode):
                        read_version_code(path)

    def test_a_file_that_is_not_a_zip_is_unreadable(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = os.path.join(tmp, "a.apk")
            with open(path, "wb") as handle:
                handle.write(b"not a zip")
            with self.assertRaises(UnreadableVersionCode):
                read_version_code(path)


class AssessTests(unittest.TestCase):
    def test_passes_when_every_artifact_matches(self):
        verdict = assess({"a.apk": 1800, "a.aab": 1800}, 1800)
        self.assertTrue(verdict.ok)
        self.assertEqual(verdict.reasons, [])

    def test_names_every_mismatched_artifact(self):
        verdict = assess({"a.apk": 1800, "b.apk": 444, "a.aab": 1}, 1800)
        self.assertFalse(verdict.ok)
        self.assertEqual(len(verdict.reasons), 2)
        self.assertIn("b.apk", verdict.reasons[0])
        self.assertIn("444", verdict.reasons[0])
        self.assertIn("1800", verdict.reasons[0])


class MainTests(unittest.TestCase):
    def _run(self, argv):
        out = io.StringIO()
        with redirect_stdout(out):
            code = verify_release_version_code.main(argv)
        return code, out.getvalue()

    def _version_file(self, tmp, text):
        path = os.path.join(tmp, "VERSION")
        with open(path, "w") as handle:
            handle.write(text)
        return path

    def test_passes_when_the_artifact_matches_the_formula(self):
        with tempfile.TemporaryDirectory() as tmp:
            version = self._version_file(tmp, "0.18.0 # x-release-please-version\n")
            aab = _write_zip(tmp, "a.aab", {BUNDLE_MANIFEST_ENTRY: _proto_manifest(
                [_proto_attribute("versionCode", value="1800", int_decimal=1800)])})
            code, out = self._run(["--version-file", version, aab])
        self.assertEqual(code, 0)
        self.assertIn("OK", out)

    def test_fails_clearly_on_a_mismatch(self):
        # The real v0.14.0 manifest against its own VERSION: 279 != 1400.
        with tempfile.TemporaryDirectory() as tmp:
            version = self._version_file(tmp, "0.14.0 # x-release-please-version\n")
            apk = _write_zip(tmp, "doggiehood-v0.14.0.apk", {"AndroidManifest.xml": _v0_14_0_manifest_bytes()})
            code, out = self._run(["--version-file", version, apk])
        self.assertEqual(code, 1)
        self.assertIn("::error title=Release versionCode check::", out)
        self.assertIn("doggiehood-v0.14.0.apk", out)
        self.assertIn("279", out)
        self.assertIn("1400", out)

    def test_fails_clearly_on_an_unreadable_artifact(self):
        with tempfile.TemporaryDirectory() as tmp:
            version = self._version_file(tmp, "0.18.0\n")
            apk = os.path.join(tmp, "broken.apk")
            with open(apk, "wb") as handle:
                handle.write(b"not a zip")
            code, out = self._run(["--version-file", version, apk])
        self.assertEqual(code, 1)
        self.assertIn("::error title=Release versionCode check::", out)
        self.assertIn("broken.apk", out)

    def test_fails_clearly_on_a_version_the_formula_cannot_encode(self):
        with tempfile.TemporaryDirectory() as tmp:
            version = self._version_file(tmp, "0.1.100\n")
            code, out = self._run(["--print-expected", version])
        self.assertEqual(code, 1)
        self.assertIn("::error title=Release versionCode check::", out)

    def test_print_expected_prints_only_the_code(self):
        with tempfile.TemporaryDirectory() as tmp:
            version = self._version_file(tmp, "0.18.0 # x-release-please-version\n")
            code, out = self._run(["--print-expected", version])
        self.assertEqual(code, 0)
        self.assertEqual(out.strip(), "1800")


class WorkflowWiringTests(unittest.TestCase):
    def _read(self, name):
        with open(os.path.join(WORKFLOWS, name)) as handle:
            return handle.read()

    def test_release_workflows_compute_the_code_from_version_not_the_commit_count(self):
        for name in RELEASE_WORKFLOWS:
            with self.subTest(workflow=name):
                text = self._read(name)
                self.assertNotIn("rev-list", text)
                self.assertIn("verify_release_version_code.py --print-expected VERSION", text)

    def test_release_workflows_pass_the_formula_code_to_all_three_builds(self):
        for name in RELEASE_WORKFLOWS:
            with self.subTest(workflow=name):
                inputs = re.findall(r"androidVersionCode:\s*(.+)", self._read(name))
                self.assertEqual(len(inputs), 3)
                for value in inputs:
                    self.assertEqual(value.strip(), "${{ steps.version.outputs.code }}")

    def test_release_workflows_gate_all_three_assets_before_upload(self):
        for name in RELEASE_WORKFLOWS:
            with self.subTest(workflow=name):
                text = self._read(name)
                gate = re.search(
                    r"verify_release_version_code\.py --version-file VERSION \\\s*"
                    r'"doggiehood-\$\{TAG\}\.apk" "doggiehood-\$\{TAG\}-emulator\.apk" "doggiehood-\$\{TAG\}\.aab"',
                    text)
                self.assertIsNotNone(gate, "{0} must run the versionCode gate on all three assets".format(name))
                self.assertLess(gate.start(), text.index("gh release upload"))
                self.assertIn('-p "test_verify_release_version_code.py"', text)

    def test_debug_workflows_stay_on_the_commit_count(self):
        for name in DEBUG_WORKFLOWS:
            with self.subTest(workflow=name):
                text = self._read(name)
                self.assertIn('VERSION_CODE="$(git rev-list --count HEAD)"', text)
                self.assertNotIn("verify_release_version_code.py --print-expected", text)

    def test_ci_tests_runs_this_suite_on_every_pr(self):
        self.assertIn('-p "test_verify_release_version_code.py"', self._read("ci-tests.yml"))


if __name__ == "__main__":
    unittest.main()
