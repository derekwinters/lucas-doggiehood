"""Unit tests for the release completeness check (issue #989).

After the uploads, both release workflows list the release's assets and fail
unless they are exactly the expected names: the device APK, the emulator APK,
the app bundle, and `store-listing-<tag>.zip` unless the listing was skipped
for a tag that predates it (docs/specs/store-listing.md, "Release packaging",
STORE-LIST-003 and STORE-LIST-004).
"""

import io
import json
import os
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import verify_release_assets  # noqa: E402
from verify_release_assets import assess, expected_assets, parse_assets  # noqa: E402

TAG = "v0.19.0"
APKS_AND_BUNDLE = {
    "doggiehood-v0.19.0.apk",
    "doggiehood-v0.19.0-emulator.apk",
    "doggiehood-v0.19.0.aab",
}
ALL_FOUR = APKS_AND_BUNDLE | {"store-listing-v0.19.0.zip"}


class ExpectedAssetsTests(unittest.TestCase):
    def test_a_release_expects_both_apks_the_bundle_and_the_listing(self):
        self.assertEqual(expected_assets(TAG, listing=True), ALL_FOUR)

    def test_a_skipped_listing_expects_no_zip(self):
        self.assertEqual(expected_assets(TAG, listing=False), APKS_AND_BUNDLE)


class AssessTests(unittest.TestCase):
    def test_all_four_expected_names_pass(self):
        self.assertEqual(assess(ALL_FOUR, TAG, listing=True), [])

    def test_a_missing_asset_fails_naming_it(self):
        problems = assess(ALL_FOUR - {"doggiehood-v0.19.0.aab"}, TAG, listing=True)
        self.assertEqual(len(problems), 1)
        self.assertIn("missing", problems[0])
        self.assertIn("doggiehood-v0.19.0.aab", problems[0])

    def test_a_missing_listing_zip_fails(self):
        problems = assess(APKS_AND_BUNDLE, TAG, listing=True)
        self.assertEqual(len(problems), 1)
        self.assertIn("store-listing-v0.19.0.zip", problems[0])

    def test_an_extra_asset_fails_naming_it(self):
        problems = assess(ALL_FOUR | {"doggiehood-v0.18.0.apk"}, TAG, listing=True)
        self.assertEqual(len(problems), 1)
        self.assertIn("unexpected", problems[0])
        self.assertIn("doggiehood-v0.18.0.apk", problems[0])

    def test_a_skipped_listing_passes_without_the_zip(self):
        self.assertEqual(assess(APKS_AND_BUNDLE, TAG, listing=False), [])

    def test_a_zip_when_the_listing_was_skipped_is_unexpected(self):
        problems = assess(ALL_FOUR, TAG, listing=False)
        self.assertEqual(len(problems), 1)
        self.assertIn("store-listing-v0.19.0.zip", problems[0])

    def test_an_empty_release_fails_for_every_asset(self):
        self.assertEqual(len(assess(set(), TAG, listing=True)), len(ALL_FOUR))


class ParseAssetsTests(unittest.TestCase):
    def test_reads_names_from_gh_release_view_json(self):
        text = json.dumps({"assets": [{"name": name, "size": 1} for name in sorted(ALL_FOUR)]})
        self.assertEqual(parse_assets(text), ALL_FOUR)

    def test_a_release_with_no_assets_parses_to_nothing(self):
        self.assertEqual(parse_assets(json.dumps({"assets": []})), set())

    def test_malformed_json_is_rejected(self):
        with self.assertRaises(ValueError):
            parse_assets("not json")

    def test_json_without_an_assets_list_is_rejected(self):
        with self.assertRaises(ValueError):
            parse_assets(json.dumps({"name": TAG}))


class MainTests(unittest.TestCase):
    def _run(self, names, *flags):
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "assets.json")
            with open(path, "w", encoding="utf-8") as handle:
                json.dump({"assets": [{"name": name} for name in sorted(names)]}, handle)
            with redirect_stdout(io.StringIO()), redirect_stderr(io.StringIO()):
                return verify_release_assets.main(["--tag", TAG, "--assets-json", path, *flags])

    def test_exit_zero_when_the_release_is_complete(self):
        self.assertEqual(self._run(ALL_FOUR, "--listing", "true"), 0)

    def test_exit_one_when_an_asset_is_missing(self):
        self.assertEqual(self._run(APKS_AND_BUNDLE, "--listing", "true"), 1)

    def test_listing_false_expects_no_zip(self):
        self.assertEqual(self._run(APKS_AND_BUNDLE, "--listing", "false"), 0)

    def test_fails_closed_on_an_unreadable_assets_file(self):
        with redirect_stdout(io.StringIO()), redirect_stderr(io.StringIO()):
            code = verify_release_assets.main(
                ["--tag", TAG, "--listing", "true", "--assets-json", "/nonexistent.json"])
        self.assertEqual(code, 1)


REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(
    os.path.dirname(os.path.abspath(__file__)))))
WORKFLOWS = os.path.join(REPO_ROOT, ".github", "workflows")
RELEASE_WORKFLOWS = ("release-please.yml", "release-build.yml")
LISTING_CHECK = ".github/scripts/store_listing.py --check"
PACKAGER = ".github/scripts/package_store_listing.py"
COMPLETENESS = ".github/scripts/verify_release_assets.py"
UPLOAD_STEP = "- name: Attach the release assets"
FIRST_BUILD = "uses: game-ci/unity-builder"
TEST_FILES = ("test_package_store_listing.py", "test_verify_release_assets.py")


def _code_lines(name):
    with open(os.path.join(WORKFLOWS, name), encoding="utf-8") as handle:
        return [line for line in handle.read().splitlines()
                if not line.strip().startswith("#")]


def _first(lines, needle):
    found = [i for i, line in enumerate(lines) if needle in line]
    return found[0] if found else None


class ReleaseWorkflowWiringTests(unittest.TestCase):
    """STORE-LIST-001..004: the release checks, packages, attaches and verifies the listing."""

    def test_ci_tests_runs_both_test_files_on_every_pr(self):
        text = "\n".join(_code_lines("ci-tests.yml"))
        for test_file in TEST_FILES:
            with self.subTest(test_file=test_file):
                self.assertIn('-p "{0}"'.format(test_file), text)

    def test_every_release_workflow_unit_tests_both_scripts(self):
        for workflow in RELEASE_WORKFLOWS:
            text = "\n".join(_code_lines(workflow))
            for test_file in TEST_FILES:
                with self.subTest(workflow=workflow, test_file=test_file):
                    self.assertIn('-p "{0}"'.format(test_file), text)

    def test_the_listing_check_runs_at_the_tag_before_any_build(self):
        for workflow in RELEASE_WORKFLOWS:
            with self.subTest(workflow=workflow):
                lines = _code_lines(workflow)
                check = _first(lines, LISTING_CHECK)
                build = _first(lines, FIRST_BUILD)
                self.assertIsNotNone(check, "{0} never runs {1}".format(workflow, LISTING_CHECK))
                self.assertLess(check, build, "the listing check must run before any build")

    def test_the_release_never_generates_listing_content(self):
        """The invariant: store_listing.py only ever runs with --check in a release."""
        for workflow in RELEASE_WORKFLOWS:
            runs = [line for line in _code_lines(workflow)
                    if "python3 .github/scripts/store_listing.py" in line]
            with self.subTest(workflow=workflow):
                self.assertTrue(runs, "{0} never runs the listing check".format(workflow))
                for line in runs:
                    self.assertIn("--check", line)

    def test_the_listing_is_packaged_and_attached_before_the_completeness_check(self):
        for workflow in RELEASE_WORKFLOWS:
            with self.subTest(workflow=workflow):
                lines = _code_lines(workflow)
                package = _first(lines, PACKAGER + " --output")
                upload = _first(lines, UPLOAD_STEP)
                zip_upload = _first(lines, 'store-listing-${TAG}.zip" --clobber')
                view = _first(lines, 'gh release view "$TAG" --json assets')
                verify = _first(lines, COMPLETENESS)
                for name, index in (("packaging", package), ("upload step", upload),
                                    ("zip upload", zip_upload), ("asset listing", view),
                                    ("completeness check", verify)):
                    self.assertIsNotNone(index, "{0} has no {1}".format(workflow, name))
                self.assertLess(package, upload)
                self.assertLess(upload, zip_upload)
                self.assertLess(zip_upload, view)
                self.assertLess(view, verify)

    def test_only_the_backfill_may_skip_a_tag_that_predates_the_listing(self):
        backfill = "\n".join(_code_lines("release-build.yml"))
        self.assertIn("::notice", backfill)
        self.assertIn('echo "attach=false"', backfill)
        release = "\n".join(_code_lines("release-please.yml"))
        self.assertNotIn('echo "attach=false"', release)


if __name__ == "__main__":
    unittest.main()
