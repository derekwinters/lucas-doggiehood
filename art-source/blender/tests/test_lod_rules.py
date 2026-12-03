"""What the house kit keeps and bakes at each level of detail (#972), on plain data.

  python3 -m unittest discover -s art-source/blender/tests

lod_rules.py holds the pure half of the house LODs: which primitives a level keeps, and the
grey value the detail map bakes for a texel. A texel's grey is how much darker the LOD0 detail
it covers is than the level's own surface, averaged over all 12 schemes and never above 1, so
the map is colour-neutral and the slot colour times the map reproduces LOD0 in any scheme.
"""
import os
import sys
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(TESTS))
import lod_rules as LR  # noqa: E402

LIGHT, DARK, WHITE = "#C0C0C0", "#404040", "#FFFFFF"


BLOCK = (3.0, 2.0, 1.0)        # a wall-sized box: longest, middle, shortest side (m)


class Keeps(unittest.TestCase):
    def test_lod0_keeps_everything(self):
        self.assertTrue(LR.keeps(0, "glass", (0.01, 0.01, 0.01)))

    def test_lod1_drops_window_and_door_detail(self):
        for mat in ("glass", "shutter", "flowerbox", "flower_a", "flower_b", "leaf", "door",
                    "door_panel", "metal", "roof_seam"):
            self.assertFalse(LR.keeps(1, mat, BLOCK), mat)

    def test_lod1_keeps_the_massing_and_the_porch(self):
        for mat in ("siding", "roof", "trim", "brick", "concrete", "deck"):
            self.assertTrue(LR.keeps(1, mat, BLOCK), mat)

    def test_each_level_drops_what_is_shorter_than_its_minimum(self):
        self.assertFalse(LR.keeps(1, "trim", (LR.MIN_EXTENT_M[1] * 0.99, 0.4, 0.4)))
        self.assertTrue(LR.keeps(1, "trim", (LR.MIN_EXTENT_M[1], 0.4, 0.4)))
        self.assertLess(LR.MIN_EXTENT_M[1], LR.MIN_EXTENT_M[2])

    def test_each_level_drops_thin_sticks(self):
        """A batten or a baluster is long but thin in both other directions."""
        self.assertFalse(LR.keeps(1, "siding", (4.0, LR.MIN_STICK_M[1] * 0.99, 0.05)))
        self.assertTrue(LR.keeps(1, "siding", (4.0, LR.MIN_STICK_M[1], 0.05)))
        self.assertLess(LR.MIN_STICK_M[1], LR.MIN_STICK_M[2])

    def test_a_thin_slab_is_not_a_stick(self):
        self.assertTrue(LR.keeps(2, "stone_a", (5.5, 3.5, 0.08)))

    def test_framing_is_never_dropped_as_a_stick(self):
        """Framing is all sticks; its own builders thin it (dh_house_kit._thinned)."""
        for mat in ("framing", "framing_dark"):
            self.assertTrue(LR.keeps(2, mat, (2.8, 0.16, 0.12)), mat)

    def test_lod2_drops_trim_and_ridge_caps_too(self):
        for mat in ("trim", "roof_cap"):
            self.assertTrue(LR.keeps(1, mat, BLOCK), mat)
            self.assertFalse(LR.keeps(2, mat, BLOCK), mat)

    def test_lod2_keeps_walls_roofs_and_the_chimney(self):
        for mat in ("siding", "roof", "brick", "concrete"):
            self.assertTrue(LR.keeps(2, mat, BLOCK), mat)

    def test_the_order_of_the_sides_does_not_matter(self):
        self.assertEqual(LR.keeps(1, "siding", (0.05, 4.0, 0.06)),
                         LR.keeps(1, "siding", (4.0, 0.06, 0.05)))


class HiddenFaces(unittest.TestCase):
    """The game camera always looks down, so a face pointing straight down is never seen."""

    def test_a_face_pointing_straight_down_is_dropped(self):
        self.assertTrue(LR.drops_face(1, -1.0))
        self.assertTrue(LR.drops_face(2, -1.0))

    def test_sloped_vertical_and_upward_faces_stay(self):
        for z in (-0.9, 0.0, 1.0):
            self.assertFalse(LR.drops_face(1, z), z)

    def test_lod0_keeps_every_face(self):
        self.assertFalse(LR.drops_face(0, -1.0))


class DetailShade(unittest.TestCase):
    def test_the_surface_itself_bakes_white(self):
        self.assertEqual(LR.detail_shade("siding", "siding", [{"siding": DARK}]), 1.0)

    def test_darker_detail_bakes_its_luminance_ratio(self):
        shade = LR.detail_shade("glass", "siding", [{"siding": LIGHT, "glass": DARK}])
        expected = LR.luminance(DARK) / LR.luminance(LIGHT)
        self.assertAlmostEqual(shade, expected, places=6)
        self.assertLess(shade, 0.2)

    def test_lighter_detail_never_brightens_the_slot(self):
        self.assertEqual(LR.detail_shade("trim", "siding", [{"siding": LIGHT, "trim": WHITE}]), 1.0)

    def test_the_shade_is_the_average_over_every_scheme(self):
        palettes = [{"siding": LIGHT, "glass": DARK}, {"siding": LIGHT, "glass": LIGHT}]
        one = LR.detail_shade("glass", "siding", palettes[:1])
        self.assertAlmostEqual(LR.detail_shade("glass", "siding", palettes), (one + 1.0) / 2, places=6)

    def test_a_textured_hit_is_scaled_by_its_mask_mean(self):
        shade = LR.detail_shade("roof", "roof", [{"roof": DARK}], hit_factor=0.7)
        self.assertAlmostEqual(shade, 0.7, places=6)

    def test_a_miss_bakes_white(self):
        self.assertEqual(LR.detail_shade(None, "siding", [{"siding": DARK}]), 1.0)

    def test_grey_bytes_are_srgb_encoded(self):
        self.assertEqual(LR.grey_byte(1.0), 255)
        self.assertEqual(LR.grey_byte(0.0), 0)
        self.assertEqual(LR.grey_byte(0.2158), 128)


if __name__ == "__main__":
    unittest.main()
