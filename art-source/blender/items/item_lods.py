"""Yard-item and pest-bug levels of detail (#1032, following #970 and #1030): which models ship
levels, and the checks.

Plain Python, no Blender. Each set's exporter runs set_problems() on the exports it writes and
fails on any problem; tests/test_item_lods.py runs every_problem() on the committed files.

The rules (art-style.md, "Level of detail on zoom-out") are checked by the shared
art-source/blender/prop_lod_checks.py. This module only says, for each yard item and the pest
bug, which files are its models, whether it may be hidden when far away, and the tolerances the
READMEs state. It adds one rule of its own: every level of the bug keeps the root, body and both
wing nodes at LOD0's pivots, so the WingFlap clip still flaps the wings at every zoom.

Colourways share one mesh, so each mesh gets one set of levels; the files follow LOD0's layout,
one level file beside each colourway's LOD0 file (ball_red_lod1.gltf, blanket_navy_lod1.glb).
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
KIT = os.path.normpath(os.path.join(HERE, ".."))          # art-source/blender
sys.path.insert(0, KIT)
sys.path.insert(0, os.path.join(HERE, "blanket"))
import prop_lod_checks as L  # noqa: E402
import blanket_spec as BS  # noqa: E402

ALWAYS_DRAWN = False
MAY_HIDE = True
BALL_VARIANTS = ("blue", "orange", "red", "magenta", "purple", "navy")   # dh_ball_tex.VARIANTS
TOYS = ("disc", "chew_cone", "hotdog", "rubber_chicken", "rope_knot")    # dh_toy.DESIGNS

# Set -> its folder (under art-source/blender), its file type, its models (file stems; one per
# colourway where colourways are separate files) and whether it may be hidden below the 12 px
# LOD2 switch point (the hide list: balls, toys, the chew bone, the package, beds, cushions and
# blankets; the pest bugs and pools are always drawn).
SETS = {
    "ball": ("items/ball", L.GLTF, tuple("ball_" + v for v in BALL_VARIANTS), MAY_HIDE),
    "toy": ("items/toy", L.GLTF, tuple("toy_" + t for t in TOYS), MAY_HIDE),
    "bed": ("items/bed", L.GLTF, ("dog_bed",), MAY_HIDE),
    "blanket": ("items/blanket", L.GLB, tuple("blanket_" + k for k, _ in BS.COLOURWAYS), MAY_HIDE),
    "cushion": ("items/cushion", L.GLTF, ("item_cushion",), MAY_HIDE),
    "chew-bone": ("items/chew-bone", L.GLTF, ("chew_bone",), MAY_HIDE),
    "package": ("items/package", L.GLB, ("package",), MAY_HIDE),
    "pool": ("items/pool", L.GLB, ("pool_circle", "pool_oval"), ALWAYS_DRAWN),
    "bug": ("pests/bug", L.GLTF, ("pest_bug",), ALWAYS_DRAWN),
}

# Same place, to the millimetre: placement reads the pivot, and the bug's wings hinge on theirs.
PIVOT_TOLERANCE_M = 0.001
# The other #974 sets' footprint tolerance (street props, the truck). Every level here is the
# same plan as LOD0 to within it, so placement, the pool's clearance and the tap collider never
# depend on the level.
FOOTPRINT_TOLERANCE_M = 0.02

BUG_NODES = ("pest_bug", "pest_bug_body", "pest_bug_wing_L", "pest_bug_wing_R")


def exports_dir(set_name, kit=KIT):
    return os.path.join(kit, SETS[set_name][0], "exports")


def model_problems(directory, set_name, stem):
    """Every shared level check on one model, read from `directory`."""
    _folder, ext, _stems, may_hide = SETS[set_name]
    out = L.export_problems(directory, stem, PIVOT_TOLERANCE_M, FOOTPRINT_TOLERANCE_M,
                            may_hide=may_hide, ext=ext)
    if set_name == "bug":
        out += bug_problems(directory, stem)
    return out


def node_problems(name, lod0_gltf, lod_gltf, nodes):
    """Each named node is in the level, at LOD0's pivot."""
    want = L.HL.summary_of(lod0_gltf)["origins"]
    have = L.HL.summary_of(lod_gltf)["origins"]
    out = []
    for node in nodes:
        if node not in have:
            out.append("%s: no %s node, so the clip would not move it at this level" % (name, node))
        elif max(abs(a - b) for a, b in zip(want[node], have[node])) > PIVOT_TOLERANCE_M:
            out.append("%s: %s pivot moved from %s to %s" % (name, node, want[node], have[node]))
    return out


def bug_problems(directory, stem):
    lod0 = L.read_gltf(os.path.join(directory, stem + L.GLTF))
    out = []
    for lod in L.shipped_levels(directory, stem):
        name = L.lod_file_name(stem, lod)
        out += node_problems(name, lod0, L.read_gltf(os.path.join(directory, name)), BUG_NODES)
    return out


def set_problems(set_name, directory=None):
    """Every level check on every model of one set (its committed exports by default)."""
    directory = directory or exports_dir(set_name)
    return [p for stem in SETS[set_name][2] for p in model_problems(directory, set_name, stem)]


def every_problem(kit=KIT):
    return [p for s in SETS for p in set_problems(s, exports_dir(s, kit))]


def level_tris(directory, set_name, stem):
    """{"lod0": tris, "lod1": ..., "lod2": ...} for the levels a model ships: what each set's
    stats JSON records under lod_tris."""
    ext = SETS[set_name][1]
    out = {"lod0": L.summary_of(L.read_model(os.path.join(directory, stem + ext))[0])["tris"]}
    for lod in L.shipped_levels(directory, stem, ext):
        g = L.read_model(os.path.join(directory, L.lod_file_name(stem, lod, ext)))[0]
        out["lod%d" % lod] = L.summary_of(g)["tris"]
    return out
