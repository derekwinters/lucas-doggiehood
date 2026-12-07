"""Unit tests for the release target-API-level gate (issue #865).

Google Play refuses new apps and updates that target an Android API level below
its current floor (API 36 / Android 16 for submissions from 31 August 2026).
The project used to leave `AndroidTargetSdkVersion` at `0` — Unity's
"Automatic (highest installed)" — so the level a release targeted was whatever
platform the CI image happened to carry, not a decision.

**Invariant — the release build's target API level is pinned in the repository
and never falls below Play's current requirement; it is never left to whatever
SDK the build machine has installed.** These tests pin the three halves that
enforce it:

* the committed `ProjectSettings.asset` value (not Automatic, never below the
  pinned floor);
* `verify_target_sdk.assess`, the pure pass/fail call the release jobs make on
  the just-built APKs — reading the target with the repo's one binary-manifest
  parser, imported rather than copied;
* the workflow wiring — both release workflows unit-test and run the gate on
  the device and emulator APKs before anything is uploaded, and no Android
  build step overrides the committed target on the command line.
"""

import os
import re
import sys
import tempfile
import unittest
import zipfile

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import verify_emulator_build_variant  # noqa: E402

import verify_target_sdk  # noqa: E402
from verify_target_sdk import (  # noqa: E402
    REQUIRED_TARGET_SDK,
    MalformedManifest,
    assess,
    read_apk_target_sdk,
)

FIXTURES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fixtures")
SHIPPED_MANIFEST = os.path.join(FIXTURES, "doggiehood-v0.14.0-emulator-AndroidManifest.axml")

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(
    os.path.dirname(os.path.abspath(__file__)))))
PROJECT_SETTINGS = os.path.join(REPO_ROOT, "ProjectSettings", "ProjectSettings.asset")
WORKFLOWS = os.path.join(REPO_ROOT, ".github", "workflows")

# Play's floor for new apps and updates from 31 August 2026: Android 16. Spelled
# out here rather than read back from the gate's constant, so lowering the
# constant fails a test instead of quietly lowering the bar.
PLAY_REQUIRED_TARGET_SDK = 36

# Unity's AndroidSdkVersions.AndroidApiLevelAuto serializes as 0.
AUTOMATIC_TARGET_SDK = 0

RELEASE_WORKFLOWS = ("release-please.yml", "release-build.yml")
ANDROID_BUILD_WORKFLOWS = RELEASE_WORKFLOWS + ("pr-build.yml", "rc-build.yml")
GATE_SCRIPT = ".github/scripts/verify_target_sdk.py"
GATE_TESTS = "test_verify_target_sdk.py"
UPLOAD_STEP = "Attach the release assets"


def _fixture_bytes():
    with open(SHIPPED_MANIFEST, "rb") as handle:
        return handle.read()


class PinnedRequirementTests(unittest.TestCase):
    def test_the_gate_pins_plays_current_requirement(self):
        self.assertEqual(REQUIRED_TARGET_SDK, PLAY_REQUIRED_TARGET_SDK)

    def test_the_gate_reuses_the_one_binary_manifest_parser(self):
        # There is exactly one binary-AndroidManifest parser in this repo, the
        # one proven against a real shipped manifest; a copy would drift.
        self.assertIs(
            verify_target_sdk.read_manifest_target_sdk,
            verify_emulator_build_variant.read_manifest_target_sdk,
        )


class CommittedTargetSdkTests(unittest.TestCase):
    """Pinned at the serialization level, so it holds without a Unity editor and
    before any APK exists. `AndroidApiLevel36 = 36` in Unity 6000.3's
    `AndroidSdkVersions`, and real projects serialize it as the integer."""

    def _committed_target_sdk(self):
        with open(PROJECT_SETTINGS, encoding="utf-8") as handle:
            source = handle.read()
        match = re.search(r"^  AndroidTargetSdkVersion: (\d+)$", source, re.MULTILINE)
        self.assertIsNotNone(
            match, "ProjectSettings.asset no longer has an AndroidTargetSdkVersion entry")
        return int(match.group(1))

    def test_the_target_is_not_left_on_automatic(self):
        self.assertNotEqual(
            self._committed_target_sdk(), AUTOMATIC_TARGET_SDK,
            "AndroidTargetSdkVersion 0 means 'highest SDK installed on the build "
            "machine' — the target must be a decision, not a CI-image accident")

    def test_the_target_meets_the_pinned_requirement(self):
        self.assertGreaterEqual(self._committed_target_sdk(), REQUIRED_TARGET_SDK)


class AssessTests(unittest.TestCase):
    def test_a_target_equal_to_the_requirement_passes(self):
        self.assertTrue(assess({"a.apk": 36}, 36).ok)

    def test_a_target_above_the_requirement_passes(self):
        self.assertTrue(assess({"a.apk": 37}, 36).ok)

    def test_a_target_below_the_requirement_fails(self):
        verdict = assess({"a.apk": 35}, 36)
        self.assertFalse(verdict.ok)
        self.assertEqual(len(verdict.reasons), 1)
        self.assertIn("a.apk", verdict.reasons[0])
        self.assertIn("35", verdict.reasons[0])

    def test_a_missing_target_fails(self):
        verdict = assess({"a.apk": None}, 36)
        self.assertFalse(verdict.ok)
        self.assertIn("a.apk", verdict.reasons[0])

    def test_every_low_artifact_is_reported_not_just_the_first(self):
        verdict = assess({"a.apk": 34, "b.apk": 36, "c.apk": 35}, 36)
        self.assertFalse(verdict.ok)
        self.assertEqual(len(verdict.reasons), 2)

    def test_no_artifacts_is_not_a_pass(self):
        self.assertFalse(assess({}, 36).ok)


class ReadApkTargetSdkTests(unittest.TestCase):
    def test_reads_the_target_from_an_apk(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "sample.apk")
            with zipfile.ZipFile(path, "w") as apk:
                apk.writestr("AndroidManifest.xml", _fixture_bytes())
            self.assertEqual(read_apk_target_sdk(path), 36)

    def test_rejects_an_apk_with_no_manifest(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "empty.apk")
            with zipfile.ZipFile(path, "w") as apk:
                apk.writestr("classes.dex", b"stub")
            with self.assertRaises(MalformedManifest):
                read_apk_target_sdk(path)

    def test_rejects_a_file_that_is_not_an_apk(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "not.apk")
            with open(path, "wb") as handle:
                handle.write(b"not a zip")
            with self.assertRaises(MalformedManifest):
                read_apk_target_sdk(path)


class MainTests(unittest.TestCase):
    def _apk(self, directory, manifest):
        path = os.path.join(directory, "doggiehood.apk")
        with zipfile.ZipFile(path, "w") as apk:
            apk.writestr("AndroidManifest.xml", manifest)
        return path

    def test_exit_zero_when_the_target_meets_the_requirement(self):
        with tempfile.TemporaryDirectory() as directory:
            self.assertEqual(verify_target_sdk.main([self._apk(directory, _fixture_bytes())]), 0)

    def test_exit_nonzero_when_the_target_cannot_be_read(self):
        renamed = _fixture_bytes().replace(
            "targetSdkVersion".encode("utf-16-le"), "targetSdkVersioX".encode("utf-16-le"))
        with tempfile.TemporaryDirectory() as directory:
            self.assertEqual(verify_target_sdk.main([self._apk(directory, renamed)]), 1)


def _workflow_text(name):
    with open(os.path.join(WORKFLOWS, name), encoding="utf-8") as handle:
        return handle.read()


def _code_lines(text):
    return [line for line in text.splitlines() if not line.strip().startswith("#")]


class ReleaseWorkflowWiringTests(unittest.TestCase):
    def test_every_release_workflow_unit_tests_the_gate(self):
        for workflow in RELEASE_WORKFLOWS:
            with self.subTest(workflow=workflow):
                self.assertIn('-p "{0}"'.format(GATE_TESTS), _workflow_text(workflow))

    def test_every_release_workflow_gates_both_apks_before_uploading(self):
        for workflow in RELEASE_WORKFLOWS:
            with self.subTest(workflow=workflow):
                lines = _code_lines(_workflow_text(workflow))
                gate = [i for i, line in enumerate(lines) if GATE_SCRIPT in line]
                self.assertTrue(gate, "{0} never runs {1}".format(workflow, GATE_SCRIPT))
                upload = [i for i, line in enumerate(lines)
                          if line.strip() == "- name: {0}".format(UPLOAD_STEP)]
                self.assertTrue(upload, "{0} has no '{1}' step".format(workflow, UPLOAD_STEP))
                self.assertLess(gate[0], upload[0], "the gate must run before any upload")

                invocation = " ".join(lines[gate[0]:gate[0] + 2])
                self.assertIn('"doggiehood-${TAG}.apk"', invocation)
                self.assertIn('"doggiehood-${TAG}-emulator.apk"', invocation)

    def test_ci_tests_runs_the_gate_tests_on_every_pr(self):
        self.assertIn('-p "{0}"'.format(GATE_TESTS), _workflow_text("ci-tests.yml"))


class NoCommandLineOverrideTests(unittest.TestCase):
    """The committed ProjectSettings value is the one source of the target. A
    unity-builder `androidTargetSdkVersion:` input would re-set it at build
    time, so a bump in ProjectSettings could be silently undone by a stale
    workflow value. game-ci's container entrypoint already installs
    `platforms;android-<committed value>` with sdkmanager before Unity starts."""

    def test_no_android_build_step_overrides_the_committed_target(self):
        for workflow in ANDROID_BUILD_WORKFLOWS:
            with self.subTest(workflow=workflow):
                for line in _code_lines(_workflow_text(workflow)):
                    self.assertNotIn("androidTargetSdkVersion:", line)


if __name__ == "__main__":
    unittest.main()
