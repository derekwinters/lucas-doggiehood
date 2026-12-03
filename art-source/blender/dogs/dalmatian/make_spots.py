"""Dalmatian-only extra: lay out the coat's spots and print the FUR_SPOTS to paste into breed.py.

  python3 art-source/blender/dogs/dalmatian/make_spots.py

The spots are breed data (FUR_SPOTS in breed.py, painted by kit/dh_dog_tex._spots); this script
only proposes a layout, and is re-run by hand after a shape change, like solve-sit. It builds the
Dalmatian's full body in its bind pose (no textures), scatters candidate points over the skin by
area with a fixed seed, sorts each into its body region (the nearest field volume, as the kit's
skin weights do) and accepts them in turn when they keep clear of the spots already laid, of the
eyes and of the nose, until each region has its count. Same seed, same body: the same layout.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(os.path.dirname(HERE), "kit"))
import dh_breed  # noqa: E402

dh_breed.use(HERE)
import bpy  # noqa: E402,F401  (loads bmesh / mathutils)
import numpy as np  # noqa: E402
import dh_dog as D  # noqa: E402
import dh_dog_rig as RG  # noqa: E402

SEED = 1029
CANDIDATES = 40000
# per region: (spot count, radius range m, clear gap to the next spot m)
PLAN = {
    "body": (62, (0.030, 0.046), 0.035),
    "thigh": (12, (0.026, 0.038), 0.030),
    "fleg": (16, (0.018, 0.027), 0.026),
    "bleg": (12, (0.018, 0.026), 0.026),
    "paw": (4, (0.013, 0.017), 0.030),
    "head": (10, (0.013, 0.022), 0.030),
    "tail": (8, (0.016, 0.024), 0.022),
}
KEEP_CLEAR = {"eye_L": 0.085, "eye_R": 0.085, "nose": 0.085}     # no spot centre this near (m)
COLLAR_Y = (-0.43, -0.29)      # spots under the collar would be hidden: none with a centre in this y band ...
COLLAR_Z = (0.95, 1.13)        # ... and z band (authored)
SOFT = 0.006                   # the spots' edge half width (m)
WOBBLE = 0.006                 # how far the coat's low-frequency noise moves the edge (m)


def main():
    parts = D.build(list(D.T.COATS)[0], materials=False)
    shift = np.array((0.0, D.OY, 0.0))
    body = parts["body"]
    me = body.data
    me.calc_loop_triangles()
    mw = body.matrix_world
    co = np.array([(mw @ v.co)[:] for v in me.vertices]) - shift
    tris = np.array([t.vertices[:] for t in me.loop_triangles
                     if me.polygons[t.polygon_index].material_index == D.FUR])
    keep = {k: np.array(parts[k].matrix_world.translation[:]) - shift for k in KEEP_CLEAR}
    a, b, c = co[tris[:, 0]], co[tris[:, 1]], co[tris[:, 2]]
    area = 0.5 * np.linalg.norm(np.cross(b - a, c - a), axis=1)
    rng = np.random.default_rng(SEED)
    ti = rng.choice(len(tris), CANDIDATES, p=area / area.sum())
    u, v = rng.random(CANDIDATES), rng.random(CANDIDATES)
    flip = u + v > 1
    u[flip], v[flip] = 1 - u[flip], 1 - v[flip]
    pts = a[ti] + u[:, None] * (b[ti] - a[ti]) + v[:, None] * (c[ti] - a[ti])
    radii = rng.random(CANDIDATES)
    dist = RG.volume_distances(pts)
    names = list(dist)
    region = np.array([D.REGION_OF[names[i]] for i in np.argmin(np.stack([dist[n] for n in names], 1), 1)])
    spots = []
    count = {k: 0 for k in PLAN}
    for i in range(CANDIDATES):
        reg = region[i]
        if reg not in PLAN or count[reg] >= PLAN[reg][0]:
            continue
        p = pts[i]
        if COLLAR_Y[0] < p[1] < COLLAR_Y[1] and COLLAR_Z[0] < p[2] < COLLAR_Z[1]:
            continue
        if any(np.linalg.norm(p - keep[k]) < d for k, d in KEEP_CLEAR.items()):
            continue
        n, (r0, r1), gap = PLAN[reg]
        r = r0 + (r1 - r0) * radii[i]
        if any(np.linalg.norm(p - np.array(s[:3])) < r + s[3] + gap for s in spots):
            continue
        spots.append(tuple(round(float(x), 4) for x in p) + (round(r, 4),))
        count[reg] += 1
    print("# %d spots: %s" % (len(spots), ", ".join("%s %d" % kv for kv in count.items())))
    print("FUR_SPOTS = {\"soft\": %s, \"wobble\": %s, \"spots\": [" % (SOFT, WOBBLE))
    for s in spots:
        print("    (%s, %s, %s, %s)," % s)
    print("]}")


if __name__ == "__main__":
    main()
