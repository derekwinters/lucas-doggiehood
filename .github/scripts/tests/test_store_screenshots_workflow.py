"""Guards the store screenshot verify job (issue #868).

Invariant — a store screenshot is never re-recorded by CI
(docs/specs/store-listing.md, STORE-SHOT-018). The workflow that renders the
store screenshots may only render and compare: read-only repository
permissions, only the capture's Verify entry point, nothing that commits or
pushes, and it draws on the software renderer (never -nographics) in the one
container image whose xvfb screen fits the 2560x1440 frame.

STORE_SCREENSHOTS_WORKFLOW may point the tests at another file, which is how
the red phase was shown against a workflow that could write.
"""

import os
import re
import unittest

import yaml

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
WORKFLOW_PATH = os.environ.get(
    "STORE_SCREENSHOTS_WORKFLOW",
    os.path.join(REPO_ROOT, ".github", "workflows", "store-screenshots.yml"))
DOCKERFILE_PATH = os.path.join(REPO_ROOT, ".github", "store-screenshots", "Dockerfile")

VERIFY_METHOD = "Doggiehood.Unity.Editor.StoreScreenshotCapture.Verify"
WRITE_COMMANDS = re.compile(r"\bgit\s+(push|commit)\b|StoreScreenshotCapture\.Record|contents:\s*write")


def load():
    with open(WORKFLOW_PATH, encoding="utf-8") as f:
        return yaml.safe_load(f)


def raw():
    with open(WORKFLOW_PATH, encoding="utf-8") as f:
        return f.read()


def steps():
    for job in load()["jobs"].values():
        for step in job.get("steps", []):
            yield job, step


class StoreScreenshotsWorkflowTests(unittest.TestCase):
    def test_repository_permissions_are_read_only(self):
        workflow = load()
        self.assertEqual(workflow.get("permissions"), {"contents": "read"})
        for name, job in workflow["jobs"].items():
            self.assertIn(job.get("permissions", {"contents": "read"}), ({"contents": "read"},), name)

    def test_every_unity_run_is_the_verify_entry_point(self):
        unity_steps = [s for _, s in steps() if str(s.get("uses", "")).startswith("game-ci/")]
        self.assertTrue(unity_steps, "the workflow renders the shots")
        for step in unity_steps:
            self.assertEqual(step["with"]["buildMethod"], VERIFY_METHOD)

    def test_nothing_commits_pushes_or_records(self):
        self.assertIsNone(WRITE_COMMANDS.search(raw()))

    def test_it_runs_on_pull_requests_only(self):
        # PyYAML reads the bare `on:` key as boolean True.
        triggers = load().get(True) or load().get("on")
        self.assertEqual(set(triggers), {"pull_request"})

    def test_it_renders_on_the_software_renderer_never_nographics(self):
        for _, step in steps():
            params = str(step.get("with", {}).get("customParameters", ""))
            self.assertNotIn("-nographics", params)
        unity_steps = [s for _, s in steps() if str(s.get("uses", "")).startswith("game-ci/")]
        for step in unity_steps:
            self.assertIn("-force-glcore", step["with"]["customParameters"])
            self.assertIn("customImage", step["with"])

    def test_the_image_gives_xvfb_a_screen_the_size_of_the_frame(self):
        with open(DOCKERFILE_PATH, encoding="utf-8") as f:
            dockerfile = f.read()
        self.assertIn('-screen 0 2560x1440x24', dockerfile)
        self.assertIn("xvfb-run", dockerfile)


if __name__ == "__main__":
    unittest.main()
