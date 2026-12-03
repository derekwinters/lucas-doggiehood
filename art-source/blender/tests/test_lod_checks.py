"""House-kit levels of detail (#972), on plain data: no Blender needed.

  python3 -m unittest discover -s art-source/blender/tests

lod_checks.py holds the level ceilings and the checks the house export runs on every LOD1 and
LOD2 it writes (#970's targets, as hard ceilings):
  - LOD1 is at most 40% of that model's LOD0 triangles, LOD2 at most 500;
  - every level keeps LOD0's pivot (its object and ATTACH_* origins) and footprint (its plan
    bounds), within the tolerances named in the kit README;
  - every LOD1/LOD2 material is named from the scheme slots only (#906's rule), and its texture
    is the level's one greyscale detail map, so the scheme's colour comes only from the slot.
"""
import os
import struct
import sys
import json
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(TESTS))
import export_rules as R  # noqa: E402
import lod_checks as L  # noqa: E402

REPO_ROOT = os.path.abspath(os.path.join(TESTS, "..", "..", ".."))
EXPORTS = os.path.join(REPO_ROOT, R.EXPORTS_DIR)
SCHEMES = R.load_colour_schemes(os.path.join(REPO_ROOT, R.COLOUR_SCHEMES_PATH))


def summary(tris, bounds=(-4.0, 4.0, -5.0, 4.0), origins=None):
    return {"tris": tris, "bounds": list(bounds),
            "origins": origins if origins is not None else {"base_house_1_finished": [0, 0, 0],
                                                            "ATTACH_DECK": [0, 3.5, 0]}}


class Ceilings(unittest.TestCase):
    """Invariant: a simpler level never costs more than its ceiling."""

    def test_the_agreed_ceilings(self):
        self.assertEqual(L.LOD1_FRACTION_OF_LOD0, 0.40)
        self.assertEqual(L.LOD2_MAX_TRIS, 500)

    def test_a_lod1_over_forty_percent_of_its_lod0_fails(self):
        problems = L.tri_problems("base-01-level1", 1000, 401, 300)
        self.assertEqual(len(problems), 1)
        self.assertIn("LOD1", problems[0])
        self.assertIn("401", problems[0])

    def test_a_lod1_at_forty_percent_passes(self):
        self.assertEqual(L.tri_problems("base-01-level1", 1000, 400, 300), [])

    def test_a_lod2_over_five_hundred_fails(self):
        problems = L.tri_problems("base-01-level4", 4000, 1200, 501)
        self.assertEqual(len(problems), 1)
        self.assertIn("LOD2", problems[0])
        self.assertIn("501", problems[0])

    def test_a_lod2_at_five_hundred_passes(self):
        self.assertEqual(L.tri_problems("base-01-level4", 4000, 1200, 500), [])

    def test_both_levels_over_report_together(self):
        self.assertEqual(len(L.tri_problems("piece-deck", 1000, 900, 800)), 2)


class PivotAndFootprint(unittest.TestCase):
    """Invariant: every level keeps LOD0's pivot and footprint."""

    def test_the_tolerances_are_named(self):
        self.assertEqual(L.PIVOT_TOLERANCE_M, 0.001)
        self.assertEqual(L.FOOTPRINT_TOLERANCE_M, 0.10)

    def test_an_identical_level_passes(self):
        self.assertEqual(L.placement_problems("x-lod1", summary(1000), summary(300)), [])

    def test_a_footprint_edge_within_tolerance_passes(self):
        lod = summary(300, bounds=(-3.95, 4.0, -5.0, 3.92))
        self.assertEqual(L.placement_problems("x-lod1", summary(1000), lod), [])

    def test_a_footprint_edge_past_tolerance_fails(self):
        lod = summary(300, bounds=(-4.0, 4.0, -4.6, 4.0))
        problems = L.placement_problems("x-lod2", summary(1000), lod)
        self.assertEqual(len(problems), 1)
        self.assertIn("footprint", problems[0])

    def test_a_moved_pivot_fails(self):
        lod = summary(300, origins={"base_house_1_finished": [0, 0.01, 0], "ATTACH_DECK": [0, 3.5, 0]})
        problems = L.placement_problems("x-lod1", summary(1000), lod)
        self.assertEqual(len(problems), 1)
        self.assertIn("base_house_1_finished", problems[0])

    def test_a_missing_attach_point_fails(self):
        lod = summary(300, origins={"base_house_1_finished": [0, 0, 0]})
        problems = L.placement_problems("x-lod1", summary(1000), lod)
        self.assertEqual(len(problems), 1)
        self.assertIn("ATTACH_DECK", problems[0])


def material(name, image=0):
    return {"name": name, "pbrMetallicRoughness": {"baseColorTexture": {"index": image},
                                                    "baseColorFactor": [0.5, 0.5, 0.5, 1.0]}}


class DetailMaterials(unittest.TestCase):
    """Invariant: a simpler level carries no scheme colour of its own."""

    def gltf(self, materials, textures=1):
        return {"materials": materials, "textures": [{"source": i} for i in range(textures)]}

    def test_slot_materials_sharing_one_greyscale_map_pass(self):
        g = self.gltf([material("DH_siding"), material("DH_roof"), material("DH_concrete")])
        self.assertEqual(L.material_problems("x-lod1", g, SCHEMES, lambda image: L.PNG_GREYSCALE), [])

    def test_a_scheme_specific_name_fails(self):
        g = self.gltf([material("DH_SageCottage_siding")])
        problems = L.material_problems("x-lod1", g, SCHEMES, lambda image: L.PNG_GREYSCALE)
        self.assertEqual(len(problems), 1)
        self.assertIn("DH_SageCottage_siding", problems[0])

    def test_a_material_with_no_detail_map_fails(self):
        g = self.gltf([material("DH_siding"), {"name": "DH_trim", "pbrMetallicRoughness": {}}])
        problems = L.material_problems("x-lod1", g, SCHEMES, lambda image: L.PNG_GREYSCALE)
        self.assertEqual(len(problems), 1)
        self.assertIn("DH_trim", problems[0])

    def test_a_colour_texture_fails(self):
        g = self.gltf([material("DH_siding")])
        problems = L.material_problems("x-lod1", g, SCHEMES, lambda image: 2)
        self.assertEqual(len(problems), 1)
        self.assertIn("greyscale", problems[0])

    def test_two_different_maps_in_one_level_fail(self):
        g = self.gltf([material("DH_siding", 0), material("DH_roof", 1)], textures=2)
        problems = L.material_problems("x-lod1", g, SCHEMES, lambda image: L.PNG_GREYSCALE)
        self.assertEqual(len(problems), 1)
        self.assertIn("one detail map", problems[0])


class LodNames(unittest.TestCase):
    def test_lod_file_names(self):
        self.assertEqual(L.lod_file_name("base-01-level1.glb", 1), "base-01-level1-lod1.glb")
        self.assertEqual(L.lod_file_name("piece-deck-base-10.glb", 2), "piece-deck-base-10-lod2.glb")

    def test_lod_files_follow_the_naming_convention(self):
        for name in ("base-01-framing-lod1.glb", "base-10-level4-lod2.glb", "piece-garage-lod1.glb",
                     "piece-patio-base-07-lod2.glb", "piece-addition-lod2.glb"):
            self.assertTrue(R.valid_file_name(name), name)
        for bad in ("base-01-level1-lod3.glb", "base-01-level1-lod0.glb", "driveway-base-01-lod1.glb"):
            self.assertFalse(R.valid_file_name(bad), bad)

    def test_driveways_are_exempt(self):
        self.assertFalse(L.has_lods("driveway-base-03.glb"))
        for name in ("base-03-framing.glb", "base-03-level4.glb", "piece-addition.glb",
                     "piece-deck-base-03.glb"):
            self.assertTrue(L.has_lods(name), name)
        self.assertFalse(L.has_lods("base-03-level4-lod1.glb"))


def lod0_exports():
    return sorted(f for f in os.listdir(EXPORTS) if f.endswith(".glb") and L.has_lods(f))


class CommittedExports(unittest.TestCase):
    """Every committed house and piece export has a LOD1 and a LOD2 within the ceilings."""

    def test_every_base_level_and_piece_has_both_levels(self):
        names = lod0_exports()
        self.assertEqual(len(names), 84)    # 10 x (framing + 4 levels), 30 fitted pieces, 4 pieces
        for f in names:
            for lod in L.LEVELS:
                self.assertTrue(os.path.exists(os.path.join(EXPORTS, L.lod_file_name(f, lod))),
                                L.lod_file_name(f, lod))

    def test_driveways_have_no_levels(self):
        for f in os.listdir(EXPORTS):
            self.assertFalse(f.startswith("driveway") and "-lod" in f, f)

    def test_every_level_is_within_its_ceiling_and_keeps_pivot_and_footprint(self):
        for f in lod0_exports():
            problems = L.export_problems(EXPORTS, f, SCHEMES)
            self.assertEqual(problems, [], f)

    def test_bases_stats_lists_triangles_per_level(self):
        with open(os.path.join(REPO_ROOT, "art-source/blender/bases_stats.json")) as fh:
            stats = json.load(fh)
        for n in range(1, R.BASE_COUNT + 1):
            levels = stats[str(n)]["lod_tris"]
            for version in ("framing", "level1", "level2", "level3", "level4",
                            "piece-garage", "piece-deck", "piece-patio"):
                f = ("piece-%s-base-%02d.glb" % (version[len("piece-"):], n)
                     if version.startswith("piece-") else "base-%02d-%s.glb" % (n, version))
                expected = [L.glb_summary(os.path.join(EXPORTS, f if lod == 0 else
                                                       L.lod_file_name(f, lod)))["tris"]
                            for lod in (0,) + L.LEVELS]
                self.assertEqual([levels[version]["lod%d" % i] for i in range(3)], expected,
                                 "%s %s" % (n, version))
        self.assertIn("pieces_lod_tris", stats)


if __name__ == "__main__":
    unittest.main()
