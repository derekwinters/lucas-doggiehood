"""Bake the greyscale detail map of a house LOD1 or LOD2 (#972). Needs headless Blender.

A simpler level keeps every surface on its scheme-slot material (#906) and multiplies the slot
colour by ONE greyscale detail map per base, version and level, the way #906 tints the roof
mask (Derek, 2026-12-01). The map is baked by casting a ray from each texel of the simpler
mesh back onto LOD0: where LOD0 has a window, door or shutter there, the texel takes how much
darker that is than the texel's own surface, averaged over the 12 schemes
(lod_rules.detail_shade), so it carries no scheme colour and repaints with the house.

lod0_surfaces() reads LOD0 into plain data before the scene is reset for the simpler level;
bake() then unwraps the simpler level, bakes the map into `png_path` and tints every
material of the level with it.
"""

import math

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from PIL import Image

import dh_house_kit as K
import lod_rules

RAY_OUT_M = 0.5            # a texel's ray starts this far outside the simpler surface ...
RAY_IN_M = 0.3             # ... and reaches this far behind it
UV_ANGLE_LIMIT_DEG = 66.0
UV_ISLAND_MARGIN = 0.02
DILATE_PASSES = 4          # grow the baked texels over the island margins (no seams)
INSIDE_EPS = -1e-6         # barycentric slack, so texels on a shared edge are not lost
EMPTY = -1.0
BYTE_MAX = 255
ROOF_KEY = "roof"


def _mask_mean(style):
    """Mean linear grey of a roof style's mask: what a far roof texel shows of the shingles."""
    with Image.open(K.roof_mask(style)) as img:
        px = np.asarray(img.convert("L"), dtype=np.float64) / BYTE_MAX
    lin = np.where(px <= lod_rules.SRGB_LINEAR_KNEE, px / lod_rules.SRGB_LINEAR_SLOPE,
                   ((px + lod_rules.SRGB_OFFSET) / lod_rules.SRGB_SCALE) ** lod_rules.SRGB_GAMMA)
    return float(lin.mean())


def _hex(linear_rgba):
    out = []
    for c in linear_rgba[:3]:
        srgb = (c * lod_rules.SRGB_LINEAR_SLOPE if c <= lod_rules.LINEAR_SRGB_KNEE
                else lod_rules.SRGB_SCALE * c ** (1 / lod_rules.SRGB_GAMMA) - lod_rules.SRGB_OFFSET)
        out.append(int(round(srgb * BYTE_MAX)))
    return "#%02X%02X%02X" % tuple(out)


def lod0_surfaces(objects, palette):
    """LOD0 as plain data that survives a scene reset: world-space triangle corners, each
    triangle's palette key, and the factor a textured roof hit carries."""
    bpy.context.view_layer.update()
    verts, tris, keys = [], [], []
    scheme_keys = K.scheme_palette(K.COLOR_SCHEMES[0])
    own = {}
    for o in objects:
        if o.type != "MESH":
            continue
        mw = o.matrix_world
        base = len(verts)
        verts += [tuple(mw @ v.co) for v in o.data.vertices]
        for p in o.data.polygons:
            tris.append([base + i for i in p.vertices])
            keys.append(o.data.materials[p.material_index][K.PALETTE_KEY_PROP])
        for mat in o.data.materials:
            key = mat[K.PALETTE_KEY_PROP]
            if key not in scheme_keys:
                # a base's own fixed colour (the craftsman's pier stone): the same in every scheme
                own[key] = _hex(mat.diffuse_color)
    style = palette.get("_roof_style")
    roof_factor = _mask_mean(style) if style in K.ROOF_TEX_METRES else lod_rules.FULL
    return {"verts": verts, "tris": tris, "keys": keys, "roof_factor": roof_factor, "own": own}


def scheme_palettes(lod0):
    """Every approved scheme's palette, plus the part's own scheme-independent colours."""
    return [dict(K.scheme_palette(s), **lod0["own"]) for s in K.COLOR_SCHEMES]


def _unwrap(objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(UV_ANGLE_LIMIT_DEG),
                             island_margin=UV_ISLAND_MARGIN)
    bpy.ops.object.mode_set(mode="OBJECT")


def _dilate(img):
    for _ in range(DILATE_PASSES):
        empty = img == EMPTY
        if not empty.any():
            break
        total = np.zeros_like(img)
        count = np.zeros_like(img)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            shifted = np.roll(img, (dy, dx), axis=(0, 1))
            ok = shifted != EMPTY
            total += np.where(ok, shifted, 0.0)
            count += ok
        fill = empty & (count > 0)
        img[fill] = total[fill] / count[fill]
    img[img == EMPTY] = lod_rules.FULL
    return img


def _rasterise(objects, lod0, palettes, size):
    tree = BVHTree.FromPolygons(lod0["verts"], lod0["tris"])
    shades = {}

    def shade(hit, own):
        factor = lod0["roof_factor"] if hit == ROOF_KEY else lod_rules.FULL
        if (hit, own) not in shades:
            shades[(hit, own)] = lod_rules.detail_shade(hit, own, palettes, hit_factor=factor)
        return shades[(hit, own)]

    img = np.full((size, size), EMPTY)
    reach = RAY_OUT_M + RAY_IN_M
    for o in objects:
        me = o.data
        mw = o.matrix_world
        uv = me.uv_layers.active.data
        for p in me.polygons:
            own = me.materials[p.material_index][K.PALETTE_KEY_PROP]
            n = (mw.to_3x3() @ p.normal).normalized()
            corners = [mw @ me.vertices[i].co for i in p.vertices]
            uvs = [Vector(uv[li].uv) * size for li in p.loop_indices]
            (ax, ay), (bx, by), (cx, cy) = uvs
            det = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
            if abs(det) < 1e-12:
                continue
            x0, x1 = max(0, int(math.floor(min(ax, bx, cx)))), min(size - 1, int(math.ceil(max(ax, bx, cx))))
            y0, y1 = max(0, int(math.floor(min(ay, by, cy)))), min(size - 1, int(math.ceil(max(ay, by, cy))))
            for j in range(y0, y1 + 1):
                py = j + 0.5
                for i in range(x0, x1 + 1):
                    px = i + 0.5
                    w0 = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / det
                    w1 = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / det
                    w2 = 1.0 - w0 - w1
                    if w0 < INSIDE_EPS or w1 < INSIDE_EPS or w2 < INSIDE_EPS:
                        continue
                    point = corners[0] * w0 + corners[1] * w1 + corners[2] * w2
                    _, _, index, _ = tree.ray_cast(point + n * RAY_OUT_M, -n, reach)
                    hit = None if index is None else lod0["keys"][index]
                    img[j, i] = shade(hit, own)
    return img


def bake(objects, lod0, lod, png_path, palettes):
    """Unwrap the simpler level's meshes into one atlas, bake its detail map into png_path and
    tint each of its materials with it."""
    meshes = [o for o in objects if o.type == "MESH"]
    bpy.context.view_layer.update()
    _unwrap(meshes)
    size = lod_rules.DETAIL_PX[lod]
    img = _dilate(_rasterise(meshes, lod0, palettes, size))
    to_byte = np.vectorize(lod_rules.grey_byte, otypes=[np.uint8])
    # UV v runs up the image; PNG rows run down it
    Image.fromarray(np.flipud(to_byte(img))).save(png_path, optimize=False)
    mats = []
    for o in meshes:
        for mat in o.data.materials:
            if mat not in mats:
                mats.append(mat)
    for mat in mats:
        K.tint_by_texture(mat, png_path)
