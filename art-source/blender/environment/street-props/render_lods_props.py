"""Review renders of the street-prop levels of detail (#1030), from the committed exports.

    python3 art-source/blender/environment/street-props/render_lods_props.py OUT_DIR

Imports the six in-use street props and lays them out along a street corner as three rows:
LOD0 at the back, LOD1 in the middle, and each prop's simplest level in front (the lamp post's
LOD2, the hydrant's LOD1; the four exempt props are LOD0 in every row). Rendered at the game
camera (orthographic, pitch 45) at two yaws, at the real pixel size of zoom 54 on the 1,200-px
reference screen (art-style.md, #970), and once large to see what each level is:
  lod-props-zoom54-yaw<Y>.png   600 / 54 px per metre (about 11 px per metre), with a 4x
                                nearest-neighbour enlargement (-x4) to look at
  lod-props-closeup.png         the same three rows, large
Needs headless Blender (`pip install bpy==5.3.0`), EEVEE (Mesa software EGL without a GPU)
and Pillow.
"""

import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
KIT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, KIT)
import bpy  # noqa: E402
from PIL import Image  # noqa: E402

import dh_house_kit as K  # noqa: E402
import street_prop_lods as SL  # noqa: E402

EXPORTS = os.path.join(HERE, "exports")
REFERENCE_PX_PER_HALF_HEIGHT = 600.0       # px per metre = this / zoom (art-style.md)
ZOOM = 54
YAWS = (K.GAME_YAW, K.GAME_YAW + 90.0)     # the game camera, and a quarter turn round
ROWS = (2, 1, 0)                           # front to back
ENLARGE = 4
PALETTE_COLOURS = 256
SPACING_X = 4.0                            # metres between props along a row
SPACING_Y = 3.0                            # metres between the rows
MARGIN = 1.08
SAMPLES = 24
CLOSEUP_RES = (2400, 1600)
CLOSEUP_SAMPLES = 48
BG = "#DDE5DA"
GROUND = "#9DB38A"
GROUND_SIZE = 200.0


def place(path, dx, dy):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        if o.parent is None:
            o.location.x += dx
            o.location.y += dy
    return [o for o in new if o.type == "MESH"]


def level_file(stem, lod):
    """The file the row shows: this level, or the prop's nearest simpler level it ships."""
    shipped = [l for l in SL.L.shipped_levels(EXPORTS, stem) if l <= lod]
    return SL.L.lod_file_name(stem, max(shipped)) if shipped else stem + ".gltf"


def corner_scene():
    K.reset_scene()
    meshes = []
    for row, lod in enumerate(ROWS):
        for i, stem in enumerate(SL.IN_USE):
            meshes += place(os.path.join(EXPORTS, level_file(stem, lod)), i * SPACING_X, row * SPACING_Y)
    K.ground_plane(GROUND_SIZE, GROUND)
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
        sc.render.resolution_y = int(round(width * ppm * 3 / 4))
    K.render()


def shrink(path, enlarge=False):
    with Image.open(path) as img:
        img = img.convert("RGB")
    img.quantize(PALETTE_COLOURS).save(path, optimize=True)    # keep review/ small
    if enlarge:
        big = img.resize((img.width * ENLARGE, img.height * ENLARGE), Image.NEAREST)
        big.quantize(PALETTE_COLOURS).save(path.replace(".png", "-x%d.png" % ENLARGE), optimize=True)


def main(argv):
    out = argv[0]
    os.makedirs(out, exist_ok=True)
    path = os.path.join(out, "lod-props-closeup.png")
    render(corner_scene(), YAWS[0], path)
    shrink(path)
    for yaw in YAWS:
        path = os.path.join(out, "lod-props-zoom%d-yaw%d.png" % (ZOOM, round(yaw)))
        render(corner_scene(), yaw, path, ZOOM)
        shrink(path, enlarge=True)


if __name__ == "__main__":
    main(sys.argv[1:])
