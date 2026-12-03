"""House-kit levels of detail (#972): what each level keeps and what its detail map bakes.

Pure data and arithmetic (no Blender), so tests/test_lod_rules.py runs anywhere. The kit
(dh_house_kit.MeshBuilder) asks keeps() about every primitive it builds at LOD1 or LOD2, and
dh_lod.py bakes each level's greyscale detail map with detail_shade().

The detail map (Derek, 2026-12-01, on #972): every LOD1/LOD2 surface keeps its scheme-slot
material, and the slot colour multiplies one greyscale map per base, version and level, the way
#906 tints the roof mask. A texel's grey is how much darker the LOD0 detail it covers (glass,
a door, a shutter) is than the surface it is baked onto, averaged over the 12 schemes and
capped at 1. So the map carries no scheme colour, and the detail shows as darker siding.
"""

# Materials a level leaves out entirely: window and door detail becomes texture at LOD1, and
# LOD2 is massing only (walls, roof planes, the chimney), so trim and ridge caps go too.
LOD1_DROPS = ("glass", "shutter", "flowerbox", "flower_a", "flower_b", "leaf", "door",
              "door_panel", "metal", "roof_seam")
DROP_MATERIALS = {
    1: frozenset(LOD1_DROPS),
    2: frozenset(LOD1_DROPS + ("trim", "roof_cap")),
}
# A primitive whose longest side is under this is too small to read at the level's switch
# point (35 px and 12 px tall, #970), so the level leaves it to the detail map.
MIN_EXTENT_M = {1: 0.5, 2: 1.0}
# A stick (a batten, a baluster, a porch post at LOD2) is long but thinner than this across
# both other sides, so it goes to the detail map too. Framing is all sticks and is thinned
# by its own builders instead.
MIN_STICK_M = {1: 0.1, 2: 0.25}
FRAMING_MATERIALS = frozenset(("framing", "framing_dark"))

# Detail-map size in pixels: about 0.1 m per texel at LOD1 and 0.2 m at LOD2 on a house.
DETAIL_PX = {1: 256, 2: 128}

FULL = 1.0
LUMA = (0.2126, 0.7152, 0.0722)
MIN_LUMINANCE = 1e-4
SRGB_LINEAR_KNEE = 0.04045
SRGB_LINEAR_SLOPE = 12.92
SRGB_GAMMA = 2.4
SRGB_OFFSET = 0.055
SRGB_SCALE = 1.055
LINEAR_SRGB_KNEE = 0.0031308
BYTE_MAX = 255


def keeps(lod, mat, extents):
    """Whether a level builds a primitive of material `mat` whose bounding box has the sides
    `extents` (metres, any order)."""
    if lod == 0:
        return True
    _, middle, longest = sorted(extents)
    if mat in DROP_MATERIALS[lod] or longest < MIN_EXTENT_M[lod]:
        return False
    return middle >= MIN_STICK_M[lod] or mat in FRAMING_MATERIALS


# The game camera always looks down on the world (art-style.md), so a face whose normal
# points straight down (box bottoms, the underside of a slab) is never seen.
DOWN_FACING_Z = -0.999


def drops_face(lod, normal_z):
    """Whether a simpler level leaves out a face with this normal z."""
    return lod > 0 and normal_z <= DOWN_FACING_Z


def _linear(c):
    if c <= SRGB_LINEAR_KNEE:
        return c / SRGB_LINEAR_SLOPE
    return ((c + SRGB_OFFSET) / SRGB_SCALE) ** SRGB_GAMMA


def luminance(hex_colour):
    """Relative luminance (linear light) of a #RRGGBB colour."""
    h = hex_colour.lstrip("#")
    rgb = [_linear(int(h[i:i + 2], 16) / BYTE_MAX) for i in (0, 2, 4)]
    return sum(w * c for w, c in zip(LUMA, rgb))


def detail_shade(hit_key, own_key, palettes, hit_factor=FULL):
    """Linear grey for a texel of an `own_key` surface that covers LOD0's `hit_key` surface
    (None: nothing there). hit_factor scales a textured hit (a roof: its mask's mean)."""
    if hit_key is None:
        return FULL
    if hit_key == own_key and hit_factor == FULL:
        return FULL
    total = 0.0
    for p in palettes:
        ratio = luminance(p[hit_key]) * hit_factor / max(luminance(p[own_key]), MIN_LUMINANCE)
        total += min(FULL, ratio)
    return total / len(palettes)


def grey_byte(linear):
    """The sRGB-encoded byte a glTF base-colour texture stores for a linear grey."""
    v = max(0.0, min(FULL, linear))
    s = v * SRGB_LINEAR_SLOPE if v <= LINEAR_SRGB_KNEE else SRGB_SCALE * v ** (1 / SRGB_GAMMA) - SRGB_OFFSET
    return int(round(s * BYTE_MAX))
