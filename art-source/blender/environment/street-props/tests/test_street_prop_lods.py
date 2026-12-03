"""Street-prop levels of detail (#1030, following #970), on plain data: no Blender needed.

  python3 -m unittest discover -s art-source/blender/environment/street-props/tests

street_prop_lods.py lists the six in-use street props with whether each may be hidden when far
away, names the pivot and footprint tolerances the README states, and runs the shared level
check (art-source/blender/prop_lod_checks.py) on the committed exports:
  - the lantern lamp post (354 triangles, always drawn) ships LOD1 and LOD2;
  - the fire hydrant (361, may be hidden) ships LOD1 only;
  - the stop sign, mailbox, park bench and newspaper box are at most 300 triangles, so they are
    exempt and ship no levels;
  - every level is within its ceiling and keeps LOD0's pivot, footprint and textures, and
    street_props_stats.json records the triangles of every level each piece ships.
"""
import json
import os
import sys
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
PROPS = os.path.dirname(TESTS)
sys.path.insert(0, PROPS)
import street_prop_lods as S  # noqa: E402

EXPORTS = os.path.join(PROPS, "exports")
STATS = os.path.join(EXPORTS, "street_props_stats.json")
README = os.path.join(PROPS, "README.md")


def stats():
    with open(STATS) as fh:
        return json.load(fh)


class InUse(unittest.TestCase):
    """The six in-use props and their hide rule (art-style.md, the hide list)."""

    def test_the_six_in_use_props(self):
        self.assertEqual(sorted(S.IN_USE), sorted(["lamp_post_lantern", "fire_hydrant", "stop_sign",
                                                   "mailbox", "bench_park", "newspaper_box"]))

    def test_lamp_posts_are_always_drawn_and_the_rest_may_be_hidden(self):
        self.assertFalse(S.IN_USE["lamp_post_lantern"])
        for stem in ("fire_hydrant", "stop_sign", "mailbox", "bench_park", "newspaper_box"):
            self.assertTrue(S.IN_USE[stem], stem)

    def test_the_tolerances_are_named_in_the_readme(self):
        self.assertEqual(S.PIVOT_TOLERANCE_M, 0.001)
        self.assertEqual(S.FOOTPRINT_TOLERANCE_M, 0.02)
        with open(README) as fh:
            text = fh.read()
        self.assertIn("**0.001 m**", text)
        self.assertIn("**0.02 m**", text)


class CommittedExports(unittest.TestCase):

    def test_each_in_use_prop_ships_the_levels_it_should(self):
        want = {"lamp_post_lantern": (1, 2), "fire_hydrant": (1,), "stop_sign": (), "mailbox": (),
                "bench_park": (), "newspaper_box": ()}
        got = {stem: S.L.shipped_levels(EXPORTS, stem) for stem in S.IN_USE}
        self.assertEqual(got, want)

    def test_every_level_file_has_its_bin(self):
        for stem in S.IN_USE:
            for lod in S.L.shipped_levels(EXPORTS, stem):
                name = S.L.lod_file_name(stem, lod)[:-len(".gltf")] + ".bin"
                self.assertTrue(os.path.isfile(os.path.join(EXPORTS, name)), name)

    def test_the_in_use_set_passes_every_level_check(self):
        self.assertEqual(S.set_problems(EXPORTS), [])

    def test_stats_list_triangles_per_level(self):
        st = stats()
        for stem in S.IN_USE:
            expected = {"lod0": S.L.summary_of(S.L.read_gltf(os.path.join(EXPORTS, stem + ".gltf")))["tris"]}
            for lod in S.L.shipped_levels(EXPORTS, stem):
                g = S.L.read_gltf(os.path.join(EXPORTS, S.L.lod_file_name(stem, lod)))
                expected["lod%d" % lod] = S.L.summary_of(g)["tris"]
            self.assertEqual(st[stem]["lod_tris"], expected, stem)
            self.assertEqual(st[stem]["tris"], expected["lod0"], stem)


if __name__ == "__main__":
    unittest.main()
