"""Tree levels of detail (#973, following #970): the numbers and the geometry
of the simpler levels, used by dh_trees_tex.TreeBuilder.

- LOD1 is the same tree, lighter: the trunk and limbs with about half the
  sides and every other ring, the thinnest twigs dropped, and an even share of
  LOD0's leaf cards, each grown about its centre so the crown stays as full.
  The share is chosen so the level lands at LOD1_TARGET of LOD0's triangles
  (#970: about 35-40%; tree_lod_checks enforces the 40% ceiling). The spruce
  keeps every branch, as one wider spray card instead of two crossed ones.
  Cards stay fixed in the model, as at LOD0; nothing faces the camera.
- LOD2 is a trunk, the first-order limbs and a few closed canopy masses: the
  LOD0 crown's card positions grouped by k-means, one low-poly lumpy ellipsoid
  per group (the spruce: stacked cones). The masses carry the tree's own leaf
  atlas, read opaque (dh_trees_tex.canopy_material), so no texture is added;
  their UVs cover only the atlas window with the most leaf in it
  (leaf_window), so the sprigs' twigs don't streak across a mass.
- Both levels are then fitted to LOD0: their canopy is scaled, axis by axis,
  onto LOD0's plan bounds and top, about the unmoved pivot.

Needs Blender's mathutils (bpy==5.3.0), like the rest of the tree kit.
"""
import math

import numpy as np
from mathutils import Vector, noise
from PIL import Image

NAME_SUFFIX = "_lod%d"

# --- LOD1 --------------------------------------------------------------------
LOD1_TARGET = 0.35              # of LOD0's triangles: the bottom of #970's 35-40%
LOD1_MIN_SIDES = 4              # a LOD1 tube has half LOD0's sides, never fewer than this
LOD1_TWIG_RATIO = 0.2           # tubes thinner than this share of their limb are dropped
TRIS_PER_CARD = 4               # a V-folded leaf card
CARD_CENTRE = 0.45              # a card's centre, as a share of its length from the sprig base
CARD_GROWTH_EXP = 0.5           # grow kept cards by (all / kept) ** this: 0.5 keeps the leaf area
CARD_GROWTH_MAX = 1.6           # ...but never more than this, so no card turns into a sheet
LOD1_SPRUCE_WIDTH = 1.35        # the one spray card per branch, as wide as this many LOD0 sprays
LOD1_SPRUCE_TILTS = (-0.5, 0.5) # alternate branches keep LOD0's two tilts
LOD1_SPRUCE_PATH = (0, 2, 3)    # branch path points the spray runs through: 2 segments, not 3
LOD1_SPRUCE_LEADER_CARDS = 2    # crossed leader fronds kept (LOD0 has 3)

# --- LOD2 --------------------------------------------------------------------
LOD2_TRUNK_SIDES = 6
LOD2_LIMB_SIDES = 4
MASSES_DEFAULT = 4              # canopy masses per tree
MASSES_LARGE = 5                # the large maple and large cherry
MASSES_COLUMNAR = 3
KMEANS_ITERATIONS = 20
MASS_SIDES = 8                  # an 8 x 4 ellipsoid: 48 triangles
MASS_RINGS = 4
MASS_SPREAD = 2.3               # mass radius per axis, in standard deviations of its points
MASS_LUMP = 0.12                # radial noise on a mass, as a share of its radius
MASS_LUMP_FREQ = 1.6
WINDOW_SIZE = 1 / 8             # leaf_window: a square this share of the atlas side...
WINDOW_STEP = 1 / 32            # ...searched on this grid
ALPHA_OPAQUE = 127              # an atlas texel with more alpha than this is leaf
CROWN_NORMAL_W = 0.7            # mass normals bend this far toward the whole crown (as LOD0's cards)
CONE_TIERS = 4                  # spruce: stacked cones
CONE_SIDES = 10
CONE_HEIGHT_BANDS = 2.0         # a cone reaches this many bands up, overlapping the next
CONE_MID_HEIGHT = 0.45          # a mid ring this far up the cone...
CONE_MID_RADIUS = 0.62          # ...at this share of its base radius, for a slightly full profile
CONE_NORMAL_UP = 0.55           # as the LOD0 spruce's card normals
CANOPY_ROUGHNESS = 0.65         # as the leaf cards'
EPS = 1e-6


def is_bark(key):
    return key.startswith("bark")


def leaf_base(key):
    return key[:-len("_inner")] if key.endswith("_inner") else key


def canopy_key(key):
    return leaf_base(key) + "_canopy"


def every_other(n):
    keep = list(range(0, n, 2))
    return keep if keep[-1] == n - 1 else keep + [n - 1]


def cards_to_keep(total, lod0_tris, own_tris):
    """How many of LOD0's cards LOD1 keeps, beside its own `own_tris` of bark."""
    want = int((LOD1_TARGET * lod0_tris - own_tris) // TRIS_PER_CARD)
    return max(1, min(total, want))


def card_growth(keep, total):
    return min(CARD_GROWTH_MAX, (total / keep) ** CARD_GROWTH_EXP)


def even_subset(n, k):
    """k indices spread evenly over range(n)."""
    return [i for i in range(n) if (i + 1) * k // n > i * k // n]


def bounds(pts):
    """(min x, max x, min y, max y, min z, max z)."""
    out = []
    for a in range(3):
        vals = [p[a] for p in pts]
        out += [min(vals), max(vals)]
    return out


def fit(verts, target):
    """Scale verts axis by axis onto target's plan bounds, and in z (about
    their own bottom) onto target's top."""
    own = bounds(verts)

    def axis(v, a0, a1, t0, t1):
        return t0 + (v - a0) * (t1 - t0) / max(a1 - a0, EPS)
    out = []
    for x, y, z in verts:
        out.append((axis(x, own[0], own[1], target[0], target[1]),
                    axis(y, own[2], own[3], target[2], target[3]),
                    axis(z, own[4], own[5], own[4], target[5])))
    return out


def kmeans(points, k):
    """Deterministic k-means: farthest-point seeds from the highest point."""
    pts = [Vector(p) for p in points]
    centres = [max(pts, key=lambda p: (p.z, p.x, p.y))]
    while len(centres) < k:
        centres.append(max(pts, key=lambda p: min((p - c).length_squared for c in centres)))
    groups = []
    for _ in range(KMEANS_ITERATIONS):
        groups = [[] for _ in centres]
        for p in pts:
            groups[min(range(len(centres)), key=lambda i: (p - centres[i]).length_squared)].append(p)
        centres = [sum(g, Vector()) / len(g) if g else c for g, c in zip(groups, centres)]
    return [g for g in groups if g]


def _ellipsoid_normal(c, r):
    def fn(p):
        q = Vector(p) - c
        n = Vector((q.x / r[0] ** 2, q.y / r[1] ** 2, q.z / r[2] ** 2))
        return n.normalized() if n.length > EPS else Vector((0, 0, 1))
    return fn


def _outward(face, centre):
    """Wind a (verts, uvs, normals) face so its front faces away from centre."""
    vs, uvs, nrms = face
    fn = (Vector(vs[1]) - Vector(vs[0])).cross(Vector(vs[2]) - Vector(vs[0]))
    mid = sum((Vector(v) for v in vs), Vector()) / len(vs)
    if fn.dot(mid - centre) < 0:
        return list(reversed(vs)), list(reversed(uvs)), list(reversed(nrms))
    return face


def _crown(points):
    b = bounds(points)
    c = Vector(((b[0] + b[1]) / 2, (b[2] + b[3]) / 2, (b[4] + b[5]) / 2))
    r = (max((b[1] - b[0]) / 2, EPS), max((b[3] - b[2]) / 2, EPS), max((b[5] - b[4]) / 2, EPS))
    return _ellipsoid_normal(c, r)


def _grid_faces(grid, uv, normal, centre):
    """Faces of a (rings + 1) x sides lat/long grid; rows 0 and -1 are poles."""
    faces = []
    rows = len(grid)
    sides = len(grid[1])
    for j in range(rows - 1):
        for i in range(sides):
            i1 = i + 1
            a, b = grid[j][i % len(grid[j])], grid[j][i1 % len(grid[j])]
            c, d = grid[j + 1][i1 % len(grid[j + 1])], grid[j + 1][i % len(grid[j + 1])]
            corners = [(a, uv(i, j)), (b, uv(i1, j)), (c, uv(i1, j + 1)), (d, uv(i, j + 1))]
            if len(grid[j]) == 1:                     # top pole: a == b
                corners = [corners[0], corners[2], corners[3]]
            elif len(grid[j + 1]) == 1:               # bottom pole: c == d
                corners = corners[:3]
            vs = [tuple(p) for p, _ in corners]
            faces.append(_outward((vs, [t for _, t in corners], [tuple(normal(p)) for p, _ in corners]), centre))
    return faces


def leaf_window(path):
    """(u0, v0, u1, v1): the WINDOW_SIZE square of the atlas with the most leaf
    texels (the first such, scanning rows from the top), in glTF/Blender UVs."""
    alpha = np.asarray(Image.open(path).convert("RGBA"))[..., 3] > ALPHA_OPAQUE
    h, w = alpha.shape
    size, step = int(w * WINDOW_SIZE), int(w * WINDOW_STEP)
    best = None
    for y in range(0, h - size + 1, step):
        for x in range(0, w - size + 1, step):
            cover = int(alpha[y:y + size, x:x + size].sum())
            if best is None or cover > best[0]:
                best = (cover, x, y)
    _, x, y = best
    return (x / w, 1 - (y + size) / h, (x + size) / w, 1 - y / h)


def _window_uv(window, fu, fv):
    u0, v0, u1, v1 = window
    return (u0 + (u1 - u0) * fu, v0 + (v1 - v0) * fv)


def masses(points, k, window):
    """LOD2 canopy: one lumpy low-poly ellipsoid per k-means group of the
    LOD0 crown's card vertices. Returns (verts, uvs, normals) faces."""
    crown_n = _crown(points)
    faces = []
    for m, g in enumerate(kmeans(points, k)):
        c = sum(g, Vector()) / len(g)
        r = [max(MASS_SPREAD * math.sqrt(sum((p[a] - c[a]) ** 2 for p in g) / len(g)), EPS) for a in range(3)]
        mass_n = _ellipsoid_normal(c, r)
        off = Vector((m * 7.3, 1.7, 3.1))
        grid = []
        for j in range(MASS_RINGS + 1):
            th = math.pi * j / MASS_RINGS
            ring = []
            for i in range(1 if j in (0, MASS_RINGS) else MASS_SIDES):
                ph = 2 * math.pi * i / MASS_SIDES
                d = Vector((math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), math.cos(th)))
                s = 1.0 + MASS_LUMP * noise.noise(d * MASS_LUMP_FREQ + off)
                ring.append(c + Vector((d.x * r[0], d.y * r[1], d.z * r[2])) * s)
            grid.append(ring)

        def normal(p, mass_n=mass_n):
            return (crown_n(p) * CROWN_NORMAL_W + mass_n(p) * (1 - CROWN_NORMAL_W)).normalized()

        def uv(i, j):
            return _window_uv(window, i / MASS_SIDES, 1.0 - j / MASS_RINGS)
        faces += _grid_faces(grid, uv, normal, c)
    return faces


def cones(points, window):
    """LOD2 spruce canopy: CONE_TIERS stacked, overlapping cones fitted to the
    LOD0 whorls in equal height bands."""
    b = bounds(points)
    z0, z1 = b[4], b[5]
    band = (z1 - z0) / CONE_TIERS
    faces = []
    for t in range(CONE_TIERS):
        lo = z0 + t * band
        inside = [p for p in points if lo - EPS <= p[2] <= lo + band + EPS]
        rad = max(math.hypot(p[0], p[1]) for p in inside)
        apex = min(z1, lo + CONE_HEIGHT_BANDS * band) if t < CONE_TIERS - 1 else z1
        mid = lo + CONE_MID_HEIGHT * (apex - lo)

        def ring(z, rr):
            return [Vector((rr * math.cos(2 * math.pi * i / CONE_SIDES),
                            rr * math.sin(2 * math.pi * i / CONE_SIDES), z)) for i in range(CONE_SIDES)]
        grid = [[Vector((0, 0, apex))], ring(mid, rad * CONE_MID_RADIUS), ring(lo, rad), [Vector((0, 0, lo))]]

        def normal(p, lo=lo):
            q = Vector((p.x, p.y, 0))
            if q.length < EPS:
                return Vector((0, 0, 1)) if p.z > lo + EPS else Vector((0, 0, -1))
            return (q.normalized() + Vector((0, 0, CONE_NORMAL_UP))).normalized()

        def uv(i, j):
            return _window_uv(window, i / CONE_SIDES, 1.0 - j / (len(grid) - 1))
        faces += _grid_faces(grid, uv, normal, Vector((0, 0, lo + (apex - lo) * CONE_MID_HEIGHT / 2)))
    return faces
