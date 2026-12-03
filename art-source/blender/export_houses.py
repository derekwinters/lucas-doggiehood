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

and, for every one of those except the driveways (flat ground, #972 as #974), a LOD1
and a LOD2 beside it (#972): NAME-lod1.glb and NAME-lod2.glb, built by the same scripts
inside K.level_of_detail(), each with its greyscale detail map baked from LOD0 (dh_lod.py).

Every part is checked before it is written (export_rules.part_problems: unapplied
transforms, missing ATTACH_* empties, naming); a failure exits non-zero. LOD0 triangle
counts are not checked; every LOD1/LOD2 is checked against its ceiling, LOD0's pivot and
footprint and the slot-material rule (lod_checks.py), and a failure exits non-zero.
Writing into art-source/blender/exports also records the triangles per level in
bases_stats.json ("lod_tris" per base, "pieces_lod_tris" for the default-size pieces).

Roofs: the embedded roof image is the tinted copy for the base's scheme
(textures/roof_<style>_<HEX>.png), wired straight into the glTF base colour
with no baseColorFactor, so every roof carries exactly one tint and viewers
show it as rendered in Blender.
"""

import importlib
import json
import os
import sys
import tempfile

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
import dh_lod as D  # noqa: E402
import lod_checks as L  # noqa: E402

EXPORTS_DIR = os.path.join(HERE, "exports")
SCHEMES_PATH = os.path.join(HERE, "colour-schemes.json")

BASE_COUNT = R.BASE_COUNT
LEVELS = (1, 2, 3, 4)
PIECE_SCHEME = "Sage Cottage"
STATS_PATH = os.path.join(HERE, "bases_stats.json")
LOD_TRIS_KEY = "lod_tris"
PIECES_LOD_TRIS_KEY = "pieces_lod_tris"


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


def write_with_lods(path, make, palette, written, tmp_dir):
    """Export a part at LOD0 and at LOD1/LOD2 (#972): make() builds the part's objects in a
    fresh scene at the current level. Each simpler level gets its detail map baked from LOD0,
    then every level is checked (lod_checks); a failure raises. Returns the triangles per
    level as {"lod0": .., "lod1": .., "lod2": ..}."""
    K.reset_scene()
    objs = make()
    write(path, objs, written)
    lod0 = D.lod0_surfaces(objs, palette)
    palettes = D.scheme_palettes(lod0)
    name = os.path.basename(path)
    for lod in L.LEVELS:
        with K.level_of_detail(lod):
            K.reset_scene()
            objs = make()
        png = os.path.join(tmp_dir, "%s-detail.png" % L.lod_file_name(name, lod)[:-len(".glb")])
        D.bake(objs, lod0, lod, png, palettes)
        write(os.path.join(os.path.dirname(path), L.lod_file_name(name, lod)), objs, written)
    problems = L.export_problems(os.path.dirname(path), name, R.load_colour_schemes(SCHEMES_PATH))
    if problems:
        raise R.CheckFailed("%s failed %d level check(s):\n  %s"
                            % (name, len(problems), "\n  ".join(problems)))
    tris = [L.glb_summary(path)["tris"]] + [
        L.glb_summary(os.path.join(os.path.dirname(path), L.lod_file_name(name, lod)))["tris"]
        for lod in L.LEVELS]
    return {"lod%d" % i: t for i, t in enumerate(tris)}


def _first(ob):
    return ob[0] if isinstance(ob, tuple) else ob


def write_lod_stats(per_base, pieces):
    """Record triangles per level in bases_stats.json, keeping everything else in it."""
    with open(STATS_PATH) as f:
        stats = json.load(f)
    for n, levels in per_base.items():
        stats[str(n)][LOD_TRIS_KEY] = levels
    stats[PIECES_LOD_TRIS_KEY] = pieces
    with open(STATS_PATH, "w") as f:
        json.dump(stats, f, indent=1, default=str)


def main(out_dir):
    os.makedirs(out_dir, exist_ok=True)
    written = []
    per_base, pieces = {}, {}
    with tempfile.TemporaryDirectory() as tmp:
        for n in range(1, BASE_COUNT + 1):
            base = importlib.import_module("base_house_%d" % n)
            pal = K.scheme_palette(base.RENDER_SCHEME)
            levels = per_base[n] = {}
            path = os.path.join(out_dir, "base-%02d-framing.glb" % n)
            levels["framing"] = write_with_lods(
                path, lambda: [base.build("framing", palette=pal)[0]], pal, written, tmp)
            for lv in LEVELS:
                path = os.path.join(out_dir, "base-%02d-level%d.glb" % (n, lv))
                levels["level%d" % lv] = write_with_lods(
                    path, lambda: S.meshes(S.build_level(base, pal, lv)), pal, written, tmp)
            K.reset_scene()
            dw, _ = S.driveway(base, palette=pal)
            path = os.path.join(out_dir, "driveway-base-%02d.glb" % n)
            write(path, [dw], written)       # flat ground: no levels (#972, as #974)
            add_d, deck_d, patio_d = S.fit_pieces(base)
            for nm, mod, dims in (("garage", piece_garage, add_d), ("deck", piece_deck, deck_d),
                                  ("patio", piece_patio, patio_d)):
                path = os.path.join(out_dir, "piece-%s-base-%02d.glb" % (nm, n))
                levels["piece-%s" % nm] = write_with_lods(
                    path, lambda: [_first(mod.build(pal, d=dims, name="piece_%s" % nm))],
                    pal, written, tmp)
        pal = K.scheme_palette(PIECE_SCHEME)
        for nm, mod in (("garage", piece_garage), ("addition", piece_addition),
                        ("deck", piece_deck), ("patio", piece_patio)):
            path = os.path.join(out_dir, "piece-%s.glb" % nm)
            pieces["piece-%s" % nm] = write_with_lods(
                path, lambda: [_first(mod.build(pal, name="piece_%s" % nm))], pal, written, tmp)
    if os.path.abspath(out_dir) == os.path.abspath(EXPORTS_DIR):
        write_lod_stats(per_base, pieces)
    print("exported %d files" % len(written))


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    main(sys.argv[1])
