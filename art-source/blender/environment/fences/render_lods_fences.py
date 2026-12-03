"""Review renders of the fence levels of detail (#1033), from the committed exports.

    python3 art-source/blender/environment/fences/render_lods_fences.py OUT_DIR

For the two styles with levels (privacy, picket):
  lod-fence-<style>-lineup.png     panel LOD0, LOD1 and LOD2 in a row, each between two line
                                   posts, large, so the joints can be checked for gaps
  lod-fence-<style>-zoom<Z>.png    the ranch (base 2) at level 4 on the starter corner lot,
                                   fenced, at the game camera (orthographic, pitch 45, yaw -40)
                                   and at the real pixel size of zoom Z on the 1,200-px
                                   reference screen (art-style.md, #970): 54 (about 11 px per
                                   metre) and the full-map zoom-out 400 (1.5 px per metre),
                                   each with a nearest-neighbour enlargement (-x4, -x8)
In the lot renders every panel is the level the game would draw at that zoom, chosen from its
on-screen height with art-style.md's 35 px and 12 px switch points; posts are exempt and stay
LOD0. Needs headless Blender (`pip install bpy==5.3.0`), EEVEE (Mesa software EGL without a
GPU) and Pillow.
"""
import os
import sys

if "VK_ICD_FILENAMES" not in os.environ and os.path.exists("/opt/lavapipe/lvp_icd.json"):
    os.environ["VK_ICD_FILENAMES"] = "/opt/lavapipe/lvp_icd.json"

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import dh_fences as F  # noqa: E402  (puts ../street-props, ../trees and the house kit on the path)
import dh_fence_fit as FF  # noqa: E402
import bpy  # noqa: E402
from PIL import Image  # noqa: E402
import dh_house_kit as K  # noqa: E402
import dh_scene as S  # noqa: E402
import fence_lods as FL  # noqa: E402

EXPORTS = os.path.join(HERE, "exports")
STYLES = ("privacy", "picket")
F_BASE = 2                                 # the ranch, as render_fences.py's lot view
REFERENCE_PX_PER_HALF_HEIGHT = 600.0       # px per metre = this / zoom (art-style.md)
LOD1_BELOW_PX = 35                         # art-style.md's switch points (#970)
LOD2_BELOW_PX = 12
ZOOM_ROAD = 54
ZOOM_FULL_MAP = 400                        # the full-map zoom-out (art-style.md, ~400)
ENLARGE = {ZOOM_ROAD: 4, ZOOM_FULL_MAP: 8}
PALETTE_COLOURS = 256
BG = K.COMMON["ground_studio"]
SAMPLES = 24
LINEUP_RES = (2400, 900)
LINEUP_SAMPLES = 48
LINEUP_GAP = 0.8                           # space between one level's posts and the next level's
LINEUP_YAW = -22
LINEUP_PITCH = 14
MARGIN = 1.02
GROUND_SIZE = 60.0
ASPECT = 3 / 4


def import_mesh(path):
    """The one mesh object of a committed export."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    assert len(new) == 1, path
    return new[0]


def level_at(height_m, zoom, shipped):
    """The level the game draws: by on-screen height (art-style.md), the panel's own levels only."""
    px = height_m * REFERENCE_PX_PER_HALF_HEIGHT / zoom
    lod = 0 if px >= LOD1_BELOW_PX else (1 if px >= LOD2_BELOW_PX else 2)
    return max([0] + [l for l in shipped if l <= lod])


def panel_path(style, lod):
    stem = FL.piece_name(style, "panel")
    return os.path.join(EXPORTS, (FL.L.lod_file_name(stem, lod) if lod else stem + FL.L.GLTF))


def protos(style, lod):
    """lay_runs' pieces: the panel at `lod` from the exports, the exempt pieces as LOD0."""
    out = {kind: import_mesh(os.path.join(EXPORTS, FL.piece_name(style, kind) + FL.L.GLTF))
           for kind in F.PIECE_KINDS if kind != "panel"}
    out["panel"] = import_mesh(panel_path(style, lod))
    return out


def lot_scene(style, lod):
    """The ranch on the starter corner lot with its five runs fenced (render_fences.py's lot)."""
    K.reset_scene()
    lot = FF.build_lot(F_BASE, True)
    ends = FF.contact_ends(FF.check(lot))
    runs = list(lot["runs"])
    lo, hi = ends["connector_low"], ends["connector_high"]
    runs[0] = (lo[0], lo[1], runs[0][2], runs[0][3])
    runs[4] = (runs[4][0], runs[4][1], hi[0], hi[1])
    fx0, fx1, _, rear = lot["P"]["fence"]
    house_ends = {(round(lo[0], 4), round(lo[1], 4)), (round(hi[0], 4), round(hi[1], 4))}
    fence, _report = F.lay_runs(runs, style, ((fx0 + fx1) / 2, rear / 2), house_ends,
                                protos=protos(style, lod), name="fence_" + style)
    K.ground_plane(GROUND_SIZE * 2, K.COMMON["grass"])
    return S.meshes(lot["objs"]) + fence


def shrink(path, enlarge=None):
    with Image.open(path) as img:
        img = img.convert("RGB")
    img.quantize(PALETTE_COLOURS).save(path, optimize=True)    # keep review/ small
    if enlarge:
        big = img.resize((img.width * enlarge, img.height * enlarge), Image.NEAREST)
        big.quantize(PALETTE_COLOURS).save(path.replace(".png", "-x%d.png" % enlarge), optimize=True)


def render_lot(style, zoom, out):
    height = F.STYLES[style]["height"]
    lod = level_at(height, zoom, FL.L.shipped_levels(EXPORTS, FL.piece_name(style, "panel")))
    objs = lot_scene(style, lod)
    path = os.path.join(out, "lod-fence-%s-zoom%d.png" % (style, zoom))
    ppm = REFERENCE_PX_PER_HALF_HEIGHT / zoom
    K.setup_render(path, bg=BG, samples=SAMPLES)
    cam = K.frame_camera(objs, margin=MARGIN)
    sc = bpy.context.scene
    sc.render.resolution_x = int(round(cam.data.ortho_scale * ppm))
    sc.render.resolution_y = int(round(cam.data.ortho_scale * ppm * ASPECT))
    K.render()
    shrink(path, ENLARGE[zoom])
    print("%s zoom %d: panel LOD%d (%.1f px tall)" % (style, zoom, lod, height * ppm))


def render_lineup(style, out):
    """LOD0, LOD1, LOD2 left to right, each panel between two line posts."""
    K.reset_scene()
    post = import_mesh(os.path.join(EXPORTS, FL.piece_name(style, "line_post") + FL.L.GLTF))
    post.hide_render = True
    objs, x = [], 0.0
    for lod in (0, 1, 2):
        panel = import_mesh(panel_path(style, lod))
        panel.location.x = x + F.NOMINAL_LEN / 2
        objs.append(panel)
        for px in (x, x + F.NOMINAL_LEN):
            o = bpy.data.objects.new("post_%d_%d" % (lod, len(objs)), post.data)
            bpy.context.scene.collection.objects.link(o)
            o.location.x = px
            objs.append(o)
        x += F.NOMINAL_LEN + LINEUP_GAP
    K.ground_plane(GROUND_SIZE, K.COMMON["grass"])
    path = os.path.join(out, "lod-fence-%s-lineup.png" % style)
    K.setup_render(path, res=LINEUP_RES, bg=BG, samples=LINEUP_SAMPLES)
    K.frame_camera(objs, margin=MARGIN, yaw=LINEUP_YAW, pitch=LINEUP_PITCH, res=LINEUP_RES)
    K.render()
    shrink(path)


def main(argv):
    out = argv[0]
    os.makedirs(out, exist_ok=True)
    for style in STYLES:
        render_lineup(style, out)
        for zoom in (ZOOM_ROAD, ZOOM_FULL_MAP):
            render_lot(style, zoom, out)


if __name__ == "__main__":
    main(sys.argv[1:])
