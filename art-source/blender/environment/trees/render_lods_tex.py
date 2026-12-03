"""Review renders of the tree levels of detail (#973), from the committed exports.

    python3 art-source/blender/environment/trees/render_lods_tex.py OUT_DIR

Imports all 10 trees at LOD0, LOD1 and LOD2 and lays them out as three streets: LOD0 at the
back, LOD1 in the middle, LOD2 in front. Each street is rendered at the game camera
(orthographic, pitch 45) at two yaws, at the real pixel size of two zooms on the 1,200-px
reference screen (art-style.md, #970):
  lod-street-zoom54-yaw<Y>.png    600 / 54 px per metre: trees are 30-110 px tall, so the
                                  game draws LOD0 or LOD1 here
  lod-street-zoom400-yaw<Y>.png   600 / 400 px per metre (the full-map zoom-out, LOD2), and a
                                  4x nearest-neighbour enlargement (-x4) to look at
  lod-trees-closeup.png           the same three streets, large, to see what each level is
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
import dh_trees_tex as TT  # noqa: E402
import tree_lod_checks as L  # noqa: E402

EXPORTS = os.path.join(HERE, "exports")
REFERENCE_PX_PER_HALF_HEIGHT = 600.0       # px per metre = this / zoom (art-style.md)
ZOOMS = (54, 400)
YAWS = (K.GAME_YAW, K.GAME_YAW + 90.0)     # the game camera, and a quarter turn round
ENLARGE = 4
PALETTE_COLOURS = 256
SPACING_X = 9.0                            # metres between trees along a street
SPACING_Y = 12.0                           # metres between the three streets
MARGIN = 1.06
SAMPLES = 24
CLOSEUP_RES = (2400, 1600)
CLOSEUP_SAMPLES = 48
BG = "#DDE5DA"
GROUND = "#9DB38A"
GROUND_SIZE = 400.0


def place(path, dx, dy):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        if o.parent is None:
            o.location.x += dx
            o.location.y += dy
    return [o for o in new if o.type == "MESH"]


def street_scene():
    K.reset_scene()
    meshes = []
    for row, lod in enumerate((2, 1, 0)):
        for i, key in enumerate(TT.PIECES):
            name = key + ".gltf" if lod == 0 else L.lod_file_name(key, lod)
            meshes += place(os.path.join(EXPORTS, name), i * SPACING_X, row * SPACING_Y)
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
    path = os.path.join(out, "lod-trees-closeup.png")
    render(street_scene(), YAWS[0], path)
    shrink(path)
    for zoom in ZOOMS:
        for yaw in YAWS:
            path = os.path.join(out, "lod-street-zoom%d-yaw%d.png" % (zoom, round(yaw)))
            render(street_scene(), yaw, path, zoom)
            shrink(path, enlarge=zoom != ZOOMS[0])


if __name__ == "__main__":
    main(sys.argv[1:])
