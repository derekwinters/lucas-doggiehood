"""The one-command export's pure rules (#775): no Blender, so unit tests run anywhere.

    python3 -m unittest discover -s art-source/blender/tests

export_all.py and export_houses.py apply these to the real models:
  - house checks on each exported part: unapplied transforms, missing ATTACH_* empties and
    names that break the convention. Triangle counts are recorded elsewhere, never checked
    here (the budget check belongs to #799),
  - the list of house files copied into Assets/Art/Houses/Doggiehood/Resources/,
  - the list of road-kit files copied into Assets/Art/World/roads/Resources/ (#809),
  - the list of fence files copied into Assets/Art/World/fences/Resources/ (#813),
  - the list of paving files copied into Assets/Art/World/paving/Resources/ (#810),
  - the list of street-prop files copied into Assets/Art/World/street-props/Resources/ (#812),
  - the list of ground (lawn) files copied into Assets/Art/World/ground/Resources/ (#808),
  - the list of each dog breed's files copied into Assets/Art/Dogs/<breed>/Resources/<breed>/ (#922),
  - the plan of export and review-render steps the single command runs,
  - the material names a house or piece export may use (#906): DH_<slot> for a colour-scheme
    slot, DH_<shade> for a derived shade listed in colour-schemes.json, or one of the
    scheme-independent FIXED_MATERIALS. Unity repaints the first two from the house's scheme.

Objects are described as plain dicts: {"name", "type" ("MESH" | "EMPTY"), "scale", "rotation"}.
"""

import json
import os
import re
import shutil
import subprocess
import sys

BASE_COUNT = 10
FITTED_PIECES = ("garage", "deck", "patio")
HOUSE_DEST = "Assets/Art/Houses/Doggiehood/Resources"
EXPORTS_DIR = "art-source/blender/exports"
REVIEW_SUBDIRS = ("houses", "trees", "street-props")

# The road kit (#802, look A; #809): one model per road tile type, copied with its shared
# textures so each .gltf's ../textures/ URIs still resolve under Assets.
ROAD_SRC = "art-source/blender/environment/roads"
ROAD_DEST = "Assets/Art/World/roads/Resources"
ROAD_LOOK = "a"
ROAD_TYPES = ("FourWay", "StraightNS", "StraightEW", "TurnNE", "TurnNW", "TurnSE", "TurnSW",
              "TeeNorth", "TeeSouth", "TeeEast", "TeeWest",
              "CulDeSacNorth", "CulDeSacSouth", "CulDeSacEast", "CulDeSacWest")
ROAD_TEXTURES = ("asphalt_fresh_color.png", "asphalt_fresh_normal.png",
                 "road_markings_clean_color.png", "road_markings_clean_normal.png")
UNITY_META = ".meta"

# The approved backyard fences (#806/#830, style D #986), #813: each style's in-use pieces (the
# gate leaf is reference only) and the privacy and picket panels' LOD1/LOD2 (#1033), copied with
# the textures they point at so each .gltf's ../textures/ URIs still resolve under Assets.
# Loaded by name (Core: FenceStyles). Stats and review renders stay in art-source.
FENCE_SRC = "art-source/blender/environment/fences"
FENCE_DEST = "Assets/Art/World/fences/Resources"
FENCE_STYLES = ("privacy", "picket", "splitrail", "chainlink")
FENCE_KINDS = ("panel", "line_post", "corner_post", "end_post")
FENCE_PANEL_LEVEL_STYLES = ("privacy", "picket")
FENCE_LEVELS = ("_lod1", "_lod2")
FENCE_TEXTURES = tuple("fence_%s_%s.png" % (t, m)
                       for t in ("cedar", "paintwood", "rail", "wire", "chainlink", "metal")
                       for m in ("color", "normal"))

# The approved paving (#803, P1 #851), #810: every P1 export (each road tile type's sample
# sidewalk and the starter lot; all carry the one concrete material the game draws its Core-laid
# slabs with) and the P1 concrete textures, side by side so the ../textures/ URIs resolve. P2/P3
# and their textures are reference only. Stats, the layout dump and the renders stay in art-source.
PAVING_SRC = "art-source/blender/environment/paving"
PAVING_DEST = "Assets/Art/World/paving/Resources"
PAVING_OPTION = "p1"
PAVING_TEXTURES = ("paving_concrete_classic_color.png", "paving_concrete_classic_normal.png")

# The approved lawn (#801, look C, edge set 1), #808: the game builds each tile's lawn from Core
# at run time, so the one sample tile export goes in only for its lawn material (the 8-cell
# atlas, colour and normal); the lawn shader also samples the macro tint, which the export does
# not reference. The render-only concrete, the stats and the renders stay in art-source.
GROUND_SRC = "art-source/blender/environment/ground"
GROUND_DEST = "Assets/Art/World/ground/Resources"
GROUND_EXPORT = "ground_c_tile_rec"
GROUND_TEXTURES = ("lawn_c_cells8_color.png", "lawn_c_cells8_normal.png", "ground_macro.png")

# The six in-use street props (#797/#805), #812: each LOD0 plus the lamp's and hydrant's levels
# (#1030, for #975), with the shared textures they point at so each .gltf's ../textures/ URIs
# resolve under Assets. Loaded by name (Core: StreetPropModels). The other 20 props are reference
# only; stats and renders stay in art-source.
STREET_PROP_SRC = "art-source/blender/environment/street-props"
STREET_PROP_DEST = "Assets/Art/World/street-props/Resources"
STREET_PROP_MODELS = ("stop_sign", "lamp_post_lantern", "lamp_post_lantern_lod1", "lamp_post_lantern_lod2",
                      "mailbox", "fire_hydrant", "fire_hydrant_lod1", "bench_park", "newspaper_box")
STREET_PROP_TEXTURES = tuple("prop_%s_%s.png" % (t, m)
                             for t in ("paint", "galv", "labels", "wood") for m in ("color", "normal"))

# Colour schemes (#906): the data Unity repaints house materials from, and its Resources copy.
COLOUR_SCHEMES_PATH = "art-source/blender/colour-schemes.json"
COLOUR_SCHEMES_DEST = HOUSE_DEST + "/colour-schemes.json"
MATERIAL_PREFIX = "DH_"
# Slots that are not a colour: the roof style picks the roof's look, not a material.
NON_COLOUR_SLOTS = ("roof_style",)
# House surfaces that are the same in every scheme, so Unity never repaints them.
FIXED_MATERIALS = ("glass", "concrete", "metal", "leaf", "stone", "stone_c",
                   "framing", "framing_dark", "subfloor")

TRANSFORM_TOLERANCE = 1e-6
IDENTITY_SCALE = 1.0
ZERO_ROTATION = 0.0

ATTACH_NAMES = ("ATTACH_ADDITION", "ATTACH_DECK", "ATTACH_PATIO")
# Attach empties a part must carry, by its object-name pattern.
REQUIRED_ATTACH = (
    (re.compile(r"^base_house_\d+_(finished|framing)$"), ("ATTACH_ADDITION", "ATTACH_DECK")),
    (re.compile(r"^piece_(garage|addition)$"), ("ATTACH_PATIO",)),
)
BASE_OBJECT = re.compile(r"^base_house_(\d+)_(finished|framing)$")
OTHER_OBJECT = re.compile(r"^(piece_(garage|deck|patio|addition)|driveway)$")
BASE_FILE = re.compile(r"^base-(\d{2})-(framing|level[1-4])\.glb$")
DRIVEWAY_FILE = re.compile(r"^driveway-base-(\d{2})\.glb$")
PIECE_FILE = re.compile(r"^piece-(garage|deck|patio|addition)\.glb$")
FITTED_FILE = re.compile(r"^piece-(garage|deck|patio)-base-(\d{2})\.glb$")


def load_colour_schemes(path):
    with open(path) as f:
        return json.load(f)


def colour_slots(schemes):
    return [s for s in schemes["slots"] if s not in NON_COLOUR_SLOTS]


def material_problems(names, schemes):
    """Every material name that is not DH_<colour slot | derived shade | fixed material>."""
    allowed = set(colour_slots(schemes)) | set(schemes["derived"]["materials"]) | set(FIXED_MATERIALS)
    out = []
    for name in names:
        if not (name.startswith(MATERIAL_PREFIX) and name[len(MATERIAL_PREFIX):] in allowed):
            out.append("%s: not %s<scheme slot, derived shade or fixed material>"
                       % (name, MATERIAL_PREFIX))
    return out


def copy_colour_schemes(src_path, dest_path):
    """Copy colour-schemes.json into Resources/ unchanged, so Unity reads the same data."""
    os.makedirs(os.path.dirname(dest_path), exist_ok=True)
    shutil.copyfile(src_path, dest_path)


class CheckFailed(Exception):
    """A check, copy or step failed. The message lists every problem."""


def _base_number_ok(text):
    return 1 <= int(text) <= BASE_COUNT


LOD_FILE = re.compile(r"^(?P<lod0>.+)-lod(?P<lod>[12])\.glb$")


def valid_file_name(name):
    """A house export name; a LOD1/LOD2 file (#972) is its LOD0 name plus -lod1/-lod2, and
    driveways have no levels."""
    m = LOD_FILE.match(name)
    if m:
        lod0 = m.group("lod0") + ".glb"
        return not (DRIVEWAY_FILE.match(lod0) or LOD_FILE.match(lod0)) and valid_file_name(lod0)
    for pattern, group in ((BASE_FILE, 1), (DRIVEWAY_FILE, 1), (FITTED_FILE, 2)):
        m = pattern.match(name)
        if m:
            return _base_number_ok(m.group(group))
    return bool(PIECE_FILE.match(name))


def _valid_object_name(name):
    m = BASE_OBJECT.match(name)
    if m:
        return _base_number_ok(m.group(1))
    return bool(OTHER_OBJECT.match(name))


def name_problems(objs):
    out = []
    for o in objs:
        if o["type"] == "EMPTY":
            if o["name"] not in ATTACH_NAMES:
                out.append("%s: empty is not one of %s" % (o["name"], ", ".join(ATTACH_NAMES)))
        elif not _valid_object_name(o["name"]):
            out.append("%s: name breaks the convention (base_house_<1-%d>_finished|framing, "
                       "piece_<garage|deck|patio|addition>, driveway)" % (o["name"], BASE_COUNT))
    return out


def transform_problems(objs):
    out = []
    for o in objs:
        if o["type"] != "MESH":
            continue
        if any(abs(v - IDENTITY_SCALE) > TRANSFORM_TOLERANCE for v in o["scale"]):
            out.append("%s: unapplied scale %s" % (o["name"], tuple(o["scale"])))
        if any(abs(v - ZERO_ROTATION) > TRANSFORM_TOLERANCE for v in o["rotation"]):
            out.append("%s: unapplied rotation %s" % (o["name"], tuple(o["rotation"])))
    return out


def attach_problems(objs):
    have = {o["name"] for o in objs if o["type"] == "EMPTY"}
    out = []
    for o in objs:
        if o["type"] != "MESH":
            continue
        for pattern, required in REQUIRED_ATTACH:
            if pattern.match(o["name"]):
                for need in required:
                    if need not in have:
                        out.append("%s: missing %s" % (o["name"], need))
    return out


def part_problems(objs):
    return name_problems(objs) + transform_problems(objs) + attach_problems(objs)


def assert_part_ok(label, objs):
    problems = part_problems(objs)
    if problems:
        raise CheckFailed("%s failed %d check(s):\n  %s" % (label, len(problems),
                                                           "\n  ".join(problems)))


HOUSE_LEVELS = ("", "-lod1", "-lod2")


def house_copy_list():
    """The files copied into HOUSE_DEST: each base's framing and finished model, and each
    base's fitted garage, deck and patio, each with its LOD1 and LOD2 (#972, for #975's
    LODGroups). Composites, default-size pieces, driveways and the addition stay in art-source/
    as review references."""
    stems = []
    for n in range(1, BASE_COUNT + 1):
        stems.append("base-%02d-framing" % n)
        stems.append("base-%02d-level1" % n)
        for piece in FITTED_PIECES:
            stems.append("piece-%s-base-%02d" % (piece, n))
    return ["%s%s.glb" % (stem, level) for stem in stems for level in HOUSE_LEVELS]


def copy_houses(src_dir, dest_dir):
    """Copy exactly the listed files; remove any other .glb from dest_dir. Returns the names."""
    wanted = house_copy_list()
    missing = [f for f in wanted if not os.path.isfile(os.path.join(src_dir, f))]
    if missing:
        raise CheckFailed("%d house export(s) missing from %s: %s" % (len(missing), src_dir,
                                                                     ", ".join(missing)))
    os.makedirs(dest_dir, exist_ok=True)
    for f in os.listdir(dest_dir):
        if f.endswith(".glb") and f not in wanted:
            os.remove(os.path.join(dest_dir, f))
    for f in wanted:
        shutil.copyfile(os.path.join(src_dir, f), os.path.join(dest_dir, f))
    return wanted


def road_copy_list():
    """The road files copied into ROAD_DEST, as paths relative to the set's folder: each
    type's .gltf and .bin under exports/, and the look's four textures under textures/."""
    files = []
    for t in ROAD_TYPES:
        for ext in (".gltf", ".bin"):
            files.append("exports/road_%s_%s%s" % (ROAD_LOOK, t, ext))
    files += ["textures/" + f for f in ROAD_TEXTURES]
    return files


def copy_roads(src_dir, dest_dir):
    """Copy exactly the listed road files from the set folder src_dir; remove any other file
    (except Unity .meta files) from dest_dir's exports/ and textures/. Returns the names."""
    return _copy_textured_set(src_dir, dest_dir, road_copy_list(), "road")


# The in-use textured trees (#811): maple, cherry, spruce and columnar, each large and young,
# copied with their LOD1 and LOD2 (#973, for #975's LODGroups) and only the textures they
# reference so each .gltf's ../textures/ URIs still resolve under Assets. The street tree and the
# Japanese maple stay in art-source.
TREE_SRC = "art-source/blender/environment/trees"
TREE_DEST = "Assets/Art/World/trees/Resources"
TREE_SPECIES = ("maple", "cherry", "spruce", "columnar")
TREE_SIZES = ("large", "small")
TREE_LEVELS = ("", "_lod1", "_lod2")
TREE_TEXTURES = ("bark_color.png", "bark_normal.png", "bark_cherry_color.png", "bark_cherry_normal.png",
                 "bark_spruce_color.png", "bark_spruce_normal.png", "maple_leaf_atlas.png",
                 "cherry_blossom_atlas.png", "spruce_needle_atlas.png", "column_leaf_atlas.png")


def tree_copy_list():
    """The tree files copied into TREE_DEST, as paths relative to the set's folder: each in-use
    tree's .gltf and .bin at each level under exports/, and the textures they use under textures/."""
    files = []
    for species in TREE_SPECIES:
        for size in TREE_SIZES:
            for level in TREE_LEVELS:
                for ext in (".gltf", ".bin"):
                    files.append("exports/tree-%s-%s%s%s" % (species, size, level, ext))
    files += ["textures/" + f for f in TREE_TEXTURES]
    return files


def copy_trees(src_dir, dest_dir):
    """Copy exactly the listed tree files from the set folder src_dir; remove any other file
    (except Unity .meta files) from dest_dir's exports/ and textures/. Returns the names."""
    return _copy_textured_set(src_dir, dest_dir, tree_copy_list(), "tree")


def _copy_textured_set(src_dir, dest_dir, wanted, what):
    missing = [f for f in wanted if not os.path.isfile(os.path.join(src_dir, f))]
    if missing:
        raise CheckFailed("%d %s export(s) missing from %s: %s" % (len(missing), what, src_dir,
                                                                  ", ".join(missing)))
    for sub in ("exports", "textures"):
        d = os.path.join(dest_dir, sub)
        os.makedirs(d, exist_ok=True)
        for f in os.listdir(d):
            if not f.endswith(UNITY_META) and "%s/%s" % (sub, f) not in wanted:
                os.remove(os.path.join(d, f))
    for f in wanted:
        shutil.copyfile(os.path.join(src_dir, f), os.path.join(dest_dir, f))
    return wanted


def fence_copy_list():
    """#813: the fence files copied into FENCE_DEST, as paths relative to the set's folder."""
    stems = ["fence_%s_%s" % (s, k) for s in FENCE_STYLES for k in FENCE_KINDS]
    stems += ["fence_%s_panel%s" % (s, lod) for s in FENCE_PANEL_LEVEL_STYLES for lod in FENCE_LEVELS]
    files = ["exports/%s.%s" % (stem, ext) for stem in stems for ext in ("gltf", "bin")]
    return files + ["textures/" + t for t in FENCE_TEXTURES]


def copy_fences(src_dir, dest_dir):
    """Copy exactly the listed fence files from the set folder src_dir, keeping exports/ and
    textures/ side by side; remove any other file (except Unity .meta files). Returns the names."""
    return copy_layout(src_dir, dest_dir, fence_copy_list(), "fence")


def street_prop_copy_list():
    """#812: the street-prop files copied into STREET_PROP_DEST, as paths relative to the set's folder."""
    files = ["exports/%s.%s" % (stem, ext) for stem in STREET_PROP_MODELS for ext in ("gltf", "bin")]
    return files + ["textures/" + t for t in STREET_PROP_TEXTURES]


def copy_street_props(src_dir, dest_dir):
    """Copy exactly the listed street-prop files from the set folder src_dir, keeping exports/ and
    textures/ side by side; remove any other file (except Unity .meta files). Returns the names."""
    return copy_layout(src_dir, dest_dir, street_prop_copy_list(), "street-prop")


def paving_copy_list():
    """#810: the paving files copied into PAVING_DEST, as paths relative to the set's folder.
    The game builds every slab from Core's layout, so only the starter lot's export goes in,
    for the one concrete material it carries; the per-tile sidewalk exports stay here."""
    stem = "paving_%s_lot" % PAVING_OPTION
    files = ["exports/%s.%s" % (stem, ext) for ext in ("gltf", "bin")]
    return files + ["textures/" + t for t in PAVING_TEXTURES]


def copy_paving(src_dir, dest_dir):
    """Copy exactly the listed paving files from the set folder src_dir, keeping exports/ and
    textures/ side by side; remove any other file (except Unity .meta files). Returns the names."""
    return copy_layout(src_dir, dest_dir, paving_copy_list(), "paving")


def ground_copy_list():
    """#808: the ground files copied into GROUND_DEST, as paths relative to the set's folder."""
    files = ["exports/%s.%s" % (GROUND_EXPORT, ext) for ext in ("gltf", "bin")]
    return files + ["textures/" + t for t in GROUND_TEXTURES]


def copy_ground(src_dir, dest_dir):
    """Copy exactly the listed ground files from the set folder src_dir, keeping exports/ and
    textures/ side by side; remove any other file (except Unity .meta files). Returns the names."""
    return copy_layout(src_dir, dest_dir, ground_copy_list(), "ground")


def copy_layout(src_dir, dest_dir, wanted, what):
    """Copy exactly the listed files (paths relative to src_dir) keeping their relative layout;
    remove any other file (except Unity .meta files) from dest_dir's subfolders. Returns the names."""
    missing = [f for f in wanted if not os.path.isfile(os.path.join(src_dir, f))]
    if missing:
        raise CheckFailed("%d %s export(s) missing from %s: %s" % (len(missing), what, src_dir,
                                                                  ", ".join(missing)))
    for sub in sorted({os.path.dirname(f) for f in wanted}):
        d = os.path.join(dest_dir, sub)
        os.makedirs(d, exist_ok=True)
        for f in os.listdir(d):
            path = os.path.join(d, f)
            if os.path.isfile(path) and not f.endswith(UNITY_META) and "%s/%s" % (sub, f) not in wanted:
                os.remove(path)
    for f in wanted:
        shutil.copyfile(os.path.join(src_dir, f), os.path.join(dest_dir, f))
    return list(wanted)


# The approved dog breeds (#922): kit folder -> (file stem, coats, default first). Each breed's
# models, motion clips and textures go into Assets/Art/Dogs/<folder>/Resources/<folder>/ with
# the kit's own layout (exports/, motion/exports/, textures/), so every .gltf's relative texture
# URIs still resolve. The extra <folder> level keeps Resources load paths unique: every breed's
# textures share file names.
DOG_SRC_ROOT = "art-source/blender/dogs"
DOG_DEST_ROOT = "Assets/Art/Dogs"
DOG_BREEDS = {
    "golden-retriever": ("dog_golden", ("default", "light", "dark")),
    "labrador": ("dog_labrador", ("yellow", "black", "chocolate")),
    "german-shepherd": ("dog_shepherd", ("default", "black")),
    "beagle": ("dog_beagle", ("default", "light")),
    "french-bulldog": ("dog_frenchie", ("default",)),
    "puggle": ("dog_puggle", ("default", "black", "light")),
    "chihuahua": ("dog_chihuahua", ("default", "black")),
    "frenchton": ("dog_frenchton", ("default", "dark", "light")),
    "dalmatian": ("dog_dalmatian", ("default",)),  # #936; art from #1029
}
DOG_SUBDIRS = ("exports", "motion/exports", "textures")
DOG_LEVELS = ("lod1", "lod2")


def dog_src(breed):
    return "%s/%s" % (DOG_SRC_ROOT, breed)


def dog_dest(breed):
    return "%s/%s/Resources/%s" % (DOG_DEST_ROOT, breed, breed)


def dog_copy_list(breed):
    """The files copied for one breed, relative to its kit folder: each coat's model and its
    full, LOD1 and LOD2 colour textures, the LOD1 and LOD2 models (#971, for #975's LODGroup),
    the motion clips, and the shared normal and trim textures. Review renders, stats and the fur
    masks stay in art-source."""
    stem, coats = DOG_BREEDS[breed]
    files = []
    for coat in coats:
        files += ["exports/%s_%s.gltf" % (stem, coat), "exports/%s_%s.bin" % (stem, coat),
                  "textures/dog_fur_%s_color.png" % coat]
        files += ["textures/dog_fur_%s_%s_color.png" % (level, coat) for level in DOG_LEVELS]
    for level in DOG_LEVELS:
        files += ["exports/%s_%s.gltf" % (stem, level), "exports/%s_%s.bin" % (stem, level)]
    files += ["motion/exports/%s_anim.gltf" % stem, "motion/exports/%s_anim.bin" % stem,
              "textures/dog_fur_normal.png"]
    files += ["textures/dog_fur_%s_normal.png" % level for level in DOG_LEVELS]
    files += ["textures/dog_trim_color.png"]
    return files


def copy_dog(src_dir, dest_dir, breed):
    """Copy exactly one breed's listed files from its kit folder src_dir; remove any other file
    (except Unity .meta files) from dest_dir's subfolders. Returns the names."""
    wanted = dog_copy_list(breed)
    missing = [f for f in wanted if not os.path.isfile(os.path.join(src_dir, f))]
    if missing:
        raise CheckFailed("%d %s export(s) missing from %s: %s" % (len(missing), breed, src_dir,
                                                                  ", ".join(missing)))
    for sub in DOG_SUBDIRS:
        d = os.path.join(dest_dir, sub)
        os.makedirs(d, exist_ok=True)
        for f in os.listdir(d):
            path = os.path.join(d, f)
            if os.path.isfile(path) and not f.endswith(UNITY_META) and "%s/%s" % (sub, f) not in wanted:
                os.remove(path)
    for f in wanted:
        shutil.copyfile(os.path.join(src_dir, f), os.path.join(dest_dir, f))
    return wanted


def copy_dogs(root):
    """Copy every approved breed into Assets. Returns the number of files copied."""
    return sum(len(copy_dog(os.path.join(root, dog_src(b)), os.path.join(root, dog_dest(b)), b))
               for b in DOG_BREEDS)


# The approved bug (#334, #927): one .gltf + .bin holding its mesh and WingFlap clip, loaded by
# name (Core: PestModelCatalog). Review renders and stats stay in art-source.
PEST_SRC = "art-source/blender/pests/bug/exports"
PEST_DEST = "Assets/Art/Pests/bug/Resources"


def pest_copy_list():
    """The bug and its LOD1 and LOD2 (#1032, for #975's LODGroup)."""
    return ["pest_bug%s.%s" % (level, ext) for level in ("", "_lod1", "_lod2") for ext in ("gltf", "bin")]


def copy_pests(src_dir, dest_dir):
    """Copy exactly the bug's listed files from src_dir; remove any other file (except Unity
    .meta files) from dest_dir. Returns the names."""
    wanted = pest_copy_list()
    missing = [f for f in wanted if not os.path.isfile(os.path.join(src_dir, f))]
    if missing:
        raise CheckFailed("%d pest export(s) missing from %s: %s" % (len(missing), src_dir,
                                                                    ", ".join(missing)))
    os.makedirs(dest_dir, exist_ok=True)
    for f in os.listdir(dest_dir):
        path = os.path.join(dest_dir, f)
        if os.path.isfile(path) and not f.endswith(UNITY_META) and f not in wanted:
            os.remove(path)
    for f in wanted:
        shutil.copyfile(os.path.join(src_dir, f), os.path.join(dest_dir, f))
    return wanted


# The approved delivery truck (#924) and package (#410), #930: each one self-contained .glb (the
# package's textures embedded), loaded by name (Core: DeliveryTruckModel, DeliveryPackageModel).
# Review renders and stats stay in art-source.
TRUCK_SRC = "art-source/blender/vehicles/delivery-truck/exports"
TRUCK_DEST = "Assets/Art/Vehicles/delivery-truck/Resources"
PACKAGE_SRC = "art-source/blender/items/package/exports"
PACKAGE_DEST = "Assets/Art/Items/package/Resources"

# The approved round and oval backyard pools (#741), #926: each a self-contained .glb with its
# LOD1 and LOD2 beside it, loaded by name (Core: PoolModels). Stats and review renders stay in
# art-source; the pools are rebuilt with items/pool/export_pool.py.
POOL_SRC = "art-source/blender/items/pool/exports"
POOL_DEST = "Assets/Art/Items/pool/Resources"
POOL_SHAPES = ("pool_circle", "pool_oval")


def truck_copy_list():
    """The truck and its LOD1 and LOD2 (#1031, for #975's LODGroup)."""
    return ["delivery_truck%s.glb" % level for level in ("", "_lod1", "_lod2")]


def package_copy_list():
    return ["package.glb"]


def pool_copy_list():
    """#926: both approved pools (#741) and their LOD1/LOD2 levels (#1032), self-contained .glb."""
    return ["%s%s.glb" % (shape, level) for shape in POOL_SHAPES for level in ("", "_lod1", "_lod2")]


def copy_listed(src_dir, dest_dir, wanted, what):
    """Copy exactly the listed files from src_dir; remove any other file (except Unity .meta
    files) from dest_dir. Returns the names."""
    missing = [f for f in wanted if not os.path.isfile(os.path.join(src_dir, f))]
    if missing:
        raise CheckFailed("%d %s export(s) missing from %s: %s" % (len(missing), what, src_dir,
                                                                  ", ".join(missing)))
    os.makedirs(dest_dir, exist_ok=True)
    for f in os.listdir(dest_dir):
        path = os.path.join(dest_dir, f)
        if os.path.isfile(path) and not f.endswith(UNITY_META) and f not in wanted:
            os.remove(path)
    for f in wanted:
        shutil.copyfile(os.path.join(src_dir, f), os.path.join(dest_dir, f))
    return list(wanted)


# The approved comfort items (#411 bed, #412 cushion, #413 blanket), #932: each item's models go
# into Assets/Art/Items/<item>/Resources/ with the kit's own layout (exports/, textures/), so the
# bed's ../textures/ URIs still resolve. Loaded by name (Core: ComfortItemModels). Review renders,
# stats and the colour lists stay in art-source.
ITEM_SRC_ROOT = "art-source/blender/items"
ITEM_DEST_ROOT = "Assets/Art/Items"
# Each comfort item, toy and ball may be hidden when far away, so it ships LOD1 only (#1032);
# its LOD1 comes in beside LOD0 for #975's LODGroup.
ITEM_LEVELS = ("", "_lod1")
COMFORT_ITEMS = {
    "bed": ["exports/dog_bed%s.%s" % (level, ext) for level in ITEM_LEVELS for ext in ("gltf", "bin")]
    + ["textures/bed_cover_color.png", "textures/bed_cover_normal.png",
       "textures/bed_fleece_color.png", "textures/bed_fleece_normal.png"],
    "cushion": ["exports/item_cushion%s.%s" % (level, ext) for level in ITEM_LEVELS for ext in ("gltf", "bin")],
    "blanket": ["exports/blanket_%s%s.glb" % (c, level) for c in ("navy", "red", "green", "purple")
                for level in ITEM_LEVELS],
}

# The approved toy (#332, five designs) and ball (#333, six felt colours), #928: copied the same
# way, each with its LOD1 (#975), with the textures the .gltf files' ../textures/ URIs point at.
# Each dog shows one design and one colour (Core: PlayItemModels).
TOY_DESIGNS = ("disc", "chew_cone", "hotdog", "rubber_chicken", "rope_knot")
BALL_COLOURS = ("blue", "orange", "red", "magenta", "purple", "navy")
PLAY_ITEMS = {
    "toy": ["exports/toy_%s%s.%s" % (d, level, ext) for d in TOY_DESIGNS for level in ITEM_LEVELS
            for ext in ("gltf", "bin")]
    + ["textures/toy_fleece_color.png", "textures/toy_fleece_normal.png"],
    "ball": ["exports/ball_%s%s.%s" % (c, level, ext) for c in BALL_COLOURS for level in ITEM_LEVELS
             for ext in ("gltf", "bin")]
    + ["textures/ball_felt_%s_color.png" % c for c in BALL_COLOURS] + ["textures/ball_felt_normal.png"],
    # #929: the approved chew bone (#923), one design, shown in the back yard once delivered.
    "chew-bone": ["exports/chew_bone.gltf", "exports/chew_bone.bin",
                  "textures/chew_bone_color.png", "textures/chew_bone_normal.png"],
}
ITEMS = dict(COMFORT_ITEMS, **PLAY_ITEMS)


def item_src(item):
    return "%s/%s" % (ITEM_SRC_ROOT, item)


def item_dest(item):
    return "%s/%s/Resources" % (ITEM_DEST_ROOT, item)


def item_copy_list(item):
    return list(ITEMS[item])


def copy_item(src_dir, dest_dir, item):
    """Copy exactly one item's listed files from its kit folder src_dir, keeping their
    relative layout; remove any other file (except Unity .meta files) from dest_dir's
    subfolders. Returns the names."""
    wanted = item_copy_list(item)
    missing = [f for f in wanted if not os.path.isfile(os.path.join(src_dir, f))]
    if missing:
        raise CheckFailed("%d %s export(s) missing from %s: %s" % (len(missing), item, src_dir,
                                                                  ", ".join(missing)))
    for sub in sorted({os.path.dirname(f) for f in wanted}):
        d = os.path.join(dest_dir, sub)
        os.makedirs(d, exist_ok=True)
        for f in os.listdir(d):
            path = os.path.join(d, f)
            if os.path.isfile(path) and not f.endswith(UNITY_META) and "%s/%s" % (sub, f) not in wanted:
                os.remove(path)
    for f in wanted:
        shutil.copyfile(os.path.join(src_dir, f), os.path.join(dest_dir, f))
    return wanted


def copy_items(root):
    """Copy every approved comfort item, toy and ball into Assets. Returns the number of files
    copied."""
    return sum(len(copy_item(os.path.join(root, item_src(i)), os.path.join(root, item_dest(i)), i))
               for i in ITEMS)


class Step:
    def __init__(self, name, argv):
        self.name, self.argv = name, argv

    def __repr__(self):
        return "Step(%r)" % self.name


def plan(root, review_dir, renders=True):
    """Every set's export, in order, then (when `renders`) its review renders. Each step is a
    plain `python3 <script> ...` run from the repo root."""
    bl = os.path.join(root, "art-source", "blender")
    trees = os.path.join(bl, "environment", "trees")
    props = os.path.join(bl, "environment", "street-props")
    py = sys.executable

    def step(name, script, *args):
        return Step(name, [py, script] + list(args))

    rev = lambda *p: os.path.join(review_dir, *p)  # noqa: E731
    steps = [
        step("export:houses", os.path.join(bl, "export_houses.py"), os.path.join(root, EXPORTS_DIR)),
        step("export:colour-schemes", os.path.join(bl, "export_colour_schemes.py")),
        step("export:trees", os.path.join(trees, "export_trees_tex.py"), os.path.join(trees, "exports")),
        step("export:street-props", os.path.join(props, "export_props.py")),
        step("export:roads", os.path.join(root, ROAD_SRC, "export_roads.py")),
        step("export:fences", os.path.join(root, FENCE_SRC, "export_fences.py")),
        step("export:paving", os.path.join(root, PAVING_SRC, "export_paving.py")),
        step("export:ground", os.path.join(root, GROUND_SRC, "export_ground.py")),
    ]
    if renders:
        steps += [
            step("render:houses:bases", os.path.join(bl, "render_bases.py"), rev("houses")),
            step("render:houses:garage", os.path.join(bl, "render_garage.py"), rev("houses")),
            step("render:trees:sampler", os.path.join(trees, "render_samplers_tex.py"),
                 rev("trees", "sampler-trees.png")),
            step("render:trees:closeup", os.path.join(trees, "render_tree_closeup_tex.py"),
                 rev("trees", "closeup-trees.png")),
            step("render:trees:street", os.path.join(trees, "render_street_tex.py"), "dressed",
                 rev("trees", "street-trees.png")),
        ]
        panels = ("lights", "signs", "furniture", "decals")
        for p in panels:
            steps.append(step("render:street-props:panel-" + p,
                              os.path.join(props, "render_props_sampler.py"), "panel", p,
                              rev("street-props", "panel-%s.png" % p)))
        steps.append(step("render:street-props:sampler", os.path.join(props, "render_props_sampler.py"),
                          "compose", rev("street-props", "sampler-street-props.png"),
                          *[rev("street-props", "panel-%s.png" % p) for p in panels]))
        for mode in ("dressed", "closeup"):
            steps.append(step("render:street-props:" + mode, os.path.join(props, "render_street_props.py"),
                              mode, rev("street-props", "street-%s.png" % mode)))
    return steps


def run_steps(steps, run):
    """Run every step (a later step still runs after a failure, so one pass reports them all),
    then raise CheckFailed naming each step whose run() returned non-zero."""
    failed = [s.name for s in steps if run(s) != 0]
    if failed:
        raise CheckFailed("%d step(s) failed: %s" % (len(failed), ", ".join(failed)))


def run_subprocess(step, cwd):
    print("== %s" % step.name, flush=True)
    return subprocess.call(step.argv, cwd=cwd)
