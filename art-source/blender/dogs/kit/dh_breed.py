"""The active breed for the shared dog kit.

A breed is a folder holding a breed.py of plain data (see ../golden-retriever/breed.py and
../README.md). Its outputs (textures/, exports/, review/, motion/exports/, motion/review/) are
written into that folder.

Every kit module reads the breed through get() when it is imported, so a script chooses the
breed with use() before it imports anything else from the kit:

    import dh_breed
    dh_breed.use(sys.argv[1])          # a folder name under dogs/ or a path to a breed folder
    import dh_dog as D

or the DH_BREED environment variable names it. One process builds one breed.

Invariant - a breed definition holds data only: numbers, strings, booleans, None, and tuples,
lists and dicts of them. No imports, no functions and no Blender calls. load() refuses anything
else.
"""
import importlib.util
import os
import sys

KIT = os.path.dirname(os.path.abspath(__file__))
DOGS = os.path.dirname(KIT)

# every name a breed.py must define (the kit reads all of them)
REQUIRED = (
    "NAME", "DISPLAY_NAME", "STATS_NAME", "MOTION_STATUS", "MATERIAL_NAMES", "MATERIAL_SHADING",
    "BUDGET", "SKIN_FACES", "LOD_SKIN_TRIS", "LOD2_SKIN_TRIS", "HEAD_DY", "OY", "JAW_REST_OPEN_DEG",
    "FIELD_GRID", "TORSO", "HEAD", "TAIL", "FRONT_X", "BACK_X", "BACK_THIGH_DX",
    "FRONT_UPPER", "FRONT_FORE", "FRONT_PASTERN", "FRONT_PAW", "BACK_THIGH", "BACK_GASKIN", "BACK_META",
    "BACK_PAW", "PAW", "LOFT_STYLE", "FIELD",
    "HINGE", "LIP_RUN", "LIP_DROP", "LIP_BAND", "MOUTH_MAX_OPEN_DEG", "MOUTH_ZONE", "JAW_TIP", "TONGUE",
    "EARS", "EYES", "NOSE", "COLLAR",
    "SPINE", "TAIL_BONES", "JOINTS", "TORSO_CHAIN", "SIT", "SIT_POSE", "LIE",
    "SANITY", "MEASURE",
    "COATS", "COAT_LABELS", "FUR_FLOW", "FUR_MARKINGS", "TRIM_COLOURS",
    "GAITS", "SIT_DOWN", "PLAY_BOW", "RENDER",
)
# optional names: a breed may leave these out and gets the kit's default (the Golden's look)
#   FUR_STRAND   the fur strand look, any of its keys (see STRAND in dh_dog_tex.py): a short coat
#                sets shorter, less clumped strands and a flatter normal map (../labrador/breed.py)
#   FUR_PATCHES  dark / light patches over the coat's dark channel: a saddle, a mask
#                (dh_dog_tex._patches; ../german-shepherd/breed.py); "pale" patches lay white
#                markings over the feathering channel and clear the dark one (../beagle/breed.py);
#                "plain" patches clear the feathering channel, so a coat has no paler underside
#                apart from its own "pale" markings (../frenchton/breed.py)
#   FUR_SPOTS    a fixed list of small round spots painted into the coat's dark channel after the
#                patches: {"spots": [(x, y, z, r), ...], "regions", "soft", "strength", "wobble"}
#                (dh_dog_tex._spots; ../dalmatian/breed.py); every build paints the same spots
#   TAIL_SWING   multipliers on the clips' tail rotations per world axis (Idle, Walk, Run, TailWag,
#                PlayBow, Shake and the "wag" test pose; not the sit): a tail curled over the back
#                drops the lifts that would drive it into the back (../puggle/breed.py)
#   SWIM         the Swim clip: {"water_z": the water line's height (m), "paddle": the front paws'
#                half stroke (m)}; either key left out comes from the breed's skeleton (the rest
#                height of the neck bone's head; 0.2 of the front leg's height) (dh_dog_clips.swim_params)
# and optional keys inside required fields:
#   EARS["side"]   the ear loft's side axis (default +Y, a hanging ear); an erect ear's width runs across
#   EARS["swing"]  multipliers on the clips' ear rotations per world axis (an erect ear: (-x, -y, z))
#   SIT_DOWN["tail_lift"], SIT_DOWN["tail_lag"]  how far the tail swings clear on the way down
#                (default 18 deg) and how many frames it trails the hips (default 6), in SitDown
#                and LieDown
#   SIT_POSE["tail_on_ground"]  False: the tail is carried in the sit (a curled tail) instead of
#                lying on the ground: it leaves the sit's contact groups and must stay 1 cm clear of
#                the ground; SIT["tail"] is then chosen, not solved (default True)
#   COLLAR["ray"]  how far out the collar's rays start when they find the skin (default 0.6 m): nearer
#                when a tail curled over the back would be the first thing they meet
_SCALARS = (bool, int, float, str, type(None))

# The levels of detail (#970, #971): 0 = the full model, 1 = LOD1, 2 = LOD2 (the far one). A level
# is an int (False / True still mean 0 / 1). LEVELS[level] is its key in BUDGET, dog_stats.json and
# sit_contact_m.
LEVELS = ("full", "lod1", "lod2")


def level_suffix(level):
    """Object / file name suffix of a level: "", "_lod1", "_lod2"."""
    return "_lod%d" % int(level) if int(level) else ""


def fur_prefix(level):
    """The fur atlas of a level: dog_fur, dog_fur_lod1, dog_fur_lod2."""
    return "dog_fur" + level_suffix(level)


# How far a sit contact (rump/haunches, hocks, hind feet, front paws, a tail resting on the ground)
# may hover above the ground, per level, in metres. LOD0 and LOD1 keep 1 cm; LOD2 allows 12 cm
# (Derek, 2026-12-03, #971): at 400 triangles the hind legs and tail can't reach the ground, and a
# LOD2 dog is 12 px tall or less, where 12 cm is under a pixel. Sinking stays limited to 1 cm.
SIT_HOVER_M = (0.01, 0.01, 0.12)


def sit_hover_tol(level):
    """The sit check's hover tolerance for a level (metres)."""
    return SIT_HOVER_M[int(level)]


def budget_errors(budget, level, tris):
    """[] when tris is within the level's own triangle budget, else one message."""
    key = LEVELS[int(level)]
    if tris > budget[key]:
        return ["%d triangles over the %s budget of %d" % (tris, key, budget[key])]
    return []

B = None        # the loaded breed module
DIR = None      # its folder


def resolve(arg):
    """A breed folder from a name under dogs/ or a path."""
    for d in (arg, os.path.join(DOGS, arg)):
        if os.path.isfile(os.path.join(d, "breed.py")):
            return os.path.abspath(d)
    raise SystemExit("no breed.py for breed %r (looked in %s and %s)" % (arg, os.path.abspath(arg),
                                                                       os.path.join(DOGS, arg)))


def _plain(v):
    if isinstance(v, _SCALARS):
        return True
    if isinstance(v, (tuple, list)):
        return all(_plain(x) for x in v)
    if isinstance(v, dict):
        return all(isinstance(k, _SCALARS) and _plain(x) for k, x in v.items())
    return False


def problems(module):
    """Why a loaded breed module is not a valid breed definition ([] when it is)."""
    out = ["missing %s" % k for k in REQUIRED if not hasattr(module, k)]
    for k, v in vars(module).items():
        if k.startswith("__"):
            continue
        if not _plain(v):
            out.append("%s is %s, not plain data" % (k, type(v).__name__))
    return out


def load(folder):
    """Load folder/breed.py as a module and check it is plain data."""
    spec = importlib.util.spec_from_file_location("dh_breed_data", os.path.join(folder, "breed.py"))
    m = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(m)
    bad = problems(m)
    if bad:
        raise SystemExit("%s/breed.py is not a valid breed definition: %s" % (folder, "; ".join(bad)))
    return m


def use(arg):
    """Make the breed at arg (name or folder) the active one. Returns the breed module."""
    global B, DIR
    d = resolve(arg)
    if B is not None:
        if d != DIR:
            raise RuntimeError("breed %s is already loaded in this process (asked for %s)" % (DIR, d))
        return B
    B, DIR = load(d), d
    os.environ["DH_BREED"] = d          # child processes (render helpers) see the same breed
    return B


def get():
    """The active breed, chosen by use() or else by DH_BREED."""
    if B is None:
        name = os.environ.get("DH_BREED")
        if not name:
            sys.exit("no breed chosen: pass the breed (name under dogs/ or folder) or set DH_BREED")
        use(name)
    return B
