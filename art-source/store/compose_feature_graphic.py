#!/usr/bin/env python3
"""Compose the Google Play feature graphic from the raw captures (#871).

Direction C of docs/specs/store-listing.md: the cream background, STORE-SHOT-001's
caption on the left, and two tilted game screens on the right -- STORE-SHOT-002
behind, STORE-SHOT-001 in front -- all inside the 720 x 350 safe area
(STORE-GRAPHIC-SAFE). Shares the screenshot composer's fonts, tablet drawing and
caption reader. Every value below mirrors the spec; a test fails if they drift.

    python3 art-source/store/compose_feature_graphic.py           # write the PNG
    python3 art-source/store/compose_feature_graphic.py --check   # verify only (CI)
"""

import argparse
import os
import sys
from collections import namedtuple

from PIL import Image, ImageDraw, ImageFont

import compose_screenshots as cs

# FeatureGraphic constants -- docs/specs/store-listing.md, "Composing the feature graphic".
SAFE_MARGIN_X_PX = 152
SAFE_MARGIN_Y_PX = 75
TEXT_WIDTH_PX = 360
HEADLINE_FONT_PX = 28
SUPPORTING_GAP_PX = 10
SUPPORTING_FONT_PX = 14
BEZEL_PX = 7
DEVICE_CORNER_RADIUS_PX = 14
SCREEN_CORNER_RADIUS_PX = 7
BACK_LEFT_PX = 626
BACK_TOP_PX = 106
BACK_SCREEN_WIDTH_PX = 224
BACK_SCREEN_HEIGHT_PX = 126
BACK_ROTATION_DEG = 6
FRONT_LEFT_PX = 542
FRONT_TOP_PX = 224
FRONT_SCREEN_WIDTH_PX = 272
FRONT_SCREEN_HEIGHT_PX = 153
FRONT_ROTATION_DEG = -4

SPEC_CONSTANTS = {
    "FeatureGraphic.SafeMarginXPx": SAFE_MARGIN_X_PX,
    "FeatureGraphic.SafeMarginYPx": SAFE_MARGIN_Y_PX,
    "FeatureGraphic.TextWidthPx": TEXT_WIDTH_PX,
    "FeatureGraphic.HeadlineFontPx": HEADLINE_FONT_PX,
    "FeatureGraphic.SupportingGapPx": SUPPORTING_GAP_PX,
    "FeatureGraphic.SupportingFontPx": SUPPORTING_FONT_PX,
    "FeatureGraphic.BezelPx": BEZEL_PX,
    "FeatureGraphic.DeviceCornerRadiusPx": DEVICE_CORNER_RADIUS_PX,
    "FeatureGraphic.BackLeftPx": BACK_LEFT_PX,
    "FeatureGraphic.BackTopPx": BACK_TOP_PX,
    "FeatureGraphic.BackScreenWidthPx": BACK_SCREEN_WIDTH_PX,
    "FeatureGraphic.BackScreenHeightPx": BACK_SCREEN_HEIGHT_PX,
    "FeatureGraphic.BackRotationDeg": BACK_ROTATION_DEG,
    "FeatureGraphic.FrontLeftPx": FRONT_LEFT_PX,
    "FeatureGraphic.FrontTopPx": FRONT_TOP_PX,
    "FeatureGraphic.FrontScreenWidthPx": FRONT_SCREEN_WIDTH_PX,
    "FeatureGraphic.FrontScreenHeightPx": FRONT_SCREEN_HEIGHT_PX,
    "FeatureGraphic.FrontRotationDeg": FRONT_ROTATION_DEG,
}

# STORE-GRAPHIC-001: the canvas.
CANVAS_WIDTH_PX = 1024
CANVAS_HEIGHT_PX = 500
SAFE_WIDTH_PX = CANVAS_WIDTH_PX - 2 * SAFE_MARGIN_X_PX
SAFE_HEIGHT_PX = CANVAS_HEIGHT_PX - 2 * SAFE_MARGIN_Y_PX

# STORE-GRAPHIC-003: the caption is this shot's entry in captions.md.
CAPTION_SHOT_ID = "STORE-SHOT-001"

OUTPUT_PATH = os.path.join(cs.FASTLANE_IMAGES_DIR, "featureGraphic.png")

# Rotation filter, fixed so output is byte-identical run to run.
ROTATE_RESAMPLE = Image.Resampling.BICUBIC


class Screen(namedtuple("Screen", "name shot_id left top screen_width screen_height rotation")):
    """One tilted screen: its outer top-left before rotating, its 16:9 screen size,
    and its tilt in degrees, clockwise positive (as in the mockup's CSS)."""

    @property
    def outer_width(self):
        return self.screen_width + 2 * BEZEL_PX

    @property
    def outer_height(self):
        return self.screen_height + 2 * BEZEL_PX


# STORE-GRAPHIC-005: drawn back first, then front.
LAYOUT = (
    Screen("back screen", "STORE-SHOT-002", BACK_LEFT_PX, BACK_TOP_PX,
           BACK_SCREEN_WIDTH_PX, BACK_SCREEN_HEIGHT_PX, BACK_ROTATION_DEG),
    Screen("front screen", "STORE-SHOT-001", FRONT_LEFT_PX, FRONT_TOP_PX,
           FRONT_SCREEN_WIDTH_PX, FRONT_SCREEN_HEIGHT_PX, FRONT_ROTATION_DEG),
)

TEXT_LAYER = "text"


def _fonts():
    return (ImageFont.truetype(cs.HEADLINE_FONT_PATH, HEADLINE_FONT_PX),
            ImageFont.truetype(cs.SUPPORTING_FONT_PATH, SUPPORTING_FONT_PX))


def text_layout():
    """(block top, supporting line top, block height), centred in the safe area."""
    headline_font, supporting_font = _fonts()
    h_ascent, h_descent = headline_font.getmetrics()
    s_ascent, s_descent = supporting_font.getmetrics()
    height = h_ascent + h_descent + SUPPORTING_GAP_PX + s_ascent + s_descent
    top = SAFE_MARGIN_Y_PX + (SAFE_HEIGHT_PX - height) // 2
    return top, top + h_ascent + h_descent + SUPPORTING_GAP_PX, height


def _screen_layer(raw, screen):
    """The screen drawn upright, rotated about its centre, on a full-canvas RGBA layer."""
    size = (screen.outer_width, screen.outer_height)
    bezel = cs._rgb(cs.BEZEL_HEX)
    # Transparent pixels carry the bezel colour so rotation never blends in black.
    device = Image.new("RGBA", size, bezel + (0,))
    device.paste(bezel + (255,), (0, 0) + size, cs._rounded_mask(size, DEVICE_CORNER_RADIUS_PX))
    frame = raw.convert("RGB").resize((screen.screen_width, screen.screen_height),
                                      cs.FRAME_RESAMPLE)
    device.paste(frame, (BEZEL_PX, BEZEL_PX),
                 cs._rounded_mask(frame.size, SCREEN_CORNER_RADIUS_PX))
    # Pillow turns anticlockwise for a positive angle; the spec's tilt is clockwise.
    turned = device.rotate(-screen.rotation, resample=ROTATE_RESAMPLE, expand=True)
    layer = Image.new("RGBA", (CANVAS_WIDTH_PX, CANVAS_HEIGHT_PX), bezel + (0,))
    layer.paste(turned, (screen.left + (size[0] - turned.size[0]) // 2,
                         screen.top + (size[1] - turned.size[1]) // 2))
    return layer


def _text_layer(headline, supporting):
    layer = Image.new("RGBA", (CANVAS_WIDTH_PX, CANVAS_HEIGHT_PX), (0, 0, 0, 0))
    headline_font, supporting_font = _fonts()
    top, supporting_top, _ = text_layout()
    draw = ImageDraw.Draw(layer)
    draw.text((SAFE_MARGIN_X_PX, top), headline, font=headline_font,
              fill=cs._rgb(cs.HEADLINE_HEX) + (255,), anchor="la")
    draw.text((SAFE_MARGIN_X_PX, supporting_top), supporting, font=supporting_font,
              fill=cs._rgb(cs.SUPPORTING_HEX) + (255,), anchor="la")
    return layer


def compose_layers(back_raw, front_raw, headline, supporting, layout):
    """[(element name, full-canvas RGBA layer)] in drawing order (STORE-GRAPHIC-002)."""
    for raw in (back_raw, front_raw):
        if raw.size != (cs.CANVAS_WIDTH_PX, cs.CANVAS_HEIGHT_PX):
            raise ValueError("raw capture is {0}x{1}, expected {2}x{3}".format(
                raw.size[0], raw.size[1], cs.CANVAS_WIDTH_PX, cs.CANVAS_HEIGHT_PX))
    back, front = layout
    return [(TEXT_LAYER, _text_layer(headline, supporting)),
            (back.name, _screen_layer(back_raw, back)),
            (front.name, _screen_layer(front_raw, front))]


def compose(back_raw, front_raw, headline, supporting, layout):
    """The finished feature graphic, as an RGB image."""
    canvas = Image.new("RGBA", (CANVAS_WIDTH_PX, CANVAS_HEIGHT_PX),
                       cs._rgb(cs.BACKGROUND_HEX) + (255,))
    for _, layer in compose_layers(back_raw, front_raw, headline, supporting, layout):
        canvas.alpha_composite(layer)
    return canvas.convert("RGB")


def png_bytes(image):
    return cs.png_bytes(image)


def safe_area_problems(layers):
    """Elements whose drawn pixels cross into the cut-off zones; [] if none do.

    Checked on each element's rendered pixels (STORE-GRAPHIC-006), so a rotated
    corner or a font's overhang counts exactly as drawn.
    """
    safe = (SAFE_MARGIN_X_PX, SAFE_MARGIN_Y_PX,
            CANVAS_WIDTH_PX - SAFE_MARGIN_X_PX, CANVAS_HEIGHT_PX - SAFE_MARGIN_Y_PX)
    problems = []
    for name, layer in layers:
        box = layer.getchannel("A").getbbox()
        if box is None:
            continue
        sides = [side for side, inside in (
            ("left", box[0] >= safe[0]), ("top", box[1] >= safe[1]),
            ("right", box[2] <= safe[2]), ("bottom", box[3] <= safe[3])) if not inside]
        if sides:
            problems.append("the {0} enters the cut-off zone at the {1}: drawn at {2}, "
                            "safe area is {3}".format(name, " and ".join(sides), box, safe))
    return problems


def caption_problems(headline, supporting):
    """Why the caption does not fit its one line each in the text block; [] if it fits."""
    headline_font, supporting_font = _fonts()
    problems = []
    for kind, text, font in (("headline", headline, headline_font),
                             ("supporting line", supporting, supporting_font)):
        if not text or not text.strip():
            problems.append("feature graphic: the {0} is empty".format(kind))
            continue
        if "\n" in text:
            problems.append("feature graphic: the {0} has more than one line".format(kind))
            continue
        width = font.getlength(text)
        if width > TEXT_WIDTH_PX:
            problems.append("feature graphic: the {0} is {1:.0f} px wide as rendered, wider "
                            "than the {2} px text block".format(kind, width, TEXT_WIDTH_PX))
    return problems


def read_caption(path=cs.CAPTIONS_PATH):
    """(headline, supporting) of STORE-SHOT-001's entry in captions.md."""
    return cs.read_captions(path)[CAPTION_SHOT_ID]


def traceability_problems(caption_shot_id=CAPTION_SHOT_ID, layout=LAYOUT):
    """IDs the graphic uses that are not spec shots with a caption and a raw capture."""
    spec_ids = cs.read_shot_ids()
    captions = cs.read_captions()
    problems = []
    if caption_shot_id not in spec_ids or caption_shot_id not in captions:
        problems.append("caption {0} is not a spec shot with a caption".format(caption_shot_id))
    for screen in layout:
        if screen.shot_id not in spec_ids:
            problems.append("{0} {1} is not a spec shot".format(screen.name, screen.shot_id))
        elif not os.path.isfile(os.path.join(cs.RAW_DIR, screen.shot_id + ".png")):
            problems.append("{0} {1} has no raw capture".format(screen.name, screen.shot_id))
    return problems


def _load_raw(shot_id):
    with Image.open(os.path.join(cs.RAW_DIR, shot_id + ".png")) as raw:
        raw.load()
        return raw.copy()


def expected_output():
    """(problems, PNG bytes or None) composed from the committed inputs."""
    problems = traceability_problems()
    if problems:
        return problems, None
    headline, supporting = read_caption()
    problems = caption_problems(headline, supporting)
    if problems:
        return problems, None
    back, front = LAYOUT
    back_raw, front_raw = _load_raw(back.shot_id), _load_raw(front.shot_id)
    problems = safe_area_problems(
        compose_layers(back_raw, front_raw, headline, supporting, LAYOUT))
    if problems:
        return problems, None
    return [], png_bytes(compose(back_raw, front_raw, headline, supporting, LAYOUT))


def write_output():
    problems, data = expected_output()
    if not problems:
        with open(OUTPUT_PATH, "wb") as f:
            f.write(data)
    return problems


def check_output():
    """Verify only: recompose and compare with the committed file, byte for byte."""
    problems, data = expected_output()
    if problems:
        return problems
    if not os.path.isfile(OUTPUT_PATH):
        return ["featureGraphic.png is missing: run art-source/store/compose_feature_graphic.py"]
    with open(OUTPUT_PATH, "rb") as f:
        if f.read() != data:
            return ["featureGraphic.png is out of date: re-run "
                    "art-source/store/compose_feature_graphic.py"]
    return []


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n", 1)[0])
    parser.add_argument("--check", action="store_true",
                        help="verify the committed feature graphic; never write")
    args = parser.parse_args(argv)
    problems = check_output() if args.check else write_output()
    for problem in problems:
        print("error: " + problem, file=sys.stderr)
    if not problems:
        print("feature graphic {0}".format("up to date" if args.check else "written"))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
