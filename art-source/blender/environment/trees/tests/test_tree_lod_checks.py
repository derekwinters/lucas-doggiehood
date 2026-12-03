"""Tree levels of detail (#973, following #970), on plain data: no Blender needed.

  python3 -m unittest discover -s art-source/blender/environment/trees/tests

tree_lod_checks.py holds the level ceilings and the checks export_trees_tex.py runs on every
tree's LOD1 and LOD2 (#970's targets, the top of each range, as hard ceilings):
  - LOD1 has at most 40% of that tree's LOD0 triangles, LOD2 at most 300;
  - every level keeps LOD0's pivot and canopy footprint (its plan bounds), within the
    tolerances named in the trees README;
  - every image a level uses is one LOD0 already uses, so the levels add no texture memory.
"""
import json
import os
import sys
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
TREES = os.path.dirname(TESTS)
sys.path.insert(0, TREES)
import tree_lod_checks as L  # noqa: E402

EXPORTS = os.path.join(TREES, "exports")
STATS = os.path.join(EXPORTS, "trees_textured_stats.json")
TREE_COUNT = 10


def summary(tris, bounds=(-3.0, 3.0, -2.5, 3.5), pivot=(0.0, 0.0, 0.0)):
    return {"tris": tris, "bounds": list(bounds), "pivot": list(pivot)}


class Ceilings(unittest.TestCase):
    """Invariant: a simpler level never costs more than its ceiling."""

    def test_the_agreed_ceilings(self):
        self.assertEqual(L.LOD1_FRACTION_OF_LOD0, 0.40)
        self.assertEqual(L.LOD2_MAX_TRIS, 300)

    def test_a_lod1_over_forty_percent_of_its_lod0_fails(self):
        problems = L.tri_problems("tree-maple-large", 4740, 1897, 250)
        self.assertEqual(len(problems), 1)
        self.assertIn("LOD1", problems[0])
        self.assertIn("1897", problems[0])

    def test_a_lod1_at_forty_percent_passes(self):
        self.assertEqual(L.tri_problems("tree-maple-large", 4740, 1896, 250), [])

    def test_a_lod2_over_three_hundred_fails(self):
        problems = L.tri_problems("tree-spruce-large", 1593, 600, 301)
        self.assertEqual(len(problems), 1)
        self.assertIn("LOD2", problems[0])
        self.assertIn("301", problems[0])

    def test_a_lod2_at_three_hundred_passes(self):
        self.assertEqual(L.tri_problems("tree-spruce-large", 1593, 600, 300), [])

    def test_both_levels_over_report_together(self):
        self.assertEqual(len(L.tri_problems("tree-columnar-small", 760, 400, 400)), 2)


class PivotAndFootprint(unittest.TestCase):
    """Invariant: every level keeps LOD0's pivot and canopy footprint."""

    def test_the_tolerances_are_named(self):
        self.assertEqual(L.PIVOT_TOLERANCE_M, 0.001)
        self.assertEqual(L.FOOTPRINT_TOLERANCE_M, 0.05)

    def test_an_identical_level_passes(self):
        self.assertEqual(L.placement_problems("x_lod1", summary(4000), summary(1000)), [])

    def test_a_footprint_edge_within_tolerance_passes(self):
        lod = summary(1000, bounds=(-2.96, 3.0, -2.5, 3.45))
        self.assertEqual(L.placement_problems("x_lod1", summary(4000), lod), [])

    def test_a_footprint_edge_past_tolerance_fails(self):
        lod = summary(200, bounds=(-3.0, 3.0, -2.5, 3.4))
        problems = L.placement_problems("x_lod2", summary(4000), lod)
        self.assertEqual(len(problems), 1)
        self.assertIn("footprint", problems[0])
        self.assertIn("max y", problems[0])

    def test_a_moved_pivot_fails(self):
        lod = summary(1000, pivot=(0.0, 0.002, 0.0))
        problems = L.placement_problems("x_lod1", summary(4000), lod)
        self.assertEqual(len(problems), 1)
        self.assertIn("pivot", problems[0])


def gltf(uris, nodes=None):
    return {"images": [{"uri": u} for u in uris],
            "nodes": nodes if nodes is not None else [{"name": "tree", "mesh": 0}]}


class NoNewTextures(unittest.TestCase):
    """Invariant: a simpler level adds no texture: every image it uses, LOD0 already uses."""

    LOD0 = ["../textures/bark_normal.png", "../textures/bark_color.png",
            "../textures/maple_leaf_atlas.png"]

    def test_the_same_images_pass(self):
        self.assertEqual(L.texture_problems("x_lod1", gltf(self.LOD0), gltf(self.LOD0)), [])

    def test_a_subset_passes(self):
        lod = gltf(["../textures/bark_color.png", "../textures/maple_leaf_atlas.png"])
        self.assertEqual(L.texture_problems("x_lod2", gltf(self.LOD0), lod), [])

    def test_an_image_lod0_does_not_use_fails(self):
        lod = gltf(self.LOD0 + ["../textures/maple_canopy.png"])
        problems = L.texture_problems("x_lod2", gltf(self.LOD0), lod)
        self.assertEqual(len(problems), 1)
        self.assertIn("maple_canopy.png", problems[0])

    def test_an_embedded_image_fails(self):
        lod = {"images": [{"bufferView": 3, "mimeType": "image/png"}]}
        problems = L.texture_problems("x_lod2", gltf(self.LOD0), lod)
        self.assertEqual(len(problems), 1)
        self.assertIn("embedded", problems[0])


class Pivot(unittest.TestCase):
    def test_the_pivot_is_the_root_node_origin_in_blender_axes(self):
        g = {"nodes": [{"name": "tree", "mesh": 0, "translation": [1.0, 2.0, 3.0]}]}
        self.assertEqual(L.pivot_of(g), [1.0, -3.0, 2.0])

    def test_a_node_with_no_translation_is_at_the_origin(self):
        self.assertEqual(L.pivot_of({"nodes": [{"name": "tree", "mesh": 0}]}), [0.0, 0.0, 0.0])


class LodNames(unittest.TestCase):
    def test_lod_file_names(self):
        self.assertEqual(L.lod_file_name("tree-maple-large", 1), "tree-maple-large_lod1.gltf")
        self.assertEqual(L.lod_file_name("tree-street", 2), "tree-street_lod2.gltf")


class CommittedExports(unittest.TestCase):
    """Every committed tree has a LOD1 and a LOD2 within the ceilings."""

    def stats(self):
        with open(STATS) as fh:
            return json.load(fh)

    def test_every_tree_has_both_levels(self):
        stats = self.stats()
        self.assertEqual(len(stats), TREE_COUNT)
        for stem in stats:
            for lod in L.LEVELS:
                for ext in (".gltf", ".bin"):
                    path = os.path.join(EXPORTS, L.lod_file_name(stem, lod)[:-len(".gltf")] + ext)
                    self.assertTrue(os.path.exists(path), path)

    def test_every_level_is_within_its_ceiling_and_keeps_pivot_footprint_and_textures(self):
        for stem in self.stats():
            self.assertEqual(L.export_problems(EXPORTS, stem), [], stem)

    def test_stats_list_triangles_per_level(self):
        for stem, entry in self.stats().items():
            expected = [L.gltf_summary(os.path.join(EXPORTS, stem + ".gltf"))["tris"]]
            expected += [L.gltf_summary(os.path.join(EXPORTS, L.lod_file_name(stem, lod)))["tris"]
                         for lod in L.LEVELS]
            self.assertEqual([entry["lod_tris"]["lod%d" % i] for i in range(3)], expected, stem)
            self.assertEqual(entry["tris"], expected[0], stem)


if __name__ == "__main__":
    unittest.main()
