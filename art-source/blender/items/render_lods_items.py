"""Review renders of the yard items' and the pest bug's levels of detail (#1032), from the
committed exports.

    python3 art-source/blender/items/render_lods_items.py OUT_DIR

Furnishes the starter lot's fenced back yard (the pool renders' scene: house, split-rail fence,
approved lawn) with the round pool, the dog bed, the cushion, the blanket, two balls, the five
toys, the chew bone, the package and two bugs in flight, every model at its simplest level
(item_lods.py): LOD1 for the items that may be hidden, LOD2 for the pool and the bugs, LOD0 for
the exempt chew bone and package. Rendered at the game camera (orthographic, pitch 45) at two
yaws at the real pixel size of zoom 54 on the 1,200-px reference screen (art-style.md, #970),
with a 4x nearest-neighbour enlargement to look at, and once large, to see what each level is:
  lod-yard-zoom54-yaw<Y>.png (+ -x4)   lod-yard-closeup.png
And a line-up of every model on the lawn, LOD0 at the back, LOD1 in the middle and LOD2 in
front (each row shows the nearest level the model ships), large:
  lod-items-lineup.png
Needs headless Blender (`pip install bpy==5.3.0`), EEVEE (Mesa software EGL without a GPU)
and Pillow.
"""

import math
import os
import sys

if "VK_ICD_FILENAMES" not in os.environ and os.path.exists("/opt/lavapipe/lvp_icd.json"):
    os.environ["VK_ICD_FILENAMES"] = "/opt/lavapipe/lvp_icd.json"

HERE = os.path.dirname(os.path.abspath(__file__))
KIT = os.path.normpath(os.path.join(HERE, ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(KIT, "environment", "ground"))
import dh_ground as G  # noqa: E402  (puts the fences, street props, trees and the kit on the path)
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402
from PIL import Image  # noqa: E402

import dh_house_kit as K  # noqa: E402
import item_lods as IL  # noqa: E402

L = IL.L
REFERENCE_PX_PER_HALF_HEIGHT = 600.0       # px per metre = this / zoom (art-style.md)
ZOOM = 54
YAWS = (K.GAME_YAW, K.GAME_YAW + 90.0)     # the game camera, and a quarter turn round
ENLARGE = 4
PALETTE_COLOURS = 256
SAMPLES = 24
CLOSEUP_RES = (2400, 1800)
CLOSEUP_SAMPLES = 48
SMALL_ASPECT = 3 / 4
BG = K.COMMON["ground_studio"]
LOOK, APPROACH = "c", "rec"                # the approved lawn (#834), as the pool renders
GROUND = "#9DB38A"
GROUND_SIZE = 200.0

# The starter lot's back yard (render_pool.py): house rear wall y = 4.23, deck to y = 7.63 for
# x >= -1.08, rear fence y = 14.9, left fence x = -8.49. (set, model, plan x, y, height z, yaw).
FURNISHED = (
    ("pool", "pool_circle", -4.4, 10.8, 0.0, 0.0),
    ("bed", "dog_bed", 0.6, 13.4, 0.0, 0.0),
    ("cushion", "item_cushion", 2.6, 13.6, 0.0, 15.0),
    ("blanket", "blanket_red", 1.3, 11.2, 0.0, -10.0),
    ("ball", "ball_orange", 3.1, 10.9, 0.0, 0.0),
    ("ball", "ball_blue", -0.7, 9.0, 0.0, 0.0),
    ("toy", "toy_disc", 3.0, 9.4, 0.0, 0.0),
    ("toy", "toy_chew_cone", 2.1, 9.1, 0.0, 0.0),
    ("toy", "toy_hotdog", 0.3, 9.6, 0.0, 30.0),
    ("toy", "toy_rubber_chicken", 1.3, 8.6, 0.0, 70.0),
    ("toy", "toy_rope_knot", -1.0, 11.6, 0.0, -20.0),
    ("chew-bone", "chew_bone", 3.3, 12.0, 0.0, 40.0),
    ("package", "package", -0.5, 8.2, 0.0, 10.0),
    ("bug", "pest_bug", -2.6, 9.4, 1.3, 120.0),
    ("bug", "pest_bug", 1.9, 12.3, 1.0, -60.0),
)
YARD_FRAME = ((-9.2, 7.2), (3.9, 15.6))    # plan box the yard views frame
YARD_TOP = 2.0
HINT = 0.02

# The line-up: (set, model), left to right, LINEUP_GAP_M apart along X; rows LINEUP_ROW_M apart.
LINEUP = (("ball", "ball_red"), ("toy", "toy_disc"), ("toy", "toy_chew_cone"), ("toy", "toy_hotdog"),
          ("toy", "toy_rubber_chicken"), ("toy", "toy_rope_knot"), ("chew-bone", "chew_bone"),
          ("package", "package"), ("bed", "dog_bed"), ("cushion", "item_cushion"),
          ("blanket", "blanket_navy"), ("bug", "pest_bug"), ("pool", "pool_circle"), ("pool", "pool_oval"))
LINEUP_WIDTH_M = {"pool_circle": 6.0, "pool_oval": 6.6, "blanket_navy": 2.4, "item_cushion": 1.9,
                  "dog_bed": 1.9}
LINEUP_GAP_M = 0.5
LINEUP_DEFAULT_WIDTH_M = 0.9
LINEUP_ROW_M = 7.0
LINEUP_BUG_Z = 0.5
LINEUP_ROWS = (0, 1, 2)                    # back to front


def model_file(set_name, stem, lod):
    """The file showing `lod`: that level, or the nearest simpler-or-equal level it ships."""
    ext = IL.SETS[set_name][1]
    shipped = [lv for lv in L.shipped_levels(IL.exports_dir(set_name), stem, ext) if lv <= lod]
    name = L.lod_file_name(stem, max(shipped), ext) if shipped else stem + ext
    return os.path.join(IL.exports_dir(set_name), name)


def simplest(set_name, stem):
    return model_file(set_name, stem, max(L.LEVELS))


def place(path, x, y, z=0.0, yaw=0.0):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for r in (o for o in new if o.parent is None):
        r.location = Vector(r.location) + Vector((x, y, z))
        e = r.matrix_basis.to_euler("XYZ")       # the importer leaves quaternion mode on
        r.rotation_mode = "XYZ"
        r.rotation_euler = (e.x, e.y, e.z + math.radians(yaw))
    bpy.context.view_layer.update()
    return [o for o in new if o.type == "MESH"]


def yard_scene():
    K.reset_scene()
    sc = G.lot_scene()
    for d in sc["dogs"]:                       # the box stand-ins; no dogs in this review
        bpy.data.objects.remove(d)
    G.lawn_tiles(LOOK, APPROACH, sc["tiles"])
    for set_name, stem, x, y, z, yaw in FURNISHED:
        place(simplest(set_name, stem), x, y, z, yaw)


def hints(box, top):
    (x0, y0), (x1, y1) = box
    out = []
    for x, y, z in ((x0, y0, 0), (x1, y0, 0), (x0, y1, 0), (x1, y1, 0), (x0, y0, top)):
        h = K.MeshBuilder("hint", {"hint": "#000000"})
        h.box((x - HINT, y - HINT, z), (x + HINT, y + HINT, z + HINT), "hint")
        out.append(h.build())
    return out


def clear_camera_and_lights():
    for o in list(bpy.data.objects):
        if o.type in ("CAMERA", "LIGHT"):
            bpy.data.objects.remove(o)


def render(frame, yaw, path, zoom=None):
    clear_camera_and_lights()
    if zoom is None:
        K.setup_render(path, res=CLOSEUP_RES, bg=BG, samples=CLOSEUP_SAMPLES)
        K.frame_camera(frame, margin=1.0, yaw=yaw, res=CLOSEUP_RES)
    else:
        ppm = REFERENCE_PX_PER_HALF_HEIGHT / zoom
        K.setup_render(path, bg=BG, samples=SAMPLES)
        cam = K.frame_camera(frame, margin=1.0, yaw=yaw)
        sc = bpy.context.scene
        width = cam.data.ortho_scale
        sc.render.resolution_x = int(round(width * ppm))
        sc.render.resolution_y = int(round(width * ppm * SMALL_ASPECT))
    K.render()
    print("wrote", path, flush=True)


def lineup_scene():
    K.reset_scene()
    K.ground_plane(GROUND_SIZE, GROUND)
    meshes = []
    for row, lod in enumerate(LINEUP_ROWS):
        x = 0.0
        for set_name, stem in LINEUP:
            w = LINEUP_WIDTH_M.get(stem, LINEUP_DEFAULT_WIDTH_M)
            z = LINEUP_BUG_Z if set_name == "bug" else 0.0
            meshes += place(model_file(set_name, stem, lod), x + w / 2, -row * LINEUP_ROW_M, z)
            x += w + LINEUP_GAP_M
    return meshes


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
    yard_scene()
    frame = hints(YARD_FRAME, YARD_TOP)
    path = os.path.join(out, "lod-yard-closeup.png")
    render(frame, YAWS[0], path)
    shrink(path)
    for yaw in YAWS:
        path = os.path.join(out, "lod-yard-zoom%d-yaw%d.png" % (ZOOM, round(yaw)))
        render(frame, yaw, path, ZOOM)
        shrink(path, enlarge=True)
    meshes = lineup_scene()
    path = os.path.join(out, "lod-items-lineup.png")
    render(meshes, YAWS[0], path)
    shrink(path)


if __name__ == "__main__":
    main(sys.argv[1:])
