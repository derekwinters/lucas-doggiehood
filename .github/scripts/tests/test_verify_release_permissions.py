"""Unit tests for the release permission gate (issue #867).

Google Play shows players every permission an app requests, and the data
safety form has to agree with them. The product scope says the game never
makes a network call (docs/specs/product-scope.md, Connectivity), but Unity
can add `android.permission.INTERNET` to the manifest on its own.

**Invariant — the release manifest requests only permissions on the committed
allow-list, and never `INTERNET`.** These tests pin the pieces that enforce it:

* the committed allow-list file — every entry carries a reason, and none is a
  hard-denied network permission;
* `verify_release_permissions.assess`, the pure pass/fail call the release jobs
  make on the just-built APKs — reading the permissions with the repo's one
  binary-manifest parser, imported rather than copied;
* the workflow wiring — both release workflows unit-test and run the gate on
  the device and emulator APKs before anything is uploaded, and every PR logs
  the permissions of the debug APK it built.
"""

import io
import os
import sys
import tempfile
import unittest
import zipfile
from contextlib import redirect_stdout

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import verify_emulator_build_variant  # noqa: E402

import verify_release_permissions  # noqa: E402
from verify_release_permissions import (  # noqa: E402
    HARD_DENIED,
    InvalidAllowlist,
    MalformedManifest,
    Requested,
    assess,
    parse_allowlist,
    read_apk_permissions,
)

FIXTURES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fixtures")
SHIPPED_MANIFEST = os.path.join(FIXTURES, "doggiehood-v0.14.0-emulator-AndroidManifest.axml")
# A current build, with the bug-report share plug-in (#695): the debug APK
# pr-build.yml built for PR #1182, captured from the job log.
CURRENT_DEBUG_MANIFEST = os.path.join(FIXTURES, "doggiehood-pr1182-debug-AndroidManifest.axml")

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(
    os.path.dirname(os.path.abspath(__file__)))))
ALLOWLIST = os.path.join(REPO_ROOT, ".github", "release-permissions-allowlist.txt")
WORKFLOWS = os.path.join(REPO_ROOT, ".github", "workflows")

INTERNET = "android.permission.INTERNET"
ACCESS_NETWORK_STATE = "android.permission.ACCESS_NETWORK_STATE"
VIBRATE = "android.permission.VIBRATE"
PACKAGE = "io.github.derekwinters.doggiehood"
EMULATOR_PACKAGE = PACKAGE + ".emulator"
DYNAMIC_RECEIVER = "DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION"

RELEASE_WORKFLOWS = ("release-please.yml", "release-build.yml")
GATE_SCRIPT = ".github/scripts/verify_release_permissions.py"
GATE_TESTS = "test_verify_release_permissions.py"
UPLOAD_STEP = "Attach the release assets"


def _fixture_bytes(path=SHIPPED_MANIFEST):
    with open(path, "rb") as handle:
        return handle.read()


def _requests(*permissions, package=PACKAGE):
    return Requested(package=package, permissions=list(permissions))


def _apk(directory, manifest, name="doggiehood.apk"):
    path = os.path.join(directory, name)
    with zipfile.ZipFile(path, "w") as apk:
        apk.writestr("AndroidManifest.xml", manifest)
    return path


def _allowlist_file(directory, text):
    path = os.path.join(directory, "allowlist.txt")
    with open(path, "w", encoding="utf-8") as handle:
        handle.write(text)
    return path


class SharedParserTests(unittest.TestCase):
    def test_the_gate_reuses_the_one_binary_manifest_parser(self):
        self.assertIs(
            verify_release_permissions.read_manifest_permissions,
            verify_emulator_build_variant.read_manifest_permissions,
        )


class HardDeniedTests(unittest.TestCase):
    def test_internet_and_network_state_are_hard_denied(self):
        self.assertIn(INTERNET, HARD_DENIED)
        self.assertIn(ACCESS_NETWORK_STATE, HARD_DENIED)


class ParseAllowlistTests(unittest.TestCase):
    def test_comments_and_blank_lines_are_ignored(self):
        text = "# header\n\n  # indented comment\n"
        self.assertEqual(parse_allowlist(text), {})

    def test_an_entry_carries_its_reason(self):
        text = "{0}  # haptics on a bark\n".format(VIBRATE)
        self.assertEqual(parse_allowlist(text), {VIBRATE: "haptics on a bark"})

    def test_an_entry_without_a_reason_is_rejected(self):
        with self.assertRaises(InvalidAllowlist):
            parse_allowlist("{0}\n".format(VIBRATE))

    def test_an_entry_with_an_empty_reason_is_rejected(self):
        with self.assertRaises(InvalidAllowlist):
            parse_allowlist("{0}  #   \n".format(VIBRATE))


class CommittedAllowlistTests(unittest.TestCase):
    def _committed(self):
        with open(ALLOWLIST, encoding="utf-8") as handle:
            return parse_allowlist(handle.read())

    def test_every_committed_entry_has_a_reason(self):
        for name, reason in self._committed().items():
            with self.subTest(permission=name):
                self.assertTrue(reason.strip())

    def test_no_hard_denied_permission_is_allow_listed(self):
        self.assertFalse(set(self._committed()) & HARD_DENIED)

    def test_a_real_current_build_passes_the_committed_allow_list(self):
        # The debug build differs from the release only in its .debug id, so
        # what it requests is what a release requests (under its own id).
        manifest = _fixture_bytes(CURRENT_DEBUG_MANIFEST)
        requested = Requested(
            package=verify_emulator_build_variant.read_manifest_package(manifest),
            permissions=verify_emulator_build_variant.read_manifest_permissions(manifest))
        verdict = assess({"debug.apk": requested}, self._committed())
        self.assertTrue(verdict.ok, verdict.reasons)


class AssessTests(unittest.TestCase):
    def test_an_apk_requesting_nothing_passes(self):
        self.assertTrue(assess({"a.apk": _requests()}, {}).ok)

    def test_an_allow_listed_permission_passes(self):
        verdict = assess({"a.apk": _requests(VIBRATE)}, {VIBRATE: "haptics"})
        self.assertTrue(verdict.ok, verdict.reasons)

    def test_a_permission_missing_from_the_allow_list_fails(self):
        verdict = assess({"a.apk": _requests(VIBRATE)}, {})
        self.assertFalse(verdict.ok)
        self.assertEqual(len(verdict.reasons), 1)
        self.assertIn("a.apk", verdict.reasons[0])
        self.assertIn(VIBRATE, verdict.reasons[0])

    def test_internet_fails_even_when_allow_listed(self):
        verdict = assess({"a.apk": _requests(INTERNET)}, {INTERNET: "someone added it"})
        self.assertFalse(verdict.ok)
        self.assertIn(INTERNET, verdict.reasons[0])

    def test_network_state_fails_even_when_allow_listed(self):
        verdict = assess(
            {"a.apk": _requests(ACCESS_NETWORK_STATE)},
            {ACCESS_NETWORK_STATE: "someone added it"})
        self.assertFalse(verdict.ok)
        self.assertIn(ACCESS_NETWORK_STATE, verdict.reasons[0])

    def test_every_offending_permission_in_every_apk_is_reported(self):
        verdict = assess(
            {"a.apk": _requests(INTERNET, VIBRATE), "b.apk": _requests(VIBRATE)}, {})
        self.assertFalse(verdict.ok)
        self.assertEqual(len(verdict.reasons), 3)

    def test_no_artifacts_is_not_a_pass(self):
        self.assertFalse(assess({}, {}).ok)


class ApplicationIdPlaceholderTests(unittest.TestCase):
    """androidx.core names its permission after the app, so the device,
    emulator and debug builds each request a different string. The allow-list
    writes it the way the library manifest does, with Gradle's placeholder,
    expanded per APK to that APK's own applicationId."""

    ALLOWLIST = {"${applicationId}." + DYNAMIC_RECEIVER: "androidx.core"}

    def test_the_placeholder_matches_each_apks_own_application_id(self):
        verdict = assess({
            "device.apk": _requests(PACKAGE + "." + DYNAMIC_RECEIVER),
            "emulator.apk": _requests(
                EMULATOR_PACKAGE + "." + DYNAMIC_RECEIVER, package=EMULATOR_PACKAGE),
        }, self.ALLOWLIST)
        self.assertTrue(verdict.ok, verdict.reasons)

    def test_the_placeholder_does_not_match_another_apps_permission(self):
        verdict = assess(
            {"device.apk": _requests("com.example.other." + DYNAMIC_RECEIVER)},
            self.ALLOWLIST)
        self.assertFalse(verdict.ok)


class ReadApkPermissionsTests(unittest.TestCase):
    def test_reads_the_permissions_from_an_apk(self):
        with tempfile.TemporaryDirectory() as directory:
            self.assertEqual(
                read_apk_permissions(_apk(directory, _fixture_bytes())),
                Requested(package="com.derekwinters.doggiehood", permissions=[]))

    def test_rejects_an_apk_with_no_manifest(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "empty.apk")
            with zipfile.ZipFile(path, "w") as apk:
                apk.writestr("classes.dex", b"stub")
            with self.assertRaises(MalformedManifest):
                read_apk_permissions(path)

    def test_rejects_a_file_that_is_not_an_apk(self):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "not.apk")
            with open(path, "wb") as handle:
                handle.write(b"not a zip")
            with self.assertRaises(MalformedManifest):
                read_apk_permissions(path)


class MainTests(unittest.TestCase):
    def _run(self, argv):
        with redirect_stdout(io.StringIO()) as out:
            code = verify_release_permissions.main(argv)
        return code, out.getvalue()

    def test_exit_zero_when_every_permission_is_allowed(self):
        with tempfile.TemporaryDirectory() as directory:
            apk = _apk(directory, _fixture_bytes())
            allowlist = _allowlist_file(directory, "# empty\n")
            code, _ = self._run(["--allowlist", allowlist, apk])
            self.assertEqual(code, 0)

    def test_fails_closed_on_an_unreadable_manifest(self):
        with tempfile.TemporaryDirectory() as directory:
            apk = _apk(directory, b'<?xml version="1.0"?><manifest/>')
            allowlist = _allowlist_file(directory, "# empty\n")
            code, out = self._run(["--allowlist", allowlist, apk])
            self.assertEqual(code, 1)
            self.assertIn("::error", out)

    def test_fails_closed_on_an_invalid_allowlist(self):
        with tempfile.TemporaryDirectory() as directory:
            apk = _apk(directory, _fixture_bytes())
            allowlist = _allowlist_file(directory, "{0}\n".format(VIBRATE))
            code, _ = self._run(["--allowlist", allowlist, apk])
            self.assertEqual(code, 1)

    def test_parse_only_logs_the_permissions_without_judging(self):
        with tempfile.TemporaryDirectory() as directory:
            apk = _apk(directory, _fixture_bytes())
            code, out = self._run(["--parse-only", apk])
            self.assertEqual(code, 0)
            self.assertIn("doggiehood.apk", out)

    def test_parse_only_still_fails_on_an_unreadable_manifest(self):
        with tempfile.TemporaryDirectory() as directory:
            apk = _apk(directory, b"not binary xml")
            code, _ = self._run(["--parse-only", apk])
            self.assertEqual(code, 1)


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
                self.assertNotIn("--parse-only", invocation)
                self.assertIn('"doggiehood-${TAG}.apk"', invocation)
                self.assertIn('"doggiehood-${TAG}-emulator.apk"', invocation)

    def test_ci_tests_runs_the_gate_tests_on_every_pr(self):
        self.assertIn('-p "{0}"'.format(GATE_TESTS), _workflow_text("ci-tests.yml"))

    def test_pr_build_logs_the_debug_apk_permissions(self):
        lines = _code_lines(_workflow_text("pr-build.yml"))
        gate = [line for line in lines if GATE_SCRIPT in line]
        self.assertTrue(gate, "pr-build.yml never runs {0}".format(GATE_SCRIPT))
        self.assertIn("--parse-only", gate[0])


if __name__ == "__main__":
    unittest.main()
