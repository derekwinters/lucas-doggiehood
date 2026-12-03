"""Review renders of the delivery truck's levels of detail (#1031), from the committed exports.

    python3 art-source/blender/vehicles/delivery-truck/render_lods_truck.py OUT_DIR

Imports LOD0, LOD1 and LOD2 side by side, each mid-delivery (rear door open, the package on
the ground behind it), in the dark-brown review colour. Rendered at the game camera
(orthographic, pitch 45) at the real pixel size on the 1,200-px reference screen (art-style.md,
#970): at zoom 54 (600 / 54, about 11 px per metre) at two yaws, and at the full-map zoom-out
(zoom 400, 1.5 px per metre). Each small render also gets a nearest-neighbour enlargement to
look at, and there is one large render to see what each level is:
  lod-truck-zoom54-yaw<Y>.png (+ -x4)   lod-truck-zoom400.png (+ -x8)   lod-truck-closeup.png
Needs headless Blender (`pip install bpy==5.3.0`), EEVEE (Mesa software EGL without a GPU)
and Pillow.
"""

import math
import os
import sys

if "VK_ICD_FILENAMES" not in os.environ and os.path.exists("/opt/lavapipe/lvp_icd.json"):
    os.environ["VK_ICD_FILENAMES"] = "/opt/lavapipe/lvp_icd.json"

HERE = os.path.dirname(os.path.abspath(__file__))
KIT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, KIT)
import bpy  # noqa: E402
from PIL import Image  # noqa: E402

import dh_house_kit as K  # noqa: E402
import truck_dims as D  # noqa: E402
import truck_lods as TL  # noqa: E402

EXPORTS = os.path.join(HERE, "exports")
PACKAGE = os.path.join(KIT, "items", "package", "exports", "package.glb")
REFERENCE_PX_PER_HALF_HEIGHT = 600.0       # px per metre = this / zoom (art-style.md)
ZOOM_ROAD = 54
ZOOM_FULL_MAP = 400                        # the full-map zoom-out (art-style.md, ~400)
YAWS = (K.GAME_YAW, K.GAME_YAW + 90.0)     # the game camera, and a quarter turn round
ENLARGE = {ZOOM_ROAD: 4, ZOOM_FULL_MAP: 8}
PALETTE_COLOURS = 256
SPACING_X = 4.0                            # metres between the trucks, side by side
PACKAGE_BEHIND_M = 1.2                     # package on the ground this far behind the rear face
PACKAGE_X = -0.5                           # toward the kerb side (-X), clear of the open door
MARGIN = 1.08
SAMPLES = 24
CLOSEUP_RES = (2400, 1600)
CLOSEUP_SAMPLES = 48
SMALL_ASPECT = 3 / 4
BG = "#DDE5DA"
GROUND = "#9DB38A"
GROUND_SIZE = 200.0
BODY_COLOUR = D.DARK_BROWN[1]


def place(path, dx, dy=0.0):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        if o.parent is None:
            o.location.x += dx
            o.location.y += dy
    return new


def mid_delivery(objs):
    """Door open, as at the drop-off."""
    for o in objs:
        if o.name.startswith("door_rear"):
            o.rotation_mode = "XYZ"
            o.rotation_euler = (0.0, 0.0, math.radians(D.DOOR_OPEN_DEG))


def tint_bodies():
    col = K.hex_rgba(BODY_COLOUR)
    for m in bpy.data.materials:
        if m.name.startswith(D.MATERIAL_PREFIX + "body") and m.use_nodes:
            bsdf = m.node_tree.nodes.get("Principled BSDF")
            if bsdf is not None:
                bsdf.inputs["Base Color"].default_value = col


def scene():
    K.reset_scene()
    meshes = []
    for i, lod in enumerate((0,) + TL.L.LEVELS):
        name = TL.lod_file_name(lod) if lod else TL.STEM + ".glb"
        objs = place(os.path.join(EXPORTS, name), i * SPACING_X)
        mid_delivery(objs)
        meshes += [o for o in objs if o.type == "MESH"]
        if os.path.isfile(PACKAGE):
            meshes += [o for o in place(PACKAGE, i * SPACING_X + PACKAGE_X, D.HALF_L + PACKAGE_BEHIND_M)
                       if o.type == "MESH"]
    tint_bodies()
    K.ground_plane(GROUND_SIZE, GROUND)
    bpy.context.view_layer.update()
    return meshes


def render(meshes, yaw, path, zoom=None):
    if zoom is None:
        K.setup_render(path, res=CLOSEUP_RES, bg=BG, samples=CLOSEUP_SAMPLES)
        K.frame_camera(meshes, margin=MARGIN, yaw=yaw, res=CLOSEUP_RES)
    else:
        ppm = REFERENCE_PX_PER_HALF_HEIGHT / zoom
        K.setup_render(path, bg=BG, samples=SAMPLES)
        cam = K.frame_camera(meshes, margin=MARGIN, yaw=yaw)
        sc = bpy.context.scene
        width = cam.data.ortho_scale
        sc.render.resolution_x = int(round(width * ppm))
        sc.render.resolution_y = int(round(width * ppm * SMALL_ASPECT))
    K.render()


def shrink(path, enlarge=0):
    with Image.open(path) as img:
        img = img.convert("RGB")
    img.quantize(PALETTE_COLOURS).save(path, optimize=True)    # keep review/ small
    if enlarge:
        big = img.resize((img.width * enlarge, img.height * enlarge), Image.NEAREST)
        big.quantize(PALETTE_COLOURS).save(path.replace(".png", "-x%d.png" % enlarge), optimize=True)


def main(argv):
    out = argv[0]
    os.makedirs(out, exist_ok=True)
    path = os.path.join(out, "lod-truck-closeup.png")
    render(scene(), YAWS[0], path)
    shrink(path)
    for yaw in YAWS:
        path = os.path.join(out, "lod-truck-zoom%d-yaw%d.png" % (ZOOM_ROAD, round(yaw)))
        render(scene(), yaw, path, ZOOM_ROAD)
        shrink(path, ENLARGE[ZOOM_ROAD])
    path = os.path.join(out, "lod-truck-zoom%d.png" % ZOOM_FULL_MAP)
    render(scene(), YAWS[0], path, ZOOM_FULL_MAP)
    shrink(path, ENLARGE[ZOOM_FULL_MAP])


if __name__ == "__main__":
    main(sys.argv[1:])
