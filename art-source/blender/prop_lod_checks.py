"""Levels of detail for #974's families: street props, vehicles, yard items and fences (#1030).

The one shared level check the four families reuse, on plain data, no Blender needed:

  python3 -m unittest discover -s art-source/blender/tests

The rules are in docs/specs/world/art-style.md, "Level of detail on zoom-out" (#970, #1030):
  - ceilings: LOD1 at most 40% of that model's LOD0 triangles, LOD2 at most 10%; over either is
    a hard failure;
  - exemptions: a model of at most 300 triangles at LOD0 (the tiny tier's ceiling, #943) or a
    flat ground piece ships no LOD1 or LOD2 and is drawn as LOD0 at every zoom;
  - a model that may be hidden when far away ships LOD1 only: it is hidden exactly where LOD2
    would show (#975 builds it as LOD0 -> LOD1 -> hidden). Every other model ships both;
  - every level keeps LOD0's pivot (its root node origin) and footprint (its plan bounds),
    within the tolerances its set names in its README;
  - every image a level uses is one LOD0 already uses, by its shared ../textures/ URI, and none
    is embedded, so the levels add no texture memory. A self-contained .glb set (the pools and
    the blanket, #1032) embeds its images in every file, so there an embedded image of a level
    must be byte for byte one LOD0 already embeds: a level adds no new texture.

A model's levels are <stem>_lod1.gltf and <stem>_lod2.gltf beside its <stem>.gltf (or
<stem>_lod1.glb and <stem>_lod2.glb beside a self-contained <stem>.glb). Which models
may be hidden, and which are flat ground, is each family's own list; this module only checks.
"""
import json
import os

import lod_checks as HL      # the house kit's glTF reader (triangles, plan bounds, Z-up axes)
import tier_checks as T

LEVELS = (1, 2)
LOD1_FRACTION_OF_LOD0 = 0.40
LOD2_FRACTION_OF_LOD0 = 0.10
FRACTION_OF_LOD0 = {1: LOD1_FRACTION_OF_LOD0, 2: LOD2_FRACTION_OF_LOD0}
EXEMPT_TIER = "tiny"
EXEMPT_MAX_TRIS = T.ceiling(EXEMPT_TIER)
PERCENT = 100
ORIGIN = [0.0, 0.0, 0.0]
GLTF = ".gltf"
GLB = ".glb"


def lod_file_name(stem, lod, ext=GLTF):
    return "%s_lod%d%s" % (stem, lod, ext)


def expected_levels(lod0_tris, flat_ground=False, may_hide=False):
    """The levels a model ships: none when exempt, LOD1 only when it may be hidden, else both."""
    if flat_ground or lod0_tris <= EXEMPT_MAX_TRIS:
        return ()
    return (1,) if may_hide else LEVELS


def shape_problems(name, lod0_tris, shipped, flat_ground=False, may_hide=False):
    """The levels a model ships against the ones it should (expected_levels)."""
    shipped = tuple(sorted(shipped))
    want = expected_levels(lod0_tris, flat_ground, may_hide)
    if shipped == want:
        return []
    have = ", ".join("LOD%d" % lod for lod in shipped) or "no levels"
    if flat_ground:
        return ["%s: a flat ground piece is exempt and ships no levels, but it has %s" % (name, have)]
    if not want:
        return ["%s: %d triangles is at most %d, so it is exempt and ships no levels, but it has %s"
                % (name, lod0_tris, EXEMPT_MAX_TRIS, have)]
    if may_hide and 2 in shipped:
        return ["%s: may be hidden when far away, so it ships LOD1 only (it is hidden where LOD2 "
                "would show), but it has %s" % (name, have)]
    return ["%s: needs %s, but it has %s" % (name, ", ".join("LOD%d" % lod for lod in want), have)]


def tri_problems(name, lod0, levels):
    """levels: {lod: triangles} for the levels the model ships."""
    out = []
    for lod, tris in sorted(levels.items()):
        top = FRACTION_OF_LOD0[lod] * lod0
        if tris > top:
            out.append("%s: LOD%d has %d triangles, over %d%% of LOD0's %d"
                       % (name, lod, tris, round(FRACTION_OF_LOD0[lod] * PERCENT), lod0))
    return out


def placement_problems(name, lod0, lod, pivot_tolerance_m, footprint_tolerance_m):
    """Pivot and footprint of one level against LOD0 (summaries from summary_of)."""
    out = []
    if max(abs(a - b) for a, b in zip(lod0["pivot"], lod["pivot"])) > pivot_tolerance_m:
        out.append("%s: pivot moved from %s to %s" % (name, lod0["pivot"], lod["pivot"]))
    edges = ("min x", "max x", "min y", "max y")
    for edge, a, b in zip(edges, lod0["bounds"], lod["bounds"]):
        if abs(a - b) > footprint_tolerance_m:
            out.append("%s: footprint %s is %.3f, LOD0's is %.3f (tolerance %.3f m)"
                       % (name, edge, b, a, footprint_tolerance_m))
    return out


def texture_problems(name, lod0_gltf, lod_gltf):
    """Every image of the level is referenced by URI and is one of LOD0's."""
    known = set(im.get("uri") for im in lod0_gltf.get("images", []))
    out = []
    for im in lod_gltf.get("images", []):
        uri = im.get("uri")
        if uri is None:
            out.append("%s: an embedded image" % name)
        elif uri not in known:
            out.append("%s: uses %s, which LOD0 does not" % (name, uri))
    return out


def embedded_images(gltf, binary):
    """The bytes of every image a .glb embeds."""
    out = []
    for im in gltf.get("images", []):
        view = gltf["bufferViews"][im["bufferView"]]
        start = view.get("byteOffset", 0)
        out.append(bytes(binary[start:start + view["byteLength"]]))
    return out


def embedded_texture_problems(name, lod0_model, lod_model):
    """Every image a .glb level embeds is byte for byte one LOD0 embeds. Models are
    (glTF JSON, binary chunk) pairs, as read_model() returns them."""
    known = set(embedded_images(*lod0_model))
    out = []
    for i, im in enumerate(lod_model[0].get("images", [])):
        if "bufferView" not in im:
            out.append("%s: image %d is not embedded, but the set is self-contained" % (name, i))
        elif embedded_images(lod_model[0], lod_model[1])[i] not in known:
            out.append("%s: embeds image %d (%s), which LOD0 does not" % (name, i, im.get("name", "")))
    return out


def pivot_of(gltf):
    """The model's root node origin, in the kit's Z-up metres."""
    nodes = gltf["nodes"]
    children = set(c for n in nodes for c in n.get("children", []))
    root = next(n for i, n in enumerate(nodes) if i not in children)
    return HL._to_blender(root.get("translation", ORIGIN))


def read_gltf(path):
    with open(path) as f:
        return json.load(f)


def read_model(path):
    """(glTF JSON, binary chunk) of a .glb, or (glTF JSON, None) of a .gltf."""
    if path.endswith(GLB):
        return HL.read_glb(path)
    return read_gltf(path), None


def summary_of(gltf):
    s = HL.summary_of(gltf)
    return {"tris": s["tris"], "bounds": s["bounds"], "pivot": pivot_of(gltf)}


def shipped_levels(exports_dir, stem, ext=GLTF):
    """The levels that exist on disk beside <stem><ext>."""
    return tuple(lod for lod in LEVELS
                 if os.path.isfile(os.path.join(exports_dir, lod_file_name(stem, lod, ext))))


def export_problems(exports_dir, stem, pivot_tolerance_m, footprint_tolerance_m,
                    flat_ground=False, may_hide=False, ext=GLTF):
    """Every check on one model's levels, read from its exports folder."""
    lod0_model = read_model(os.path.join(exports_dir, stem + ext))
    lod0 = summary_of(lod0_model[0])
    shipped = shipped_levels(exports_dir, stem, ext)
    out = shape_problems(stem, lod0["tris"], shipped, flat_ground, may_hide)
    levels = {}
    for lod in shipped:
        name = lod_file_name(stem, lod, ext)
        model = read_model(os.path.join(exports_dir, name))
        s = summary_of(model[0])
        levels[lod] = s["tris"]
        out += placement_problems(name, lod0, s, pivot_tolerance_m, footprint_tolerance_m)
        if ext == GLB:
            out += embedded_texture_problems(name, lod0_model, model)
        else:
            out += texture_problems(name, lod0_model[0], model[0])
    return out + tri_problems(stem, lod0["tris"], levels)
