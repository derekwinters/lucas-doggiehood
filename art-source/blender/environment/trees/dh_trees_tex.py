"""Textured game trees (round 3): alpha-cut leaf cards on a light branch
skeleton, standard game-tree technique.

- Leaf / blossom / needle atlases and tileable bark come from dh_tree_tex.
- Canopy: V-folded cards (4 tris) carrying one sprig cell each, placed in
  leaf clusters along the branch tips, oriented outward, sprig tips pointing
  out so the crown edge is ragged and lets light through.
- Normals: every card vertex gets a custom normal bent toward the crown
  volume (70 % whole-crown ellipsoid + 30 % its own cluster, then 15 % of
  the card's own normal), so the canopy shades as one soft mass instead of
  hundreds of noisy planes. Card winding is set so the geometric front
  faces outward, matching the bent normals.
- Materials: alpha clip (Math: Round on the texture alpha -> glTF
  alphaMode MASK, cutoff 0.5), double-sided; bark has a normal map.

Units / axes as the rest of the kit: metres, Z up, origin at the trunk base.
"""
import math
import os
import random
import sys
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
KIT = os.path.normpath(os.path.join(HERE, "..", ".."))   # art-source/blender: the committed house kit
sys.path.insert(0, KIT)
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402
import dh_house_kit as K  # noqa: E402
import dh_env as E  # noqa: E402  (reuses its branch-growth helpers)
import dh_tree_tex as T  # noqa: E402
import dh_tree_lod as LOD  # noqa: E402

BARK_TILE_W, BARK_TILE_H = 0.6, 1.2     # metres covered by one bark texture tile
_TEX = None


def textures():
    global _TEX
    if _TEX is None:
        need = [os.path.join(T.OUT, f) for f in ("maple_leaf_atlas.png", "cherry_blossom_atlas.png",
                                                  "spruce_needle_atlas.png", "bark_color.png")]
        _TEX = T.build_all() if not all(os.path.exists(p) for p in need) else {
            **{k: os.path.join(T.OUT, "%s_leaf_atlas.png" % k) for k in T.ATLASES},
            "cherry": os.path.join(T.OUT, "cherry_blossom_atlas.png"),
            "spruce": os.path.join(T.OUT, "spruce_needle_atlas.png"),
            **{b: (os.path.join(T.OUT, b + "_color.png"), os.path.join(T.OUT, b + "_normal.png"))
               for b in ("bark", "bark_cherry", "bark_spruce")}}
    return _TEX


INNER_SHADE = 0.6       # interior cards: base colour x this (cheap self-shadowing / volume)


def leaf_material(name, path, factor=1.0):
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(path, check_existing=True)
    tex.image.alpha_mode = "CHANNEL_PACKED"
    rnd = nt.nodes.new("ShaderNodeMath")
    rnd.operation = "ROUND"                       # -> glTF alphaMode MASK (cutoff 0.5)
    if factor < 1.0:                              # -> glTF baseColorFactor
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY"
        mix.inputs["Factor"].default_value = 1.0
        mix.inputs[7].default_value = (factor, factor, factor * 0.95, 1.0)
        nt.links.new(tex.outputs["Color"], mix.inputs[6])
        nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    else:
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(tex.outputs["Alpha"], rnd.inputs[0])
    nt.links.new(rnd.outputs[0], bsdf.inputs["Alpha"])
    bsdf.inputs["Roughness"].default_value = 0.65
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.1
    mat.use_backface_culling = False              # -> glTF doubleSided
    for attr, val in (("surface_render_method", "DITHERED"), ("use_transparent_shadow", True),
                      ("blend_method", "CLIP")):
        try:
            setattr(mat, attr, val)
        except (AttributeError, TypeError):
            pass
    return mat


def bark_material(name, paths):
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    col, nrm = paths
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tc = nt.nodes.new("ShaderNodeTexImage")
    tc.image = bpy.data.images.load(col, check_existing=True)
    tn = nt.nodes.new("ShaderNodeTexImage")
    tn.image = bpy.data.images.load(nrm, check_existing=True)
    tn.image.colorspace_settings.name = "Non-Color"
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nm.inputs["Strength"].default_value = 1.2
    nt.links.new(tc.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 0.9
    mat.use_backface_culling = True               # bark is closed-ish: single-sided in glTF
    return mat


def canopy_material(name, path):
    """LOD2 canopy masses (#973): the tree's own leaf atlas, sampled opaque.
    The atlases are edge-padded (leaf colour under every transparent pixel),
    so an opaque read is leafy everywhere; no alpha link -> glTF alphaMode
    OPAQUE, and the masses are closed, so single-sided."""
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(path, check_existing=True)
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = LOD.CANOPY_ROUGHNESS
    mat.use_backface_culling = True
    return mat


class TreeBuilder:
    """Accumulates faces with explicit per-loop UVs and optional per-loop
    custom normals; duck-types `tube` + `rng` for dh_env._grow.

    Levels of detail (#973): every level runs the same species code with the
    same seeded rng, so it places the same skeleton and cards as LOD0. LOD0's
    faces are always measured (lod0_pts, lod0_tris) but only emitted at lod 0;
    LOD1 emits a thinner skeleton and fewer, larger cards, and LOD2 a trunk,
    the first-order limbs and a few canopy masses (dh_tree_lod). Both are
    then fitted to LOD0's plan footprint and height."""

    def __init__(self, name, lod=0):
        self.name = name
        self.lod = lod
        self.rng = random.Random(zlib.crc32(name.encode()) & 0xFFFFFF)
        self.verts, self.faces, self.fmat, self.fuv, self.fnrm = [], [], [], [], []
        self.mats = []
        self.mat_bark = "bark"
        self.lod0_pts, self.lod0_tris = [], 0     # every LOD0 vertex as (point, is_bark)
        self.cards = []                           # LOD1: LOD0's cards, emitted by build()
        self.limbs = []                           # LOD2: (pts, radii, is_trunk) of the main skeleton
        self.leaf_key = None
        self.lod2_cones = False                   # spruce: LOD2 canopy is stacked cones
        self.lod2_masses = LOD.MASSES_DEFAULT
        self._in_grow, self._limb_r = False, None

    def _m(self, key):
        if key not in self.mats:
            self.mats.append(key)
        return self.mats.index(key)

    def face(self, vs, uvs, mat, nrms=None, lod0=True):
        """lod0: a LOD0 face, measured always and emitted only at lod 0;
        otherwise a simpler level's own face, emitted as is."""
        if lod0:
            bark = LOD.is_bark(mat)
            self.lod0_pts.extend((Vector(v), bark) for v in vs)
            self.lod0_tris += len(vs) - 2
            if not bark and self.leaf_key is None:
                self.leaf_key = mat
            if self.lod:
                return
        base = len(self.verts)
        self.verts.extend(tuple(v) for v in vs)
        self.faces.append(tuple(range(base, base + len(vs))))
        self.fmat.append(self._m(mat))
        self.fuv.append(uvs)
        self.fnrm.append(nrms)

    # --- bark ---------------------------------------------------------------
    def grow(self, *args, **kw):
        """dh_env._grow, noting the limb it starts: its first tube."""
        self._in_grow, self._limb_r = True, None
        E._grow(self, *args, **kw)
        self._in_grow = False

    def tube(self, pts, radii, mat, n=8, cap=True, flat=1.0):
        pts = [Vector(p) for p in pts]
        n = max(5, min(n, 10))
        mat = {"bark": self.mat_bark}.get(mat, mat)
        self._tube_faces(pts, radii, mat, n, list(range(len(pts))), cap, True)
        primary = not self._in_grow or self._limb_r is None
        if self._in_grow and self._limb_r is None:
            self._limb_r = max(radii)
        if self.lod == 1 and (primary or max(radii) >= LOD.LOD1_TWIG_RATIO * self._limb_r):
            self._tube_faces(pts, radii, mat, max(LOD.LOD1_MIN_SIDES, (n + 1) // 2),
                             LOD.every_other(len(pts)), False, False)
        if self.lod == 2 and primary:
            self.limbs.append((pts, radii, mat, not self._in_grow))

    def _tube_faces(self, pts, radii, mat, n, keep, cap, lod0):
        """Rings of n sides at the path points `keep` (indices into pts)."""
        t0 = (pts[1] - pts[0]).normalized()
        ref = Vector((0, 0, 1)) if abs(t0.z) < 0.9 else Vector((1, 0, 0))
        u = t0.cross(ref).normalized()
        rings, vcoord, acc = {}, [], 0.0
        for k, p in enumerate(pts):
            t = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized()
            u = (u - t * u.dot(t)).normalized()
            v = t.cross(u)
            if k:
                acc += (pts[k] - pts[k - 1]).length
            vcoord.append(acc / BARK_TILE_H)
            if k in keep:
                rings[k] = [p + (u * math.cos(2 * math.pi * i / n) + v * math.sin(2 * math.pi * i / n)) * radii[k]
                            for i in range(n)]
        reps = max(1, round(2 * math.pi * max(radii) / BARK_TILE_W))
        for k, k1 in zip(keep, keep[1:]):
            for i in range(n):
                j = (i + 1) % n
                u0, u1 = reps * i / n, reps * (i + 1) / n
                self.face([rings[k][i], rings[k][j], rings[k1][j], rings[k1][i]],
                          [(u0, vcoord[k]), (u1, vcoord[k]), (u1, vcoord[k1]), (u0, vcoord[k1])], mat, lod0=lod0)
        if cap:
            last = rings[keep[-1]]
            tip = pts[-1] + (pts[-1] - pts[-2]).normalized() * radii[-1]
            for i in range(n):
                j = (i + 1) % n
                self.face([last[i], last[j], tip], [(i / n, vcoord[-1]), ((i + 1) / n, vcoord[-1]),
                                                     ((i + 0.5) / n, vcoord[-1] + 0.1)], mat, lod0=lod0)

    # --- leaf cards -----------------------------------------------------------
    def card(self, base, vdir, wdir, width, length, rect, mat, normal_fn, cup=0.18, droop=0.0):
        """V-folded card: 3 columns x 2 rows (4 tris). base = sprig base
        (bottom centre), vdir = growth direction, wdir = outward face normal.
        rect = (u0, v0, u1, v1) atlas cell; sprig base at v0."""
        self._card_faces(base, vdir, wdir, width, length, rect, mat, normal_fn, cup, droop, True)
        if self.lod == 1:
            self.cards.append((base, vdir, wdir, width, length, rect, mat, normal_fn, cup, droop))

    def _card_faces(self, base, vdir, wdir, width, length, rect, mat, normal_fn, cup, droop, lod0):
        vdir, wdir = Vector(vdir).normalized(), Vector(wdir).normalized()
        sdir = vdir.cross(wdir).normalized()
        u0, v0, u1, v1 = rect
        grid = []
        for r, f in enumerate((0.0, 1.0)):
            row = []
            for c, g in enumerate((-0.5, 0.0, 0.5)):
                p = Vector(base) + vdir * (length * f) + sdir * (width * g) + wdir * (
                    (cup * width if c == 1 else 0.0) * (0.4 + 0.6 * f) - droop * length * f * f)
                row.append((p, (u0 + (u1 - u0) * (g + 0.5), v0 + (v1 - v0) * f)))
            grid.append(row)
        for c in range(2):
            q = [grid[0][c], grid[0][c + 1], grid[1][c + 1], grid[1][c]]
            vs = [p for p, _ in q]
            fn = (vs[1] - vs[0]).cross(vs[3] - vs[0])
            if fn.dot(wdir) < 0:                         # front face outward
                q = list(reversed(q))
                vs = [p for p, _ in q]
            nrms = [(normal_fn(p) * 0.85 + wdir * 0.15).normalized() for p in vs]
            self.face(vs, [uv for _, uv in q], mat, nrms, lod0=lod0)

    # --- simpler levels ---------------------------------------------------------
    def _emit_lod1_cards(self):
        """Keep an even share of LOD0's cards, enough to bring the level to
        LOD.LOD1_TARGET of LOD0, each grown about its centre to keep coverage."""
        own = sum(len(f) - 2 for f in self.faces)
        keep = LOD.cards_to_keep(len(self.cards), self.lod0_tris, own)
        grow = LOD.card_growth(keep, len(self.cards))
        for i in LOD.even_subset(len(self.cards), keep):
            base, vdir, wdir, width, length, rect, mat, nfn, cup, droop = self.cards[i]
            v = Vector(vdir).normalized()
            centre = Vector(base) + v * length * LOD.CARD_CENTRE
            self._card_faces(centre - v * length * grow * LOD.CARD_CENTRE, vdir, wdir, width * grow,
                             length * grow, rect, mat, nfn, cup, droop, False)

    def _emit_lod2(self):
        for pts, radii, mat, trunk in self.limbs:         # one straight segment each
            sides = LOD.LOD2_TRUNK_SIDES if trunk else LOD.LOD2_LIMB_SIDES
            self._tube_faces(pts, radii, mat, sides, [0, len(pts) - 1], False, False)
        canopy = [p for p, bark in self.lod0_pts if not bark]
        key = LOD.canopy_key(self.leaf_key)
        window = LOD.leaf_window(textures()[LOD.leaf_base(self.leaf_key)])
        shapes = LOD.cones(canopy, window) if self.lod2_cones else LOD.masses(canopy, self.lod2_masses, window)
        for vs, uvs, nrms in shapes:
            self.face(vs, uvs, key, nrms, lod0=False)

    def _fit(self):
        """Fit the level's canopy to LOD0's plan bounds and top, about its own."""
        target = LOD.bounds([p for p, _ in self.lod0_pts])
        bark = [LOD.is_bark(self.mats[m]) for m in self.fmat]
        idx = sorted(set(i for f, b in zip(self.faces, bark) if not b for i in f))
        fitted = LOD.fit([self.verts[i] for i in idx], target)
        for i, v in zip(idx, fitted):
            self.verts[i] = v

    def build(self, materials):
        if self.lod == 1:
            self._emit_lod1_cards()
        elif self.lod == 2:
            self._emit_lod2()
        name = self.name
        if self.lod:
            self._fit()
            name += LOD.NAME_SUFFIX % self.lod
            k = LOD.canopy_key(self.leaf_key)
            if k in self.mats:
                materials = dict(materials, **{k: canopy_material("DH_Tree_%s" % k,
                                                                  textures()[LOD.leaf_base(self.leaf_key)])})
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.verts, [], self.faces)
        uv = me.uv_layers.new(name="UVMap")
        li = 0
        loops_n = []
        for fi, poly in enumerate(me.polygons):
            poly.material_index = self.fmat[fi]
            poly.use_smooth = True
            for k in range(poly.loop_total):
                uv.data[poly.loop_start + k].uv = self.fuv[fi][k]
                nr = self.fnrm[fi]
                loops_n.append(tuple(nr[k]) if nr else (0.0, 0.0, 0.0))
            li += poly.loop_total
        for key in self.mats:
            me.materials.append(materials[key])
        me.update()
        me.normals_split_custom_set(loops_n)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def _cell(i):
    col, row = i % 2, i // 2
    return (col * 0.5 + 0.004, 1 - (row + 1) * 0.5 + 0.004, (col + 1) * 0.5 - 0.004, 1 - row * 0.5 - 0.004)


def _ellipsoid_normal(c, r):
    c = Vector(c)

    def fn(p):
        d = Vector(p) - c
        n = Vector((d.x / r[0] ** 2, d.y / r[1] ** 2, d.z / r[2] ** 2))
        return n.normalized() if n.length > 1e-6 else Vector((0, 0, 1))
    return fn


def _crown_box(clusters):
    xs = [c.x for c, r in clusters]
    ys = [c.y for c, r in clusters]
    zs = [c.z for c, r in clusters]
    rm = max(r for _, r in clusters)
    c = Vector(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, (min(zs) + max(zs)) / 2))
    rad = ((max(xs) - min(xs)) / 2 + rm, (max(ys) - min(ys)) / 2 + rm, (max(zs) - min(zs)) / 2 + rm * 0.8)
    return c, rad


def _canopy(b, clusters, mat, card_len, density=26.0, squash=0.8, out_bias=0.2, up_w=0.0, cup=0.3,
            crown_w=0.7, droop=0.06, inner_f=0.7):
    """Fill each (centre, radius) cluster with cards. density = cards per m^2
    of cluster cross-section."""
    rng = b.rng
    cc, cr = _crown_box(clusters)
    crown_n = _ellipsoid_normal(cc, cr)
    for (c, r) in clusters:
        rr = (r, r, r * squash)
        clus_n = _ellipsoid_normal(c, rr)
        nfn = (lambda p, cn=clus_n: (crown_n(p) * crown_w + cn(p) * (1 - crown_w)).normalized())
        count = max(6, int(density * math.pi * r * r))
        for _ in range(count):
            while True:
                d = Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1)))
                if d.length > 1e-3:
                    d.normalize()
                    break
            f = 0.45 + 0.55 * rng.random() ** 0.6
            p = Vector(c) + Vector((d.x * rr[0], d.y * rr[1], d.z * rr[2])) * f
            n_out = clus_n(p)
            if up_w:
                n_out = (n_out + Vector((0, 0, up_w))).normalized()
            a = Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1)))
            t = (a - n_out * a.dot(n_out)).normalized()
            v = (t + n_out * out_bias).normalized()
            w = (n_out - v * n_out.dot(v)).normalized()
            L = card_len * rng.uniform(0.8, 1.15)
            base = p - v * L * 0.45
            b.card(base, v, w, L, L, _cell(rng.randrange(4)), mat + ("_inner" if f < inner_f else ""), nfn, cup=cup,
                   droop=droop)


def _canopy_crown(b, c, r, mat, card_len, count, lump=0.16, out_bias=0.2, up_w=0.3, inner_f=0.72, cup=0.34,
                  droop=0.06):
    """One whole-crown ellipsoid (centre c, radii r) with a lumpy, noise-
    modulated surface; cards biased to the outer shell, normals bent to the
    crown ellipsoid. Gives a round crown with a ragged leafy edge."""
    from mathutils import noise
    rng = b.rng
    c = Vector(c)
    crown_n = _ellipsoid_normal(c, r)
    off = Vector((rng.uniform(0, 40), rng.uniform(0, 40), rng.uniform(0, 40)))
    for _ in range(count):
        while True:
            d = Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1)))
            if d.length > 1e-3:
                d.normalize()
                break
        if d.z < -0.55:                       # flatter underside
            d.z = -0.55
            d.normalize()
        k = 1.0 + lump * noise.noise(d * 2.2 + off)
        f = (0.5 + 0.5 * rng.random() ** 0.5) * k
        p = c + Vector((d.x * r[0], d.y * r[1], d.z * r[2])) * f
        n_out = (crown_n(p) + Vector((0, 0, up_w))).normalized()
        a = Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1)))
        t = (a - n_out * a.dot(n_out)).normalized()
        v = (t + n_out * out_bias).normalized()
        w = (n_out - v * n_out.dot(v)).normalized()
        L = card_len * rng.uniform(0.8, 1.15)
        b.card(p - v * L * 0.45, v, w, L, L, _cell(rng.randrange(4)), mat + ("_inner" if f < inner_f else ""),
               crown_n, cup=cup, droop=droop)


def _materials():
    tx = textures()
    m = {}
    for k in ("maple", "street", "column", "jmaple", "cherry", "spruce"):
        m[k] = leaf_material("DH_Tree_%s_leaves" % k, tx[k])
        m[k + "_inner"] = leaf_material("DH_Tree_%s_leaves_inner" % k, tx[k], INNER_SHADE)
    for bk in ("bark", "bark_cherry", "bark_spruce"):
        m[bk] = bark_material("DH_Tree_%s" % bk, tx[bk])
    m["bark_dark"] = m["bark_spruce"]
    return m


# ---------------------------------------------------------------------------
# species
# ---------------------------------------------------------------------------
def _trunk(b, h, r0, r1, n=10, flare=1.45, wobble=0.03, lean=(0, 0, 1)):
    pts = E._bend_path((0, 0, 0), lean, h, 5, b.rng, wobble=wobble)
    radii = [r0 * flare, r0 * 1.05] + [r0 + (r1 - r0) * k / 4 for k in range(1, 5)]
    b.tube(pts, radii, b.mat_bark, n=n, cap=False)
    return pts


def tree_maple(size="large", name=None, lod=0):
    s = 1.0 if size == "large" else 0.62
    b = TreeBuilder(name or "tree_maple_%s" % size, lod)
    b.lod2_masses = LOD.MASSES_LARGE if size == "large" else LOD.MASSES_DEFAULT
    trunk = _trunk(b, 3.0 * s, 0.32 * s, 0.21 * s)
    tips = []
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.4
        b.grow(trunk[-1], (0.55 * math.cos(a), 0.55 * math.sin(a), 1.0), 2.0 * s, 0.18 * s, 2, tips, "bark",
               spread=(0.35, 0.7), kids=(2, 2), up=0.35, child_len=0.62, n=8)
    top = trunk[-1].z + 2.4 * s
    _canopy_crown(b, (0, 0, top), (3.2 * s, 3.2 * s, 2.5 * s), "maple", 1.3 * s ** 0.8, int(760 if s == 1 else 440), lump=0.3)
    return b.build(_materials())


def tree_street(name=None, lod=0):
    b = TreeBuilder(name or "tree_street", lod)
    trunk = _trunk(b, 3.2, 0.22, 0.15)
    tips = []
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.9
        b.grow(trunk[-1], (0.5 * math.cos(a), 0.5 * math.sin(a), 1.0), 1.4, 0.12, 2, tips, "bark",
               spread=(0.35, 0.65), kids=(2, 2), up=0.45, child_len=0.55, n=7)
    _canopy_crown(b, (0, 0, trunk[-1].z + 1.7), (2.3, 2.3, 1.6), "street", 1.15, 440, lump=0.32)
    return b.build(_materials())


def tree_columnar(size="large", name=None, lod=0):
    s = 1.0 if size == "large" else 0.6
    b = TreeBuilder(name or "tree_columnar_%s" % size, lod)
    b.lod2_masses = LOD.MASSES_COLUMNAR
    H = 10.0 * s
    trunk = _trunk(b, H * 0.8, 0.22 * s, 0.06 * s, wobble=0.015)
    cs = []
    rings = 9
    for i in range(rings):
        f = i / (rings - 1)
        z = 1.7 * s + (H - 2.4 * s) * f
        r = 1.0 * s * (1.0 - 0.6 * f ** 1.5)
        for k in range(3 if i < rings - 2 else 1):
            a = 2 * math.pi * k / 3 + i * 1.1
            off = r * 0.35 if i < rings - 2 else 0
            cs.append((Vector((off * math.cos(a), off * math.sin(a), z)), r * 0.85))
    _canopy(b, cs, "column", 0.95 * s ** 0.7, density=12.0, squash=1.15, crown_w=0.75)
    return b.build(_materials())


def tree_cherry(size="large", name=None, lod=0):
    s = 1.0 if size == "large" else 0.62
    b = TreeBuilder(name or "tree_cherry_%s" % size, lod)
    b.lod2_masses = LOD.MASSES_LARGE if size == "large" else LOD.MASSES_DEFAULT
    b.mat_bark = "bark_cherry"
    trunk = _trunk(b, 1.3 * s, 0.25 * s, 0.19 * s, lean=(0.1, 0, 1), wobble=0.05)
    tips = []
    for k in range(5):
        a = 2 * math.pi * k / 5 + 0.3
        b.grow(trunk[-1], (math.cos(a), math.sin(a), 0.85), 1.9 * s, 0.13 * s, 2, tips, "bark",
               spread=(0.5, 0.9), kids=(2, 2), up=0.15, child_len=0.62, n=8)
    cs = [(p + Vector((0, 0, 0.3 * s)), 0.95 * s * b.rng.uniform(0.85, 1.1)) for p, d in tips]
    _canopy(b, cs, "cherry", 0.95 * s ** 0.8, density=10.0, squash=0.58, out_bias=0.5, up_w=0.35, crown_w=0.6)
    return b.build(_materials())


def tree_japanese_maple(name=None, lod=0):
    b = TreeBuilder(name or "tree_japanese_maple", lod)
    b.mat_bark = "bark_dark"
    tips = []
    for a, lean in ((0.3, 0.55), (2.4, 0.6), (4.3, 0.5)):
        b.grow((0.05 * math.cos(a), 0.05 * math.sin(a), 0), (lean * math.cos(a), lean * math.sin(a), 1.0), 1.1,
               0.08, 2, tips, "bark", spread=(0.55, 0.95), kids=(2, 2), up=0.05, child_len=0.75, n=7)
    cs = [(p + Vector((0, 0, 0.1)), 0.7 * b.rng.uniform(0.85, 1.15)) for p, d in tips]
    _canopy(b, cs, "jmaple", 0.85, density=17.0, squash=0.38, out_bias=0.35, up_w=1.2, crown_w=0.55, cup=0.1)
    return b.build(_materials())


def tree_spruce(size="large", name=None, lod=0):
    """Whorls of drooping branches, each a pair of crossed needle-spray
    cards (tilted +-28 deg about the branch) following the branch's droop;
    a lathed trunk; crossed vertical cards for the leader."""
    s = 1.0 if size == "large" else 0.55
    b = TreeBuilder(name or "tree_spruce_%s" % size, lod)
    b.mat_bark = "bark_spruce"
    b.lod2_cones = True
    rng = b.rng
    H = 10.0 * s
    trunk = [Vector((0, 0, z * H)) for z in (0, 0.05, 0.3, 0.6, 0.85, 0.97)]
    b.tube(trunk, [0.3 * s, 0.24 * s, 0.19 * s, 0.12 * s, 0.06 * s, 0.03 * s], "bark", n=9, cap=True)

    def nfn(p):
        q = Vector((p.x, p.y, 0))
        rad = q.normalized() if q.length > 1e-4 else Vector((1, 0, 0))
        return (rad + Vector((0, 0, 0.55))).normalized()

    levels = 17 if s == 1 else 13
    for i in range(levels):
        f = i / levels
        z = 0.9 * s + f * (H - 1.9 * s)
        L = 2.5 * s * (1 - f) ** 0.85 + 0.4 * s
        nb = 8 if f < 0.6 else 6
        ph = rng.uniform(0, 2 * math.pi)
        for k in range(nb):
            a = ph + 2 * math.pi * k / nb + rng.uniform(-0.15, 0.15)
            d = Vector((math.cos(a), math.sin(a), 0))
            path = [Vector((0, 0, z)) + d * (L * t) + Vector((0, 0, 0.15 * L * t - 0.42 * L * t * t))
                    for t in (0.0, 0.34, 0.67, 1.0)]
            width = (0.5 * s + 0.3 * L)
            row = rng.randrange(4)
            v0, v1 = 1 - (row + 1) / 4 + 0.004, 1 - row / 4 - 0.004
            for tilt in (-0.5, 0.5):
                _spray(b, path, width, tilt, v0, v1, nfn, (0, 1, 2, 3), True)
            if b.lod == 1:                        # one wider spray, alternating tilt, two segments
                _spray(b, path, width * LOD.LOD1_SPRUCE_WIDTH, LOD.LOD1_SPRUCE_TILTS[k % 2], v0, v1, nfn,
                       LOD.LOD1_SPRUCE_PATH, False)
    # leader: crossed vertical fronds
    for n, a in enumerate((0.0, math.pi / 2, math.pi / 4)):
        side = Vector((math.cos(a), math.sin(a), 0))
        z0, z1 = H - 1.8 * s, H + 0.2 * s
        hw = 0.35 * s
        q = [Vector((0, 0, z0)) - side * hw, Vector((0, 0, z0)) + side * hw, Vector((0, 0, z1)) + side * hw * 0.3,
             Vector((0, 0, z1)) - side * hw * 0.3]
        quv = [(0.0, 0.004), (0.0, 0.246), (0.985, 0.246), (0.985, 0.004)]
        b.face(q, quv, "spruce", [nfn(p) for p in q])
        if b.lod == 1 and n < LOD.LOD1_SPRUCE_LEADER_CARDS:
            b.face(q, quv, "spruce", [nfn(p) for p in q], lod0=False)
    return b.build(_materials())


def _spray(b, path, width, tilt, v0, v1, nfn, idx, lod0):
    """One needle-spray card along the drooping branch `path`, through its
    points `idx`, tilted `tilt` radians about the branch."""
    last = len(path) - 1
    verts, uvs = [], []
    for j in idx:
        p = path[j]
        tang = (path[min(j + 1, last)] - path[max(j - 1, 0)]).normalized()
        side = tang.cross(Vector((0, 0, 1))).normalized()
        up = side.cross(tang).normalized()
        across = (side * math.cos(tilt) + up * math.sin(tilt)).normalized()
        hw = width / 2 * (1.0 if j else 0.6)
        verts.append((p - across * hw, p + across * hw))
        uvs.append(j / last)
    for j in range(len(idx) - 1):
        q = [verts[j][0], verts[j + 1][0], verts[j + 1][1], verts[j][1]]
        quv = [(uvs[j] * 0.985, v0), (uvs[j + 1] * 0.985, v0), (uvs[j + 1] * 0.985, v1), (uvs[j] * 0.985, v1)]
        fnr = (q[1] - q[0]).cross(q[3] - q[0])
        if fnr.z < 0:
            q, quv = list(reversed(q)), list(reversed(quv))
        b.face(q, quv, "spruce", [(nfn(p) * 0.8 + Vector((0, 0, 1)) * 0.2).normalized() for p in q], lod0=lod0)


# key -> (builder taking lod=0|1|2, label)
PIECES = {
    "tree-maple-large": (lambda lod=0: tree_maple("large", lod=lod), "Maple (large)"),
    "tree-maple-small": (lambda lod=0: tree_maple("small", lod=lod), "Maple (young)"),
    "tree-cherry-large": (lambda lod=0: tree_cherry("large", lod=lod), "Cherry (large)"),
    "tree-cherry-small": (lambda lod=0: tree_cherry("small", lod=lod), "Cherry (young)"),
    "tree-spruce-large": (lambda lod=0: tree_spruce("large", lod=lod), "Spruce (large)"),
    "tree-spruce-small": (lambda lod=0: tree_spruce("small", lod=lod), "Spruce (young)"),
    "tree-columnar-large": (lambda lod=0: tree_columnar("large", lod=lod), "Columnar (large)"),
    "tree-columnar-small": (lambda lod=0: tree_columnar("small", lod=lod), "Columnar (young)"),
    "tree-street": (lambda lod=0: tree_street(lod=lod), "Street tree"),
    "tree-japanese-maple": (lambda lod=0: tree_japanese_maple(lod=lod), "Japanese maple (yard)"),
}


def install_into_env():
    """Swap dh_env's tree builders for the textured ones (street scene)."""
    E.tree_maple = lambda size="large", name=None: tree_maple(size, name)
    E.tree_cherry = lambda size="large", name=None: tree_cherry(size, name)
    E.tree_spruce = lambda size="large", name=None: tree_spruce(size, name)
    E.tree_columnar = lambda size="large", name=None: tree_columnar(size, name)
    E.tree_street = lambda name=None: tree_street(name)
    E.tree_japanese_maple = lambda name=None: tree_japanese_maple(name)
