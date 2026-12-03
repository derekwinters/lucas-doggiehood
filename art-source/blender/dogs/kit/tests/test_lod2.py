"""Every breed has a far LOD2 (#971): at most 400 triangles, its own 256 fur atlas, the same
32-joint skeleton as the full model, and the sit / stand ground contact LOD1 is held to.

  python3 art-source/blender/dogs/kit/tests/test_lod2.py           (seconds)
  python3 -m unittest discover -s art-source/blender/dogs/kit/tests

Plain Python. The level helpers and budget check need nothing else; the texture-size test imports
the kit under bpy==5.3.0 in a subprocess (skipped without it); the per-breed tests read each
approved breed's committed exports, so they hold for all 8 breeds without rebuilding them.
"""
import importlib.util
import json
import os
import subprocess
import sys
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
KIT = os.path.dirname(TESTS)
DOGS = os.path.dirname(KIT)
GOLDEN = os.path.join(DOGS, "golden-retriever")
sys.path.insert(0, KIT)

import dh_breed  # noqa: E402

BREEDS = ("golden-retriever", "labrador", "german-shepherd", "beagle", "french-bulldog", "puggle",
          "chihuahua", "frenchton")
LOD2_CEILING = 400          # #970 / #971: dog LOD2 is ~300-400 triangles; the top of the range is the ceiling
LOD2_ATLAS_PX = 256         # #971: LOD2's own fur atlas (1024 -> 512 -> 256)
JOINTS = 32
SIT_TOL = 0.01              # metres, the tolerance LOD1's sit check uses (export_dog.SIT_TOL)
SIT_ON_GROUND = ("haunches", "hocks", "hind_feet", "front_paws")


def has_bpy():
    return importlib.util.find_spec("bpy") is not None


def joint_names(gltf_path):
    with open(gltf_path) as fh:
        j = json.load(fh)
    return [j["nodes"][i]["name"] for i in j["skins"][0]["joints"]]


class LevelHelpers(unittest.TestCase):
    """The LOD is a level 0 | 1 | 2, not a boolean."""

    def test_levels_name_the_budget_keys(self):
        self.assertEqual(dh_breed.LEVELS, ("full", "lod1", "lod2"))

    def test_file_suffix_per_level(self):
        self.assertEqual([dh_breed.level_suffix(lv) for lv in (0, 1, 2)], ["", "_lod1", "_lod2"])
        self.assertEqual(dh_breed.level_suffix(False), "")
        self.assertEqual(dh_breed.level_suffix(True), "_lod1")

    def test_fur_atlas_prefix_per_level(self):
        self.assertEqual([dh_breed.fur_prefix(lv) for lv in (0, 1, 2)], ["dog_fur", "dog_fur_lod1", "dog_fur_lod2"])


class Lod2Budget(unittest.TestCase):

    def test_every_breed_caps_lod2_at_400(self):
        for b in BREEDS:
            with self.subTest(breed=b):
                budget = dh_breed.load(os.path.join(DOGS, b)).BUDGET
                self.assertEqual(budget, {"full": 4000, "lod1": 1500, "lod2": LOD2_CEILING})

    def test_lod2_over_its_budget_fails_the_check(self):
        budget = {"full": 4000, "lod1": 1500, "lod2": LOD2_CEILING}
        self.assertEqual(dh_breed.budget_errors(budget, 2, LOD2_CEILING), [])
        self.assertEqual(len(dh_breed.budget_errors(budget, 2, LOD2_CEILING + 1)), 1)
        # each level is held to its own budget, not another level's
        self.assertEqual(dh_breed.budget_errors(budget, 1, 1500), [])
        self.assertEqual(len(dh_breed.budget_errors(budget, 1, 1501)), 1)
        self.assertEqual(dh_breed.budget_errors(budget, 0, 4000), [])


@unittest.skipUnless(has_bpy(), "needs bpy==5.3.0")
class Lod2Atlas(unittest.TestCase):

    def test_tex_size_halves_per_level(self):
        code = ("import sys; sys.path.insert(0, %r); import dh_breed; dh_breed.use(%r); import bpy; import dh_dog as D; "
                "print('TEX', sorted(D.TEX_SIZE.items()))" % (KIT, GOLDEN))
        r = subprocess.run([sys.executable, "-c", code], capture_output=True, text=True, timeout=300)
        self.assertEqual(r.returncode, 0, r.stderr[-3000:])
        line = [ln for ln in r.stdout.splitlines() if ln.startswith("TEX ")][-1]
        self.assertEqual(line, "TEX [(0, 1024), (1, 512), (2, %d)]" % LOD2_ATLAS_PX)


class EveryBreedHasLod2(unittest.TestCase):
    """The committed exports of every approved breed (written by export_dog.py)."""

    def stats(self, b):
        with open(os.path.join(DOGS, b, "exports", "dog_stats.json")) as fh:
            return json.load(fh)

    def test_lod2_file_is_exported_within_budget(self):
        for b in BREEDS:
            with self.subTest(breed=b):
                name = dh_breed.load(os.path.join(DOGS, b)).NAME
                s = self.stats(b)
                f = "%s_lod2.gltf" % name
                self.assertTrue(os.path.isfile(os.path.join(DOGS, b, "exports", f)))
                self.assertEqual(s["files"][f]["errors"], [])
                self.assertLessEqual(s["files"][f]["tris"], LOD2_CEILING)
                self.assertEqual(s["lod2"]["total_tris"], s["files"][f]["tris"])
                self.assertEqual(s["budget"]["lod2"], LOD2_CEILING)
                self.assertTrue(s["all_checks_ok"])

    def test_lod2_keeps_every_lod1_part(self):
        for b in BREEDS:
            with self.subTest(breed=b):
                s = self.stats(b)
                self.assertEqual(set(s["lod2"]["parts"]), set(s["lod1"]["parts"]))
                for k, p in s["lod2"]["parts"].items():
                    self.assertGreater(p["tris"], 0, k)

    def test_lod2_joints_equal_the_full_models(self):
        for b in BREEDS:
            with self.subTest(breed=b):
                m = dh_breed.load(os.path.join(DOGS, b))
                exp = os.path.join(DOGS, b, "exports")
                full = joint_names(os.path.join(exp, "%s_%s.gltf" % (m.NAME, list(m.COATS)[0])))
                lod2 = joint_names(os.path.join(exp, "%s_lod2.gltf" % m.NAME))
                self.assertEqual(len(full), JOINTS)
                self.assertEqual(lod2, full)

    def test_lod2_sits_on_the_ground_like_lod1(self):
        for b in BREEDS:
            with self.subTest(breed=b):
                c = self.stats(b)["sit_contact_m"]["lod2"]
                for k in SIT_ON_GROUND:
                    self.assertLessEqual(abs(c[k]), SIT_TOL, k)
                self.assertGreaterEqual(c["lowest"], -SIT_TOL)
                self.assertGreaterEqual(c["lowest_any_part"], -SIT_TOL)

    def test_lod2_has_its_own_256_atlas(self):
        for b in BREEDS:
            with self.subTest(breed=b):
                coat = list(dh_breed.load(os.path.join(DOGS, b)).COATS)[0]
                tex = self.stats(b)["textures"]
                for f in ("dog_fur_lod2_%s_color.png" % coat, "dog_fur_lod2_normal.png"):
                    self.assertEqual(tex[f]["px"], [LOD2_ATLAS_PX, LOD2_ATLAS_PX], f)
                    self.assertTrue(os.path.isfile(os.path.join(DOGS, b, "textures", f)), f)


if __name__ == "__main__":
    unittest.main(verbosity=2)
