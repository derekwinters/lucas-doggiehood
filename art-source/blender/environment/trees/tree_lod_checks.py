"""Tree levels of detail (#973, following #970): the checks, on plain data, no Blender needed.

  python3 -m unittest discover -s art-source/blender/environment/trees/tests

Every tree export tree-NAME.gltf (LOD0, the approved model) has tree-NAME_lod1.gltf and
tree-NAME_lod2.gltf (+ .bin) beside it. export_trees_tex.py runs these checks on every level it
writes, and tests/test_tree_lod_checks.py runs them on the committed files:
  - ceilings (#970's targets, the top of each range): LOD1 at most 40% of that tree's LOD0
    triangles, LOD2 at most 300;
  - pivot: the level's root node is where LOD0's is, within PIVOT_TOLERANCE_M;
  - canopy footprint: the level's plan bounds match LOD0's edge for edge within
    FOOTPRINT_TOLERANCE_M, so placement and the yard-tree clearances never depend on the level;
  - textures: every image a level uses is one LOD0 already uses (by its shared ../textures/
    URI), and none is embedded, so the levels add no texture memory.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
KIT = os.path.normpath(os.path.join(HERE, "..", ".."))     # art-source/blender: the house kit
sys.path.insert(0, KIT)
import lod_checks as HL  # noqa: E402  (the house kit's level checks: same ratio, same glTF reader)

LEVELS = HL.LEVELS
LOD1_FRACTION_OF_LOD0 = HL.LOD1_FRACTION_OF_LOD0
LOD2_MAX_TRIS = 300
# Same place, to the millimetre: placement reads the pivot.
PIVOT_TOLERANCE_M = 0.001
# Under one pixel where LOD1 takes over on the shortest tree: the 2.9 m Japanese maple is
# 35 px tall there, about 0.08 m per pixel.
FOOTPRINT_TOLERANCE_M = 0.05


def lod_file_name(stem, lod):
    return "%s_lod%d.gltf" % (stem, lod)


def tri_problems(name, lod0, lod1, lod2):
    out = []
    if lod1 > LOD1_FRACTION_OF_LOD0 * lod0:
        out.append("%s: LOD1 has %d triangles, over %d%% of LOD0's %d"
                   % (name, lod1, round(LOD1_FRACTION_OF_LOD0 * 100), lod0))
    if lod2 > LOD2_MAX_TRIS:
        out.append("%s: LOD2 has %d triangles, over the %d ceiling" % (name, lod2, LOD2_MAX_TRIS))
    return out


def placement_problems(name, lod0, lod):
    """Pivot and canopy footprint of one level against LOD0 (summaries from gltf_summary)."""
    out = []
    if max(abs(a - b) for a, b in zip(lod0["pivot"], lod["pivot"])) > PIVOT_TOLERANCE_M:
        out.append("%s: pivot moved from %s to %s" % (name, lod0["pivot"], lod["pivot"]))
    edges = ("min x", "max x", "min y", "max y")
    for edge, a, b in zip(edges, lod0["bounds"], lod["bounds"]):
        if abs(a - b) > FOOTPRINT_TOLERANCE_M:
            out.append("%s: footprint %s is %.3f, LOD0's is %.3f (tolerance %.2f m)"
                       % (name, edge, b, a, FOOTPRINT_TOLERANCE_M))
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


def pivot_of(gltf):
    """The tree's root node origin, in the kit's Z-up metres."""
    nodes = gltf["nodes"]
    children = set(c for n in nodes for c in n.get("children", []))
    root = next(n for i, n in enumerate(nodes) if i not in children)
    return HL._to_blender(root.get("translation", [0.0, 0.0, 0.0]))


def read_gltf(path):
    with open(path) as f:
        return json.load(f)


def summary_of(gltf):
    s = HL.summary_of(gltf)
    return {"tris": s["tris"], "bounds": s["bounds"], "pivot": pivot_of(gltf)}


def gltf_summary(path):
    return summary_of(read_gltf(path))


def export_problems(exports_dir, stem):
    """Every check on one tree's two levels."""
    lod0_gltf = read_gltf(os.path.join(exports_dir, stem + ".gltf"))
    lod0 = summary_of(lod0_gltf)
    out, levels = [], []
    for lod in LEVELS:
        name = lod_file_name(stem, lod)
        g = read_gltf(os.path.join(exports_dir, name))
        s = summary_of(g)
        levels.append(s["tris"])
        out += placement_problems(name, lod0, s)
        out += texture_problems(name, lod0_gltf, g)
    return tri_problems(stem, lod0["tris"], *levels) + out
