"""The road kit's stop lines follow Core's stop rule (#809, #837). Plain Python, no Blender.

    python3 -m unittest discover -s art-source/blender/environment/roads/tests

Core's rule (IntersectionStops.StoppingApproaches) is read from core_geometry.json, the dump
core_dump/ makes from Core itself (check_geometry.py --refresh). Each tile's stop lines, as
dh_road_geom builds them for the exporter, must sit on exactly those approaches: a tee's stem
only, every approach of a four-way, none anywhere else. A stop line is drawn only where a stop
sign stands, and every stop sign has its stop line (world-art.md).
"""
import json
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROADS = os.path.dirname(HERE)
sys.path.insert(0, ROADS)
import dh_road_geom as R  # noqa: E402

CORE = json.load(open(os.path.join(ROADS, "core_geometry.json")))["tiles"]


def approach_of(line):
    """The tile edge whose arm a stop line sits on: the direction its centre lies furthest along."""
    c = line.centroid
    return max(R.DIRS, key=lambda e: c.x * R.DIRS[e][0] + c.y * R.DIRS[e][1])


class StopLinesFollowTheCoreStopRule(unittest.TestCase):
    def test_core_dump_names_stops_for_every_tile_type(self):
        for t in R.TILE_EDGES:
            self.assertIn("stops", CORE[t], "%s: core_geometry.json has no stop approaches; "
                                            "run check_geometry.py --refresh" % t)

    def test_each_tiles_stop_lines_are_exactly_the_core_stopping_approaches(self):
        for t in R.ROAD_TYPES:
            lines = [ln for ln, _w, _c in R.stop_lines(R.Layout(t))]
            drawn = sorted(approach_of(ln) for ln in lines)
            self.assertEqual(drawn, sorted(CORE[t]["stops"]), t)

    def test_a_tee_stops_only_its_stem_and_a_four_way_stops_everywhere(self):
        self.assertEqual(sorted(CORE["FourWay"]["stops"]), ["East", "North", "South", "West"])
        for t, stem in (("TeeNorth", "North"), ("TeeSouth", "South"), ("TeeEast", "East"), ("TeeWest", "West")):
            self.assertEqual(CORE[t]["stops"], [stem], t)


if __name__ == "__main__":
    unittest.main()
