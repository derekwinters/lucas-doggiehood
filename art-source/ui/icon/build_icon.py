#!/usr/bin/env python3
"""Doggiehood app icon, rebuilt as layered vector art (#849).

The launcher icon (the golden retriever in a red bandana in front of a colourful street)
was drawn as three flattened 1024 px raster PNGs, kept in `original/` (read-only here).
This script traces the full-size legacy icon, `original/app-icon.png`, into named vector
layers and writes the files below; since #964 the game ships the three icon PNGs, copied
one for one into `Assets/Art/Icon/`:

    icon-foreground.svg       the rounded picture, transparent around it, sized and placed
                              exactly like today's adaptive-icon foreground (696 px at 164)
    icon-background.svg       the flat #84C1D2 adaptive-icon background
    png/app-icon.png              1024 px, the legacy icon: the picture full size on white
    png/app-icon-foreground.png   1024 px, the foreground, transparent around the picture
    png/app-icon-background.png   1024 px, the flat blue field
    png/icon-mask-preview.png     the composite under circle, squircle and rounded-square
                                  masks, with the safe zone drawn in
    png/play-store-icon.png       512 px, the Google Play store icon (#870): the launcher's
                                  visible area (the central 72/108) of background + foreground,
                                  a full opaque square; import_icon.py copies it to
                                  fastlane/metadata/android/en-US/images/icon.png

Layers of the picture, bottom to top: sky, clouds, houses, trees, street, lawn, dog
(dog-fur, dog-face-details, dog-eyes, dog-nose, dog-mouth, dog-tongue) and bandana.

Pipeline (all deterministic, so a rebuild is byte-identical; self-checked):

1. Masks. The dog and its bandana are cut out of the original by flooding the street in
   from outside a rough hand-drawn silhouette until it meets the dog's dark outline (the
   splash dogs' method, art-source/splash/trace_dogs.py). The bandana is the red cloth
   inside the dog, closed and grown into its own dark-red outline. The scene around the
   dog is split into sky, clouds, houses, trees, street and lawn by colour, with a few
   hand-placed zones (the trees, the mailbox, a flower) where colour alone is ambiguous.
2. Upscale TRACE_SCALE x, flatten painted texture (mean-shift), quantize each layer to its
   own palette (deterministic k-means in Lab) and smooth the label map.
3. Trace each colour with VTracer as a stacked layer: every region is drawn as the union
   of itself and every region painted above it, so neighbours overlap instead of leaving
   hairline seams. Each layer also runs a few pixels under the layers above it, and the
   sky, the dog's fur and the dog under its bandana are completed underneath (colours
   carried in from the nearest own pixel), so every layer stands on its own.

Invariant (safe zone): the dog's face (eyes, nose, mouth, tongue) always lies inside the
adaptive-icon safe zone, the central circle 66/108 of the canvas across, so no launcher
mask can clip it. The tests check the rendered face layers against that circle.

    python3 art-source/ui/icon/build_icon.py            # build + self-check
    python3 art-source/ui/icon/build_icon.py --no-review
"""
from __future__ import annotations

import argparse
import hashlib
import io
import re
import sys
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent.parent
# The legacy raster icon the vectors are traced from. The game ships this script's exports
# since #964, so the original is kept here and a rebuild never traces its own output.
ORIGINAL = HERE / "original" / "app-icon.png"
REVIEW = HERE / "review"

# --------------------------------------------------------------------------
# Geometry (px of the 1024 px canvas)
# --------------------------------------------------------------------------
SIZE = 1024                              # every export, like today's three PNGs
MASTER_RADIUS = 170                      # corner radius of the legacy icon's picture
PICTURE_ORIGIN = 164                     # today's foreground: the picture at (164, 164) ...
PICTURE_SIZE = 696                       # ... shrunk to 696 px
PICTURE_SCALE = PICTURE_SIZE / SIZE
PICTURE_BOX = (PICTURE_ORIGIN, PICTURE_ORIGIN, PICTURE_ORIGIN + PICTURE_SIZE, PICTURE_ORIGIN + PICTURE_SIZE)
PICTURE_RADIUS = MASTER_RADIUS * PICTURE_SCALE
ADAPTIVE_DP = 108                        # adaptive-icon canvas, dp
SAFE_ZONE_DP = 66                        # its safe zone (never masked), dp
VIEWPORT_DP = 72                         # the part a launcher mask can show, dp
SAFE_ZONE_DIAMETER = SAFE_ZONE_DP / ADAPTIVE_DP * SIZE
VIEWPORT = VIEWPORT_DP / ADAPTIVE_DP * SIZE
BACKGROUND = "#84C1D2"                   # today's flat adaptive background
LEGACY_BACKDROP = "#FFFFFF"              # today's legacy icon: the picture on white

# Google Play store icon (#870, docs/specs/store-listing.md STORE-ICON-001 to 004)
STORE_ICON_SIZE = 512                    # Play's listing icon, px, full square
STORE_ICON_MAX_BYTES = 1024 * 1024       # Play's file-size limit, 1 MB
OPAQUE = 255

# --------------------------------------------------------------------------
# Trace settings
# --------------------------------------------------------------------------
TRACE_SCALE = 2            # the original is traced at this multiple of its pixels
MEANSHIFT = (4, 10)        # mean-shift spatial / colour radius on the dog (trace px)
LABEL_SIGMA = 0.6          # blur of the one-hot label map before argmax (original px)
SCENE_SIGMA = 2.0          # blur of the scene's layer map (original px)
SCENE_LABEL_SIGMA = 1.0    # blur of a scene layer's colour labels (original px)
PATH_DECIMALS = 1          # path coordinates are written to 0.1 original px
SPECKLE = 1.5              # VTracer filter_speckle, in original px
EDGE_BAND = 1.25           # original px inside the dog's silhouette drawn as outline
TUCK_PX = 3                # a layer runs this far under the layers above it (original px)
FRAME_INSET = 3            # original px inside the rounded edge used for colour sampling
CLEAN_PX = 120             # scene layer specks smaller than this (original px) are merged

# The dog: a rough hand-drawn silhouette (original px); the cut is the flood from outside
# it, stopped by the dog's dark outline.
DOG_ROUGH = [(255, 200), (330, 160), (450, 140), (560, 135), (660, 155), (765, 185), (790, 215),
             (850, 290), (905, 370), (910, 420), (880, 520), (840, 585), (815, 600), (870, 600),
             (890, 625), (905, 745), (840, 780), (800, 775), (835, 880), (800, 990), (780, 1040),
             (170, 1040), (185, 985), (205, 870), (235, 790), (255, 760), (240, 700), (230, 600),
             (170, 560), (120, 430), (110, 370), (170, 300), (225, 240)]
ROUGH_GROW = 25            # the cut may reach this far beyond the rough silhouette (px)
ROUGH_SURE = 30            # this far inside it is certainly dog (px)
INK_GROW = 2               # the outline is thickened this much to close 1-2 px gaps (px)
BOTTOM_ROW = 984           # below this the dark frame band hides the outline: the cut's
                           # last row is carried straight down to the edge
BANDANA_TOP = 590          # the bandana's dark-red outline only counts below this row
PINHOLE = 40               # holes in the dog mask smaller than this (px) are filled
DOG_MIN_AREA = 500         # dog mask pieces smaller than this are dropped (px)
BANDANA_CLOSE = 4          # closing radius that joins the bandana's cloth and stripes (px)
BANDANA_SNAP = 4           # the bandana grows this far into its own dark-red outline (px)

# Face parts (original px). Inside each zone, the non-fur colours belong to that part.
EYES = [[(340, 305), (435, 305), (435, 380), (340, 380)],
        [(590, 300), (685, 300), (685, 380), (590, 380)]]
NOSE = [[(428, 395), (597, 395), (597, 540), (428, 540)]]
MOUTH = [[(372, 572), (440, 558), (510, 558), (585, 562), (668, 558), (652, 620), (612, 682),
          (588, 748), (510, 762), (438, 748), (412, 682), (386, 620)]]
FACE = [[(320, 270), (705, 270), (705, 600), (320, 600)]]

# Scene zones (original px) where colour alone does not say which layer a pixel is on.
TREE_ZONES = [[(0, 350), (122, 350), (122, 570), (0, 570)],          # the tree on the left
              [(50, 555), (86, 555), (86, 775), (50, 775)],           # its trunk
              [(128, 148), (248, 148), (248, 282), (128, 282)],       # the tree behind the left house
              [(955, 590), (1024, 590), (1024, 722), (955, 722)]]     # the bush on the right
MAILBOX = [[(12, 585), (128, 585), (128, 666), (12, 666)]]            # blue box: street layer
FLOWER = [[(912, 680), (968, 680), (968, 742), (912, 742)]]           # pink bloom: lawn layer
HOUSE_FLOOR = 650          # non-street, non-green colours above this row are houses
STREET_TOP = 560           # grey/lavender (low-chroma) colours below this row are street
SKY_FLOOR = 450            # sky colours only occur above this row
CLOUD_FLOOR = 280          # clouds only occur above this row
TREE_L = 67                # in a tree zone, greens darker than this (Lab L) are trees
TRUNK_TOP = 555            # the trunk zone starts at this row

SCENE_LAYERS = ["sky", "clouds", "houses", "trees", "street", "lawn"]
SCENE_K = {"sky": 8, "clouds": 5, "houses": 24, "trees": 10, "street": 14, "lawn": 10}
DOG_K = 22
DOG_EXTRA = ["#f6817a"]     # the tongue's pink: too small an area for k-means to seed
SCENE_MIN_DIST = 6.0       # palette colours of a scene layer are at least this far apart (Lab)
DOG_MIN_DIST = 9.0         # ... and of the dog and its bandana
BANDANA_K = 10
DOG_PARTS = ["dog-fur", "dog-face-details", "dog-eyes", "dog-nose", "dog-mouth", "dog-tongue"]
FACE_PARTS = ["dog-eyes", "dog-nose", "dog-mouth", "dog-tongue"]
LAYER_LABELS = {
    "sky": "sky", "clouds": "clouds", "houses": "houses (left and right)",
    "trees": "trees (and the bush)", "street": "street (road, sidewalk, mailbox, steps)",
    "lawn": "lawn", "dog": "dog (golden retriever)", "bandana": "bandana",
}

# Mask preview sheet
PREVIEW_PANEL = 560        # each masked icon, px
PREVIEW_GAP = 40           # gutter between panels and around the sheet, px
PREVIEW_LABEL = 28         # strip under each panel for its label, px
PREVIEW_PAPER = (238, 238, 238)
PREVIEW_INK = (60, 60, 60)
SQUIRCLE_POWER = 4.0       # superellipse exponent of the squircle mask
ROUNDED_SQUARE_RADIUS = 0.2    # rounded-square mask corner radius, fraction of its side
SAFE_ZONE_LINE = (255, 255, 255)
SAFE_ZONE_LINE_WIDTH = 2   # px at panel size
MASKS = ("circle", "squircle", "rounded-square")


# --------------------------------------------------------------------------
# Small helpers (the same as art-source/splash/trace_dogs.py)
# --------------------------------------------------------------------------
def fmt(v: float) -> str:
    s = f"{v:.2f}".rstrip("0").rstrip(".")
    return "0" if s in ("-0", "") else s


def coord(v: float) -> str:
    """A path coordinate, to PATH_DECIMALS places."""
    s = f"{v:.{PATH_DECIMALS}f}".rstrip("0").rstrip(".")
    return "0" if s in ("-0", "") else s


def to_lab(rgb_u8):
    import cv2
    return cv2.cvtColor((np.asarray(rgb_u8, np.float32) / 255.0), cv2.COLOR_RGB2Lab)


def disk(r):
    r = int(round(r))
    y, x = np.mgrid[-r:r + 1, -r:r + 1]
    return (x * x + y * y) <= r * r


def poly_mask(shape, polys, scale=1):
    im = Image.new("L", (shape[1], shape[0]), 0)
    d = ImageDraw.Draw(im)
    for pts in polys:
        d.polygon([(x * scale, y * scale) for x, y in pts], fill=255)
    return np.asarray(im) > 0


def hexc(rgb):
    return "#%02x%02x%02x" % tuple(int(v) for v in np.clip(np.round(rgb), 0, 255))


def kmeans_lab(px, k, min_dist, iters=16):
    """Deterministic k-means: seeds are the most frequent colours, kept min_dist apart."""
    q = np.clip(px / np.array([100.0, 256.0, 256.0]) * 24 + np.array([0, 12, 12]), 0, 23).astype(int)
    key = (q[:, 0] * 24 + q[:, 1]) * 24 + q[:, 2]
    vals, inv, cnt = np.unique(key, return_inverse=True, return_counts=True)
    sums = np.zeros((len(vals), 3))
    np.add.at(sums, inv, px)
    means = sums / cnt[:, None]
    cents = []
    for i in np.argsort(-cnt, kind="stable"):
        if all(np.linalg.norm(means[i] - c) > min_dist for c in cents):
            cents.append(means[i])
        if len(cents) == k:
            break
    c = np.array(cents)
    sub = px[:: max(1, len(px) // 200000)]
    for _ in range(iters):
        lab_ = ((sub[:, None, :] - c[None]) ** 2).sum(-1).argmin(1)
        c = np.array([sub[lab_ == j].mean(0) if (lab_ == j).any() else c[j] for j in range(len(c))])
    return c


def nearest(lab, cents):
    return ((lab[..., None, :] - cents[None, None]) ** 2).sum(-1).argmin(-1)


def smooth_labels(labels, n, inside, sigma):
    import cv2
    best = np.full(labels.shape, -1, np.int32)
    score = np.full(labels.shape, -1.0, np.float32)
    for j in range(n):
        s = cv2.GaussianBlur((labels == j).astype(np.float32), (0, 0), sigma)
        upd = s > score
        best[upd] = j
        score[upd] = s[upd]
    best[~inside] = -1
    return best


def fill_from_nearest(labels, own):
    """Labels everywhere, carried in from the nearest pixel where `own` is True."""
    from scipy import ndimage as ndi
    _, (iy, ix) = ndi.distance_transform_edt(~own, return_indices=True)
    return labels[iy, ix]


def vtrace(binary, scale):
    """Trace a bool image (True = shape) to SVG path data in original px."""
    import vtracer
    ys, xs = np.nonzero(binary)
    if not len(xs):
        return []
    pad = 2
    x0, y0 = int(xs.min()), int(ys.min())
    crop = np.pad(binary[y0:int(ys.max()) + 1, x0:int(xs.max()) + 1], pad)
    x0, y0 = x0 - pad, y0 - pad
    buf = io.BytesIO()
    Image.fromarray(np.where(crop, 0, 255).astype(np.uint8)).save(buf, "PNG")
    svg = vtracer.convert_raw_image_to_svg(
        buf.getvalue(), img_format="png", colormode="binary", mode="spline",
        filter_speckle=max(1, round(SPECKLE * scale)), corner_threshold=60, length_threshold=4.0,
        splice_threshold=45, path_precision=3)
    out = []
    for d, tx, ty in re.findall(r'<path d="([^"]+)" fill="[^"]+" transform="translate\(([-\d.]+),([-\d.]+)\)"', svg):
        assert set(re.findall(r"[A-Za-z]", d)) <= {"M", "C", "Z"}, "unexpected path command"
        out.append(to_original(d, float(tx) + x0, float(ty) + y0, scale))
    return out


def to_original(d, tx, ty, s):
    toks = re.findall(r"[MCZ]|-?\d+(?:\.\d+)?", d)
    out, i = [], 0
    while i < len(toks):
        t = toks[i]
        if t in "MCZ":
            out.append(t)
            i += 1
            continue
        x, y = float(toks[i]), float(toks[i + 1])
        out.append(f"{coord((x + tx) / s)} {coord((y + ty) / s)}")
        i += 2
    return " ".join(out)


def rounded_rect_mask(n, radius, inset=0.0):
    """Pixel centres inside the n x n rounded square with corner `radius`, shrunk by inset."""
    yy, xx = np.mgrid[0:n, 0:n] + 0.5
    r = max(radius - inset, 0.0)
    lo, hi = inset + r, n - inset - r
    cx, cy = np.clip(xx, lo, hi), np.clip(yy, lo, hi)
    inside = (xx >= inset) & (xx <= n - inset) & (yy >= inset) & (yy <= n - inset)
    return inside & ((xx - cx) ** 2 + (yy - cy) ** 2 <= r * r)


# --------------------------------------------------------------------------
# 1. Masks (original px)
# --------------------------------------------------------------------------
@lru_cache(maxsize=1)
def original():
    return np.asarray(Image.open(ORIGINAL).convert("RGB"))


@lru_cache(maxsize=1)
def original_lab():
    return to_lab(original())


def rows(shape):
    return np.arange(shape[0])[:, None] + np.zeros((1, shape[1]), int)


@lru_cache(maxsize=1)
def dog_mask():
    """The dog with its bandana: flood the street in from outside the rough silhouette,
    stopping at the dog's brown outline and the bandana's dark-red one."""
    from scipy import ndimage as ndi
    lab = original_lab()
    L, a, b = lab[..., 0], lab[..., 1], lab[..., 2]
    y = rows(L.shape)
    hand = poly_mask(L.shape, [DOG_ROUGH])
    rough = ndi.binary_dilation(hand, disk(ROUGH_GROW))
    sure = ndi.binary_erosion(hand, disk(ROUGH_SURE))
    ink = (a > 15) & (b > 15) & (L < 46)
    ink |= (a > 25) & (L < 45) & (y > BANDANA_TOP)
    ink = ndi.binary_dilation(ink, disk(INK_GROW))
    passable = rough & ~ink & ~sure
    passable[BOTTOM_ROW + 1:] = False
    seeds = passable & ~ndi.binary_erosion(rough, disk(1), border_value=1)
    lbl, _ = ndi.label(passable)
    street = np.isin(lbl, np.setdiff1d(np.unique(lbl[seeds]), [0]))
    m = rough & ~street
    m[BOTTOM_ROW + 1:] = m[BOTTOM_ROW]
    m = ndi.binary_opening(m, disk(1))
    lbl, n = ndi.label(m)
    sizes = ndi.sum(m, lbl, range(1, n + 1))
    m = np.isin(lbl, [i + 1 for i, s in enumerate(sizes) if s > DOG_MIN_AREA])
    # pinholes are filled; real gaps (street seen between ear and neck) stay open
    holes, n = ndi.label(ndi.binary_fill_holes(m) & ~m)
    sizes = ndi.sum(holes > 0, holes, range(1, n + 1))
    return m | np.isin(holes, [i + 1 for i, s in enumerate(sizes) if s < PINHOLE])


@lru_cache(maxsize=1)
def bandana_mask():
    """The red cloth (and its white stripes) inside the dog, grown into its dark outline."""
    from scipy import ndimage as ndi
    lab = original_lab()
    L, a, b = lab[..., 0], lab[..., 1], lab[..., 2]
    dog = dog_mask()
    y = rows(L.shape)
    red = dog & (a > 40) & (b < 50) & (L < 70) & (y > BANDANA_TOP)
    red = ndi.binary_opening(red, disk(1))
    m = ndi.binary_closing(red, disk(BANDANA_CLOSE))
    m = ndi.binary_fill_holes(m) & dog
    dark = dog & (a > 20) & (L < 48) & (b < 35)
    for _ in range(BANDANA_SNAP):
        m |= ndi.binary_dilation(m) & dark
    lbl, n = ndi.label(m)
    sizes = ndi.sum(m, lbl, range(1, n + 1))
    return np.isin(lbl, [i + 1 for i, s in enumerate(sizes) if s > DOG_MIN_AREA])


@lru_cache(maxsize=1)
def scene_layers():
    """{layer: bool mask} of the scene around the dog, inside the rounded picture."""
    from scipy import ndimage as ndi
    lab = original_lab()
    L, a, b = lab[..., 0], lab[..., 1], lab[..., 2]
    shape = L.shape
    y = rows(shape)
    chroma = np.hypot(a, b)
    trees = poly_mask(shape, TREE_ZONES)
    mailbox = poly_mask(shape, MAILBOX)
    flower = poly_mask(shape, FLOWER)
    green = (a < -12) & (b > 10)
    cls = np.full(shape, SCENE_LAYERS.index("houses"))
    cls[(chroma < 20) & (y >= STREET_TOP)] = SCENE_LAYERS.index("street")
    cls[(y >= HOUSE_FLOOR) & (chroma >= 20)] = SCENE_LAYERS.index("street")
    cls[(b < -15) & (L > 50) & (y < SKY_FLOOR)] = SCENE_LAYERS.index("sky")
    cls[(L > 85) & (chroma < 20) & (y < CLOUD_FLOOR)] = SCENE_LAYERS.index("clouds")
    cls[green & ~trees] = SCENE_LAYERS.index("lawn")
    cls[green & trees & (L < TREE_L)] = SCENE_LAYERS.index("trees")    # darker than the lawn
    trunk = (a > 8) & (b > 20) & (L < 60)
    cls[trees & trunk & ~mailbox & (y >= TRUNK_TOP)] = SCENE_LAYERS.index("trees")
    cls[mailbox & (b < -10)] = SCENE_LAYERS.index("street")             # the blue box
    cls[flower & (a > 15) & (b < 30)] = SCENE_LAYERS.index("lawn")       # the pink bloom
    pic = rounded_rect_mask(SIZE, MASTER_RADIUS)
    core = rounded_rect_mask(SIZE, MASTER_RADIUS, inset=FRAME_INSET) & ~dog_mask()
    cls = smooth_labels(cls, len(SCENE_LAYERS), core, SCENE_SIGMA)
    # specks: merged into the layer around them
    for j in range(len(SCENE_LAYERS)):
        lbl, n = ndi.label(cls == j)
        if not n:
            continue
        sizes = ndi.sum(cls == j, lbl, range(1, n + 1))
        small = np.isin(lbl, [i + 1 for i, s in enumerate(sizes) if s < CLEAN_PX])
        cls[small] = -1
    cls = fill_from_nearest(cls, cls >= 0)
    cls[~pic] = -1
    return {name: cls == j for j, name in enumerate(SCENE_LAYERS)}


# --------------------------------------------------------------------------
# 2-3. Quantize and trace
# --------------------------------------------------------------------------
def up(mask, s=TRACE_SCALE):
    return np.kron(mask, np.ones((s, s), bool))


@lru_cache(maxsize=1)
def upscaled():
    s = TRACE_SCALE
    return np.asarray(Image.fromarray(original()).resize((SIZE * s, SIZE * s), Image.LANCZOS))


@lru_cache(maxsize=1)
def flattened():
    import cv2
    return cv2.pyrMeanShiftFiltering(np.ascontiguousarray(upscaled()[..., ::-1]), *MEANSHIFT)[..., ::-1]


@lru_cache(maxsize=2)
def lab_image(flat):
    return to_lab(flattened() if flat else upscaled())


def quantize(own, k, region, flat=True, sigma=LABEL_SIGMA, min_dist=SCENE_MIN_DIST, extra=()):
    """(label map, centroid colours in RGB, centroids in Lab): k colours fitted to the
    `own` pixels (trace px); every pixel of `region`'s bounding box is labelled with its
    nearest colour, smoothed, and pixels away from `own` take the nearest own label."""
    lab = lab_image(flat)
    cents = kmeans_lab(lab[own], k, min_dist)
    if extra:
        cents = np.vstack([cents] + [to_lab(np.array([[[int(h[i:i + 2], 16) for i in (1, 3, 5)]]], np.uint8))[0] for h in extra])
    ys, xs = np.nonzero(region | own)
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    box = nearest(lab[y0:y1, x0:x1], cents)
    box = smooth_labels(box, len(cents), np.ones(box.shape, bool), sigma * TRACE_SCALE)
    labels = np.full(own.shape, -1, np.int32)
    labels[y0:y1, x0:x1] = box
    labels[y0:y1, x0:x1] = fill_from_nearest(box, own[y0:y1, x0:x1] & (box >= 0))
    rgb = upscaled()
    cols = []
    for j in range(len(cents)):
        sel = own & (labels == j)
        cols.append(rgb[sel].astype(np.float64).mean(0) if sel.any() else None)
    return labels, cols, cents


def stacked(shape, labels, cols, base=None):
    """[(hex, path d)] for one shape: the base colour (or the largest region) fills the
    whole shape, and every other region is drawn as itself plus every region above it."""
    present = [j for j in range(len(cols)) if cols[j] is not None and (shape & (labels == j)).any()]
    present.sort(key=lambda j: (j != base, -int((shape & (labels == j)).sum()), j))
    out = []
    below = shape.copy()
    for i, j in enumerate(present):
        ds = vtrace(shape if i == 0 else below, TRACE_SCALE)
        below = below & ~(labels == j)
        if ds:
            out.append((hexc(cols[j]), " ".join(ds)))
    return out


def tucked(own, above):
    """A layer's own pixels plus the strip that runs under the layers above it."""
    import cv2
    k = disk(TUCK_PX * TRACE_SCALE).astype(np.uint8)
    return own | (cv2.dilate(own.astype(np.uint8), k).astype(bool) & above)


@lru_cache(maxsize=1)
def trace_scene():
    """{layer: [(hex, d)]} for the six scene layers."""
    s = TRACE_SCALE
    layers = {k: up(v) for k, v in scene_layers().items()}
    pic = up(rounded_rect_mask(SIZE, MASTER_RADIUS, inset=-1))
    core = up(rounded_rect_mask(SIZE, MASTER_RADIUS, inset=FRAME_INSET))
    dog = up(dog_mask())
    out = {}
    for i, name in enumerate(SCENE_LAYERS):
        own = layers[name] & core
        above = dog.copy()
        for higher in SCENE_LAYERS[i + 1:]:
            above |= layers[higher]
        if name == "sky":
            shape = np.ones_like(pic)                      # the whole sky, completed behind
        else:
            shape = tucked(layers[name], above | ~core) & pic
        labels, cols, _ = quantize(own, SCENE_K[name], shape, flat=False, sigma=SCENE_LABEL_SIGMA)
        out[name] = stacked(shape, labels, cols)
    return out


def classify(c):
    """'fur', 'ink', 'tongue' or 'other' for a dog palette colour (Lab)."""
    L, a, b = c
    if b > 30 and L > 45:
        return "fur"
    if L < 47 and a > 15 and b > 15:
        return "ink"
    if a > 30 and b < 32 and L > 30:
        return "tongue"
    return "other"


@lru_cache(maxsize=1)
def trace_dog():
    """{part: [(hex, d)]} for the dog's six parts and the bandana."""
    import cv2
    from scipy import ndimage as ndi
    s = TRACE_SCALE
    dog = up(dog_mask())
    sil = cv2.GaussianBlur(dog.astype(np.float32), (0, 0), s * 0.75) > 0.5
    bandana = up(bandana_mask())
    bandana = cv2.GaussianBlur(bandana.astype(np.float32), (0, 0), s * 0.75) > 0.5
    bandana &= sil
    body = sil & ~bandana

    labels, cols, cents = quantize(body, DOG_K, sil, min_dist=DOG_MIN_DIST, extra=DOG_EXTRA)
    kinds = [classify(c) for c in cents]
    fur_ids = [j for j, k in enumerate(kinds) if k == "fur"]
    ink_ids = [j for j, k in enumerate(kinds) if k == "ink"]
    ink_base = max(ink_ids, key=lambda j: int((body & (labels == j)).sum()))
    # the silhouette edge is the outline colour
    band = sil & ~ndi.binary_erosion(sil, disk(round(EDGE_BAND * s)))
    labels[band & ~bandana] = ink_base

    shape = labels.shape
    eyes = poly_mask(shape, EYES, s)
    nose = poly_mask(shape, NOSE, s)
    mouth = poly_mask(shape, MOUTH, s)
    face = poly_mask(shape, FACE, s)
    is_fur = np.isin(labels, fur_ids)
    not_fur = body & ~is_fur
    tongue_ids = [j for j, k in enumerate(kinds) if k == "tongue"]
    parts = {
        "dog-eyes": not_fur & eyes,
        "dog-nose": not_fur & nose,
        "dog-tongue": not_fur & mouth & np.isin(labels, tongue_ids),
    }
    parts["dog-mouth"] = not_fur & mouth & ~parts["dog-tongue"]
    # face details: enclosed line work (outline colours) in the face, away from the edge
    ink = body & np.isin(labels, ink_ids) & face & ~eyes & ~nose & ~mouth
    edge = sil & ~ndi.binary_erosion(sil, disk(3 * s))
    comp, n = ndi.label(ink, structure=np.ones((3, 3)))
    on_edge = np.unique(comp[edge & ink])
    parts["dog-face-details"] = ink & ~np.isin(comp, on_edge)

    claimed = np.zeros_like(body)
    for p in parts.values():
        claimed |= p
    # fur fills the whole silhouette: under the face parts and the bandana it is carried
    # in from the nearest fur or outline pixel, so the dog stands on its own
    fur_labels = fill_from_nearest(labels, body & ~claimed)
    out = {"dog-fur": stacked(sil, fur_labels, cols, base=ink_base)}
    k = disk(s).astype(np.uint8)
    for name in ["dog-face-details", "dog-eyes", "dog-nose", "dog-mouth", "dog-tongue"]:
        own = parts[name]
        grown = cv2.dilate(own.astype(np.uint8), k).astype(bool) & body
        part_labels = fill_from_nearest(labels, own)
        out[name] = stacked(grown, part_labels, cols)

    b_labels, b_cols, b_cents = quantize(bandana, BANDANA_K, bandana, min_dist=DOG_MIN_DIST)
    b_base = int(np.argmin([c[0] for c in b_cents]))       # the darkest: its outline
    b_band = bandana & ~ndi.binary_erosion(bandana, disk(round(EDGE_BAND * s)))
    b_labels[b_band] = b_base
    if b_cols[b_base] is None:
        b_cols[b_base] = upscaled()[b_band].mean(0)
    out["bandana"] = stacked(bandana, b_labels, b_cols, base=b_base)
    return out


# --------------------------------------------------------------------------
# Documents
# --------------------------------------------------------------------------
SVG_HEAD = ('<svg xmlns="http://www.w3.org/2000/svg" '
            'xmlns:inkscape="http://www.inkscape.org/namespaces/inkscape" '
            f'width="{SIZE}" height="{SIZE}" viewBox="0 0 {SIZE} {SIZE}">\n')


def paths(parts):
    return "".join(f'<path d="{d}" fill="{c}"/>\n' for c, d in parts)


def layer(gid, body, label=None):
    return (f'<g id="{gid}" inkscape:label="{label or gid}" inkscape:groupmode="layer">\n'
            f'{body}</g>\n')


@lru_cache(maxsize=1)
def picture_body():
    scene = trace_scene()
    dog = trace_dog()
    body = "".join(layer(name, paths(scene[name]), LAYER_LABELS[name]) for name in SCENE_LAYERS)
    dog_body = "".join(f'<g id="{p}" inkscape:label="{p}">\n{paths(dog[p])}</g>\n' for p in DOG_PARTS)
    body += layer("dog", dog_body, LAYER_LABELS["dog"])
    body += layer("bandana", paths(dog["bandana"]), LAYER_LABELS["bandana"])
    return body


def picture_svg(title, transform="", backdrop=None):
    # the rounded square as a path with true arcs (CairoSVG draws two corners of a
    # transformed <rect rx> visibly off the circle)
    r, n = MASTER_RADIUS, SIZE
    rounded = (f"M {r} 0 H {n - r} A {r} {r} 0 0 1 {n} {r} V {n - r} A {r} {r} 0 0 1 {n - r} {n} "
               f"H {r} A {r} {r} 0 0 1 0 {n - r} V {r} A {r} {r} 0 0 1 {r} 0 Z")
    clip = f'<defs><clipPath id="picture-clip"><path d="{rounded}"/></clipPath></defs>\n'
    under = f'<rect id="backdrop" width="{SIZE}" height="{SIZE}" fill="{backdrop}"/>\n' if backdrop else ""
    t = f' transform="{transform}"' if transform else ""
    return (SVG_HEAD + f"<title>{title}</title>\n" + clip + under
            + f'<g id="picture" inkscape:label="picture (the rounded icon artwork)"{t} '
            f'clip-path="url(#picture-clip)">\n' + picture_body() + "</g>\n</svg>\n")


def foreground_svg():
    t = f"translate({PICTURE_ORIGIN} {PICTURE_ORIGIN}) scale({PICTURE_SCALE!r})"
    return picture_svg("Doggiehood app icon - adaptive foreground", t)


def legacy_svg():
    return picture_svg("Doggiehood app icon - legacy", backdrop=LEGACY_BACKDROP)


def background_svg():
    return (SVG_HEAD + "<title>Doggiehood app icon - adaptive background</title>\n"
            + layer("background", f'<rect width="{SIZE}" height="{SIZE}" fill="{BACKGROUND}"/>\n',
                    "background (flat blue)")
            + "</svg>\n")


# --------------------------------------------------------------------------
# Rendering
# --------------------------------------------------------------------------
def render(svg: str, width: int = SIZE) -> Image.Image:
    import cairosvg
    png = cairosvg.svg2png(bytestring=svg.encode("utf-8"), output_width=width, output_height=width)
    return Image.open(io.BytesIO(png)).convert("RGBA")


def save_png(img: Image.Image, path: Path):
    path.parent.mkdir(parents=True, exist_ok=True)
    img.save(path, format="PNG", optimize=True)


def mask_shape(kind, n):
    yy, xx = (np.mgrid[0:n, 0:n] + 0.5) / n * 2 - 1
    if kind == "circle":
        return xx ** 2 + yy ** 2 <= 1
    if kind == "squircle":
        return np.abs(xx) ** SQUIRCLE_POWER + np.abs(yy) ** SQUIRCLE_POWER <= 1
    return rounded_rect_mask(n, ROUNDED_SQUARE_RADIUS * n)


def mask_alpha(kind, n, supersample=4):
    m = mask_shape(kind, n * supersample).astype(np.float32)
    m = m.reshape(n, supersample, n, supersample).mean((1, 3))
    return Image.fromarray(np.round(m * 255).astype(np.uint8))


def preview_sheet(composite: Image.Image) -> Image.Image:
    """The composite under the three launcher masks: what a launcher shows of it is the
    central 72/108 viewport, masked. The safe zone (66/108) is drawn as a thin circle."""
    lo = (SIZE - VIEWPORT) / 2
    view = composite.crop((round(lo), round(lo), round(lo + VIEWPORT), round(lo + VIEWPORT)))
    view = view.resize((PREVIEW_PANEL, PREVIEW_PANEL), Image.LANCZOS)
    n = len(MASKS)
    w = n * PREVIEW_PANEL + (n + 1) * PREVIEW_GAP
    h = PREVIEW_PANEL + 2 * PREVIEW_GAP + PREVIEW_LABEL
    sheet = Image.new("RGB", (w, h), PREVIEW_PAPER)
    d = ImageDraw.Draw(sheet)
    safe_r = SAFE_ZONE_DIAMETER / VIEWPORT * PREVIEW_PANEL / 2
    for i, kind in enumerate(MASKS):
        x = PREVIEW_GAP + i * (PREVIEW_PANEL + PREVIEW_GAP)
        sheet.paste(view.convert("RGB"), (x, PREVIEW_GAP), mask_alpha(kind, PREVIEW_PANEL))
        c = (x + PREVIEW_PANEL / 2, PREVIEW_GAP + PREVIEW_PANEL / 2)
        d.ellipse([c[0] - safe_r, c[1] - safe_r, c[0] + safe_r, c[1] + safe_r],
                  outline=SAFE_ZONE_LINE, width=SAFE_ZONE_LINE_WIDTH)
        d.text((x, PREVIEW_GAP + PREVIEW_PANEL + PREVIEW_LABEL // 3),
               f"{kind} (white ring: safe zone)", fill=PREVIEW_INK)
    return sheet


def store_icon(bg_svg: str, fg_svg: str) -> Image.Image:
    """The Play store icon: the launcher's visible area (the central VIEWPORT_DP/ADAPTIVE_DP)
    of the background and foreground layers, rendered so that area is exactly
    STORE_ICON_SIZE px (no resampling), as a full opaque square (Play applies its own mask)."""
    canvas = round(STORE_ICON_SIZE * ADAPTIVE_DP / VIEWPORT_DP)
    lo = (canvas - STORE_ICON_SIZE) // 2
    img = render(bg_svg, canvas)
    img.alpha_composite(render(fg_svg, canvas))
    img = img.crop((lo, lo, lo + STORE_ICON_SIZE, lo + STORE_ICON_SIZE))
    img.putalpha(OPAQUE)
    return img


def build(out: Path = HERE):
    """Write both SVGs and every PNG into `out`; returns the written paths."""
    out = Path(out)
    png = out / "png"
    png.mkdir(parents=True, exist_ok=True)
    fg, bg = foreground_svg(), background_svg()
    (out / "icon-foreground.svg").write_text(fg, encoding="utf-8")
    (out / "icon-background.svg").write_text(bg, encoding="utf-8")
    fg_img, bg_img = render(fg), render(bg)
    legacy = render(legacy_svg())
    save_png(legacy.convert("RGB"), png / "app-icon.png")
    save_png(fg_img, png / "app-icon-foreground.png")
    save_png(bg_img.convert("RGB"), png / "app-icon-background.png")
    composite = bg_img.copy()
    composite.alpha_composite(fg_img)
    save_png(preview_sheet(composite), png / "icon-mask-preview.png")
    save_png(store_icon(bg, fg), png / "play-store-icon.png")
    return sorted([out / "icon-foreground.svg", out / "icon-background.svg"] + list(png.glob("*.png")))


def build_review(out: Path = HERE):
    """review/: the original and the rebuild side by side at the same scale (not in git)."""
    REVIEW.mkdir(exist_ok=True)
    orig = Image.open(ORIGINAL).convert("RGB")
    new = Image.open(out / "png" / "app-icon.png").convert("RGB")
    sheet = Image.new("RGB", (2 * SIZE + PREVIEW_GAP, SIZE), PREVIEW_PAPER)
    sheet.paste(orig, (0, 0))
    sheet.paste(new, (SIZE + PREVIEW_GAP, 0))
    save_png(sheet, REVIEW / "icon-vs-original.png")
    for name in ("app-icon-foreground.png",):
        o = Image.open(ORIGINAL.parent / name).convert("RGB")
        fg = Image.open(out / "png" / name).convert("RGBA")
        bg = Image.new("RGBA", fg.size, BACKGROUND)
        bg.alpha_composite(fg)
        s = Image.new("RGB", (2 * SIZE + PREVIEW_GAP, SIZE), PREVIEW_PAPER)
        s.paste(o, (0, 0))
        s.paste(bg.convert("RGB"), (SIZE + PREVIEW_GAP, 0))
        save_png(s, REVIEW / "foreground-vs-original.png")


def clear_caches():
    """Forget every cached mask and trace, so the next build recomputes from scratch."""
    for f in (original, original_lab, dog_mask, bandana_mask, scene_layers, upscaled, flattened,
              lab_image, trace_scene, trace_dog, picture_body):
        f.cache_clear()


def digest(paths_):
    return {p.relative_to(HERE).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in paths_}


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--no-review", action="store_true", help="skip the review/ comparison images")
    ap.add_argument("--no-repeat-check", action="store_true", help="skip the rebuild-is-identical check")
    args = ap.parse_args()
    written = build(HERE)
    first = digest(written)
    if not args.no_repeat_check:
        clear_caches()
        second = digest(build(HERE))
        assert first == second, "rebuild is not byte-identical: " + str(
            [k for k in first if first[k] != second.get(k)])
    if not args.no_review:
        build_review(HERE)
    print(f"ok: {len(first)} files" + ("" if args.no_repeat_check else ", rebuild byte-identical"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
