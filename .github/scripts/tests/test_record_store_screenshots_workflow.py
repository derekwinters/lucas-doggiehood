"""Guards the label-triggered store image re-record flow (issue #987).

Invariant — the recording workflow never pushes to the pull request's branch
(docs/specs/store-listing.md, STORE-SHOT-023..026). Store images reach `main`
only through a pull request diff that a person pushed: the recording job
force-pushes one commit to the bot-owned side branch
`store-screenshots/pr-<number>` and nowhere else, so the pull request's own
head is always a commit that a person pushed and CI verified.

It also pins the rest of the flow: only the `record-store-screenshots` label on
a same-repository pull request starts it, one recording runs at a time per pull
request, the label is always removed again, a missing UNITY_LICENSE fails the
job loudly, the record render is configured exactly like the verify render
(store-screenshots.yml), and the side branch is deleted when the pull request
closes.

RECORD_STORE_SCREENSHOTS_WORKFLOW / DELETE_STORE_SCREENSHOTS_WORKFLOW may point
the tests at other files.
"""

import os
import re
import unittest

import yaml

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
WORKFLOWS = os.path.join(REPO_ROOT, ".github", "workflows")
RECORD_PATH = os.environ.get(
    "RECORD_STORE_SCREENSHOTS_WORKFLOW", os.path.join(WORKFLOWS, "record-store-screenshots.yml"))
DELETE_PATH = os.environ.get(
    "DELETE_STORE_SCREENSHOTS_WORKFLOW", os.path.join(WORKFLOWS, "delete-store-screenshots-branch.yml"))
VERIFY_PATH = os.path.join(WORKFLOWS, "store-screenshots.yml")
CI_TESTS_PATH = os.path.join(WORKFLOWS, "ci-tests.yml")
LOCAL_SCRIPT_PATH = os.path.join(REPO_ROOT, "store", "record-screenshots.sh")

LABEL = "record-store-screenshots"
SIDE_REFSPEC = "HEAD:refs/heads/store-screenshots/pr-${{ github.event.pull_request.number }}"
SAME_REPO_GUARD = "github.event.pull_request.head.repo.full_name == github.repository"
RECORD_METHOD = "Doggiehood.Unity.Editor.StoreScreenshotCapture.Record"
VERIFY_METHOD = "Doggiehood.Unity.Editor.StoreScreenshotCapture.Verify"
STORE_IMAGE_PATHS = ("store/screenshots/raw", "fastlane/metadata/android/en-US/images")
GIT_PUSH = re.compile(r"\bgit\s+push\b[^\n]*")


def load(path):
    with open(path, encoding="utf-8") as f:
        return yaml.safe_load(f)


def triggers(workflow):
    # PyYAML reads the bare `on:` key as boolean True.
    return workflow.get(True) or workflow.get("on")


def only_job(workflow):
    jobs = list(workflow["jobs"].values())
    assert len(jobs) == 1, "one job per workflow"
    return jobs[0]


def run_scripts(job):
    return [str(step.get("run", "")) for step in job.get("steps", [])]


def game_ci_step(job):
    steps = [s for s in job["steps"] if str(s.get("uses", "")).startswith("game-ci/")]
    assert len(steps) == 1, "exactly one Unity render"
    return steps[0]


def step_running(job, needle):
    return [s for s in job["steps"] if needle in str(s.get("run", ""))]


class RecordWorkflowTriggerTests(unittest.TestCase):
    def setUp(self):
        self.workflow = load(RECORD_PATH)
        self.job = only_job(self.workflow)

    def test_it_runs_only_when_a_pull_request_is_labelled(self):
        self.assertEqual(triggers(self.workflow), {"pull_request": {"types": ["labeled"]}})

    def test_the_job_needs_the_record_label_and_a_same_repository_branch(self):
        condition = " ".join(str(self.job["if"]).split())
        self.assertIn(f"github.event.label.name == '{LABEL}'", condition)
        self.assertIn(SAME_REPO_GUARD, condition)
        self.assertIn("&&", condition)
        self.assertNotIn("||", condition)


class RecordWorkflowPushInvariantTests(unittest.TestCase):
    """Invariant — the recording workflow never pushes to the pull request's branch."""

    def setUp(self):
        with open(RECORD_PATH, encoding="utf-8") as f:
            self.raw = f.read()
        self.job = only_job(load(RECORD_PATH))

    def test_every_push_targets_only_the_side_branch(self):
        pushes = [p for script in run_scripts(self.job) for p in GIT_PUSH.findall(script)]
        self.assertTrue(pushes, "the recording is pushed somewhere")
        for push in pushes:
            self.assertIn(SIDE_REFSPEC, push)
            self.assertNotIn("head_ref", push)
            self.assertNotIn("head.ref", push)

    def test_the_workflow_never_names_the_pull_request_branch(self):
        self.assertNotIn("head_ref", self.raw)
        self.assertNotIn("pull_request.head.ref", self.raw)

    def test_it_checks_out_the_head_commit_not_the_branch(self):
        checkout = [s for s in self.job["steps"] if str(s.get("uses", "")).startswith("actions/checkout@")]
        self.assertEqual(len(checkout), 1)
        self.assertEqual(checkout[0]["with"]["ref"], "${{ github.event.pull_request.head.sha }}")

    def test_it_commits_only_the_store_image_paths(self):
        adds = [line.strip() for script in run_scripts(self.job)
                for line in script.splitlines() if re.search(r"\bgit\s+add\b", line)]
        self.assertEqual(len(adds), 1, adds)
        add = adds[0]
        self.assertNotRegex(add, r"\s(-A|--all|\.)(\s|$)")
        paths = add.split("--", 1)[1].split()
        self.assertEqual(tuple(paths), STORE_IMAGE_PATHS)

    def test_write_permissions_are_scoped_to_this_job(self):
        workflow = load(RECORD_PATH)
        self.assertEqual(workflow.get("permissions"), {"contents": "read"})
        self.assertEqual(self.job["permissions"], {"contents": "write", "pull-requests": "write"})


class RecordWorkflowConcurrencyAndLabelTests(unittest.TestCase):
    def setUp(self):
        self.workflow = load(RECORD_PATH)
        self.job = only_job(self.workflow)

    def test_one_recording_at_a_time_per_pull_request_and_label(self):
        concurrency = self.workflow["concurrency"]
        self.assertIn("${{ github.event.pull_request.number }}", concurrency["group"])
        self.assertIn("${{ github.event.label.name }}", concurrency["group"])
        self.assertIs(concurrency["cancel-in-progress"], False)

    def test_the_label_is_always_removed_at_the_end(self):
        removal = [s for s in self.job["steps"]
                   if f"labels/{LABEL}" in str(s.get("run", "")) and "DELETE" in str(s.get("run", ""))]
        self.assertEqual(len(removal), 1)
        self.assertIs(self.job["steps"][-1], removal[0])
        self.assertEqual(removal[0]["if"], "always()")


class RecordWorkflowUnityTests(unittest.TestCase):
    def setUp(self):
        self.job = only_job(load(RECORD_PATH))
        self.verify_workflow = load(VERIFY_PATH)
        self.verify_job = only_job(self.verify_workflow)

    def test_a_missing_unity_license_fails_the_job_by_name(self):
        checks = step_running(self.job, "UNITY_LICENSE")
        self.assertEqual(len(checks), 1)
        check = checks[0]
        self.assertEqual(check["env"]["UNITY_LICENSE"], "${{ secrets.UNITY_LICENSE }}")
        self.assertIn('-z "$UNITY_LICENSE"', check["run"])
        self.assertRegex(check["run"], r"::error[^\n]*UNITY_LICENSE")
        self.assertIn("exit 1", check["run"])
        self.assertNotIn("continue-on-error", check)
        render_index = self.job["steps"].index(game_ci_step(self.job))
        self.assertLess(self.job["steps"].index(check), render_index)

    def test_it_runs_the_record_entry_point(self):
        self.assertEqual(game_ci_step(self.job)["with"]["buildMethod"], RECORD_METHOD)

    def test_the_record_render_is_configured_exactly_like_the_verify_render(self):
        record, verify = game_ci_step(self.job), game_ci_step(self.verify_job)
        self.assertEqual(verify["with"]["buildMethod"], VERIFY_METHOD)
        self.assertEqual(record["uses"], verify["uses"])
        self.assertEqual(record["env"], verify["env"])
        strip = lambda w: {k: v for k, v in w.items() if k != "buildMethod"}
        self.assertEqual(strip(record["with"]), strip(verify["with"]))

    def test_it_builds_the_same_container_image_as_the_verify_render(self):
        record_workflow = load(RECORD_PATH)
        self.assertEqual(record_workflow["env"], self.verify_workflow["env"])
        record_build = step_running(self.job, "docker build")
        verify_build = step_running(self.verify_job, "docker build")
        self.assertEqual(len(record_build), 1)
        self.assertEqual(record_build[0]["run"], verify_build[0]["run"])

    def test_it_recomposes_the_store_images_from_the_new_captures(self):
        scripts = "\n".join(run_scripts(self.job))
        self.assertRegex(scripts, r"compose_screenshots\.py(?![^\n]*--check)")
        self.assertRegex(scripts, r"compose_feature_graphic\.py(?![^\n]*--check)")


class DeleteSideBranchWorkflowTests(unittest.TestCase):
    def setUp(self):
        self.workflow = load(DELETE_PATH)
        self.job = only_job(self.workflow)

    def test_it_runs_when_a_pull_request_closes_merged_or_not(self):
        self.assertEqual(triggers(self.workflow), {"pull_request": {"types": ["closed"]}})
        self.assertNotIn("merged", str(self.job.get("if", "")))

    def test_it_deletes_the_side_branch_and_tolerates_a_missing_one(self):
        scripts = "\n".join(run_scripts(self.job))
        self.assertIn("-X DELETE", scripts)
        self.assertIn("git/refs/heads/store-screenshots/pr-", scripts)
        self.assertIn("github.event.pull_request.number", scripts)
        self.assertRegex(scripts, r"Reference does not exist|404|422")

    def test_write_permissions_are_scoped_to_this_job(self):
        self.assertEqual(self.workflow.get("permissions"), {"contents": "read"})
        self.assertEqual(self.job["permissions"], {"contents": "write"})


class LocalRecordCommandTests(unittest.TestCase):
    def test_one_local_command_records_in_the_same_image_and_recomposes(self):
        with open(LOCAL_SCRIPT_PATH, encoding="utf-8") as f:
            script = f.read()
        self.assertTrue(os.access(LOCAL_SCRIPT_PATH, os.X_OK), "the script is executable")
        self.assertIn(".github/store-screenshots", script)
        self.assertIn("-executeMethod " + RECORD_METHOD, script)
        self.assertIn("-force-glcore", script)
        self.assertNotIn("-nographics", script)
        self.assertIn("compose_screenshots.py", script)
        self.assertIn("compose_feature_graphic.py", script)


class RunsInCiTests(unittest.TestCase):
    def test_ci_tests_runs_these_guards(self):
        with open(CI_TESTS_PATH, encoding="utf-8") as f:
            self.assertIn('-p "test_record_store_screenshots_workflow.py"', f.read())


if __name__ == "__main__":
    unittest.main()
