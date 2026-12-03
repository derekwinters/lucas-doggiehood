"""Review renders of the house levels of detail (#972), from the committed exports.

    python3 art-source/blender/render_lods.py OUT_DIR [--schemes "Red Farmhouse,Coastal Blue"]

For each scheme, imports every base's level-4 LOD0, LOD1 and LOD2 export, repaints them the
way the game does (each DH_<slot> material, and each derived shade, takes the scheme's colour
from colour-schemes.json, multiplying any texture: #906's roof mask or a level's detail map),
and lays them out as three streets of ten houses: LOD0 at the back, LOD1 in the middle, LOD2
in front. Each street is rendered at the game camera (orthographic, yaw -40, pitch 45) at the
real pixel size of two zooms on the 1,200-px reference screen (art-style.md, #970):
  lod-street-<scheme>-zoom54.png    600 / 54 px per metre (houses still at LOD0 in the game)
  lod-street-<scheme>-zoom400.png   600 / 400 px per metre (the full-map zoom-out), and a
                                    4x nearest-neighbour enlargement (-x4) to look at
Needs headless Blender (`pip install bpy==5.3.0`), EEVEE (Mesa software EGL without a GPU)
and Pillow.
"""

import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
from PIL import Image  # noqa: E402

import dh_house_kit as K  # noqa: E402
import export_rules as R  # noqa: E402
import lod_checks as L  # noqa: E402

EXPORTS = os.path.join(HERE, "exports")
SCHEMES_PATH = os.path.join(HERE, "colour-schemes.json")
DEFAULT_SCHEMES = ("Red Farmhouse", "Coastal Blue")
REFERENCE_PX_PER_HALF_HEIGHT = 600.0       # px per metre = this / zoom (art-style.md)
ZOOMS = (54, 400)
ENLARGE = 4
PALETTE_COLOURS = 256
SPACING_X = 20.0                           # metres between houses along a street
SPACING_Y = 26.0                           # metres between the three streets
MARGIN = 1.04
SAMPLES = 24
BG = "#DDE5DA"
GROUND = "#9DB38A"
GROUND_SIZE = 600.0


def repaint(scheme, schemes):
    """Set every DH_ material's colour from the scheme, as Unity does (#906)."""
    derived = schemes["derived"]["materials"]
    for mat in bpy.data.materials:
        if not mat.name.startswith(R.MATERIAL_PREFIX) or mat.node_tree is None:
            continue
        key = mat.name[len(R.MATERIAL_PREFIX):].split(".")[0]
        if key in derived:
            hexc = K.darken(scheme[derived[key]["slot"]], derived[key]["factor"])
        elif key in scheme and key not in R.NON_COLOUR_SLOTS:
            hexc = scheme[key]
        else:
            continue                        # glass, concrete, framing: the same in every scheme
        col = K.hex_rgba(hexc)
        bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        link = bsdf.inputs["Base Color"].links
        if link and link[0].from_node.type == "MIX":
            mix = link[0].from_node
            for sock in mix.inputs:
                if sock.type == "RGBA" and not sock.is_linked:
                    sock.default_value = col
        else:
            bsdf.inputs["Base Color"].default_value = col


def place(path, dx, dy):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        if o.parent is None:
            o.location.x += dx
            o.location.y += dy
    return [o for o in new if o.type == "MESH"]


def street_scene(scheme, schemes):
    K.reset_scene()
    meshes = []
    for row, lod in enumerate((2, 1, 0)):
        for i in range(R.BASE_COUNT):
            name = "base-%02d-level4.glb" % (i + 1)
            if lod:
                name = L.lod_file_name(name, lod)
            meshes += place(os.path.join(EXPORTS, name), i * SPACING_X, row * SPACING_Y)
    repaint(scheme, schemes)
    K.ground_plane(GROUND_SIZE, GROUND)
    return meshes


def render(meshes, zoom, path):
    ppm = REFERENCE_PX_PER_HALF_HEIGHT / zoom
    K.setup_render(path, bg=BG, samples=SAMPLES)
    cam = K.frame_camera(meshes, margin=MARGIN, res=(1600, 900))
    sc = bpy.context.scene
    width = cam.data.ortho_scale
    sc.render.resolution_x = int(round(width * ppm))
    sc.render.resolution_y = int(round(width * ppm * 9 / 16))
    K.render()


def main(argv):
    args = [a for a in argv if not a.startswith("--")]
    out = args[0]
    names = DEFAULT_SCHEMES
    if "--schemes" in argv:
        names = tuple(argv[argv.index("--schemes") + 1].split(","))
    os.makedirs(out, exist_ok=True)
    with open(SCHEMES_PATH) as f:
        schemes = json.load(f)
    for name in names:
        scheme = next(s for s in schemes["schemes"] if s["name"] == name)
        slug = "".join(c for c in name.lower().replace(" ", "-") if c.isalnum() or c == "-")
        for zoom in ZOOMS:
            meshes = street_scene(scheme, schemes)
            path = os.path.join(out, "lod-street-%s-zoom%d.png" % (slug, zoom))
            render(meshes, zoom, path)
            with Image.open(path) as img:
                img = img.convert("RGB")
            img.quantize(PALETTE_COLOURS).save(path, optimize=True)    # keep review/ small
            if zoom != ZOOMS[0]:
                big = img.resize((img.width * ENLARGE, img.height * ENLARGE), Image.NEAREST)
                big.quantize(PALETTE_COLOURS).save(path.replace(".png", "-x%d.png" % ENLARGE),
                                                   optimize=True)


if __name__ == "__main__":
    main(sys.argv[1:])
