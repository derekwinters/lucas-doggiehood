"""Export the cushion (#412) to .gltf + .bin, read it back and check it.

  python3 art-source/blender/items/cushion/export_cushion.py [outroot]   (outroot defaults to this folder)

Writes <outroot>/cushion_colours.json (the bed's ten colours and how to tint a cushion with them) and
<outroot>/exports/:
  item_cushion.gltf + item_cushion.bin   the cushion as one node and one mesh (fabric, piping,
                                         buttons), flat material colours, no images
  cushion_stats.json                     triangles per material, size, rest-top height, the checks

Checks on the file read back (exit non-zero on failure): exactly one node and one mesh, nothing
else (no camera, light, skin, animation, image or extension); the footprint fits the declared
1.60 x 1.15 m (the dog bed's, #411), fills at least 96% of each side and is centred on the pivot; the bottom sits on the ground; triangles within the
provisional per-mesh backstop (#799) and equal to Blender's count; every material single-sided.
Prints ALL OK when everything passes. Two runs give byte-identical files.
"""
import json
import os
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import dh_cushion as C  # noqa: E402
import bpy  # noqa: E402
sys.path.insert(0, os.path.dirname(HERE))   # art-source/blender/items
import dh_item_lod as DL  # noqa: E402  (the LOD1 collapse, #1032)
import item_lods as IL  # noqa: E402  (the level checks, #1032)

K = C.K
ROOT = os.path.abspath(sys.argv[1]) if len(sys.argv) > 1 else HERE
EXP = os.path.join(ROOT, "exports")
GLTF = os.path.join(EXP, C.NAME + ".gltf")
BIN = os.path.join(EXP, C.NAME + ".bin")
GLTF_LOD1 = os.path.join(EXP, IL.L.lod_file_name(C.NAME, 1))
BIN_LOD1 = GLTF_LOD1[:-len(".gltf")] + ".bin"
STATS = os.path.join(EXP, "cushion_stats.json")
COLOURS_JSON = os.path.join(ROOT, "cushion_colours.json")
MAX_TRIS = 6000                    # provisional per-mesh backstop (#799)
FOOTPRINT_X, FOOTPRINT_Z = 1.60, 1.15  # the declared footprint, the dog bed's (#411) (glTF / Unity X and Z)
FOOTPRINT_FILL = 0.96              # the cushion fills at least this share of each side, like the bed
SLAB_X, SLAB_Z = 1.4, 1.0          # today's DecorationView slab, recorded for comparison
CENTRE_TOL = 0.005
GROUND_TOL = 0.001
ROUND = 4                          # decimals in the stats

COMP = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
NCOMP = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def accessor(j, binb, i):
    a = j["accessors"][i]
    v = j["bufferViews"][a["bufferView"]]
    fmt, size = COMP[a["componentType"]]
    n = NCOMP[a["type"]]
    stride = v.get("byteStride", size * n)
    off = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    return [struct.unpack_from("<%d%s" % (n, fmt), binb, off + k * stride) for k in range(a["count"])]


def export(ob, path=GLTF):
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.ops.export_scene.gltf(
        filepath=path, export_format="GLTF_SEPARATE", use_selection=True, export_apply=True, export_yup=True,
        export_animations=False, export_materials="EXPORT", export_cameras=False, export_lights=False,
        export_extras=False)


def check(j, binb):
    errs = []
    names = [n.get("name") for n in j["nodes"]]
    if names != [C.NAME]:
        errs.append("nodes %s" % names)
    if len(j.get("meshes", [])) != 1:
        errs.append("%d meshes" % len(j.get("meshes", [])))
    for key in ("cameras", "skins", "animations", "images", "textures", "samplers",
                "extensionsUsed", "extensionsRequired"):
        if key in j:
            errs.append("unexpected %s" % key)
    for n in j["nodes"]:
        for key in ("translation", "rotation", "scale", "matrix", "extensions"):
            if key in n:
                errs.append("node %s has %s" % (n.get("name"), key))
    if any(m.get("doubleSided") for m in j.get("materials", [])):
        errs.append("double-sided material")
    pts, tris = [], {}
    for p in j["meshes"][0]["primitives"]:
        pts += accessor(j, binb, p["attributes"]["POSITION"])
        mat = j["materials"][p["material"]]["name"].replace("DH_Item_cushion_", "")
        tris[mat] = tris.get(mat, 0) + j["accessors"][p["indices"]]["count"] // 3
    lo = [min(q[i] for q in pts) for i in range(3)]
    hi = [max(q[i] for q in pts) for i in range(3)]
    size = [hi[i] - lo[i] for i in range(3)]
    if size[0] > FOOTPRINT_X or size[2] > FOOTPRINT_Z:
        errs.append("size %.3f x %.3f m is outside the %.2f x %.2f m footprint"
                    % (size[0], size[2], FOOTPRINT_X, FOOTPRINT_Z))
    if size[0] < FOOTPRINT_X * FOOTPRINT_FILL or size[2] < FOOTPRINT_Z * FOOTPRINT_FILL:
        errs.append("size %.3f x %.3f m fills less than %d%% of the footprint"
                    % (size[0], size[2], round(FOOTPRINT_FILL * 100)))
    if abs(hi[0] + lo[0]) / 2 > CENTRE_TOL or abs(hi[2] + lo[2]) / 2 > CENTRE_TOL:
        errs.append("footprint not centred on the pivot")
    if abs(lo[1]) > GROUND_TOL:
        errs.append("lowest point %.4f m, not on the ground" % lo[1])
    return errs, tris, size


def write_colours():
    cols, default = C.palette()
    doc = {
        "source": "art-source/blender/items/bed/bed_colours.json (the bed's palette, dh_bed.PALETTE)",
        "generated_by": "art-source/blender/items/cushion/export_cushion.py",
        "how_to_tint": "Set the base colour (glTF baseColorFactor) of %s to 'fabric'. The piping and "
                       "buttons (%s) stay %s. One mesh and one export serve every colour; the exported "
                       "glTF is in the default colour." % ("DH_Item_cushion_" + C.TINT_SLOT,
                                                            ", ".join("DH_Item_cushion_" + k for k in ("piping", "button")),
                                                            C.TRIM),
        "selection": "random: each delivered cushion gets a colour picked at random from this palette, like the bed "
                     "(Derek on #412; implemented by #932)",
        "tint_material": "DH_Item_cushion_" + C.TINT_SLOT,
        "fixed_materials": ["DH_Item_cushion_piping", "DH_Item_cushion_button"],
        "fixed_colour": C.TRIM,
        "default": default,
        "colours": cols,
    }
    with open(COLOURS_JSON, "w") as fh:
        json.dump(doc, fh, indent=2)
        fh.write("\n")
    return doc


def export_lod1():
    """LOD1 (#1032): the same cushion and materials, its mesh collapsed, exported beside LOD0 as
    item_cushion_lod1.gltf and read back with the same checks. The cushion may be hidden when
    far away, so it has no LOD2. Returns the errors."""
    K.reset_scene()
    export(DL.collapse(C.build()), GLTF_LOD1)
    errs, _tris, _size = check(json.load(open(GLTF_LOD1)), open(BIN_LOD1, "rb").read())
    return ["LOD1: " + e for e in errs]


def main():
    os.makedirs(EXP, exist_ok=True)
    pal = write_colours()
    lod1_errs = export_lod1()
    K.reset_scene()
    ob = C.build()
    bpy.context.view_layer.update()
    blender_tris = K.tri_count(ob)
    export(ob)
    j = json.load(open(GLTF))
    binb = open(BIN, "rb").read()
    errs, tris, size = check(j, binb)
    tris["total"] = sum(tris.values())
    if tris["total"] != blender_tris:
        errs.append("glTF has %d triangles, Blender %d" % (tris["total"], blender_tris))
    if tris["total"] > MAX_TRIS:
        errs.append("%d triangles over the %d backstop" % (tris["total"], MAX_TRIS))
    j.setdefault("asset", {})["extras"] = {
        "dh_note": "Doggiehood cushion (#412), design build pending approval; pivot at the footprint centre on "
                   "the ground; long side along X; a dog rests on the top at about %.2f m" % C.rest_top()}
    with open(GLTF, "w") as fh:
        json.dump(j, fh, indent=1)
    errs += lod1_errs + IL.set_problems("cushion", EXP)
    stats = {"name": C.NAME, "tris": tris, "lod_tris": IL.level_tris(EXP, "cushion", C.NAME),
             "tri_backstop": MAX_TRIS,
             "size_xyz_m": [round(size[0], ROUND), round(size[2], ROUND), round(size[1], ROUND)],
             "size_note": "length (X) x depth (Blender Y / glTF Z) x height",
             "footprint_m": [FOOTPRINT_X, FOOTPRINT_Z],
             "slab_footprint_m": [SLAB_X, SLAB_Z],
             "rest_top_m": round(C.rest_top(), ROUND),
             "seam_height_m": C.SEAM_Z,
             "units": "metres; Blender axes front -Y up +Z (glTF: front +Z, up +Y)",
             "pivot": "centre of the footprint, on the ground",
             "materials": sorted(m["name"] for m in j["materials"]),
             "colours": "cushion_colours.json (%d colours, default %s)" % (len(pal["colours"]), pal["default"]),
             "gltf_bytes": os.path.getsize(GLTF), "bin_bytes": os.path.getsize(BIN),
             "checks_ok": not errs}
    with open(STATS, "w") as fh:
        json.dump(stats, fh, indent=1)
    print("%s: %d triangles %s, size %s m, rest top %.3f m"
          % (C.NAME, tris["total"], tris, stats["size_xyz_m"], C.rest_top()))
    print("ALL OK" if not errs else "FAILED: %s" % errs)
    sys.exit(0 if not errs else 1)


if __name__ == "__main__":
    main()
