"""Delivery-truck levels of detail (#1031, following #970 and #1030): the checks.

Plain Python, no Blender. export_truck.py runs export_problems() on the levels it writes and
fails on any problem; tests/test_truck_lods.py runs it on the committed files.

The rules (art-style.md, "Level of detail on zoom-out") are checked by the shared
art-source/blender/prop_lod_checks.py: the truck is always drawn, so it ships LOD1 and LOD2,
each within its ceiling and keeping LOD0's pivot, footprint and textures (it has none). This
module adds the truck's own rules:
  - every level keeps the four wheel nodes and the rear-door node at LOD0's pivots, so the
    wheels still turn and the rear door still swings at every zoom;
  - every level carries the car-colour material (DH_Truck_body) on the body and door only.
The levels are self-contained .glb files beside delivery_truck.glb, like LOD0.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "..")))   # art-source/blender
import prop_lod_checks as L  # noqa: E402
import truck_check as C  # noqa: E402
import truck_dims as D  # noqa: E402

STEM = "delivery_truck"
MAY_HIDE = False            # always drawn (the always-drawn list)
MOVING_PARTS = tuple(D.WHEEL_PIVOTS) + ("door_rear",)
TINTED = sorted((STEM, "door_rear"))

# Same place, to the millimetre: the game turns the wheels and swings the door about these.
PIVOT_TOLERANCE_M = 0.001
# The street props' footprint tolerance: well under a pixel where LOD1 takes over on the truck
# (2.475 m tall at 35 px, about 0.07 m per pixel).
FOOTPRINT_TOLERANCE_M = 0.02

load = C.load


def lod_file_name(lod):
    return "%s_lod%d.glb" % (STEM, lod)


def tris_of(gltf):
    return L.summary_of(gltf)["tris"]


def part_problems(name, lod0_gltf, lod_gltf):
    """The wheels and the rear door: present in the level, at LOD0's pivots."""
    want = L.HL.summary_of(lod0_gltf)["origins"]
    have = L.HL.summary_of(lod_gltf)["origins"]
    out = []
    for part in MOVING_PARTS:
        if part not in have:
            out.append("%s: no %s node, so it would not move at this level" % (name, part))
        elif max(abs(a - b) for a, b in zip(want[part], have[part])) > PIVOT_TOLERANCE_M:
            out.append("%s: %s pivot moved from %s to %s" % (name, part, want[part], have[part]))
    return out


def tint_problems(name, lod_gltf):
    used = C.materials_per_node(lod_gltf)
    tinted = sorted(n for n, ms in used.items() if D.MATERIAL_PREFIX + "body" in ms)
    if tinted != TINTED:
        return ["%s: the car colour is on %s, not on %s" % (name, tinted, TINTED)]
    return []


def levels_problems(lod0_gltf, levels):
    """Every level check, for LOD0 and {lod: gltf} of the levels the truck ships."""
    lod0 = L.summary_of(lod0_gltf)
    out = L.shape_problems(STEM, lod0["tris"], tuple(levels), may_hide=MAY_HIDE)
    tris = {}
    for lod, g in sorted(levels.items()):
        name = "%s LOD%d" % (STEM, lod)
        s = L.summary_of(g)
        tris[lod] = s["tris"]
        out += L.placement_problems(name, lod0, s, PIVOT_TOLERANCE_M, FOOTPRINT_TOLERANCE_M)
        out += L.texture_problems(name, lod0_gltf, g)
        out += part_problems(name, lod0_gltf, g)
        out += tint_problems(name, g)
    return out + L.tri_problems(STEM, lod0["tris"], tris)


def shipped_levels(exports_dir):
    return tuple(lod for lod in L.LEVELS if os.path.isfile(os.path.join(exports_dir, lod_file_name(lod))))


def export_problems(exports_dir):
    lod0 = load(os.path.join(exports_dir, STEM + ".glb"))
    levels = {lod: load(os.path.join(exports_dir, lod_file_name(lod))) for lod in shipped_levels(exports_dir)}
    return levels_problems(lod0, levels)
