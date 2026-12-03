"""The shared LOD1 step of the soft yard items (#1032): the approved LOD0 mesh, collapsed.

Needs headless Blender. The ball, the toys, the bed, the blanket and the cushion may be hidden
when far away, so each ships LOD1 only (item_lods.py, art-style.md). Their LOD1 is their own
LOD0, built by the same builder and then collapsed (quadric decimation, like the dogs' LOD
bodies) to LOD1_FRACTION of its triangles: the silhouette, the pivot, the materials, the UVs and
so the textures all stay LOD0's, and the surface detail is already carried by those textures.
The pools and the bug are hard-edged and always drawn, so their builders make their levels with
fewer sides and parts instead (dh_pool.py, dh_bug.py).

The collapse is deterministic: the same LOD0 gives the same LOD1 bytes every run.
"""
import bpy

# About 35-40% of LOD0 (art-style.md's LOD1 target), under the 40% ceiling with room for the
# collapse landing a few triangles over the ratio it is given.
LOD1_FRACTION = 0.36


def tri_count(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def collapse(ob, fraction=LOD1_FRACTION):
    """Collapse ob's mesh in place to about `fraction` of its triangles; returns ob."""
    md = ob.modifiers.new("lod1", "DECIMATE")
    md.decimate_type = "COLLAPSE"
    md.use_collapse_triangulate = True
    md.ratio = fraction
    with bpy.context.temp_override(object=ob, active_object=ob):
        bpy.ops.object.modifier_apply(modifier=md.name)
    return ob
