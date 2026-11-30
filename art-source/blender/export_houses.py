"""Export the approved concept house models as .glb files.

    python3 art-source/blender/export_houses.py art-source/blender/exports

Needs headless Blender as a Python module (`pip install bpy==5.3.0`).

For each base house N (1-10), in that base's RENDER_SCHEME:
  base-NN-framing.glb   the framing version of the base alone
  base-NN-level1.glb    the finished base
  base-NN-level2.glb    + the garage (#780, #817)
  base-NN-level3.glb    + the deck
  base-NN-level4.glb    + the patio (behind the garage)
  driveway-base-NN.glb  the decorative driveway on its own (base-local
                        coordinates, same pivot as the house)
and the upgrade pieces on their own, with their default DIMS, in base 1's
scheme (Sage Cottage):
  piece-garage.glb, piece-deck.glb, piece-patio.glb
  piece-addition.glb    the superseded concept addition, kept for comparison
                        (dh_scene still derives each garage's roof pitch from it)
and each piece fitted to each base (#775; the garage's roof and the deck's stairs are
solved per base), in the base's own scheme, on the piece's own pivot:
  piece-garage-base-NN.glb, piece-deck-base-NN.glb, piece-patio-base-NN.glb

Every part is checked before it is written (export_rules.part_problems: unapplied
transforms, missing ATTACH_* empties, naming); a failure exits non-zero. Triangle
counts are not checked.

Roofs: the embedded roof image is the tinted copy for the base's scheme
(textures/roof_<style>_<HEX>.png), wired straight into the glTF base colour
with no baseColorFactor, so every roof carries exactly one tint and viewers
show it as rendered in Blender.
"""

import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy  # noqa: E402,F401
import dh_house_kit as K  # noqa: E402
import dh_scene as S  # noqa: E402
import piece_addition  # noqa: E402
import piece_garage  # noqa: E402
import piece_deck  # noqa: E402
import piece_patio  # noqa: E402
import export_rules as R  # noqa: E402

BASE_COUNT = R.BASE_COUNT
LEVELS = (1, 2, 3, 4)
PIECE_SCHEME = "Sage Cottage"


def describe(objects):
    """The exported objects and their children as the plain dicts export_rules checks."""
    seen, out = set(), []
    for o in objects:
        for x in [o] + list(o.children):
            if x.name in seen:
                continue
            seen.add(x.name)
            out.append({"name": x.name, "type": x.type, "scale": tuple(x.scale),
                        "rotation": tuple(x.rotation_euler)})
    return out


def write(path, objects, written):
    """Check the part, then export it. A failed check raises before anything is written."""
    R.assert_part_ok(os.path.basename(path), describe(objects))
    K.export_glb(path, objects)
    written.append(path)


def main(out_dir):
    os.makedirs(out_dir, exist_ok=True)
    written = []
    for n in range(1, BASE_COUNT + 1):
        base = importlib.import_module("base_house_%d" % n)
        pal = K.scheme_palette(base.RENDER_SCHEME)
        K.reset_scene()
        ob, _ = base.build("framing", palette=pal)
        path = os.path.join(out_dir, "base-%02d-framing.glb" % n)
        write(path, [ob], written)
        for lv in LEVELS:
            K.reset_scene()
            objs = S.build_level(base, pal, lv)
            path = os.path.join(out_dir, "base-%02d-level%d.glb" % (n, lv))
            write(path, S.meshes(objs), written)
        K.reset_scene()
        dw, _ = S.driveway(base, palette=pal)
        path = os.path.join(out_dir, "driveway-base-%02d.glb" % n)
        write(path, [dw], written)
        add_d, deck_d, patio_d = S.fit_pieces(base)
        for nm, mod, dims in (("garage", piece_garage, add_d), ("deck", piece_deck, deck_d),
                              ("patio", piece_patio, patio_d)):
            K.reset_scene()
            ob = mod.build(pal, d=dims, name="piece_%s" % nm)
            if isinstance(ob, tuple):
                ob = ob[0]
            path = os.path.join(out_dir, "piece-%s-base-%02d.glb" % (nm, n))
            write(path, [ob], written)
    pal = K.scheme_palette(PIECE_SCHEME)
    for nm, mod in (("garage", piece_garage), ("addition", piece_addition),
                    ("deck", piece_deck), ("patio", piece_patio)):
        K.reset_scene()
        ob = mod.build(pal, name="piece_%s" % nm)
        if isinstance(ob, tuple):
            ob = ob[0]
        path = os.path.join(out_dir, "piece-%s.glb" % nm)
        write(path, [ob], written)
    print("exported %d files" % len(written))


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    main(sys.argv[1])
