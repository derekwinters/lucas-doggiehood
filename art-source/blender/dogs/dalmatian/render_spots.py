"""Dalmatian-only extra: the spots close up (left, right, top and 3/4 rear on the full model, and the
left side of the LOD1), so the fixed layout can be checked on both sides and on the LOD.

  python3 art-source/blender/dogs/dalmatian/render_spots.py [out_dir]

out_dir defaults to this folder's out/. Each tile frames the standing dog (rest pose, default coat)
with the same orthographic camera as its pair, so the full model's and the LOD's left sides line up
spot for spot. One process, 5 renders.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
KIT = os.path.join(os.path.dirname(HERE), "kit")
sys.path.insert(0, KIT)
OUT_ARG = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "out")
sys.argv = [sys.argv[0], HERE, OUT_ARG]
os.environ["DH_BREED"] = HERE
import render_dog as RDG  # noqa: E402  (chooses this breed from argv, sets up lavapipe)
from PIL import Image, ImageDraw  # noqa: E402

R, D = RDG.R, RDG.D
OUT = RDG.OUT
TMP = RDG.TMP
BOX = ((-0.36, -0.95, 0.0), (0.36, 1.12, 1.62))
RES = (900, 640)
# (label, LOD?, yaw, pitch)
TILES = [("Left side", False, -90, 4), ("Right side", False, 90, 4), ("LOD1, left side (512 atlas)", True, -90, 4),
         ("Top", False, -90, 89), ("3/4 rear", False, -145, 22)]


def tile(i, lod, yaw, pitch):
    path = os.path.join(TMP, "spots_%d.png" % i)
    RDG.scene(path, RES, samples=64)
    RDG.dog(lod=lod)
    R.camera([R.box_object(*BOX)], yaw, pitch, RES, ortho=True, margin=1.04)
    R.render()
    return Image.open(path).convert("RGB")


def main():
    head_h = 46
    ims = [tile(i, lod, yaw, pitch) for i, (_, lod, yaw, pitch) in enumerate(TILES)]
    cols = 3
    rows = (len(ims) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * RES[0], rows * (RES[1] + head_h)), RDG.BG)
    d = ImageDraw.Draw(sheet)
    for i, ((name, _, _, _), im) in enumerate(zip(TILES, ims)):
        x, y = (i % cols) * RES[0], (i // cols) * (RES[1] + head_h)
        sheet.paste(im, (x, y + head_h))
        d.text((x + 16, y + 10), name, fill=RDG.INK, font=RDG.font(24, True))
    n = len(D.B.FUR_SPOTS["spots"])
    sheet = RDG.header(sheet, "Spots - close up",
                       "One fixed layout of %d spots (FUR_SPOTS), baked into the coat texture: the same on every "
                       "Dalmatian and on the LOD1. Ears black to the tip." % n)
    sheet.save(os.path.join(OUT, "spots.png"))
    print("rendered spots")


if __name__ == "__main__":
    main()
