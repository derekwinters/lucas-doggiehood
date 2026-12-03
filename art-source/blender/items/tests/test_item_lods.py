"""Yard-item and pest-bug levels of detail (#1032, following #970 and #1030), on plain data: no
Blender needed.

  python3 -m unittest discover -s art-source/blender/items/tests

item_lods.py lists every yard item and the pest bug with its model files and whether it may be
hidden when far away, names the pivot and footprint tolerances the READMEs state, and runs the
shared level check (art-source/blender/prop_lod_checks.py) on the exports:
  - the ball, the five toys, the bed, the blanket and the cushion may be hidden, so each ships
    LOD1 only;
  - the chew bone (300 triangles) and the package (88) are exempt and ship no levels;
  - both pools and the bug are always drawn, so each ships LOD1 and LOD2;
  - every level is within its ceiling and keeps LOD0's pivot, footprint and textures, and the
    bug keeps its root, body and both wing nodes at LOD0's pivots, so the flap still plays;
  - each set's stats JSON records the triangles of every level each model ships.
"""
import json
import os
import shutil
import struct
import sys
import tempfile
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
ITEMS = os.path.dirname(TESTS)
KIT = os.path.dirname(ITEMS)
sys.path.insert(0, ITEMS)
import item_lods as I  # noqa: E402

L = I.L


def mesh_gltf(tris, half=0.2, translation=None, images=()):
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


def glb_bytes(g):
    js = json.dumps(g).encode()
    js += b" " * (-len(js) % 4)
    body = struct.pack("<I4s", len(js), b"JSON") + js
    return struct.pack("<4sII", b"glTF", 2, 12 + len(body)) + body


WING_HINGE = [0.045, 0.10, -0.01]          # glTF axes (Y up, front +Z)


def bug_gltf(body_tris, wing_tris, half=0.2, wings=("pest_bug_wing_L", "pest_bug_wing_R"),
             hinge=WING_HINGE):
    """The bug's node tree: root empty -> body mesh -> the wing meshes at their hinges."""
    g = mesh_gltf(body_tris, half)
    g["nodes"] = [{"name": "pest_bug", "children": [1]},
                  {"name": "pest_bug_body", "mesh": 0, "children": list(range(2, 2 + len(wings)))}]
    for i, w in enumerate(wings):
        side = 1 if w.endswith("_L") else -1
        g["nodes"].append({"name": w, "mesh": 1 + i,
                           "translation": [side * hinge[0], hinge[1], hinge[2]]})
        g["meshes"].append({"primitives": [{"attributes": {"POSITION": 1}, "indices": 2}]})
    g["accessors"].append({"count": wing_tris * 3})
    return g


class Registry(unittest.TestCase):
    """Which models are in the family and the hide rule (art-style.md, the hide list)."""

    def test_the_sets(self):
        self.assertEqual(sorted(I.SETS), sorted(["ball", "toy", "bed", "blanket", "cushion",
                                                 "chew-bone", "package", "pool", "bug"]))

    def test_pools_and_the_bug_are_always_drawn_and_the_rest_may_be_hidden(self):
        for s in ("pool", "bug"):
            self.assertFalse(I.SETS[s][3], s)
        for s in ("ball", "toy", "bed", "blanket", "cushion", "chew-bone", "package"):
            self.assertTrue(I.SETS[s][3], s)

    def test_every_model_file_exists(self):
        for s, (folder, ext, stems, _hide) in I.SETS.items():
            for stem in stems:
                self.assertTrue(os.path.isfile(os.path.join(KIT, folder, "exports", stem + ext)), stem)

    def test_every_colourway_is_listed(self):
        self.assertEqual(len(I.SETS["ball"][2]), 6)
        self.assertEqual(len(I.SETS["toy"][2]), 5)
        self.assertEqual(len(I.SETS["blanket"][2]), 4)

    def test_the_tolerances_are_named_in_every_readme(self):
        self.assertEqual(I.PIVOT_TOLERANCE_M, 0.001)
        self.assertEqual(I.FOOTPRINT_TOLERANCE_M, 0.02)
        for s, (folder, _ext, _stems, _hide) in I.SETS.items():
            if s in ("chew-bone", "package"):
                continue
            with open(os.path.join(KIT, folder, "README.md")) as fh:
                text = fh.read()
            self.assertIn("**0.001 m**", text, s)
            self.assertIn("**0.02 m**", text, s)


class KitCheck(unittest.TestCase):
    """The checklist's failing kit tests: a level over its ceiling, a hidden item with a LOD2 and
    an exempt item with any level all fail; the pool and bug levels keep LOD0's pivot and
    footprint, and the bug keeps both wing nodes."""

    def setUp(self):
        self.dir = tempfile.mkdtemp()

    def tearDown(self):
        shutil.rmtree(self.dir)

    def write(self, name, g):
        path = os.path.join(self.dir, name)
        if name.endswith(L.GLB):
            with open(path, "wb") as f:
                f.write(glb_bytes(g))
        else:
            with open(path, "w") as f:
                json.dump(g, f)

    def problems(self, set_name, stem):
        return I.model_problems(self.dir, set_name, stem)

    # -- ceilings -----------------------------------------------------------------------------
    def test_an_item_lod1_over_its_ceiling_fails(self):
        self.write("toy_disc.gltf", mesh_gltf(1440))
        self.write("toy_disc_lod1.gltf", mesh_gltf(577))
        problems = self.problems("toy", "toy_disc")
        self.assertEqual(len(problems), 1)
        self.assertIn("LOD1", problems[0])

    def test_an_item_lod1_at_its_ceiling_passes(self):
        self.write("toy_disc.gltf", mesh_gltf(1440))
        self.write("toy_disc_lod1.gltf", mesh_gltf(576))
        self.assertEqual(self.problems("toy", "toy_disc"), [])

    def test_a_pool_lod2_over_its_ceiling_fails(self):
        self.write("pool_oval.glb", mesh_gltf(600, half=3.2))
        self.write("pool_oval_lod1.glb", mesh_gltf(240, half=3.2))
        self.write("pool_oval_lod2.glb", mesh_gltf(61, half=3.2))
        problems = self.problems("pool", "pool_oval")
        self.assertEqual(len(problems), 1)
        self.assertIn("LOD2", problems[0])

    # -- which levels ---------------------------------------------------------------------------
    def test_a_hidden_item_that_ships_a_lod2_fails(self):
        self.write("blanket_navy.glb", mesh_gltf(2080))
        self.write("blanket_navy_lod1.glb", mesh_gltf(800))
        self.write("blanket_navy_lod2.glb", mesh_gltf(200))
        problems = self.problems("blanket", "blanket_navy")
        self.assertEqual(len(problems), 1)
        self.assertIn("hidden", problems[0])

    def test_a_hidden_item_without_its_lod1_fails(self):
        self.write("item_cushion.gltf", mesh_gltf(4732))
        self.assertEqual(len(self.problems("cushion", "item_cushion")), 1)

    def test_the_chew_bone_shipping_any_level_fails(self):
        self.write("chew_bone.gltf", mesh_gltf(300))
        self.write("chew_bone_lod1.gltf", mesh_gltf(100))
        problems = self.problems("chew-bone", "chew_bone")
        self.assertEqual(len(problems), 1)
        self.assertIn("exempt", problems[0])

    def test_the_package_shipping_any_level_fails(self):
        self.write("package.glb", mesh_gltf(88))
        self.write("package_lod2.glb", mesh_gltf(8))
        problems = self.problems("package", "package")
        self.assertEqual(len(problems), 1)
        self.assertIn("exempt", problems[0])

    def test_the_exempt_items_with_no_levels_pass(self):
        self.write("chew_bone.gltf", mesh_gltf(300))
        self.write("package.glb", mesh_gltf(88))
        self.assertEqual(self.problems("chew-bone", "chew_bone"), [])
        self.assertEqual(self.problems("package", "package"), [])

    def test_a_pool_without_its_lod2_fails(self):
        self.write("pool_circle.glb", mesh_gltf(914, half=2.7))
        self.write("pool_circle_lod1.glb", mesh_gltf(360, half=2.7))
        self.assertEqual(len(self.problems("pool", "pool_circle")), 1)

    # -- pivot and footprint ------------------------------------------------------------------
    def test_pool_levels_keeping_pivot_and_footprint_pass(self):
        self.write("pool_circle.glb", mesh_gltf(914, half=2.7))
        self.write("pool_circle_lod1.glb", mesh_gltf(360, half=2.69))
        self.write("pool_circle_lod2.glb", mesh_gltf(90, half=2.71))
        self.assertEqual(self.problems("pool", "pool_circle"), [])

    def test_a_pool_level_with_a_smaller_footprint_fails(self):
        self.write("pool_circle.glb", mesh_gltf(914, half=2.7))
        self.write("pool_circle_lod1.glb", mesh_gltf(360, half=2.7))
        self.write("pool_circle_lod2.glb", mesh_gltf(90, half=2.65))
        problems = self.problems("pool", "pool_circle")
        self.assertEqual(len(problems), 4)
        self.assertTrue(all("footprint" in p for p in problems))

    def test_a_pool_level_with_a_moved_pivot_fails(self):
        self.write("pool_oval.glb", mesh_gltf(600, half=3.2))
        self.write("pool_oval_lod1.glb", mesh_gltf(240, half=3.2, translation=[0.0, 0.0, 0.002]))
        self.write("pool_oval_lod2.glb", mesh_gltf(60, half=3.2))
        self.assertTrue(any("pivot" in p for p in self.problems("pool", "pool_oval")))

    def test_bug_levels_keeping_every_node_pass(self):
        self.write("pest_bug.gltf", bug_gltf(1356, 76))
        self.write("pest_bug_lod1.gltf", bug_gltf(450, 20))
        self.write("pest_bug_lod2.gltf", bug_gltf(120, 10))
        self.assertEqual(self.problems("bug", "pest_bug"), [])

    def test_a_bug_level_with_a_wider_footprint_fails(self):
        self.write("pest_bug.gltf", bug_gltf(1356, 76))
        self.write("pest_bug_lod1.gltf", bug_gltf(450, 20, half=0.25))
        self.write("pest_bug_lod2.gltf", bug_gltf(120, 10))
        self.assertEqual(len(self.problems("bug", "pest_bug")), 4)

    def test_a_bug_level_that_loses_a_wing_fails(self):
        self.write("pest_bug.gltf", bug_gltf(1356, 76))
        self.write("pest_bug_lod1.gltf", bug_gltf(450, 20))
        self.write("pest_bug_lod2.gltf", bug_gltf(120, 10, wings=("pest_bug_wing_L",)))
        problems = self.problems("bug", "pest_bug")
        # the missing wing also narrows the footprint; the node check names it
        self.assertEqual([p for p in problems if "pest_bug_wing_R" in p],
                         ["pest_bug_lod2.gltf: no pest_bug_wing_R node, so the clip would not "
                          "move it at this level"])

    def test_a_bug_level_with_a_moved_wing_hinge_fails(self):
        self.write("pest_bug.gltf", bug_gltf(1356, 76))
        self.write("pest_bug_lod1.gltf", bug_gltf(450, 20, hinge=[0.05, 0.10, -0.01]))
        self.write("pest_bug_lod2.gltf", bug_gltf(120, 10))
        problems = self.problems("bug", "pest_bug")
        self.assertEqual(len(problems), 2)
        self.assertTrue(all("wing" in p and "pivot" in p for p in problems))


class CommittedExports(unittest.TestCase):

    WANT = {"ball": (1,), "toy": (1,), "bed": (1,), "blanket": (1,), "cushion": (1,),
            "chew-bone": (), "package": (), "pool": (1, 2), "bug": (1, 2)}

    def test_each_model_ships_the_levels_it_should(self):
        for s, (folder, ext, stems, _hide) in I.SETS.items():
            for stem in stems:
                self.assertEqual(L.shipped_levels(I.exports_dir(s), stem, ext), self.WANT[s], stem)

    def test_every_gltf_level_has_its_bin(self):
        for s, (folder, ext, stems, _hide) in I.SETS.items():
            if ext != L.GLTF:
                continue
            for stem in stems:
                for lod in L.shipped_levels(I.exports_dir(s), stem):
                    name = L.lod_file_name(stem, lod)[:-len(L.GLTF)] + ".bin"
                    self.assertTrue(os.path.isfile(os.path.join(I.exports_dir(s), name)), name)

    def test_the_family_passes_every_level_check(self):
        self.assertEqual(I.every_problem(), [])

    def test_colourways_share_one_mesh_per_level(self):
        for s in ("ball", "blanket"):
            _folder, ext, stems, _hide = I.SETS[s]
            for lod in L.shipped_levels(I.exports_dir(s), stems[0], ext):
                plans = set()
                for stem in stems:
                    g = L.read_model(os.path.join(I.exports_dir(s), L.lod_file_name(stem, lod, ext)))[0]
                    sm = L.summary_of(g)
                    plans.add((sm["tris"], tuple(round(b, 6) for b in sm["bounds"])))
                self.assertEqual(len(plans), 1, s)


STATS = {   # set -> (stats file, how to find a model's entry in it)
    "ball": ("ball_stats.json", lambda st, stem: st["variants"][stem[len("ball_"):]]),
    "toy": ("toy_stats.json", lambda st, stem: st[stem]),
    "bed": ("bed_stats.json", lambda st, stem: st),
    "blanket": ("blanket_stats.json", lambda st, stem: st["colourways"][stem[len("blanket_"):]]),
    "cushion": ("cushion_stats.json", lambda st, stem: st),
    "pool": (None, lambda st, stem: st),
    "bug": ("bug_stats.json", lambda st, stem: st),
}


class Stats(unittest.TestCase):

    def test_stats_list_triangles_per_level(self):
        for s, (stats_file, entry) in STATS.items():
            _folder, _ext, stems, _hide = I.SETS[s]
            d = I.exports_dir(s)
            for stem in stems:
                with open(os.path.join(d, stats_file or stem + "_stats.json")) as fh:
                    st = json.load(fh)
                self.assertEqual(entry(st, stem)["lod_tris"], I.level_tris(d, s, stem), stem)


if __name__ == "__main__":
    unittest.main()
