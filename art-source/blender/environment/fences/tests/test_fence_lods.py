"""Fence levels of detail (#1033, following #970 and #1030), on plain data: no Blender needed.

  python3 -m unittest discover -s art-source/blender/environment/fences/tests

fence_lods.py lists every fence piece of every style, names the tolerances the README states,
and runs the shared level check (art-source/blender/prop_lod_checks.py) plus the fences' own
end-point check on the exports:
  - fences are always drawn, so a piece heavy enough for levels ships LOD1 and LOD2;
  - the privacy panel (376 triangles) and the picket panel (312) ship LOD1 + LOD2;
  - every post, every gate and every split-rail and chain-link piece is at most 300 triangles,
    so it is exempt and ships no levels;
  - every level is within its ceiling and keeps LOD0's pivot, footprint and textures, and every
    level keeps LOD0's length and both end points along the run, so a panel still meets its
    posts without a gap at every zoom;
  - fences_stats.json records the triangles of every level each piece ships.
"""
import json
import os
import shutil
import sys
import tempfile
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
FENCES = os.path.dirname(TESTS)
sys.path.insert(0, FENCES)
import fence_lods as F  # noqa: E402

L = F.L
EXPORTS = os.path.join(FENCES, "exports")
STATS = os.path.join(EXPORTS, "fences_stats.json")
README = os.path.join(FENCES, "README.md")
PANELS_WITH_LEVELS = ("fence_privacy_panel", "fence_picket_panel")


def panel_gltf(tris, x_lo=-1.1875, x_hi=1.1875, y_lo=-0.1, y_hi=0.0, translation=None):
    """A minimal glTF in glTF axes (Y up, Blender -Y is glTF +Z): one node, one triangle-list
    mesh whose plan runs x_lo..x_hi along the run and y_lo..y_hi across it (Blender axes)."""
    node = {"name": "m", "mesh": 0}
    if translation:
        node["translation"] = translation
    return {
        "nodes": [node],
        "meshes": [{"primitives": [{"attributes": {"POSITION": 1}, "indices": 0}]}],
        "accessors": [{"count": tris * 3},
                      {"min": [x_lo, 0.0, -y_hi], "max": [x_hi, 1.8, -y_lo]}],
    }


def stats():
    with open(STATS) as fh:
        return json.load(fh)


class Registry(unittest.TestCase):
    """Every piece of every style, and the always-drawn rule (art-style.md)."""

    def test_every_piece_of_every_style(self):
        self.assertEqual(F.STYLES, ("privacy", "picket", "splitrail", "chainlink"))
        self.assertEqual(F.PIECE_KINDS, ("panel", "line_post", "corner_post", "end_post", "gate"))
        self.assertEqual(len(F.pieces()), 20)
        self.assertIn("fence_privacy_panel", F.pieces())
        self.assertIn("fence_chainlink_gate", F.pieces())

    def test_every_piece_has_its_lod0_export(self):
        for stem in F.pieces():
            self.assertTrue(os.path.isfile(os.path.join(EXPORTS, stem + L.GLTF)), stem)

    def test_fences_are_always_drawn(self):
        self.assertFalse(F.MAY_HIDE)

    def test_the_tolerances_are_named_in_the_readme(self):
        self.assertEqual(F.PIVOT_TOLERANCE_M, 0.001)
        self.assertEqual(F.FOOTPRINT_TOLERANCE_M, 0.02)
        self.assertEqual(F.END_TOLERANCE_M, 0.001)
        with open(README) as fh:
            text = fh.read()
        self.assertIn("pivot **0.001 m**", text)
        self.assertIn("footprint **0.02 m**", text)
        self.assertIn("end points **0.001 m**", text)


class KitCheck(unittest.TestCase):
    """The checklist's failing kit tests: a panel level over its ceiling fails, an exempt piece
    that ships any level fails, and a panel level whose length or end points move fails."""

    def setUp(self):
        self.dir = tempfile.mkdtemp()

    def tearDown(self):
        shutil.rmtree(self.dir)

    def write(self, name, g):
        with open(os.path.join(self.dir, name), "w") as f:
            json.dump(g, f)

    def problems(self, stem):
        return F.piece_problems(self.dir, stem)

    def privacy(self, lod1, lod2):
        self.write("fence_privacy_panel.gltf", panel_gltf(376))
        self.write("fence_privacy_panel_lod1.gltf", lod1)
        self.write("fence_privacy_panel_lod2.gltf", lod2)
        return self.problems("fence_privacy_panel")

    # -- ceilings -----------------------------------------------------------------------------
    def test_panel_levels_at_their_ceilings_pass(self):
        self.assertEqual(self.privacy(panel_gltf(150), panel_gltf(37)), [])

    def test_a_panel_lod1_over_its_ceiling_fails(self):
        problems = self.privacy(panel_gltf(151), panel_gltf(37))
        self.assertEqual(len(problems), 1)
        self.assertIn("LOD1", problems[0])

    def test_a_panel_lod2_over_its_ceiling_fails(self):
        self.write("fence_picket_panel.gltf", panel_gltf(312))
        self.write("fence_picket_panel_lod1.gltf", panel_gltf(124))
        self.write("fence_picket_panel_lod2.gltf", panel_gltf(32))
        problems = self.problems("fence_picket_panel")
        self.assertEqual(len(problems), 1)
        self.assertIn("LOD2", problems[0])

    def test_a_panel_without_its_lod2_fails(self):
        self.write("fence_privacy_panel.gltf", panel_gltf(376))
        self.write("fence_privacy_panel_lod1.gltf", panel_gltf(150))
        problems = self.problems("fence_privacy_panel")
        self.assertEqual(len(problems), 1)
        self.assertIn("LOD2", problems[0])

    # -- exemptions ---------------------------------------------------------------------------
    def test_an_exempt_piece_that_ships_a_level_fails(self):
        self.write("fence_privacy_gate.gltf", panel_gltf(244, -0.59, 0.59))
        self.write("fence_privacy_gate_lod1.gltf", panel_gltf(90, -0.59, 0.59))
        problems = self.problems("fence_privacy_gate")
        self.assertEqual(len(problems), 1)
        self.assertIn("exempt", problems[0])

    def test_an_exempt_post_with_no_levels_passes(self):
        self.write("fence_picket_end_post.gltf", panel_gltf(76, 0.0, 0.1))
        self.assertEqual(self.problems("fence_picket_end_post"), [])

    # -- length and end points ----------------------------------------------------------------
    def test_a_panel_level_that_keeps_its_ends_passes(self):
        lod1 = panel_gltf(110, x_lo=-1.1875 + 0.0004, x_hi=1.1875 - 0.0004)
        self.assertEqual(self.privacy(lod1, panel_gltf(12)), [])

    def test_a_panel_level_that_is_shorter_fails(self):
        lod1 = panel_gltf(110, x_lo=-1.1875 + 0.005, x_hi=1.1875 - 0.005)
        problems = self.privacy(lod1, panel_gltf(12))
        self.assertTrue(any("length" in p for p in problems), problems)
        self.assertTrue(all("LOD1" in p or "lod1" in p for p in problems), problems)

    def test_a_panel_level_whose_end_point_moves_fails(self):
        lod2 = panel_gltf(12, x_lo=-1.1875 + 0.004, x_hi=1.1875 + 0.004)
        problems = self.privacy(panel_gltf(110), lod2)
        self.assertEqual(len(problems), 2, problems)
        self.assertTrue(all("end point" in p for p in problems), problems)

    def test_an_end_point_moved_less_than_the_footprint_tolerance_still_fails(self):
        # 0.01 m is inside the shared 0.02 m footprint tolerance, but not the end-point one.
        lod1 = panel_gltf(110, x_hi=1.1875 + 0.01)
        problems = self.privacy(lod1, panel_gltf(12))
        self.assertTrue(any("end point" in p for p in problems), problems)
        self.assertFalse(any("footprint" in p for p in problems), problems)


class CommittedExports(unittest.TestCase):

    def test_each_piece_ships_the_levels_it_should(self):
        for stem in F.pieces():
            want = (1, 2) if stem in PANELS_WITH_LEVELS else ()
            self.assertEqual(L.shipped_levels(EXPORTS, stem), want, stem)

    def test_every_level_file_has_its_bin(self):
        for stem in PANELS_WITH_LEVELS:
            for lod in (1, 2):
                name = L.lod_file_name(stem, lod)[:-len(L.GLTF)] + ".bin"
                self.assertTrue(os.path.isfile(os.path.join(EXPORTS, name)), name)

    def test_every_piece_passes_every_level_check(self):
        self.assertEqual(F.set_problems(EXPORTS), [])

    def test_stats_list_triangles_per_level(self):
        st = stats()
        for stem in F.pieces():
            expected = F.level_tris(EXPORTS, stem)
            self.assertEqual(st[stem]["lod_tris"], expected, stem)
            self.assertEqual(st[stem]["tris"], expected["lod0"], stem)
        for stem in PANELS_WITH_LEVELS:
            self.assertEqual(sorted(st[stem]["lod_tris"]), ["lod0", "lod1", "lod2"], stem)


if __name__ == "__main__":
    unittest.main()
