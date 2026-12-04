"""Dalmatian: the breed definition for the shared dog kit (../kit/).

Data only: numbers, strings, tuples, lists and dicts. No imports and no Blender calls; the kit
checks that when it loads this file (kit/dh_breed.py). Started as a copy of the approved Golden
Retriever's breed.py (../golden-retriever/breed.py documents every field); the values that make a
Dalmatian a Dalmatian are marked "Dalmatian:".

What changes from the Golden (the reference is the splash Dalmatian, #841):
  - body: the same height and leg lengths, a little narrower, with a deep chest and a clearly
    tucked-up loin, so it reads lean and athletic; slimmer neck;
  - head: a little narrower and flatter on top, with a moderate stop and the Golden's muzzle
    length, a touch slimmer;
  - ears: thin, medium-sized hanging ears set high, carried close to the cheek, tapering to a
    rounded tip (between the Lab's and the Golden's in length), black;
  - tail: long, thin and evenly tapering, carried out behind with a slight upward curve; no plume;
  - coat: short, smooth and glossy (the Lab's FUR_STRAND), one coat (#1029): white with black
    spots and black ears. The spots are the kit's optional FUR_SPOTS: one fixed layout, baked
    into the texture, the same on every Dalmatian and on the LOD.
Kept: the Golden's leg lengths and joints (so its gaits and SitDown / PlayBow heights), the mouth
(lips wrap the corners), the one continuous skin, the rig, the red collar and the eyes.

Conventions: metres, Blender axes (front -Y, up +Z, the dog's left +X), authored coordinates
(before the OY shift that puts the origin mid-span). Head-group points (head, jaw, ears, eyes,
nose, tongue) are authored before the HEAD_DY move-back; the kit adds HEAD_DY.

Build it:  python3 art-source/blender/dogs/kit/build_breed.py dalmatian
"""

# ----------------------------------------------------------------------------- names
NAME = "dog_dalmatian"                    # object and file name stem (dog_dalmatian_body, dog_dalmatian_default.gltf)
DISPLAY_NAME = "Dalmatian"
STATS_NAME = "Dalmatian (adult) concept, round 1"
MOTION_STATUS = "Dalmatian motion clips, first pass (concept)"
MATERIAL_NAMES = ["DH_Dog_Fur_%s", "DH_Dog_Gloss", "DH_Dog_Soft"]   # fur (per coat), gloss, soft
# (roughness, specular IOR level) per material. Dalmatian: the Lab's short, glossy coat.
MATERIAL_SHADING = {"fur": (0.60, 0.42), "gloss": (0.30, 0.35), "soft": (0.55, 0.35)}

# ----------------------------------------------------------------------------- budgets
BUDGET = {"full": 4000, "lod1": 1500, "lod2": 400}     # triangles per file, per level (#971: LOD2 at most 400)
SKIN_FACES = 1490                         # QuadriFlow target (quads) for the body. Dalmatian: like the Lab, QuadriFlow cuts the long thin tail short at some targets (1475 and 1500 do); 1490 keeps it, within the budget, and its LOD sits on its hocks (README)
LOD_SKIN_TRIS = 820                       # the LOD1 body: the full retopology decimated to this
LOD2_SKIN_TRIS = 100                      # the LOD2 body: the same retopology decimated to this (the whole LOD2 fits BUDGET["lod2"])

# ----------------------------------------------------------------------------- placement
HEAD_DY = 0.035                # head group moved back by this after building
OY = 0.10                      # shift so the origin is under the middle of the nose-to-rump span
JAW_REST_OPEN_DEG = 12.0       # the file's default pose opens the jaw this much

# ----------------------------------------------------------------------------- body shape
# Dalmatian: the grid reaches 4 cm further back for the longer tail
FIELD_GRID = {"h": 0.012, "origin": (-0.42, -0.92, -0.02), "extent": (0.84, 2.08, 1.62), "voxel": 0.008}

# torso + neck: (y, z, half width, top, bottom, exponent)
# Dalmatian: about 1-2 cm narrower each side than the Golden; the chest as deep, the loin tucked up
# 2-3 cm more, so the underline rises steeply behind the ribs; a slimmer neck.
TORSO = [
    (0.625, 0.84, 0.068, 0.058, 0.068, 2.0),
    (0.610, 0.84, 0.172, 0.145, 0.172, 2.2),
    (0.560, 0.83, 0.225, 0.195, 0.190, 2.4),
    (0.490, 0.82, 0.244, 0.210, 0.182, 2.5),
    (0.420, 0.81, 0.244, 0.215, 0.166, 2.5),     # hip loop
    (0.310, 0.81, 0.244, 0.210, 0.158, 2.5),
    (0.190, 0.80, 0.252, 0.210, 0.172, 2.5),     # loin, well tucked up
    (0.060, 0.80, 0.262, 0.215, 0.238, 2.5),
    (-0.060, 0.80, 0.265, 0.220, 0.290, 2.5),    # ribcage, deep
    (-0.150, 0.81, 0.258, 0.220, 0.302, 2.5),    # shoulder loop
    (-0.240, 0.84, 0.244, 0.215, 0.295, 2.5),
    (-0.295, 0.89, 0.222, 0.205, 0.260, 2.4),    # front of chest
    (-0.330, 0.96, 0.210, 0.195, 0.226, 2.3),    # neck base
    (-0.360, 1.04, 0.195, 0.175, 0.190, 2.2),    # collar loop
    (-0.375, 1.12, 0.176, 0.155, 0.160, 2.1),
    (-0.385, 1.20, 0.152, 0.135, 0.135, 2.0),    # neck top, inside the skull
]

# head with the lower jaw: (y, z, half width, top, bottom, exponent)
# Dalmatian: the Golden's head about 6% narrower and 4-5% flatter on top, a little squarer in
# section; the same muzzle length (nose at y -0.868), slimmer.
HEAD = [
    (-0.195, 1.335, 0.066, 0.068, 0.068, 2.0),
    (-0.225, 1.34, 0.179, 0.165, 0.168, 2.1),
    (-0.285, 1.345, 0.254, 0.212, 0.212, 2.3),
    (-0.370, 1.345, 0.282, 0.228, 0.240, 2.3),
    (-0.460, 1.335, 0.277, 0.218, 0.250, 2.3),
    (-0.545, 1.315, 0.248, 0.186, 0.258, 2.4),
    (-0.610, 1.28, 0.208, 0.143, 0.248, 2.5),    # the stop
    (-0.670, 1.245, 0.176, 0.114, 0.228, 2.6),
    (-0.740, 1.235, 0.162, 0.106, 0.208, 2.6),
    (-0.805, 1.23, 0.140, 0.095, 0.178, 2.5),
    (-0.848, 1.225, 0.097, 0.068, 0.125, 2.2),
    (-0.868, 1.225, 0.046, 0.038, 0.057, 2.0),
]

# tail: (y, z, half width, top, bottom)
# Dalmatian: long, thin and round, tapering evenly to the tip; carried out behind, dipping a
# little and then curving gently up (the splash Dalmatian carries it higher). No plume.
TAIL = [
    (0.560, 0.872, 0.074, 0.074, 0.070),
    (0.650, 0.862, 0.068, 0.068, 0.064),
    (0.760, 0.850, 0.060, 0.060, 0.057),
    (0.870, 0.850, 0.052, 0.052, 0.050),
    (0.970, 0.866, 0.043, 0.043, 0.041),
    (1.045, 0.890, 0.037, 0.037, 0.036),
    (1.095, 0.912, 0.028, 0.028, 0.027),
]

# legs: the Golden's lengths, joints and widths
FRONT_X = 0.165
BACK_X = 0.180
BACK_THIGH_DX = 0.025
FRONT_UPPER = [(-0.150, 0.92, 0.090, 0.10, 0.11), (-0.195, 0.77, 0.092, 0.105, 0.10),
               (-0.165, 0.62, 0.090, 0.090, 0.095), (-0.125, 0.50, 0.086, 0.085, 0.095)]
FRONT_FORE = [(-0.118, 0.53, 0.086, 0.085, 0.095), (-0.128, 0.40, 0.080, 0.078, 0.080),
              (-0.138, 0.27, 0.074, 0.072, 0.070), (-0.145, 0.18, 0.071, 0.068, 0.066)]
FRONT_PASTERN = [(-0.145, 0.19, 0.070, 0.066, 0.064), (-0.152, 0.14, 0.068, 0.064, 0.062),
                 (-0.165, 0.10, 0.070, 0.066, 0.062)]
FRONT_PAW = (-0.095, -0.330)          # heel y, toe y
BACK_THIGH = [(0.470, 0.86, 0.125, 0.12, 0.15), (0.445, 0.75, 0.140, 0.13, 0.185),
              (0.400, 0.62, 0.112, 0.105, 0.160), (0.360, 0.52, 0.090, 0.085, 0.115),
              (0.345, 0.47, 0.080, 0.075, 0.085)]
BACK_GASKIN = [(0.350, 0.49, 0.078, 0.075, 0.090), (0.405, 0.40, 0.070, 0.060, 0.090),
               (0.460, 0.31, 0.062, 0.052, 0.070), (0.495, 0.255, 0.058, 0.050, 0.066)]
BACK_META = [(0.497, 0.27, 0.057, 0.050, 0.064), (0.487, 0.18, 0.058, 0.052, 0.056),
             (0.475, 0.10, 0.062, 0.056, 0.054)]
BACK_PAW = (0.505, 0.265)             # heel y, toe y
PAW = {"z": 0.064, "half_width": 0.096, "top": 0.064, "bottom": 0.064, "e": 2.6, "rings": 7}

# Dalmatian: the tail's section is round (the Lab's exponent)
LOFT_STYLE = {"torso_dome": 0.35, "head_dome": 0.5, "tail": (2.0, 0.7), "front_leg": (2.2, 0.3),
              "back_thigh": (2.3, 0.3), "back_leg": (2.2, 0.3), "ear": (2.2, 0.8)}

FIELD = [
    ("core", 0.0, [("torso", 0.0), ("head", 0.045), ("tail", 0.05)]),
    ("front_L", 0.06, [("front_upper_L", 0.0), ("front_fore_L", 0.035), ("front_pastern_L", 0.025), ("front_paw_L", 0.03)]),
    ("front_R", 0.06, [("front_upper_R", 0.0), ("front_fore_R", 0.035), ("front_pastern_R", 0.025), ("front_paw_R", 0.03)]),
    ("back_L", 0.05, [("back_thigh_L", 0.0), ("back_gaskin_L", 0.04), ("back_meta_L", 0.03), ("back_paw_L", 0.03)]),
    ("back_R", 0.05, [("back_thigh_R", 0.0), ("back_gaskin_R", 0.04), ("back_meta_R", 0.03), ("back_paw_R", 0.03)]),
]

# ----------------------------------------------------------------------------- muzzle and mouth
# Dalmatian: the Golden's mouth on the same-length, slimmer muzzle
HINGE = (-0.53, 1.12)
LIP_RUN = 0.33
LIP_DROP = 0.055
LIP_BAND = 0.013
MOUTH_MAX_OPEN_DEG = 34.0
MOUTH_ZONE = {"below_hinge": 0.22, "behind_hinge": 0.10}
JAW_TIP = (-0.78, 1.07)

TONGUE = {
    "pivot": (-0.565, 1.13),
    "rings": [(-0.565, 0.012, 0.058, 0.016), (-0.640, 0.016, 0.078, 0.020), (-0.730, 0.018, 0.082, 0.021),
              (-0.810, 0.016, 0.078, 0.019), (-0.855, -0.012, 0.065, 0.016), (-0.874, -0.052, 0.048, 0.014)],
    "lod_rings": (0, 2, 4, 5),
    "e": 2.6,
}

# ----------------------------------------------------------------------------- ears, eyes, nose, collar
# Dalmatian: thin hanging ears 0.31 m long (Lab 0.26, Golden 0.385) and 0.23 m wide at the widest,
# set high on the narrower skull, close to the cheek, tapering to a rounded tip
EARS = {
    "rings": [(0.248, -0.405, 1.505, 0.066, 0.018), (0.287, -0.425, 1.462, 0.104, 0.024),
              (0.311, -0.445, 1.395, 0.116, 0.026), (0.317, -0.460, 1.315, 0.104, 0.025),
              (0.309, -0.468, 1.250, 0.072, 0.021), (0.297, -0.472, 1.200, 0.030, 0.015)],
    "lod_rings": (0, 1, 3, 4, 5),
    "bones": [(0.250, -0.405, 1.505), (0.317, -0.460, 1.33), (0.297, -0.472, 1.200)],
}
# Dalmatian: the eyes a little closer together on the narrower skull
EYES = {"ray_x": 0.142, "ray_z": 1.385, "face_bias": 0.6, "inset": 0.008, "radii": (0.056, 0.033, 0.064),
        "shine_offset": (0.026, 0.028, 0.016), "shine_radii": (0.012, 0.010, 0.012)}
NOSE = {"ray_z": 1.26, "offset": (0.012, 0.006), "length": 0.040, "radii": (0.080, 0.052, 0.040), "e": 2.4}
COLLAR = {"ring": 13, "gap": 0.014, "gap_lod": 0.022, "strap": (0.034, 0.012), "e": 3.0,
          "tag_radii": (0.038, 0.008), "tag_out": 0.020, "tag_drop": 0.042}

# ----------------------------------------------------------------------------- skeleton
SPINE = {
    "hips": ((0.42, 0.80), (0.60, 0.84)),
    "spine_1": ((0.42, 0.80), (0.13, 0.80)),
    "spine_2": ((0.13, 0.80), (-0.17, 0.82)),
    "spine_3": ((-0.17, 0.82), (-0.335, 0.96)),
    "neck": ((-0.335, 0.96), (-0.37, 1.15)),
    "head": ((-0.37, 1.15), (-0.62, 1.30)),
}
# Dalmatian: the tail bones follow the long, gently upcurved tail
TAIL_BONES = [(0.58, 0.870), (0.70, 0.857), (0.82, 0.850), (0.95, 0.862), (1.095, 0.912)]
JOINTS = {
    "front_shoulder": (-0.200, 0.80), "front_elbow": (-0.122, 0.50), "front_wrist": (-0.146, 0.17),
    "front_paw": (-0.170, 0.075), "front_toe": (-0.315, 0.045),
    "back_hip": (0.445, 0.80), "back_stifle": (0.350, 0.48), "back_hock": (0.500, 0.255),
    "back_foot": (0.472, 0.085), "back_toe": (0.285, 0.045),
}
TORSO_CHAIN = [(0.60, 0.84), (0.42, 0.80), (0.13, 0.80), (-0.17, 0.82), (-0.335, 0.96), (-0.335, 1.15)]

# ----------------------------------------------------------------------------- sit pose
# Solved against the skinned mesh by kit/solve_sit.py (paste its output here after changing the
# shape or the rig). The hip tilt and stifle height are chosen; the rest are solved.
SIT = {"hips": -62.6422, "drop": -0.549, "shoulder": -8.0, "stifle_z": 0.1, "hock_z": 0.0369, "foot_pitch": 16.1973, "tail": 40.0018}
SIT_POSE = {"spine_3": 4, "neck": 28, "head": 24, "tail_2": 12, "tail_3": 6}

# ----------------------------------------------------------------------------- lie pose (Rest)
# Solved against the skinned mesh by kit/solve_lie.py (paste its output here after changing the
# shape or the rig). The hip tilt, the stifle height and tail_2 / tail_3 are chosen; the rest are
# solved.
LIE = {"hips": 0.0, "drop": -0.5109, "elbow_z": 0.0839, "wrist_z": 0.0736, "stifle_z": 0.1, "hock_z": 0.0369, "foot_pitch": 16.1973, "tail": -60.2586, "tail_2": 12, "tail_3": 6}

# ----------------------------------------------------------------------------- checks
SANITY = {"head_min_z": 0.85, "tail_min_y": 0.45}
MEASURE = {"rump_min_abs_x": 0.10, "back_y": (0.0, 0.6)}

# ----------------------------------------------------------------------------- coat
# sRGB hex: main coat, "feathering" (the kit's paler underside), dark (ears and spots).
# Dalmatian: one coat (Derek, #1029), keyed by the game's Default slot: a warm white (the splash's
# #FCFAF1, toned down so the shading reads) with near-black ears and spots (the splash's cool
# charcoal #353142, darkened). The feathering colour is the same white, so the kit's underside
# does not show.
COATS = {
    "default": ("#F2F0E9", "#F2F0E9", "#25222B"),
}
COAT_LABELS = {"default": "Default (black-spotted)"}
FUR_FLOW = {
    "body": ((0.0, 1.0, -0.25), ("body", "head")),
    "leg": ((0.0, 0.15, -1.0), ("fleg", "bleg", "thigh", "paw")),
    "tail": ((0.0, 1.0, -0.15), ("tail",)),
    "ear": ((0.0, -0.15, -1.0), ("ear",)),
}
# Dalmatian: crown_y and ear_tip_z are set far outside the dog, so there is no darker crown wash
# and the ears are black right to the tip (the kit's ramps never start)
FUR_MARKINGS = {"bib_y": (-0.12, -0.26), "rump_y": (0.50, 0.60), "muzzle_y": (-0.57, -0.69),
                "crown_y": (5.0, 6.0), "pale_z": (0.08, 0.26), "tail_tip_y": (0.62, 0.76),
                "ear_tip_z": (5.0, 6.0)}
# Dalmatian: the Lab's short, dense, smooth coat
FUR_STRAND = {"fine": (0.07, 0.30), "mid": (0.16, 0.45), "clump": (0.40, 0.7), "low": (5.0, 7.0),
              "mix": (0.60, 0.35, 0.10), "normal": 0.16, "contrast": 0.20}
# the fixed spot layout (kit/dh_dog_tex._spots): (x, y, z, r) in authored coordinates, laid out by
# make_spots.py (fixed seed) and pasted here; every build paints exactly these, on the LOD too
# 124 spots: body 62, thigh 12, fleg 16, bleg 12, paw 4, head 10, tail 8
FUR_SPOTS = {"soft": 0.006, "wobble": 0.006, "spots": [
    (0.1039, 0.3826, 0.581, 0.0308),
    (0.028, 0.9572, 0.8893, 0.0193),
    (-0.1785, -0.3602, 0.6521, 0.0361),
    (-0.0436, 0.0264, 0.5477, 0.0336),
    (-0.2257, 0.47, 0.9268, 0.0316),
    (-0.112, 0.3455, 0.5839, 0.0275),
    (-0.0078, 0.7815, 0.8955, 0.0183),
    (-0.1395, -0.1763, 1.3471, 0.0178),
    (-0.1167, 0.0123, 1.0035, 0.0311),
    (0.2062, -0.5383, 1.2237, 0.0195),
    (0.1676, 0.408, 0.3029, 0.0204),
    (-0.238, -0.3084, 1.473, 0.0149),
    (0.0377, -0.1673, 1.0524, 0.0442),
    (-0.2499, -0.2528, 0.6897, 0.0188),
    (-0.0779, -0.0597, 0.4978, 0.0247),
    (0.2404, 0.4939, 0.5155, 0.0352),
    (0.1602, 0.3053, 0.588, 0.0262),
    (-0.2036, 0.0444, 0.6225, 0.0407),
    (0.2324, 0.457, 0.2749, 0.0209),
    (0.0524, -0.2731, 0.5347, 0.0349),
    (-0.1462, 0.4332, 0.9977, 0.0432),
    (0.0278, -0.7213, 1.0418, 0.0201),
    (0.1364, 0.5151, 0.5768, 0.0265),
    (0.279, 0.6015, 0.7385, 0.027),
    (0.0815, -0.2087, 1.1967, 0.0155),
    (-0.1543, -0.2684, 0.5613, 0.0331),
    (0.2619, -0.0581, 0.7417, 0.04),
    (-0.1599, -0.0817, 0.1672, 0.0263),
    (0.0719, 0.4609, 0.623, 0.0304),
    (-0.2612, -0.0247, 0.7415, 0.034),
    (0.1416, -0.2219, 1.2019, 0.0152),
    (-0.0502, -0.2278, 1.5472, 0.0216),
    (-0.0511, -0.7464, 1.3287, 0.0192),
    (0.1724, 0.0574, 0.6009, 0.045),
    (0.2176, 0.2818, 0.9249, 0.0338),
    (-0.2245, 0.0593, 0.9322, 0.0304),
    (0.1452, -0.1764, 1.4202, 0.0143),
    (0.0887, -0.1224, 0.35, 0.0223),
    (-0.2562, 0.4408, 0.0863, 0.0136),
    (0.0949, -0.1938, 1.5061, 0.022),
    (-0.1531, 0.2026, 0.9834, 0.0303),
    (0.2679, 0.509, 0.875, 0.0341),
    (-0.2436, 0.3707, 0.3997, 0.0204),
    (0.1152, -0.1881, 0.2708, 0.0223),
    (-0.2697, -0.1783, 0.8059, 0.0236),
    (0.0204, -0.5361, 0.8747, 0.0337),
    (0.0937, -0.0409, 1.0113, 0.033),
    (-0.2459, 0.255, 0.8282, 0.0453),
    (-0.1015, -0.144, 0.1678, 0.0231),
    (-0.0328, 0.5368, 1.0141, 0.0424),
    (0.1204, -0.0214, 0.5188, 0.0199),
    (0.1515, -0.2775, 0.1134, 0.0157),
    (0.1442, -0.1987, 0.434, 0.0257),
    (0.1656, 0.4397, 0.1943, 0.02),
    (-0.2079, -0.0411, 0.5584, 0.0229),
    (-0.2336, 0.4204, 0.3177, 0.0234),
    (0.3111, 0.3817, 0.8293, 0.0323),
    (0.34, 0.4549, 0.727, 0.0354),
    (-0.181, -0.2152, 0.1495, 0.0265),
    (-0.1999, -0.3991, 0.7922, 0.0382),
    (0.1707, -0.2448, 0.5437, 0.0222),
    (-0.3105, 0.3842, 0.837, 0.0279),
    (0.269, 0.3117, 0.617, 0.0371),
    (0.0238, 1.0367, 0.9059, 0.0202),
    (-0.2377, -0.1489, 0.3798, 0.026),
    (0.1955, -0.3666, 0.6923, 0.0314),
    (-0.1568, 0.6093, 0.8769, 0.0352),
    (-0.1241, -0.1789, 1.0287, 0.035),
    (-0.234, 0.4921, 0.2212, 0.0257),
    (-0.1557, -0.1971, 0.3564, 0.0244),
    (-0.2109, 0.3162, 0.1086, 0.0157),
    (0.1256, 0.4612, 1.0082, 0.0363),
    (0.035, 0.114, 1.011, 0.0379),
    (-0.161, 0.206, 0.6571, 0.0398),
    (0.1365, -0.162, 0.0088, 0.0152),
    (-0.2601, -0.1908, 0.8959, 0.0237),
    (0.0503, -0.4909, 0.72, 0.0452),
    (0.1992, 0.3094, 0.4282, 0.0206),
    (-0.1412, -0.0533, 0.4554, 0.0234),
    (0.1514, 0.1261, 0.9859, 0.0327),
    (0.1902, -0.4236, 0.8146, 0.0407),
    (0.0628, 0.2624, 1.0129, 0.0348),
    (-0.0738, 0.6365, 0.8364, 0.0202),
    (0.1193, 0.6225, 0.8387, 0.0448),
    (-0.0247, 0.7054, 0.8923, 0.0182),
    (-0.1222, 0.4906, 0.1452, 0.0247),
    (0.2627, -0.0809, 0.8692, 0.0343),
    (0.1203, 0.6084, 0.6622, 0.0323),
    (0.058, 0.6792, 0.8773, 0.0167),
    (-0.189, -0.2822, 1.0297, 0.0364),
    (-0.1218, -0.5088, 0.9529, 0.0327),
    (0.2606, 0.0614, 0.8019, 0.0453),
    (-0.0803, 0.6264, 0.7005, 0.0374),
    (-0.1199, 0.359, 0.4227, 0.0228),
    (-0.2171, -0.3327, 0.8975, 0.0439),
    (0.1202, 0.4827, 0.0974, 0.0209),
    (0.208, -0.3681, 0.9253, 0.036),
    (-0.1201, 0.4757, 0.3391, 0.0233),
    (0.0351, -0.4045, 0.6042, 0.0428),
    (0.1087, -0.5148, 0.986, 0.0417),
    (0.2445, 0.4367, 0.3925, 0.0251),
    (0.111, 0.1723, 0.6282, 0.0417),
    (0.2355, 0.0956, 0.9114, 0.0363),
    (0.1973, -0.2621, 1.0022, 0.0412),
    (-0.0941, -0.4592, 0.684, 0.0302),
    (0.0186, 0.7684, 0.8039, 0.0174),
    (-0.256, 0.1093, 0.7566, 0.0353),
    (0.2523, -0.2669, 0.7756, 0.0333),
    (-0.002, 0.2388, 0.6393, 0.0334),
    (-0.0598, 0.3265, 1.0176, 0.0389),
    (-0.0681, 0.4766, 0.6352, 0.0397),
    (0.0045, 1.0056, 0.8426, 0.0202),
    (-0.2635, -0.1356, 0.6943, 0.032),
    (-0.0588, -0.1631, 0.4866, 0.0331),
    (0.2489, 0.1852, 0.7648, 0.0427),
    (-0.2355, -0.0705, 0.9295, 0.0332),
    (-0.1686, -0.4445, 1.081, 0.0308),
    (0.0188, 0.6152, 0.7542, 0.0307),
    (0.0039, 0.3467, 0.6519, 0.0304),
    (-0.0796, 0.1216, 1.006, 0.0399),
    (0.1947, -0.007, 0.9671, 0.0456),
    (0.024, 0.6222, 0.9527, 0.035),
    (0.1592, 0.262, 0.6802, 0.0334),
    (-0.0834, -0.3611, 0.5836, 0.0353),
]}
# Dalmatian: the Golden's trim with a blacker nose
TRIM_COLOURS = {"eye": "#1C1411", "iris": "#4A2C1A", "pupil": "#140E0B", "shine": "#FFFFFF", "nose": "#1E1B1F",
                "tag": "#D6AC45", "mouth": "#5E2B2C", "lip": "#2C2120", "tongue": "#E7848A",
                "collar": "#C3282E", "stitch": "#E8B0A8"}

# ----------------------------------------------------------------------------- motion
# The Golden's leg lengths, so the Golden's gaits.
GAITS = {
    "Walk": {"frames": 30, "speed": 0.80,
             "phase": {"HL": 0.0, "FL": 0.22, "HR": 0.5, "FR": 0.72},
             "duty": {"HL": 0.62, "HR": 0.62, "FL": 0.64, "FR": 0.64},
             "lift": {"F": 0.075, "H": 0.06}, "roll": {"F": (28.0, 0.22), "H": (24.0, 0.22)},
             "curl": {"F": 40.0, "H": 18.0}, "fold": {"F": 30.0, "H": -14.0},
             "center": {"F": -0.02, "H": 0.0}, "win": 1, "sigma": 1.2, "k": {"F": 0.85, "H": 0.45},
             "notes": "four-beat lateral-sequence walk; touchdowns LH 0.00, LF 0.22, RH 0.50, RF 0.72 "
                      "of the cycle; duty 0.62 hind / 0.64 fore"},
    "Run": {"frames": 16, "speed": 3.5,
            "phase": {"HR": 0.0, "HL": 0.11, "FR": 0.40, "FL": 0.50},
            "duty": {"HR": 0.30, "HL": 0.30, "FR": 0.30, "FL": 0.30},
            "lift": {"F": 0.16, "H": 0.12}, "roll": {"F": (35.0, 0.3), "H": (30.0, 0.3)},
            "curl": {"F": 75.0, "H": 30.0}, "fold": {"F": 55.0, "H": -25.0},
            "center": {"F": -0.06, "H": -0.10}, "suspension": (0.035, 0.90, 0.30), "win": 1, "sigma": 1.0,
            "k": {"F": 0.9, "H": 0.6}, "land": 0.985, "reach": {"F": 0.965, "H": 0.95},
            "notes": "transverse gallop, right-hind lead: touchdowns RH 0.00, LH 0.11, RF 0.40, LF 0.50; "
                     "duty 0.30; gathered suspension 0.80-1.00"},
}
SIT_DOWN = {"rock_radius": 0.62, "dip": 0.025, "hind_step_lift": 0.035, "front_step_lift": 0.05}
PLAY_BOW = {"elbow_z": 0.115, "wrist_z": 0.095}

# ----------------------------------------------------------------------------- review renders
RENDER = {
    "head_box": ((-0.36, -0.76, 1.00), (0.36, -0.12, 1.60)),
    "mouth_box": ((-0.2, -0.76, 0.98), (0.2, -0.45, 1.20)),
    "hips_box": {"rest": ((-0.40, 0.05, 0.0), (0.40, 1.00, 1.0)), "sit": ((-0.40, -0.10, 0.0), (0.40, 1.25, 0.80))},
    "body_box": ((-0.4, -0.95, 0.0), (0.4, 1.10, 1.62)),
    "chest_box": ((-0.42, -0.85, 0.0), (0.42, 0.30, 1.62)),
    "chest_cut_y": -0.08,
    "join_views": [("Shoulder", "front_shoulder_L", (0.02, 0.05, -0.12), (0.24, 0.30, 0.34), -72, 6),
                   ("Hip / haunch", "back_hip_L", (0.02, 0.03, -0.16), (0.24, 0.33, 0.38), -118, 8),
                   ("Tail base", "tail_1", (0.0, 0.04, -0.06), (0.22, 0.26, 0.26), -150, 24)],
    "sit_closeups": {"hind": ("back_hock_L", 0.60, 0.55), "front": ("front_paw_L", 0.45, 0.40)},
    "before": {},
    "captions": {
        "turnaround": ("Dalmatian - turnaround (orthographic)",
                       "Round 1 on the shared kit: lean, deep chest, tucked-up loin, black ears, long tail, "
                       "white coat with fixed black spots."),
        "gamecam": ("Dalmatian at the game camera",
                    "Orthographic, 45 deg pitch, yaw -40. Approved base 1 (level 1), mailbox and hydrant for scale."),
        "face": ("Dalmatian - face, 3/4",
                 "A slimmer, flatter-topped Golden head with the same muzzle length; black ears; the Golden's "
                 "mouth (lips wrap the corners); jaw open 12 deg."),
        "coats": ("Coat and puppy",
                  "One coat (#1029): white with black spots and black ears, one fixed spot layout baked into "
                  "the texture. Puppy = adult x 0.55, the same coat."),
        "splash": ("3D concept vs splash Dalmatian",
                   "Kept: white coat, black spots and ears, big dark eyes + catch-light, black nose, open mouth "
                   "+ pink tongue, red collar."),
        "mouth": ("Mouth", "The Golden's mouth on the slimmer muzzle: lips meet at the corners on the hinge."),
        "mouth_rows": ("Open (default pose, jaw 12 deg)", "Closed (jaw bone at 0, tongue hidden)"),
        "hips": ("Hip study - hind leg (skinned), sit",
                 "Red dots = joints: hips, hip, stifle, hock, foot (both legs), tail base."),
        "hips_notes": ["The Golden's approved hind-leg build: thigh into a rounded haunch, stifle, lower thigh "
                       "back to the hock,",
                       "and a near-vertical rear foot. The long thin tail leaves the rump in a smooth fillet.",
                       "Sit: the hips drop and tilt so the rump rests on the ground; hock and rear foot lie flat, "
                       "front paws stay planted.",
                       "Contact is measured on the skinned mesh and checked at export (see sit.png)."],
        "joins": ("Joins - shoulder, hip / haunch, tail base",
                  "One skin: the volumes blend with a smooth minimum, then retopologise."),
        "joins_rows": ("Rest", "Bent (sit): the junctions stay smooth"),
        "sit": ("Sit - ground contact",
                "Side views from a level camera at ground height; the dark line is the ground plane."),
        "chest": ("Chest", "Orthographic: front, front section, side, 3/4."),
        "chest_row": "Dalmatian: a little narrower than the Golden, as deep, with a tucked-up loin",
    },
}
