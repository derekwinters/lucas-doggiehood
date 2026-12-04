"""Dump the approved paving's sidewalk slab layout (#803/#851) for Core's tests (#810).

    python3 dump_layout.py          # writes slab_layout.json beside this file

Pure Python + shapely, no Blender. For every road tile type at grid (0, 0) (tile-local =
world), and for a few frontage cases (a lot's walkway and driveway edges on a straight
sidewalk), it records exactly what dh_paving_geom.sidewalk_slabs makes: each run's length and
joint intervals, and each slab's mode, run, stations, centroid, area and its hashed atlas slot
and tone. Core's SidewalkSlabLayout must match it slab for slab (SidewalkSlabLayoutTests).
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "roads")))
import dh_paving_geom as PG  # noqa: E402
import dh_road_geom as R  # noqa: E402
from shapely.ops import polygonize, unary_union  # noqa: E402

SPACING = 1.5                     # P1 (dh_paving.OPTIONS["p1"]["spacing"])
OUT = os.path.join(HERE, "slab_layout.json")
DIGITS = 9

# Frontage cases: tile-local points on a sidewalk (a lot's walkway edges, then its driveway's
# two edges and centre joint), as dh_paving.lot_frontage puts them.
FRONTAGE = [
    {"type": "StraightEW", "points": [(-20.8, R.OFF), (-19.2, R.OFF), (-14.5, R.OFF), (-13.0, R.OFF),
                                      (-11.5, R.OFF), (6.3, -R.OFF), (8.5, -R.OFF)]},
    {"type": "StraightNS", "points": [(R.OFF, 2.2), (R.OFF, 4.4), (R.OFF, 9.0), (R.OFF, 10.5), (R.OFF, 12.0)]},
    {"type": "FourWay", "points": [(-14.1, R.OFF), (-12.5, R.OFF), (-9.0, R.OFF), (-7.5, R.OFF), (-6.0, R.OFF)]},
]


def _r(v):
    return round(v, DIGITS)


def layout(lay, frontage=()):
    runs, cuts = PG.joint_lines(lay, SPACING, frontage)
    sw = lay.sidewalk
    faces = [f for f in polygonize(unary_union([sw.boundary] + cuts))
             if f.area > PG.SLIVER and sw.contains(f.representative_point())]
    slabs = []
    for f in faces:
        s = PG._classify(f, runs)
        c = s.poly.centroid
        k, t = PG.slab_hash(c.x, c.y)
        row = {"mode": s.mode, "cx": _r(c.x), "cy": _r(c.y), "area": _r(s.poly.area), "slot": k, "tone": _r(t)}
        if s.mode == "run":
            row.update({"run": next(i for i, (ln, _) in enumerate(runs) if ln is s.line),
                        "s0": _r(s.s0), "s1": _r(s.s1)})
        slabs.append(row)
    slabs.sort(key=lambda r: (r["cx"], r["cy"]))
    return {"runs": [{"length": _r(ln.length), "intervals": [[_r(a), _r(b), m] for a, b, m in iv]}
                     for ln, iv in runs],
            "slabs": slabs}


def main():
    out = {"spacing": SPACING, "seed": PG.HASH_SEED, "tiles": {}, "frontage": []}
    for t in R.ROAD_TYPES:
        out["tiles"][t] = layout(R.Layout(t))
    for case in FRONTAGE:
        row = {"type": case["type"], "points": [list(p) for p in case["points"]]}
        row.update(layout(R.Layout(case["type"]), case["points"]))
        out["frontage"].append(row)
    with open(OUT, "w") as f:
        json.dump(out, f, separators=(",", ":"))
        f.write("\n")
    print("wrote %s: %d tile types, %d frontage cases" % (OUT, len(out["tiles"]), len(out["frontage"])))


if __name__ == "__main__":
    main()
