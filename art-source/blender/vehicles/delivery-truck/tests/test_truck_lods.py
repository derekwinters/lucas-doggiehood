"""Delivery-truck levels of detail (#1031, following #970 and #1030), on plain data.

  python3 -m unittest discover -s art-source/blender/vehicles/delivery-truck/tests

truck_lods.py runs the shared level check (art-source/blender/prop_lod_checks.py) on the truck,
which is always drawn and so ships LOD1 and LOD2, and adds the truck's own check:
  - every level within its ceiling (LOD1 at most 40% of LOD0's triangles, LOD2 at most 10%),
    keeping LOD0's pivot and footprint within the tolerances the README names;
  - every level keeps the four wheel nodes and the rear-door node at LOD0's pivots, so the
    wheels still turn and the door still swings at every zoom;
  - every level tints only the body and the door, so the car colour still lands on the body.
Only RebuildIsByteIdentical needs bpy (skipped without it).
"""
import hashlib
import importlib.util
import json
import os
import subprocess
import sys
import tempfile
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
ASSET = os.path.dirname(TESTS)
sys.path.insert(0, ASSET)
import truck_lods as TL  # noqa: E402

EXPORTS = os.path.join(ASSET, "exports")
STATS = os.path.join(EXPORTS, "delivery_truck_stats.json")
README = os.path.join(ASSET, "README.md")

LOD0_TRIS = 1830
ROOT = "delivery_truck"
WHEELS = ("wheel_front_left", "wheel_front_right", "wheel_rear_left", "wheel_rear_right")
DOOR = "door_rear"
DECALS = ("decal_delivery_left", "decal_delivery_right")
BODY_MAT = "DH_Truck_body"
TRIM_MAT = "DH_Truck_trim"
# glTF (Y up, front +Z) pivots of LOD0's children, from the README's parts table
PIVOTS = {
    "wheel_front_left": [0.9, 0.42, 1.5],
    "wheel_front_right": [-0.9, 0.42, 1.5],
    "wheel_rear_left": [0.9, 0.42, -1.05],
    "wheel_rear_right": [-0.9, 0.42, -1.05],
    "door_rear": [0.95, 0.55, -2.32],
    "decal_delivery_left": [1.119, 1.66, -0.76],
    "decal_delivery_right": [-1.119, 1.66, -0.76],
}
BODY_MIN = [-1.125, 0.0, -2.4375]
BODY_MAX = [1.125, 2.475, 2.4375]
PART_MIN = [-0.1, -0.1, -0.1]
PART_MAX = [0.1, 0.1, 0.1]


def truck(total_tris, drop=(), move=None, body_on=(ROOT, DOOR)):
    """A glTF truck with the root body and its seven children. total_tris is split so the
    root carries the remainder; drop leaves children out; move = (node, [dx, dy, dz])."""
    children = [n for n in WHEELS + (DOOR,) + DECALS if n not in drop]
    per_child = 1
    names = [ROOT] + children
    tris = {n: per_child for n in children}
    tris[ROOT] = total_tris - per_child * len(children)
    nodes, meshes, accessors = [], [], []
    for i, name in enumerate(names):
        t = list(PIVOTS.get(name, [0.0, 0.0, 0.0]))
        if move and move[0] == name:
            t = [a + b for a, b in zip(t, move[1])]
        lo, hi = (BODY_MIN, BODY_MAX) if name == ROOT else (PART_MIN, PART_MAX)
        accessors.append({"count": tris[name] * 3})
        accessors.append({"count": 3, "min": lo, "max": hi})
        mat = 0 if name in body_on else 1
        meshes.append({"primitives": [{"indices": 2 * i, "attributes": {"POSITION": 2 * i + 1},
                                       "material": mat}]})
        node = {"name": name, "mesh": i, "translation": t}
        if name == ROOT:
            node["children"] = list(range(1, len(names)))
            node["translation"] = [0.0, 0.0, 0.0]
        nodes.append(node)
    return {"nodes": nodes, "meshes": meshes, "accessors": accessors,
            "materials": [{"name": BODY_MAT}, {"name": TRIM_MAT}]}


def good_levels():
    return {1: truck(700), 2: truck(180)}


class Rules(unittest.TestCase):

    def test_the_truck_is_always_drawn_so_it_needs_lod1_and_lod2(self):
        self.assertFalse(TL.MAY_HIDE)
        self.assertEqual(TL.L.expected_levels(LOD0_TRIS, may_hide=TL.MAY_HIDE), (1, 2))

    def test_the_moving_parts_are_the_four_wheels_and_the_rear_door(self):
        self.assertEqual(sorted(TL.MOVING_PARTS), sorted(WHEELS + (DOOR,)))

    def test_the_level_files_sit_beside_the_glb(self):
        self.assertEqual(TL.lod_file_name(1), "delivery_truck_lod1.glb")
        self.assertEqual(TL.lod_file_name(2), "delivery_truck_lod2.glb")

    def test_the_tolerances_are_named_in_the_readme(self):
        self.assertEqual(TL.PIVOT_TOLERANCE_M, 0.001)
        self.assertEqual(TL.FOOTPRINT_TOLERANCE_M, 0.02)
        with open(README) as fh:
            text = fh.read()
        self.assertIn("**0.001 m**", text)
        self.assertIn("**0.02 m**", text)


class Ceilings(unittest.TestCase):
    """Invariant: a simpler level never costs more than its ceiling (a hard failure)."""

    def test_levels_within_their_ceilings_pass(self):
        self.assertEqual(TL.levels_problems(truck(LOD0_TRIS), {1: truck(732), 2: truck(183)}), [])

    def test_a_lod1_over_forty_percent_fails(self):
        problems = TL.levels_problems(truck(LOD0_TRIS), {1: truck(733), 2: truck(183)})
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("LOD1", problems[0])
        self.assertIn("733", problems[0])

    def test_a_lod2_over_ten_percent_fails(self):
        problems = TL.levels_problems(truck(LOD0_TRIS), {1: truck(732), 2: truck(184)})
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("LOD2", problems[0])
        self.assertIn("184", problems[0])

    def test_a_missing_lod2_fails(self):
        problems = TL.levels_problems(truck(LOD0_TRIS), {1: truck(700)})
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("LOD2", problems[0])


class MovingParts(unittest.TestCase):
    """Invariant: every level keeps the wheels and the rear door at LOD0's pivots."""

    def test_a_level_missing_a_wheel_fails(self):
        levels = good_levels()
        levels[1] = truck(700, drop=("wheel_rear_left",))
        problems = TL.levels_problems(truck(LOD0_TRIS), levels)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("wheel_rear_left", problems[0])
        self.assertIn("LOD1", problems[0])

    def test_a_level_missing_the_rear_door_fails(self):
        levels = good_levels()
        levels[2] = truck(180, drop=(DOOR,))
        problems = TL.levels_problems(truck(LOD0_TRIS), levels)
        self.assertTrue(any(DOOR in p and "LOD2" in p for p in problems), problems)

    def test_a_wheel_moved_beyond_the_tolerance_fails(self):
        levels = good_levels()
        levels[2] = truck(180, move=("wheel_front_right", [0.0, 0.0, 0.002]))
        problems = TL.levels_problems(truck(LOD0_TRIS), levels)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("wheel_front_right", problems[0])

    def test_the_door_moved_beyond_the_tolerance_fails(self):
        levels = good_levels()
        levels[1] = truck(700, move=(DOOR, [0.002, 0.0, 0.0]))
        problems = TL.levels_problems(truck(LOD0_TRIS), levels)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn(DOOR, problems[0])

    def test_a_part_moved_within_the_tolerance_passes(self):
        levels = good_levels()
        levels[1] = truck(700, move=(DOOR, [0.0005, 0.0, 0.0]))
        self.assertEqual(TL.levels_problems(truck(LOD0_TRIS), levels), [])


class Tint(unittest.TestCase):
    """Every level carries the car-colour material on the body and the door only."""

    def test_a_level_tinting_a_wheel_fails(self):
        levels = good_levels()
        levels[1] = truck(700, body_on=(ROOT, DOOR, "wheel_front_left"))
        problems = TL.levels_problems(truck(LOD0_TRIS), levels)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("wheel_front_left", problems[0])

    def test_a_level_whose_door_does_not_take_the_tint_fails(self):
        levels = good_levels()
        levels[2] = truck(180, body_on=(ROOT,))
        problems = TL.levels_problems(truck(LOD0_TRIS), levels)
        self.assertEqual(len(problems), 1, problems)


def stats():
    with open(STATS) as fh:
        return json.load(fh)


class CommittedExports(unittest.TestCase):

    def test_the_truck_ships_lod1_and_lod2(self):
        self.assertEqual(TL.shipped_levels(EXPORTS), (1, 2))

    def test_the_committed_levels_pass_every_level_check(self):
        self.assertEqual(TL.export_problems(EXPORTS), [])

    def test_stats_list_triangles_per_level(self):
        st = stats()
        want = {"lod0": TL.tris_of(TL.load(os.path.join(EXPORTS, TL.STEM + ".glb")))}
        for lod in TL.L.LEVELS:
            want["lod%d" % lod] = TL.tris_of(TL.load(os.path.join(EXPORTS, TL.lod_file_name(lod))))
        self.assertEqual(st["lod_tris"], want)
        self.assertEqual(st["tris_total"], want["lod0"])

    def test_the_readme_lists_the_triangles_of_every_level(self):
        st = stats()
        with open(README) as fh:
            text = fh.read()
        for lod in TL.L.LEVELS:
            self.assertIn("| **LOD%d** | **%s** |" % (lod, format(st["lod_tris"]["lod%d" % lod], ",")),
                          text)


def _sha(path):
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


@unittest.skipUnless(importlib.util.find_spec("bpy"), "needs bpy==5.3.0")
class RebuildIsByteIdentical(unittest.TestCase):
    """Invariant - the committed levels are reproducible from the script."""

    def test_export_twice_in_fresh_processes_matches_committed(self):
        names = [TL.lod_file_name(lod) for lod in TL.L.LEVELS]
        want = {n: _sha(os.path.join(EXPORTS, n)) for n in names}
        for _ in range(2):
            with tempfile.TemporaryDirectory() as tmp:
                subprocess.run([sys.executable, os.path.join(ASSET, "export_truck.py"), tmp],
                               check=True, capture_output=True)
                self.assertEqual({n: _sha(os.path.join(tmp, n)) for n in names}, want)


if __name__ == "__main__":
    unittest.main()
