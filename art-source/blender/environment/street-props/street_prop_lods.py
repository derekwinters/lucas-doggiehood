"""Street-prop levels of detail (#1030, following #970): which props ship levels, and the checks.

Plain Python, no Blender. export_props.py runs set_problems() on the exports it writes and
fails on any problem; tests/test_street_prop_lods.py runs it on the committed files.

The rules (art-style.md, "Level of detail on zoom-out") are checked by the shared
art-source/blender/prop_lod_checks.py. This module only says, for each in-use prop, whether it
may be hidden when far away, and names the tolerances the README states. Reference-only props
never ship and get no levels; no in-use street prop is a flat ground piece.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "..")))   # art-source/blender
import prop_lod_checks as L  # noqa: E402

ALWAYS_DRAWN = False
MAY_HIDE = True

# In-use prop -> whether it may be hidden below the 12 px LOD2 switch point (the hide list:
# signs, mailboxes, hydrants, the bench and the newspaper box; lamp posts are always drawn).
IN_USE = {
    "lamp_post_lantern": ALWAYS_DRAWN,
    "fire_hydrant": MAY_HIDE,
    "stop_sign": MAY_HIDE,
    "mailbox": MAY_HIDE,
    "bench_park": MAY_HIDE,
    "newspaper_box": MAY_HIDE,
}

# Same place, to the millimetre: placement reads the pivot.
PIVOT_TOLERANCE_M = 0.001
# Under one pixel where LOD1 takes over on the shortest prop with levels: the 0.92 m hydrant is
# 35 px tall there, about 0.026 m per pixel.
FOOTPRINT_TOLERANCE_M = 0.02


def prop_problems(exports_dir, stem):
    return L.export_problems(exports_dir, stem, PIVOT_TOLERANCE_M, FOOTPRINT_TOLERANCE_M,
                             may_hide=IN_USE[stem])


def set_problems(exports_dir):
    """Every level check on every in-use prop."""
    return [p for stem in IN_USE for p in prop_problems(exports_dir, stem)]
