"""Export every fence piece of every style to .gltf + .bin in exports/, all
pointing at this set's one shared textures/ folder by relative URI (same
layout as ../street-props and ../trees). Reads each .gltf back and checks:
image URIs relative and inside textures/; every opaque material has a colour
and a normal texture and is single-sided; the wire meshes (welded wire, chain
link) are alphaMode MASK and double-sided; style D (chain link, #986)
exports every piece with its expected materials and stands 1.22 m (posts:
+ cap). Writes exports/fences_stats.json (triangles, sizes, top height,
materials) and exits non-zero if a check fails. The privacy and picket panels also export
<piece>_lod1/_lod2.gltf beside LOD0 (dh_fences.levels_of, #1033) under the same read-back checks;
every piece's triangles per level go into the stats under lod_tris, and fence_lods.set_problems()
must pass on the exports. outroot defaults to this folder.
Usage: python3 export_fences.py [outroot]"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import dh_fences as F  # noqa: E402  (puts ../street-props, ../trees and the house kit on the path)
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402
import dh_house_kit as K  # noqa: E402
import fence_lods as FL  # noqa: E402  (the level checks, #1033)

ROOT = sys.argv[1] if len(sys.argv) > 1 else HERE
EXP = os.path.join(ROOT, "exports")
TEX = os.path.realpath(os.path.join(ROOT, "textures"))
os.makedirs(EXP, exist_ok=True)


def export_gltf(path, ob):
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLTF_SEPARATE", use_selection=True,
                              export_apply=True, export_yup=True, export_keep_originals=True)


def uris_ok(path, j):
    for im in j.get("images", []):
        uri = im.get("uri")
        if uri is None or os.path.isabs(uri) or ":" in uri:
            return False
        f = os.path.realpath(os.path.join(os.path.dirname(path), uri))
        if os.path.dirname(f) != TEX or not os.path.isfile(f):
            return False
    return True


MASKED = ("DH_Fence_wire", "DH_Fence_chainlink")     # alpha-masked, double-sided mesh materials

# Style D, black chain link (#986): every piece, the materials it must carry,
# and its height (Derek, 2026-11-28: 1.22 m, plain top rail). Posts may rise
# above 1.22 m by their cap, at most CHAIN_CAP_MAX.
CHAIN = "chainlink"
CHAIN_HEIGHT = 1.22
CHAIN_HEIGHT_TOL = 0.005
CHAIN_CAP_MAX = 0.06
_FRAME = "DH_Fence_black_vinyl"
CHAIN_MATS = {
    "panel": {_FRAME, "DH_Fence_chainlink"},
    "line_post": {_FRAME, "DH_Fence_hardware"},
    "corner_post": {_FRAME, "DH_Fence_hardware"},
    "end_post": {_FRAME, "DH_Fence_hardware"},
    "gate": {_FRAME, "DH_Fence_chainlink", "DH_Fence_hardware"},
}


def mat_ok(name, v):
    if name in MASKED:
        return v["alphaMode"] == "MASK" and v["doubleSided"] and v["baseColorTexture"] and v["normalTexture"]
    return v["alphaMode"] == "OPAQUE" and not v["doubleSided"] and v["baseColorTexture"] and v["normalTexture"]


def chain_problems(stats):
    """What is wrong with style D's exports (empty when everything is right)."""
    out = []
    for kind, want in CHAIN_MATS.items():
        s = stats.get(F.piece_name(CHAIN, kind)) if CHAIN in F.STYLES else None
        if s is None:
            out.append("%s %s: not exported" % (CHAIN, kind))
            continue
        if set(s["materials"]) != want:
            out.append("%s %s: materials %s, want %s" % (CHAIN, kind, sorted(s["materials"]), sorted(want)))
        h = s["top_z_m"]
        if kind == "panel" and abs(h - CHAIN_HEIGHT) > CHAIN_HEIGHT_TOL:
            out.append("%s panel: height %.3f, want %.2f" % (CHAIN, h, CHAIN_HEIGHT))
        if kind.endswith("_post") and not (CHAIN_HEIGHT - CHAIN_HEIGHT_TOL <= h <= CHAIN_HEIGHT + CHAIN_CAP_MAX):
            out.append("%s %s: height %.3f, want %.2f + cap (<= %.2f)" % (
                CHAIN, kind, h, CHAIN_HEIGHT, CHAIN_HEIGHT + CHAIN_CAP_MAX))
    return out


def export_piece(key, build):
    """Build one model, export it to exports/<key>.gltf and return its stats entry."""
    K.reset_scene()
    ob = build()
    bpy.context.view_layer.update()
    pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    size = [round(max(p[i] for p in pts) - min(p[i] for p in pts), 3) for i in range(3)]
    path = os.path.join(EXP, key + ".gltf")
    export_gltf(path, ob)
    j = json.load(open(path))
    mats = {}
    for m in j["materials"]:
        pbr = m.get("pbrMetallicRoughness", {})
        mats[m["name"]] = {"alphaMode": m.get("alphaMode", "OPAQUE"), "doubleSided": m.get("doubleSided", False),
                           "baseColorTexture": "baseColorTexture" in pbr, "normalTexture": "normalTexture" in m,
                           "baseColorFactor": [round(v, 3) for v in pbr.get("baseColorFactor", [1, 1, 1, 1])]}
    top = round(max(p[2] for p in pts), 3)
    return {"tris": K.tri_count(ob), "size_xyz_m": size, "top_z_m": top,
            "materials": mats, "images": sorted(im.get("uri") for im in j.get("images", [])),
            "uris_ok": uris_ok(path, j), "materials_ok": all(mat_ok(n, v) for n, v in mats.items()),
            "gltf_bytes": os.path.getsize(path),
            "bin_bytes": os.path.getsize(os.path.join(EXP, key + ".bin"))}


def ok(s):
    return s["uris_ok"] and s["materials_ok"]


stats = {}
bad_levels = []
for style in F.STYLES:
    for kind in F.PIECE_KINDS:
        key = F.piece_name(style, kind)
        s = dict(style=style, kind=kind, **export_piece(key, lambda: F.build_piece(style, kind)))
        s["lod_tris"] = {"lod0": s["tris"]}
        for lod, build in sorted(F.levels_of(style, kind).items()):
            level = export_piece(F.level_name(style, kind, lod), build)
            s["lod_tris"]["lod%d" % lod] = level["tris"]
            if not ok(level):
                bad_levels.append("%s LOD%d" % (key, lod))
        stats[key] = s
        print("%-28s %4d tris  %s  uris %s mats %s  levels %s" % (key, s["tris"], s["size_xyz_m"], s["uris_ok"],
                                                                 s["materials_ok"], s["lod_tris"]))
with open(os.path.join(EXP, "fences_stats.json"), "w") as f:
    json.dump(stats, f, indent=1)
bad = [k for k, s in stats.items() if not ok(s)] + bad_levels + chain_problems(stats)
lod_problems = FL.set_problems(EXP)
for p in lod_problems:
    print("LOD CHECK FAILED: %s" % p)
print("ALL OK" if not (bad or lod_problems) else "FAILED: %s" % bad)
if bad or lod_problems:
    sys.exit(1)
