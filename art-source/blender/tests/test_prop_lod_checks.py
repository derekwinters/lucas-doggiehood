"""Levels of detail for #974's families (street props, vehicles, yard items, fences), on plain
data: no Blender needed.

  python3 -m unittest discover -s art-source/blender/tests

prop_lod_checks.py is the one shared level check the four families reuse (#1030, following
#970; the rules are in docs/specs/world/art-style.md, "Level of detail on zoom-out"):
  - ceilings: LOD1 at most 40% of that model's LOD0 triangles, LOD2 at most 10%;
  - exemptions: a model of at most 300 triangles (the tiny tier's ceiling, #943) or a flat
    ground piece ships no levels;
  - a model that may be hidden when far away ships LOD1 only (it is hidden where LOD2 would
    show), and every other model ships LOD1 and LOD2;
  - every level keeps LOD0's pivot and footprint within the tolerances its set's README names.
"""
import json
import os
import shutil
import struct
import sys
import tempfile
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(TESTS))
import prop_lod_checks as L  # noqa: E402
import tier_checks as T  # noqa: E402

PIVOT_TOL = 0.001
FOOTPRINT_TOL = 0.02


def summary(tris, bounds=(-0.2, 0.2, -0.25, 0.2), pivot=(0.0, 0.0, 0.0)):
    return {"tris": tris, "bounds": list(bounds), "pivot": list(pivot)}


class Ceilings(unittest.TestCase):
    """Invariant: a simpler level never costs more than its ceiling."""

    def test_the_agreed_ceilings(self):
        self.assertEqual(L.LOD1_FRACTION_OF_LOD0, 0.40)
        self.assertEqual(L.LOD2_FRACTION_OF_LOD0, 0.10)

    def test_a_lod1_over_forty_percent_fails(self):
        problems = L.tri_problems("lamp_post_lantern", 1000, {1: 401, 2: 100})
        self.assertEqual(len(problems), 1)
        self.assertIn("LOD1", problems[0])
        self.assertIn("401", problems[0])

    def test_a_lod1_at_forty_percent_passes(self):
        self.assertEqual(L.tri_problems("lamp_post_lantern", 1000, {1: 400, 2: 100}), [])

    def test_a_lod2_over_ten_percent_fails(self):
        problems = L.tri_problems("lamp_post_lantern", 1000, {1: 400, 2: 101})
        self.assertEqual(len(problems), 1)
        self.assertIn("LOD2", problems[0])
        self.assertIn("101", problems[0])

    def test_a_lod2_at_ten_percent_passes(self):
        self.assertEqual(L.tri_problems("lamp_post_lantern", 1000, {1: 400, 2: 100}), [])

    def test_a_lod1_only_model_is_checked_on_lod1(self):
        self.assertEqual(len(L.tri_problems("fire_hydrant", 361, {1: 145})), 1)
        self.assertEqual(L.tri_problems("fire_hydrant", 361, {1: 144}), [])

    def test_the_real_street_prop_ceilings(self):
        # the lantern lamp post (354) and the hydrant (361), from the issue's table
        self.assertEqual(L.tri_problems("lamp_post_lantern", 354, {1: 141, 2: 35}), [])
        self.assertEqual(len(L.tri_problems("lamp_post_lantern", 354, {1: 142, 2: 36})), 2)


class WhichLevels(unittest.TestCase):
    """Invariant: an exempt model ships no levels, and a hidden one ships LOD1 only."""

    def test_the_exemption_is_the_tiny_tier_ceiling(self):
        self.assertEqual(L.EXEMPT_MAX_TRIS, 300)
        self.assertEqual(L.EXEMPT_MAX_TRIS, T.ceiling("tiny"))

    def test_a_model_over_the_exemption_that_is_always_drawn_gets_both_levels(self):
        self.assertEqual(L.expected_levels(354), (1, 2))

    def test_a_model_over_the_exemption_that_may_be_hidden_gets_lod1_only(self):
        self.assertEqual(L.expected_levels(361, may_hide=True), (1,))

    def test_a_model_at_the_exemption_gets_none(self):
        self.assertEqual(L.expected_levels(300), ())
        self.assertEqual(L.expected_levels(300, may_hide=True), ())
        self.assertEqual(L.expected_levels(301), (1, 2))

    def test_a_flat_ground_piece_gets_none_whatever_its_size(self):
        self.assertEqual(L.expected_levels(5000, flat_ground=True), ())

    def test_an_exempt_model_that_ships_a_level_fails(self):
        for shipped in ((1,), (2,), (1, 2)):
            problems = L.shape_problems("stop_sign", 64, shipped)
            self.assertEqual(len(problems), 1, shipped)
            self.assertIn("exempt", problems[0])

    def test_a_flat_ground_piece_that_ships_a_level_fails(self):
        problems = L.shape_problems("crosswalk", 12, (1,), flat_ground=True)
        self.assertEqual(len(problems), 1)
        self.assertIn("flat ground", problems[0])

    def test_an_exempt_model_with_no_levels_passes(self):
        self.assertEqual(L.shape_problems("stop_sign", 64, ()), [])
        self.assertEqual(L.shape_problems("crosswalk", 12, (), flat_ground=True), [])

    def test_a_hidden_model_that_ships_a_lod2_fails(self):
        problems = L.shape_problems("fire_hydrant", 361, (1, 2), may_hide=True)
        self.assertEqual(len(problems), 1)
        self.assertIn("LOD2", problems[0])
        self.assertIn("hidden", problems[0])

    def test_a_hidden_model_with_lod1_only_passes(self):
        self.assertEqual(L.shape_problems("fire_hydrant", 361, (1,), may_hide=True), [])

    def test_a_model_missing_a_level_it_needs_fails(self):
        self.assertEqual(len(L.shape_problems("lamp_post_lantern", 354, (1,))), 1)
        self.assertEqual(len(L.shape_problems("lamp_post_lantern", 354, ())), 1)
        self.assertEqual(len(L.shape_problems("fire_hydrant", 361, (), may_hide=True)), 1)

    def test_a_model_with_both_levels_it_needs_passes(self):
        self.assertEqual(L.shape_problems("lamp_post_lantern", 354, (1, 2)), [])


class PivotAndFootprint(unittest.TestCase):
    """Invariant: placement never depends on the level."""

    def check(self, lod):
        return L.placement_problems("x_lod1.gltf", summary(361), lod, PIVOT_TOL, FOOTPRINT_TOL)

    def test_the_same_pivot_and_footprint_pass(self):
        self.assertEqual(self.check(summary(100)), [])

    def test_a_footprint_edge_inside_the_tolerance_passes(self):
        self.assertEqual(self.check(summary(100, bounds=(-0.22, 0.2, -0.25, 0.2))), [])

    def test_a_footprint_edge_outside_the_tolerance_fails(self):
        problems = self.check(summary(100, bounds=(-0.2, 0.2, -0.25, 0.23)))
        self.assertEqual(len(problems), 1)
        self.assertIn("max y", problems[0])

    def test_a_moved_pivot_fails(self):
        problems = self.check(summary(100, pivot=(0.0, 0.002, 0.0)))
        self.assertEqual(len(problems), 1)
        self.assertIn("pivot", problems[0])

    def test_a_pivot_inside_the_tolerance_passes(self):
        self.assertEqual(self.check(summary(100, pivot=(0.0005, 0.0, 0.0))), [])


def gltf(tris, half=0.2, translation=None, images=("../textures/a.png",)):
    """A minimal glTF: one node, one triangle-list mesh with plan half-size `half`."""
    node = {"name": "m", "mesh": 0}
    if translation:
        node["translation"] = translation
    return {
        "nodes": [node],
        "meshes": [{"primitives": [{"attributes": {"POSITION": 1}, "indices": 0}]}],
        "accessors": [{"count": tris * 3},
                      {"min": [-half, 0.0, -half], "max": [half, 1.0, half]}],
        "images": [{"uri": u} for u in images],
    }


class OnDisk(unittest.TestCase):
    """export_problems reads a model's level files beside its LOD0 and runs every check."""

    def setUp(self):
        self.dir = tempfile.mkdtemp()

    def tearDown(self):
        shutil.rmtree(self.dir)

    def write(self, name, g):
        with open(os.path.join(self.dir, name), "w") as f:
            json.dump(g, f)

    def problems(self, stem, **kw):
        return L.export_problems(self.dir, stem, PIVOT_TOL, FOOTPRINT_TOL, **kw)

    def test_the_level_file_names(self):
        self.assertEqual(L.lod_file_name("fire_hydrant", 1), "fire_hydrant_lod1.gltf")

    def test_the_levels_on_disk(self):
        self.write("a.gltf", gltf(400))
        self.write("a_lod2.gltf", gltf(40))
        self.assertEqual(L.shipped_levels(self.dir, "a"), (2,))

    def test_an_always_drawn_model_with_good_levels_passes(self):
        self.write("a.gltf", gltf(400))
        self.write("a_lod1.gltf", gltf(160))
        self.write("a_lod2.gltf", gltf(40))
        self.assertEqual(self.problems("a"), [])

    def test_a_hidden_model_with_a_lod2_on_disk_fails(self):
        self.write("a.gltf", gltf(400))
        self.write("a_lod1.gltf", gltf(160))
        self.write("a_lod2.gltf", gltf(40))
        problems = self.problems("a", may_hide=True)
        self.assertEqual(len(problems), 1)
        self.assertIn("hidden", problems[0])

    def test_an_exempt_model_with_a_level_on_disk_fails(self):
        self.write("a.gltf", gltf(64))
        self.write("a_lod1.gltf", gltf(20))
        self.assertEqual(len(self.problems("a", may_hide=True)), 1)

    def test_a_level_over_its_ceiling_on_disk_fails(self):
        self.write("a.gltf", gltf(400))
        self.write("a_lod1.gltf", gltf(161))
        self.assertEqual(len(self.problems("a", may_hide=True)), 1)

    def test_a_level_with_a_wider_footprint_on_disk_fails(self):
        self.write("a.gltf", gltf(400))
        self.write("a_lod1.gltf", gltf(160, half=0.25))
        self.assertEqual(len(self.problems("a", may_hide=True)), 4)

    def test_a_level_with_a_moved_pivot_on_disk_fails(self):
        self.write("a.gltf", gltf(400))
        self.write("a_lod1.gltf", gltf(160, translation=[0.0, 0.0, 0.01]))
        self.assertTrue(any("pivot" in p for p in self.problems("a", may_hide=True)))

    def test_a_level_using_a_texture_lod0_does_not_fails(self):
        self.write("a.gltf", gltf(400))
        self.write("a_lod1.gltf", gltf(160, images=("../textures/b.png",)))
        problems = self.problems("a", may_hide=True)
        self.assertEqual(len(problems), 1)
        self.assertIn("b.png", problems[0])


def glb_bytes(g, binary=b""):
    """A .glb file of glTF JSON g and binary chunk `binary` (both padded to 4 bytes)."""
    js = json.dumps(g).encode()
    js += b" " * (-len(js) % 4)
    binary += b"\0" * (-len(binary) % 4)
    body = struct.pack("<I4s", len(js), b"JSON") + js
    if binary:
        body += struct.pack("<I4s", len(binary), b"BIN\0") + binary
    return struct.pack("<4sII", b"glTF", 2, 12 + len(body)) + body


def glb_model(tris, half=0.2, pngs=(b"PNG-A",)):
    """A minimal self-contained model: gltf() with its images embedded in the binary chunk."""
    g = gltf(tris, half, images=())
    views, binary = [], b""
    for png in pngs:
        views.append({"buffer": 0, "byteOffset": len(binary), "byteLength": len(png)})
        binary += png
    g["bufferViews"] = views
    g["images"] = [{"bufferView": i, "mimeType": "image/png"} for i in range(len(pngs))]
    return g, binary


class OnDiskGlb(unittest.TestCase):
    """Self-contained .glb sets (the pools, the blanket, #1032): the same checks, and an embedded
    image of a level must be byte for byte one LOD0 already embeds, so a level adds no new
    texture."""

    def setUp(self):
        self.dir = tempfile.mkdtemp()

    def tearDown(self):
        shutil.rmtree(self.dir)

    def write(self, name, model):
        with open(os.path.join(self.dir, name), "wb") as f:
            f.write(glb_bytes(*model))

    def problems(self, stem, **kw):
        return L.export_problems(self.dir, stem, PIVOT_TOL, FOOTPRINT_TOL, ext=L.GLB, **kw)

    def test_the_level_file_names(self):
        self.assertEqual(L.lod_file_name("pool_circle", 2, L.GLB), "pool_circle_lod2.glb")

    def test_the_levels_on_disk(self):
        self.write("a.glb", glb_model(400))
        self.write("a_lod1.glb", glb_model(160))
        self.assertEqual(L.shipped_levels(self.dir, "a", L.GLB), (1,))
        self.assertEqual(L.shipped_levels(self.dir, "a"), ())

    def test_an_always_drawn_model_with_good_levels_passes(self):
        self.write("a.glb", glb_model(400))
        self.write("a_lod1.glb", glb_model(160))
        self.write("a_lod2.glb", glb_model(40))
        self.assertEqual(self.problems("a"), [])

    def test_a_hidden_model_with_a_lod2_on_disk_fails(self):
        self.write("a.glb", glb_model(400))
        self.write("a_lod1.glb", glb_model(160))
        self.write("a_lod2.glb", glb_model(40))
        problems = self.problems("a", may_hide=True)
        self.assertEqual(len(problems), 1)
        self.assertIn("hidden", problems[0])

    def test_a_level_over_its_ceiling_on_disk_fails(self):
        self.write("a.glb", glb_model(400))
        self.write("a_lod1.glb", glb_model(161))
        self.assertEqual(len(self.problems("a", may_hide=True)), 1)

    def test_a_level_with_a_wider_footprint_on_disk_fails(self):
        self.write("a.glb", glb_model(400))
        self.write("a_lod1.glb", glb_model(160, half=0.25))
        self.assertEqual(len(self.problems("a", may_hide=True)), 4)

    def test_a_level_embedding_the_same_image_passes(self):
        self.write("a.glb", glb_model(400, pngs=(b"PNG-A", b"PNG-B")))
        self.write("a_lod1.glb", glb_model(160, pngs=(b"PNG-B",)))
        self.assertEqual(self.problems("a", may_hide=True), [])

    def test_a_level_embedding_a_new_image_fails(self):
        self.write("a.glb", glb_model(400))
        self.write("a_lod1.glb", glb_model(160, pngs=(b"PNG-C",)))
        problems = self.problems("a", may_hide=True)
        self.assertEqual(len(problems), 1)
        self.assertIn("image", problems[0])


if __name__ == "__main__":
    unittest.main()
