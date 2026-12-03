"""House-kit levels of detail (#972, following #970): the checks, on plain data, no Blender needed.

  python3 -m unittest discover -s art-source/blender/tests

Every house and piece export NAME.glb (LOD0, the approved model) has NAME-lod1.glb and
NAME-lod2.glb beside it; driveways are flat ground and have none (#974's ruling). The export
runs these checks on every level it writes, and tests/test_lod_checks.py runs them on the
committed files:
  - ceilings (#970's targets, the top of each range): LOD1 at most 40% of that model's LOD0
    triangles, LOD2 at most 500;
  - pivot: every object and ATTACH_* empty of LOD0 is at the same place in the level, within
    PIVOT_TOLERANCE_M;
  - footprint: the level's plan bounds match LOD0's edge for edge within FOOTPRINT_TOLERANCE_M;
  - materials: every material is named from the scheme slots (#906's rule) and textured with
    the level's single greyscale detail map, so all its colour comes from the slot.
"""
import json
import os
import struct

import export_rules as R

LEVELS = (1, 2)
LOD1_FRACTION_OF_LOD0 = 0.40
LOD2_MAX_TRIS = 500
# Same place, to the millimetre: placement, the walkway and the tap collider read the pivot.
PIVOT_TOLERANCE_M = 0.001
# Under one pixel where LOD1 takes over (35 px for a ~6 m house is ~0.17 m per pixel).
FOOTPRINT_TOLERANCE_M = 0.10
PNG_GREYSCALE = 0

GLB_HEADER = 12
CHUNK_HEADER = 8
PNG_COLOUR_TYPE_OFFSET = 25
TRIANGLES_MODE = 4
VERTS_PER_TRI = 3


def lod_file_name(lod0_name, lod):
    return "%s-lod%d.glb" % (lod0_name[:-len(".glb")], lod)


def has_lods(name):
    """A LOD0 house or piece export; driveways and the levels themselves have none."""
    return (R.valid_file_name(name) and not R.DRIVEWAY_FILE.match(name)
            and not R.LOD_FILE.match(name))


def tri_problems(name, lod0, lod1, lod2):
    out = []
    if lod1 > LOD1_FRACTION_OF_LOD0 * lod0:
        out.append("%s: LOD1 has %d triangles, over %d%% of LOD0's %d"
                   % (name, lod1, round(LOD1_FRACTION_OF_LOD0 * 100), lod0))
    if lod2 > LOD2_MAX_TRIS:
        out.append("%s: LOD2 has %d triangles, over the %d ceiling" % (name, lod2, LOD2_MAX_TRIS))
    return out


def placement_problems(name, lod0, lod):
    """Pivot and footprint of one level against LOD0 (summaries from glb_summary)."""
    out = []
    for obj, p0 in sorted(lod0["origins"].items()):
        p = lod["origins"].get(obj)
        if p is None:
            out.append("%s: %s is missing" % (name, obj))
        elif max(abs(a - b) for a, b in zip(p0, p)) > PIVOT_TOLERANCE_M:
            out.append("%s: %s moved from %s to %s" % (name, obj, p0, p))
    edges = ("min x", "max x", "min y", "max y")
    for edge, a, b in zip(edges, lod0["bounds"], lod["bounds"]):
        if abs(a - b) > FOOTPRINT_TOLERANCE_M:
            out.append("%s: footprint %s is %.3f, LOD0's is %.3f (tolerance %.2f m)"
                       % (name, edge, b, a, FOOTPRINT_TOLERANCE_M))
    return out


def material_problems(name, gltf, schemes, png_colour_type):
    """Slot names only, each textured with the one greyscale detail map of the level.
    png_colour_type(image index) -> the PNG colour type of that embedded image."""
    mats = gltf.get("materials", [])
    out = ["%s: %s" % (name, p) for p in R.material_problems([m["name"] for m in mats], schemes)]
    images = set()
    for m in mats:
        tex = m.get("pbrMetallicRoughness", {}).get("baseColorTexture")
        if tex is None:
            out.append("%s: %s has no detail map" % (name, m["name"]))
            continue
        image = gltf["textures"][tex["index"]]["source"]
        images.add(image)
        if png_colour_type(image) != PNG_GREYSCALE:
            out.append("%s: %s's detail map is not greyscale" % (name, m["name"]))
    if len(images) > 1:
        out.append("%s: %d maps, not one detail map per level" % (name, len(images)))
    return out


def read_glb(path):
    """(glTF JSON, binary chunk) of a .glb file."""
    with open(path, "rb") as f:
        data = f.read()
    length = struct.unpack("<I", data[GLB_HEADER:GLB_HEADER + 4])[0]
    start = GLB_HEADER + CHUNK_HEADER
    return json.loads(data[start:start + length]), data[start + length + CHUNK_HEADER:]


def png_colour_type(gltf, binary, image):
    view = gltf["bufferViews"][gltf["images"][image]["bufferView"]]
    offset = view.get("byteOffset", 0)
    return binary[offset:offset + view["byteLength"]][PNG_COLOUR_TYPE_OFFSET]


def _to_blender(v):
    """glTF is Y-up (+Z toward the viewer); the kit is Z-up with the front at -Y."""
    return [v[0], -v[2], v[1]]


def summary_of(gltf):
    """Triangles, plan bounds (min x, max x, min y, max y) and each node's origin, in the
    kit's Z-up metres."""
    nodes = gltf.get("nodes", [])
    parent = {}
    for i, n in enumerate(nodes):
        for c in n.get("children", []):
            parent[c] = i

    def origin(i):
        t = nodes[i].get("translation", [0.0, 0.0, 0.0])
        if i in parent:
            p = origin(parent[i])
            return [a + b for a, b in zip(p, t)]
        return list(t)

    tris, xs, ys = 0, [], []
    origins = {}
    for i, n in enumerate(nodes):
        o = origin(i)
        origins[n["name"]] = [round(c, 6) for c in _to_blender(o)]
        if "mesh" not in n:
            continue
        for prim in gltf["meshes"][n["mesh"]]["primitives"]:
            if prim.get("mode", TRIANGLES_MODE) != TRIANGLES_MODE:
                continue
            tris += gltf["accessors"][prim["indices"]]["count"] // VERTS_PER_TRI
            acc = gltf["accessors"][prim["attributes"]["POSITION"]]
            for corner in (acc["min"], acc["max"]):
                b = _to_blender([a + c for a, c in zip(o, corner)])
                xs.append(b[0])
                ys.append(b[1])
    return {"tris": tris, "bounds": [min(xs), max(xs), min(ys), max(ys)], "origins": origins}


def glb_summary(path):
    return summary_of(read_glb(path)[0])


def export_problems(exports_dir, lod0_name, schemes):
    """Every check on one LOD0 export's two levels."""
    path = os.path.join(exports_dir, lod0_name)
    lod0 = glb_summary(path)
    stem = lod0_name[:-len(".glb")]
    out, levels = [], []
    for lod in LEVELS:
        name = lod_file_name(lod0_name, lod)
        gltf, binary = read_glb(os.path.join(exports_dir, name))
        s = summary_of(gltf)
        levels.append(s["tris"])
        out += placement_problems(name, lod0, s)
        out += material_problems(name, gltf, schemes, lambda image: png_colour_type(gltf, binary, image))
    return tri_problems(stem, lod0["tris"], *levels) + out
