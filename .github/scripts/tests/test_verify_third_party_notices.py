"""Unit tests for the third-party notices release gate (issue #990).

The game ships two third-party pieces whose licences require a notice to go
with every copy: the DejaVu Sans UI font (Bitstream Vera licence) and the
androidx.core library (Apache 2.0). Their full licence texts are committed in
`Assets/StreamingAssets/ThirdPartyNotices/`, which Unity copies unchanged into
the APK's `assets/` and the app bundle's `base/assets/`.

**Invariant — a release never ships a third-party file without the notice its
licence requires.** These tests pin the pieces that enforce it on the built
binaries:

* `verify_third_party_notices.missing_notices`, the pure pass/fail call the
  release jobs make on the just-built APKs and bundle;
* the required list staying in step with the committed notices folder;
* the workflow wiring — both release workflows unit-test and run the gate before
  anything is uploaded or kept, every PR proves it on the debug APK and bundle
  it built, and ci-tests runs these tests on every PR.
"""

import io
import os
import sys
import tempfile
import unittest
import zipfile
from contextlib import redirect_stdout

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import verify_third_party_notices  # noqa: E402
from verify_third_party_notices import (  # noqa: E402
    AssetError,
    REQUIRED_NOTICES,
    missing_notices,
)

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(
    os.path.dirname(os.path.abspath(__file__)))))
NOTICES_SOURCE = os.path.join(REPO_ROOT, "Assets", "StreamingAssets", "ThirdPartyNotices")
WORKFLOWS = os.path.join(REPO_ROOT, ".github", "workflows")

GATE_SCRIPT = "verify_third_party_notices.py"
GATE_TESTS = "test_verify_third_party_notices.py"

DEJAVU = "ThirdPartyNotices/DejaVuSans-LICENSE.txt"
ANDROIDX = "ThirdPartyNotices/androidx.core-LICENSE.txt"
LICENCE_TEXT = b"licence text\n"


def _write_asset(directory, name, entries):
    """A zip at `directory/name` holding `entries` ({path: bytes})."""
    path = os.path.join(directory, name)
    with zipfile.ZipFile(path, "w") as archive:
        archive.writestr("AndroidManifest.xml", b"manifest")
        for entry, data in entries.items():
            archive.writestr(entry, data)
    return path


def _apk_entries(*notices):
    return {"assets/" + notice: LICENCE_TEXT for notice in notices}


def _bundle_entries(*notices):
    return {"base/assets/" + notice: LICENCE_TEXT for notice in notices}


class RequiredNoticesTests(unittest.TestCase):
    def test_both_licence_texts_are_required(self):
        self.assertIn(DEJAVU, REQUIRED_NOTICES)
        self.assertIn(ANDROIDX, REQUIRED_NOTICES)

    def test_the_required_list_matches_the_committed_notices_folder(self):
        committed = sorted(
            "ThirdPartyNotices/" + name for name in os.listdir(NOTICES_SOURCE)
            if not name.endswith(".meta"))
        self.assertEqual(sorted(REQUIRED_NOTICES), committed,
                         "every committed notice is checked in the build, and only those")


class MissingNoticesTests(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.dir = self._tmp.name

    def tearDown(self):
        self._tmp.cleanup()

    def test_an_apk_with_both_notices_passes(self):
        apk = _write_asset(self.dir, "game.apk", _apk_entries(DEJAVU, ANDROIDX))
        self.assertEqual(missing_notices(apk), [])

    def test_an_apk_without_the_notices_fails_naming_both(self):
        apk = _write_asset(self.dir, "game.apk", {})
        self.assertEqual(missing_notices(apk), ["assets/" + DEJAVU, "assets/" + ANDROIDX])

    def test_an_apk_missing_one_notice_names_only_that_one(self):
        apk = _write_asset(self.dir, "game.apk", _apk_entries(DEJAVU))
        self.assertEqual(missing_notices(apk), ["assets/" + ANDROIDX])

    def test_an_empty_notice_counts_as_missing(self):
        entries = _apk_entries(DEJAVU)
        entries["assets/" + ANDROIDX] = b""
        apk = _write_asset(self.dir, "game.apk", entries)
        self.assertEqual(missing_notices(apk), ["assets/" + ANDROIDX])

    def test_a_bundle_with_both_notices_in_its_base_module_passes(self):
        aab = _write_asset(self.dir, "game.aab", _bundle_entries(DEJAVU, ANDROIDX))
        self.assertEqual(missing_notices(aab), [])

    def test_a_bundle_without_the_notices_fails_naming_both(self):
        aab = _write_asset(self.dir, "game.aab", {})
        self.assertEqual(missing_notices(aab),
                         ["base/assets/" + DEJAVU, "base/assets/" + ANDROIDX])

    def test_a_bundle_with_the_notices_at_the_apk_path_fails(self):
        aab = _write_asset(self.dir, "game.aab", _apk_entries(DEJAVU, ANDROIDX))
        self.assertEqual(missing_notices(aab),
                         ["base/assets/" + DEJAVU, "base/assets/" + ANDROIDX])

    def test_a_file_that_is_not_a_zip_fails_closed(self):
        path = os.path.join(self.dir, "broken.apk")
        with open(path, "wb") as handle:
            handle.write(b"not a zip")
        with self.assertRaises(AssetError):
            missing_notices(path)

    def test_an_unknown_asset_type_fails_closed(self):
        path = _write_asset(self.dir, "game.zip", _apk_entries(DEJAVU, ANDROIDX))
        with self.assertRaises(AssetError):
            missing_notices(path)


class MainTests(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.dir = self._tmp.name

    def tearDown(self):
        self._tmp.cleanup()

    def _run(self, *paths):
        out = io.StringIO()
        with redirect_stdout(out):
            code = verify_third_party_notices.main(list(paths))
        return code, out.getvalue()

    def test_exit_zero_when_every_asset_carries_every_notice(self):
        apk = _write_asset(self.dir, "game.apk", _apk_entries(DEJAVU, ANDROIDX))
        aab = _write_asset(self.dir, "game.aab", _bundle_entries(DEJAVU, ANDROIDX))
        code, out = self._run(apk, aab)
        self.assertEqual(code, 0)
        self.assertIn("OK", out)

    def test_exit_nonzero_with_an_error_naming_the_missing_notice(self):
        apk = _write_asset(self.dir, "game.apk", _apk_entries(DEJAVU, ANDROIDX))
        aab = _write_asset(self.dir, "game.aab", _bundle_entries(DEJAVU))
        code, out = self._run(apk, aab)
        self.assertEqual(code, 1)
        self.assertIn("::error", out)
        self.assertIn("game.aab", out)
        self.assertIn("base/assets/" + ANDROIDX, out)

    def test_exit_nonzero_when_an_asset_cannot_be_read(self):
        path = os.path.join(self.dir, "broken.apk")
        with open(path, "wb") as handle:
            handle.write(b"not a zip")
        code, out = self._run(path)
        self.assertEqual(code, 1)
        self.assertIn("::error", out)


def _workflow_text(name):
    with open(os.path.join(WORKFLOWS, name), encoding="utf-8") as handle:
        return handle.read()


def _code_lines(text):
    return [line for line in text.splitlines() if not line.strip().startswith("#")]


def _step_index(lines, step):
    matches = [i for i, line in enumerate(lines) if line.strip() == "- name: {0}".format(step)]
    return matches[0] if matches else None


def _gate_index(lines):
    matches = [i for i, line in enumerate(lines)
               if "python3 .github/scripts/" + GATE_SCRIPT in line]
    return matches[0] if matches else None


class WorkflowWiringTests(unittest.TestCase):
    def test_release_build_unit_tests_the_gate(self):
        self.assertIn('-p "{0}"'.format(GATE_TESTS), _workflow_text("release-build.yml"))

    def test_release_build_gates_every_shipped_asset_before_uploading(self):
        lines = _code_lines(_workflow_text("release-build.yml"))
        gate = _gate_index(lines)
        self.assertIsNotNone(gate, "release-build.yml never runs {0}".format(GATE_SCRIPT))
        upload = _step_index(lines, "Attach the release assets")
        self.assertIsNotNone(upload)
        self.assertLess(gate, upload, "the gate must run before any upload")
        invocation = " ".join(lines[gate:gate + 2])
        self.assertIn('"doggiehood-${TAG}.apk"', invocation)
        self.assertIn('"doggiehood-${TAG}-emulator.apk"', invocation)
        self.assertIn('"doggiehood-${TAG}.aab"', invocation)

    def test_rc_build_unit_tests_the_gate(self):
        self.assertIn('-p "{0}"'.format(GATE_TESTS), _workflow_text("rc-build.yml"))

    def test_rc_build_gates_the_rc_apk_before_keeping_it(self):
        lines = _code_lines(_workflow_text("rc-build.yml"))
        gate = _gate_index(lines)
        self.assertIsNotNone(gate, "rc-build.yml never runs {0}".format(GATE_SCRIPT))
        upload = _step_index(lines, "Upload APK artifact")
        self.assertIsNotNone(upload)
        self.assertLess(gate, upload, "the gate must run before the RC APK is kept")
        self.assertIn("build/Android", " ".join(lines[gate - 6:gate + 1]))

    def test_pr_build_proves_the_gate_on_the_debug_apk_and_bundle(self):
        lines = _code_lines(_workflow_text("pr-build.yml"))
        gate = _gate_index(lines)
        self.assertIsNotNone(gate, "pr-build.yml never runs {0}".format(GATE_SCRIPT))
        bundle_build = _step_index(lines, "Build Android debug app bundle")
        self.assertIsNotNone(bundle_build)
        self.assertGreater(gate, bundle_build, "the proof needs the bundle built first")
        block = " ".join(lines[gate - 8:gate + 1])
        self.assertIn("build/Android", block)
        self.assertIn("build-bundle/Android", block)

    def test_ci_tests_runs_the_gate_tests_on_every_pr(self):
        self.assertIn('-p "{0}"'.format(GATE_TESTS), _workflow_text("ci-tests.yml"))


if __name__ == "__main__":
    unittest.main()
