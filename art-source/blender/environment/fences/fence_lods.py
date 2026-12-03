"""Fence levels of detail (#1033, following #970 and #1030): which pieces ship levels, and the
checks.

Plain Python, no Blender. export_fences.py runs set_problems() on the exports it writes and fails
on any problem; tests/test_fence_lods.py runs it on the committed files.

The rules (art-style.md, "Level of detail on zoom-out") are checked by the shared
art-source/blender/prop_lod_checks.py. Fences are always drawn, so a piece over 300 triangles
ships LOD1 and LOD2 and every other piece is exempt; only the privacy and picket panels are over.
This module lists every piece, names the tolerances the README states, and adds one rule of its
own: every level keeps LOD0's length and both end points along the run (local X), so a panel
still meets its posts without a gap at every zoom. Pieces are placed one by one along a run, so
the count is per exported piece.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "..")))   # art-source/blender
import prop_lod_checks as L  # noqa: E402

# dh_fences.STYLES and dh_fences.PIECE_KINDS (that module needs Blender; this one must not).
STYLES = ("privacy", "picket", "splitrail", "chainlink")
PIECE_KINDS = ("panel", "line_post", "corner_post", "end_post", "gate")
MAY_HIDE = False            # fences are always drawn (the always-drawn list)

# Same place, to the millimetre: placement reads the pivot.
PIVOT_TOLERANCE_M = 0.001
# The other #974 sets' footprint tolerance (street props, the truck, the yard items).
FOOTPRINT_TOLERANCE_M = 0.02
# A panel's ends sit on the post centres, so its levels keep them to the millimetre: the run's
# joints, and the posts on them, never depend on the level.
END_TOLERANCE_M = 0.001

MIN_X, MAX_X = 0, 1         # the run's two ends in a summary's plan bounds


def piece_name(style, kind):
    return "fence_%s_%s" % (style, kind)


def pieces():
    return tuple(piece_name(s, k) for s in STYLES for k in PIECE_KINDS)


def end_problems(name, lod0, lod):
    """Length and both end points along the run (summaries from L.summary_of)."""
    out = []
    want = lod0["bounds"][MAX_X] - lod0["bounds"][MIN_X]
    have = lod["bounds"][MAX_X] - lod["bounds"][MIN_X]
    if abs(want - have) > END_TOLERANCE_M:
        out.append("%s: length %.4f, LOD0's is %.4f (tolerance %.3f m)" % (name, have, want, END_TOLERANCE_M))
    for end, i in (("-X", MIN_X), ("+X", MAX_X)):
        a, b = lod0["bounds"][i], lod["bounds"][i]
        if abs(a - b) > END_TOLERANCE_M:
            out.append("%s: end point %s at %.4f, LOD0's at %.4f (tolerance %.3f m)"
                       % (name, end, b, a, END_TOLERANCE_M))
    return out


def piece_problems(exports_dir, stem):
    """Every level check on one piece, read from its exports folder."""
    out = L.export_problems(exports_dir, stem, PIVOT_TOLERANCE_M, FOOTPRINT_TOLERANCE_M, may_hide=MAY_HIDE)
    lod0 = L.summary_of(L.read_gltf(os.path.join(exports_dir, stem + L.GLTF)))
    for lod in L.shipped_levels(exports_dir, stem):
        name = L.lod_file_name(stem, lod)
        out += end_problems(name, lod0, L.summary_of(L.read_gltf(os.path.join(exports_dir, name))))
    return out


def set_problems(exports_dir):
    """Every level check on every piece of every style."""
    return [p for stem in pieces() for p in piece_problems(exports_dir, stem)]


def level_tris(exports_dir, stem):
    """{"lod0": tris, "lod1": ..., "lod2": ...} for the levels a piece ships: what
    fences_stats.json records under lod_tris."""
    out = {"lod0": L.summary_of(L.read_gltf(os.path.join(exports_dir, stem + L.GLTF)))["tris"]}
    for lod in L.shipped_levels(exports_dir, stem):
        out["lod%d" % lod] = L.summary_of(L.read_gltf(os.path.join(exports_dir, L.lod_file_name(stem, lod))))["tris"]
    return out
