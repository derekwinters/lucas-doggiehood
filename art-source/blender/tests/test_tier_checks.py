"""Triangle budget tiers by real size (#943), on plain data: no Blender needed.

  python3 -m unittest discover -s art-source/blender/tests

tier_checks.py holds the tier ceilings and the check a new set's export runs on its stats JSON:
a model that declares a tier and is over that tier's ceiling fails; a model with no tier (every
model approved before #943) is not checked.
"""
import json
import os
import sys
import tempfile
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(TESTS))
import tier_checks as T  # noqa: E402


class TierTable(unittest.TestCase):
    def test_each_agreed_tier_has_its_ceiling(self):
        self.assertEqual(T.ceiling("tiny"), 300)
        self.assertEqual(T.ceiling("small"), 800)
        self.assertEqual(T.ceiling("medium"), 3000)
        self.assertEqual(T.ceiling("hero-dog"), 4000)
        self.assertEqual(T.ceiling("hero-dog-lod1"), 1500)
        self.assertEqual(T.ceiling("hero-house"), 3000)

    def test_an_unknown_tier_is_rejected(self):
        with self.assertRaises(ValueError) as cm:
            T.ceiling("huge")
        self.assertIn("huge", str(cm.exception))

    def test_the_backstop_is_still_above_every_tier(self):
        for tier in T.TIERS:
            self.assertLessEqual(T.ceiling(tier), T.ART_BUDGET_TRIS, tier)


class OverCeiling(unittest.TestCase):
    """Invariant: a model's triangle count fits the tier for its real size."""

    def test_a_model_over_its_tier_ceiling_fails(self):
        problems = T.tier_problems({"chew_bone": {"tris": 1598, "tier": "tiny"}})
        self.assertEqual(len(problems), 1)
        self.assertIn("chew_bone", problems[0])
        self.assertIn("1598", problems[0])
        self.assertIn("tiny", problems[0])

    def test_a_model_at_its_ceiling_passes(self):
        self.assertEqual(T.tier_problems({"chew_bone": {"tris": 300, "tier": "tiny"}}), [])

    def test_a_model_under_its_ceiling_passes(self):
        self.assertEqual(T.tier_problems({"mailbox": {"tris": 150, "tier": "small"}}), [])

    def test_a_flat_stats_file_is_one_model(self):
        stats = {"name": "Delivery package", "tris": 400, "tier": "tiny"}
        self.assertEqual(len(T.tier_problems(stats)), 1)

    def test_an_unknown_declared_tier_is_a_problem_not_a_pass(self):
        problems = T.tier_problems({"bone": {"tris": 10, "tier": "huge"}})
        self.assertEqual(len(problems), 1)
        self.assertIn("huge", problems[0])


class NewModelsOnly(unittest.TestCase):
    def test_a_model_with_no_tier_is_not_checked(self):
        self.assertEqual(T.tier_problems({"toy_disc": {"tris": 1440, "tri_budget": 6000}}), [])

    def test_only_the_models_that_declare_a_tier_are_checked(self):
        stats = {"old": {"tris": 5000}, "new": {"tris": 900, "tier": "small"}}
        problems = T.tier_problems(stats)
        self.assertEqual(len(problems), 1)
        self.assertIn("new", problems[0])

    def test_every_committed_stats_file_passes(self):
        """Approved models declare no tier, so the check never fails them retroactively."""
        root = os.path.dirname(TESTS)
        for dirpath, dirnames, filenames in os.walk(root):
            dirnames[:] = [d for d in dirnames if d != "out"]
            for f in filenames:
                if f.endswith("_stats.json"):
                    with open(os.path.join(dirpath, f)) as fh:
                        self.assertEqual(T.tier_problems(json.load(fh)), [], f)


class ExportExit(unittest.TestCase):
    """What a new set's export runs after writing its stats JSON: non-zero over a ceiling."""

    def write(self, stats):
        fd, path = tempfile.mkstemp(suffix="_stats.json")
        with os.fdopen(fd, "w") as fh:
            json.dump(stats, fh)
        self.addCleanup(os.remove, path)
        return path

    def test_an_over_ceiling_stats_file_exits_non_zero(self):
        path = self.write({"bone": {"tris": 301, "tier": "tiny"}})
        self.assertNotEqual(T.main([path]), 0)

    def test_a_within_ceiling_stats_file_exits_zero(self):
        path = self.write({"bone": {"tris": 300, "tier": "tiny"}})
        self.assertEqual(T.main([path]), 0)

    def test_enforce_raises_system_exit_over_a_ceiling(self):
        path = self.write({"bone": {"tris": 301, "tier": "tiny"}})
        with self.assertRaises(SystemExit) as cm:
            T.enforce(path)
        self.assertNotEqual(cm.exception.code, 0)

    def test_enforce_returns_quietly_within_a_ceiling(self):
        path = self.write({"bone": {"tris": 120, "tier": "tiny"}})
        T.enforce(path)


if __name__ == "__main__":
    unittest.main()
