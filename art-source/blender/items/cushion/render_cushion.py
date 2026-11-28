"""Review renders for the cushion (#412) (EEVEE, headless; Mesa lavapipe when there is no GPU).

  python3 render_cushion.py <shot> [outdir]     shot = gamecam | closeup | compare | colours | sheet | posecheck

  gamecam    the cushion in a yard beside the approved base-1 house (level 1) and a picket fence,
             with the approved adult Golden Retriever lying on it, at the game camera (ortho,
             yaw -40, pitch 45): wide, and the same camera zoomed in on the cushion
  closeup    the cushion on its own from several angles (3/4, side with a 10 cm bar, top, front),
             plus a 3/4 view with the dog lying on it, with its size and triangle count
  sheet      render-sheet.png: the two game-camera shots and the close-ups on one page (renders
             gamecam and closeup first if their parts are missing)
  compare    compare.png: the bed (#411), the cushion and the blanket (#413) side by side at the game
             camera, same scale, read from their committed exports
  colours    colours.png: the cushion in each of the bed's ten colours, 3/4 view, labelled
  posecheck  side and front views of the lying dog on the cushion, for checking the pose

outdir defaults to out/ here (git-ignored); the committed renders are in review/. The house, fence
and dog are read from their committed exports under art-source/blender; the cushion is built by
dh_cushion.py. The dog lies in the first frame of its approved LieIdle clip. Renders are not byte-reproducible. PNGs are
re-saved with Pillow, which writes no metadata chunks.
"""
import json
import math
import os
import sys

if "VK_ICD_FILENAMES" not in os.environ and os.path.exists("/opt/lavapipe/lvp_icd.json"):
    os.environ["VK_ICD_FILENAMES"] = "/opt/lavapipe/lvp_icd.json"

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.normpath(os.path.join(HERE, "..", ".."))          # art-source/blender
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ART, "dogs", "kit"))           # the shared render helpers (read-only)
import dh_cushion as C  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402
from PIL import Image, ImageDraw, ImageFont  # noqa: E402
import dh_dog_render as R  # noqa: E402

SHOT = sys.argv[1] if len(sys.argv) > 1 else "gamecam"
OUT = os.path.abspath(sys.argv[2]) if len(sys.argv) > 2 else os.path.join(HERE, "out")
TMP = os.path.join(OUT, "_parts")
HOUSE = os.path.join(ART, "exports", "base-01-level1.glb")
DOG = os.path.join(ART, "dogs", "golden-retriever", "exports", "dog_golden_default.gltf")
FENCES = os.path.join(ART, "environment", "fences", "exports")
F1 = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
F2 = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
BG = (241, 236, 227)
INK = (40, 36, 32)
SUB = (105, 98, 90)
GAME_YAW, GAME_PITCH = -40, 45
GRASS = "#8E9E68"

# --- the yard: the cushion beside the house's front-left corner, a picket fence run behind it ---
CUSHION_AT = (-7.2, -1.2, 0.0)
CUSHION_YAW = 0.0               # long side along X, as the slab is placed today
FENCE_PANEL_LEN = 2.375         # fences/README.md: one bay, post centre to post centre
FENCE_Y = 2.2
FENCE_X0, FENCE_PANELS = -12.0, 3
ZOOM_HALF = 1.6                 # half-size of the box the zoomed game-camera shot frames

# --- the lying dog: the Golden's approved LieIdle clip (#933, merged in #953), first frame, where the
# chest, elbows, paws and hocks touch the ground. On the cushion the dog's ground is the cushion top. ---
DOG_ANIM = os.path.join(ART, "dogs", "golden-retriever", "motion", "exports", "dog_golden_anim.gltf")
LIE_CLIP = "LieIdle"
DOG_SINK = 0.03                 # the dog settles this far into the soft top

# --- the comparison: the three comfort items side by side at the game camera, same scale ---
BED = os.path.join(ART, "items", "bed", "exports", "dog_bed.gltf")
BLANKET = os.path.join(ART, "items", "blanket", "exports", "blanket_navy.glb")
COMPARE_GAP = 0.6               # metres between the items' footprints
BED_W, BLANKET_W = 1.60, 2.12   # their footprint lengths along X (bed/README.md, blanket/README.md)
BED_D, BLANKET_D = 1.15, 1.40   # and depths along Y
LABEL_GAP = 0.25                # labels sit this far in front of each footprint


def font(sz, bold=False):
    return ImageFont.truetype(F1 if bold else F2, sz)


def header(img, title, sub=None, h=96):
    out = Image.new("RGB", (img.width, img.height + h), BG)
    out.paste(img, (0, h))
    d = ImageDraw.Draw(out)
    d.text((28, 18), title, fill=INK, font=font(38, True))
    if sub:
        d.text((30, 62), sub, fill=SUB, font=font(22))
    return out


def save(img, name):
    """Save through Pillow: IHDR / IDAT / IEND only, no text or C2PA chunks."""
    p = os.path.join(OUT, name)
    img.convert("RGB").save(p, "PNG", optimize=True)
    print("wrote", p)


def scene(path, res, samples=64, floor_hex=R.FLOOR, **kw):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    R.reset()
    R.setup(path, res=res, samples=samples, **kw)
    if floor_hex:
        R.floor(80, floor_hex)


def import_gltf(path, at=(0, 0, 0), yaw=0.0):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for r in (o for o in new if o.parent is None):
        r.rotation_mode = "XYZ"           # the glTF importer leaves nodes in quaternion mode
        r.location = Vector(r.location) + Vector(at)
        r.rotation_euler.z += math.radians(yaw)
    bpy.context.view_layer.update()
    return new


def cushion(at=CUSHION_AT, yaw=CUSHION_YAW, colour=None, name=C.NAME):
    """The cushion, in the default colour or a named palette colour (the fabric is tinted only)."""
    ob = C.build(name)
    if colour:
        for k, m in enumerate(ob.data.materials):
            if m.name.startswith("DH_Item_cushion_" + C.TINT_SLOT):
                m = m.copy()
                col = R.hex_lin(C.colour(colour))
                m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = col
                m.diffuse_color = col
                ob.data.materials[k] = m
    ob.location = at
    ob.rotation_euler = (0, 0, math.radians(yaw))
    bpy.context.view_layer.update()
    return ob


def stats():
    p = os.path.join(HERE, "exports", "cushion_stats.json")
    return json.load(open(p)) if os.path.exists(p) else None


# ---------------------------------------------------------------------------
# The lying dog
# ---------------------------------------------------------------------------
def lying_dog(top_z, at, yaw):
    """The Golden in the first frame of its LieIdle clip, lying on a surface at height top_z."""
    objs = import_gltf(DOG_ANIM)
    arm = next(o for o in objs if o.type == "ARMATURE")
    act = bpy.data.actions[LIE_CLIP]
    arm.animation_data.action = act
    arm.animation_data.action_slot = act.slots[0]
    bpy.context.scene.frame_set(int(act.frame_range[0]))
    for o in objs:
        if o.parent is None:
            o.rotation_mode = "XYZ"
            o.location = (at[0], at[1], at[2] + top_z - DOG_SINK)
            o.rotation_euler = (0, 0, math.radians(yaw))
    bpy.context.view_layer.update()
    return [o for o in objs if o.type == "MESH"]


def dog_on_cushion(at=CUSHION_AT, yaw=CUSHION_YAW):
    """The dog lies along the cushion's long side (the cushion's X), head toward -X."""
    return lying_dog(C.rest_top(), at, yaw - 90)


# ---------------------------------------------------------------------------
def yard():
    objs = [o for o in import_gltf(HOUSE) if o.type == "MESH"]
    for i in range(FENCE_PANELS):
        x = FENCE_X0 + i * FENCE_PANEL_LEN
        objs += [o for o in import_gltf(os.path.join(FENCES, "fence_picket_panel.gltf"), at=(x, FENCE_Y, 0))
                 if o.type == "MESH"]
        objs += [o for o in import_gltf(os.path.join(FENCES, "fence_picket_line_post.gltf"),
                                        at=(x - FENCE_PANEL_LEN / 2, FENCE_Y, 0)) if o.type == "MESH"]
    objs += [o for o in import_gltf(os.path.join(FENCES, "fence_picket_end_post.gltf"),
                                    at=(FENCE_X0 + (FENCE_PANELS - 0.5) * FENCE_PANEL_LEN, FENCE_Y, 0))
             if o.type == "MESH"]
    return objs


def gamecam():
    shots = []
    for tag, res, close in (("wide", (1500, 1100), False), ("close", (1500, 1000), True)):
        path = os.path.join(TMP, "game_%s.png" % tag)
        scene(path, res, samples=48, floor_hex=GRASS)
        house = yard()
        cu = cushion()
        dog = dog_on_cushion()
        if close:
            cx, cy = CUSHION_AT[0], CUSHION_AT[1]
            frame = [R.box_object((cx - ZOOM_HALF, cy - ZOOM_HALF, 0), (cx + ZOOM_HALF, cy + ZOOM_HALF, 1.0))]
        else:
            frame = house + [cu] + dog
        R.camera(frame, GAME_YAW, GAME_PITCH, res, margin=1.06 if not close else 1.0)
        R.render()
        shots.append(Image.open(path).convert("RGB"))
    W = 1600
    wide, close = [s.resize((W, int(s.height * W / s.width)), Image.LANCZOS) for s in shots]
    sheet = Image.new("RGB", (W, wide.height + close.height + 60), BG)
    sheet.paste(wide, (0, 0))
    d = ImageDraw.Draw(sheet)
    d.text((20, wide.height + 14), "Same camera, zoomed in on the cushion", fill=INK, font=font(21, True))
    sheet.paste(close, (0, wide.height + 60))
    st = stats()
    sub = ("%.2f x %.2f m (the bed's 1.60 x 1.15 footprint), %d triangles; default colour %s; the adult Golden lying on it (LieIdle)"
           % (st["size_xyz_m"][0], st["size_xyz_m"][1], st["tris"]["total"], C.palette()[1])) if st else None
    save(header(sheet, "Cushion in a yard at the game camera (ortho, yaw -40, pitch 45)", sub), "gamecam.png")


CLOSE_VIEWS = (   # (label, yaw, pitch, res, paste at, with dog)
    ("3/4", -40, 30, (1000, 640), (0, 0), False),
    ("Side (long edge)", 0, 0, (600, 320), (1000, 0), False),
    ("Top", 0, 89.9, (600, 320), (1000, 320), False),
    ("End", -90, 0, (500, 360), (0, 640), False),
    ("With the adult Golden lying on it", -40, 30, (1100, 600), (500, 640), True),
)
SLAB_VIEW = ("Today's graybox slab, 1.4 x 1.0 x 0.35 m, for comparison", -40, 30, (500, 240), (0, 1000))
SLAB_SIZE = (1.4, 1.0, 0.35)    # DecorationView's cube scale (X, Z, Y in Unity)
SLAB_HEX = "#FF6F61"            # DecorationView's cushion colour


def closeup():
    st = stats()
    W, H = 1600, 1240
    sheet = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(sheet)
    for i, (name, yaw, pitch, res, (x, y), with_dog) in enumerate(CLOSE_VIEWS):
        path = os.path.join(TMP, "close_%d.png" % i)
        scene(path, res, samples=48)
        cu = cushion(at=(0, 0, 0))
        objs = [cu] + (dog_on_cushion(at=(0, 0, 0)) if with_dog else [])
        cam = R.camera(objs, yaw, pitch, res, margin=1.15)
        R.render()
        im = Image.open(path).convert("RGB")
        if name.startswith("Side"):
            di = ImageDraw.Draw(im)
            ppm = res[0] / cam.data.ortho_scale * 0.1
            x0, y0 = res[0] - 30 - ppm, res[1] - 26
            di.rectangle((x0, y0, x0 + ppm, y0 + 8), fill=INK)
            di.text((x0 - 14, y0 - 28), "10 cm", fill=INK, font=font(20, True))
        sheet.paste(im, (x, y))
        d.text((x + 16, y + 10), name, fill=INK, font=font(26, True))
    name, yaw, pitch, res, (x, y) = SLAB_VIEW
    path = os.path.join(TMP, "close_slab.png")
    scene(path, res, samples=48)
    sx, sy, sz = SLAB_SIZE
    slab = R.box_object((-sx / 2, -sy / 2, 0), (sx / 2, sy / 2, sz))
    slab.hide_render = False
    bpy.context.view_layer.objects.active = slab
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.convex_hull()
    bpy.ops.object.mode_set(mode="OBJECT")
    slab.data.materials.append(C.K.material("slab", SLAB_HEX))
    R.camera([slab], yaw, pitch, res, margin=1.3)
    R.render()
    sheet.paste(Image.open(path).convert("RGB"), (x, y))
    d.text((x + 16, y + 8), name, fill=INK, font=font(20, True))
    sub = ("%d triangles (fabric %d, piping %d, buttons %d); %.3f x %.3f x %.3f m; rest top %.2f m; in %s"
           % (st["tris"]["total"], st["tris"]["fabric"], st["tris"]["piping"], st["tris"]["button"],
              *st["size_xyz_m"], st["rest_top_m"], C.palette()[1])) if st else None
    save(header(sheet, "Cushion close-up: a puffy tufted floor cushion", sub), "closeup.png")


def sheet():
    if not os.path.exists(os.path.join(OUT, "gamecam.png")):
        gamecam()
    if not os.path.exists(os.path.join(OUT, "closeup.png")):
        closeup()
    wide = Image.open(os.path.join(TMP, "game_wide.png")).convert("RGB")
    close = Image.open(os.path.join(TMP, "game_close.png")).convert("RGB")
    cl = Image.open(os.path.join(OUT, "closeup.png")).convert("RGB")
    W, half = 1600, 800
    wide = wide.resize((half, int(wide.height * half / wide.width)), Image.LANCZOS)
    close = close.resize((half, int(close.height * half / close.width)), Image.LANCZOS)
    top_h = max(wide.height, close.height) + 44
    cl = cl.resize((W, int(cl.height * W / cl.width)), Image.LANCZOS)
    if not os.path.exists(os.path.join(OUT, "compare.png")):
        compare()
    cmp_ = Image.open(os.path.join(TMP, "compare.png")).convert("RGB")
    cmp_ = cmp_.resize((W, int(cmp_.height * W / cmp_.width)), Image.LANCZOS)
    cmp_h = cmp_.height + 44
    if not os.path.exists(os.path.join(OUT, "colours.png")):
        colours()
    col = Image.open(os.path.join(TMP, "colours.png")).convert("RGB")
    col = col.resize((W, int(col.height * W / col.width)), Image.LANCZOS)
    col_h = col.height + 44
    page = Image.new("RGB", (W, top_h + cmp_h + col_h + cl.height), BG)
    d = ImageDraw.Draw(page)
    page.paste(wide, (0, 44))
    page.paste(close, (half, 44))
    d.text((16, 10), "Game camera: in the yard", fill=INK, font=font(24, True))
    d.text((half + 16, 10), "Game camera: zoomed in", fill=INK, font=font(24, True))
    d.text((16, top_h + 10), "Game camera, same scale: the bed (#411), the cushion and the blanket (#413)",
           fill=INK, font=font(24, True))
    page.paste(cmp_, (0, top_h + 44))
    d.text((16, top_h + cmp_h + 10), "The ten colours (the bed's palette; one picked at random per delivered cushion)",
           fill=INK, font=font(24, True))
    page.paste(col, (0, top_h + cmp_h + 44))
    page.paste(cl, (0, top_h + cmp_h + col_h))
    st = stats()
    sub = ("%.2f x %.2f x %.2f m inside the bed's 1.60 x 1.15 m footprint; %d triangles of the 6,000 backstop (#799); "
           "the dog lies on a %.2f m high top" % (*st["size_xyz_m"], st["tris"]["total"], st["rest_top_m"])) \
        if st else None
    save(header(page, "Cushion (#412): review sheet", sub), "render-sheet.png")


COLOUR_TILE = (320, 230)
COLOUR_COLS = 5


def colours():
    """All ten palette colours, 3/4 view like the close-up, labelled."""
    cols, default = C.palette()
    tw, th = COLOUR_TILE
    rows = -(-len(cols) // COLOUR_COLS)
    page = Image.new("RGB", (tw * COLOUR_COLS, th * rows), BG)
    d = ImageDraw.Draw(page)
    for i, c in enumerate(cols):
        path = os.path.join(TMP, "colour_%d.png" % i)
        scene(path, (tw, th), samples=32)
        ob = cushion(at=(0, 0, 0), colour=c["name"])
        R.camera([ob], -40, 30, (tw, th), margin=1.2)
        R.render()
        x, y = (i % COLOUR_COLS) * tw, (i // COLOUR_COLS) * th
        page.paste(Image.open(path).convert("RGB"), (x, y))
        label = c["name"] + (" (default)" if c["name"] == default else "")
        d.rectangle((x + 10, y + 10, x + 28, y + 28), fill=c["fabric"], outline=INK)
        d.text((x + 36, y + 8), label, fill=INK, font=font(18, True))
        d.text((x + 36, y + 32), c["fabric"], fill=SUB, font=font(15))
    page.save(os.path.join(TMP, "colours.png"), "PNG")
    save(header(page, "Cushion colours: the bed's ten cover colours",
                "Fabric tinted (glTF baseColorFactor of DH_Item_cushion_fabric); piping and buttons stay cream %s"
                % C.TRIM), "colours.png")


def compare():
    """The three comfort items in a row along X at the game camera, same scale, labelled."""
    from bpy_extras.object_utils import world_to_camera_view
    res = (1600, 620)
    path = os.path.join(TMP, "compare.png")
    scene(path, res, samples=48, floor_hex=GRASS)
    cw = 2 * (C.SEAM_HALF_X + C.PIPING_R)
    xs = [0.0]
    for w0, w1 in ((BED_W, cw), (cw, BLANKET_W)):
        xs.append(xs[-1] + w0 / 2 + COMPARE_GAP + w1 / 2)
    xs = [x - xs[1] for x in xs]                     # the cushion in the middle
    objs = [o for o in import_gltf(BED, at=(xs[0], 0, 0)) if o.type == "MESH"]
    objs += [cushion(at=(xs[1], 0, 0))]
    objs += [o for o in import_gltf(BLANKET, at=(xs[2], 0, 0)) if o.type == "MESH"]
    cam = R.camera(objs, GAME_YAW, GAME_PITCH, res, margin=1.12)
    R.render()
    im = Image.open(path).convert("RGB")
    d = ImageDraw.Draw(im)
    st = stats()
    cd = 2 * (C.SEAM_HALF_Y + C.PIPING_R)
    labels = ("Bed %.2f x %.2f" % (BED_W, BED_D), "Cushion %.2f x %.2f" % tuple(st["size_xyz_m"][:2]),
              "Blanket %.2f x %.2f" % (BLANKET_W, BLANKET_D))
    for x, depth, label in zip(xs, (BED_D, cd, BLANKET_D), labels):
        p = world_to_camera_view(bpy.context.scene, cam, Vector((x, -(depth / 2 + LABEL_GAP), 0)))
        px, py = p.x * res[0], (1 - p.y) * res[1]
        tw = d.textlength(label, font=font(24, True))
        d.text((px - tw / 2, py + 8), label, fill=INK, font=font(24, True))
    im.save(path, "PNG")
    save(header(im, "Bed, cushion and blanket at the game camera, same scale",
                "Read from the committed bed (#411) and blanket (#413, navy) exports; the cushion from dh_cushion.py"),
         "compare.png")


def posecheck():
    ims = []
    for i, (yaw, pitch) in enumerate(((90, 0), (0, 0), (-40, 30))):
        path = os.path.join(TMP, "pose_%d.png" % i)
        scene(path, (800, 500), samples=16)
        cu = cushion(at=(0, 0, 0))
        dog = dog_on_cushion(at=(0, 0, 0))
        R.camera([cu] + dog, yaw, pitch, (800, 500), margin=1.1)
        R.render()
        ims.append(Image.open(path).convert("RGB"))
    page = Image.new("RGB", (800, 1500), BG)
    for i, im in enumerate(ims):
        page.paste(im, (0, 500 * i))
    save(page, "posecheck.png")


if __name__ == "__main__":
    os.makedirs(TMP, exist_ok=True)
    {"gamecam": gamecam, "closeup": closeup, "compare": compare, "colours": colours, "sheet": sheet,
     "posecheck": posecheck}[SHOT]()
