"""Guards `.github/dependabot.yml` (issue #757).

Dependabot PRs must pass `pr-title-lint` (Conventional Commits) and the docs
gate without a human touching them, so the config has to carry the `chore`
prefix with scope and the `skip-docs` label on every ecosystem, and each
directory it names has to hold a manifest Dependabot can actually read.
"""

import os
import unittest

import yaml

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
CONFIG_PATH = os.path.join(REPO_ROOT, ".github", "dependabot.yml")

# ecosystem -> (directory, manifest glob suffix Dependabot reads there)
EXPECTED = {
    "github-actions": ("/", None),
    "nuget": ("/CoreTests/Doggiehood.Core.Tests", ".csproj"),
    "pip": ("/docs", "requirements.txt"),
}


def load():
    with open(CONFIG_PATH, encoding="utf-8") as f:
        return yaml.safe_load(f)


class DependabotConfigTests(unittest.TestCase):
    def test_version_is_2(self):
        self.assertEqual(load()["version"], 2)

    def test_each_expected_ecosystem_and_directory_present(self):
        found = {(u["package-ecosystem"], u["directory"]) for u in load()["updates"]}
        for eco, (directory, _) in EXPECTED.items():
            self.assertIn((eco, directory), found)

    def test_no_unexpected_ecosystems(self):
        ecos = {u["package-ecosystem"] for u in load()["updates"]}
        self.assertEqual(ecos, set(EXPECTED))

    def test_every_entry_uses_chore_prefix_with_scope(self):
        for u in load()["updates"]:
            cm = u.get("commit-message", {})
            self.assertEqual(cm.get("prefix"), "chore", u["package-ecosystem"])
            self.assertEqual(cm.get("include"), "scope", u["package-ecosystem"])

    def test_every_entry_applies_skip_docs(self):
        for u in load()["updates"]:
            self.assertIn("skip-docs", u.get("labels", []), u["package-ecosystem"])

    def test_every_entry_is_weekly_and_bounded(self):
        for u in load()["updates"]:
            self.assertEqual(u["schedule"]["interval"], "weekly", u["package-ecosystem"])
            self.assertLessEqual(u.get("open-pull-requests-limit", 99), 5, u["package-ecosystem"])

    def test_minor_and_patch_grouped_majors_excluded(self):
        for u in load()["updates"]:
            groups = u.get("groups", {})
            self.assertTrue(groups, u["package-ecosystem"])
            for g in groups.values():
                self.assertEqual(sorted(g["update-types"]), ["minor", "patch"])

    def test_each_directory_contains_a_readable_manifest(self):
        for u in load()["updates"]:
            eco = u["package-ecosystem"]
            path = os.path.join(REPO_ROOT, u["directory"].lstrip("/"))
            self.assertTrue(os.path.isdir(path), path)
            if eco == "github-actions":
                wf = os.path.join(REPO_ROOT, ".github", "workflows")
                self.assertTrue(any(n.endswith((".yml", ".yaml")) for n in os.listdir(wf)))
            else:
                suffix = EXPECTED[eco][1]
                self.assertTrue(any(n.endswith(suffix) for n in os.listdir(path)), path)


if __name__ == "__main__":
    unittest.main()
