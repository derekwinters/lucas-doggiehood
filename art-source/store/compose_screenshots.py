#!/usr/bin/env python3
"""Compose the Google Play store screenshots from the raw captures (#869).

Reads each raw capture `store/screenshots/raw/<shot-id>.png` (#868) and its
caption from `docs/store/captions.md`, and draws the finished 2560x1440
screenshot in Style B (caption above a tablet), as laid out in
`docs/specs/store-listing.md`. Every value below mirrors that page; a test
fails if they drift apart.

    python3 art-source/store/compose_screenshots.py           # write the PNGs
    python3 art-source/store/compose_screenshots.py --check   # verify only (CI)
"""

import argparse
import io
import os
import re
import sys

from PIL import Image, ImageDraw, ImageFont

# Style B constants -- docs/specs/store-listing.md, "Caption style".
BACKGROUND_HEX = "#FFF6E5"
CAPTION_TOP_PX = 96
HEADLINE_FONT_PX = 112
SUPPORTING_GAP_PX = 20
SUPPORTING_FONT_PX = 60
DEVICE_TOP_PX = 364
DEVICE_SCREEN_WIDTH_PX = 1680
DEVICE_SCREEN_HEIGHT_PX = 945
DEVICE_BEZEL_PX = 28
DEVICE_CORNER_RADIUS_PX = 64
SCREEN_CORNER_RADIUS_PX = 36
BEZEL_HEX = "#1B232C"

# The spec table's names, mapped to the constants above, one for one.
SPEC_CONSTANTS = {
    "StoreShot.BackgroundHex": BACKGROUND_HEX,
    "StoreShot.CaptionTopPx": CAPTION_TOP_PX,
    "StoreShot.HeadlineFontPx": HEADLINE_FONT_PX,
    "StoreShot.SupportingGapPx": SUPPORTING_GAP_PX,
    "StoreShot.SupportingFontPx": SUPPORTING_FONT_PX,
    "StoreShot.DeviceTopPx": DEVICE_TOP_PX,
    "StoreShot.DeviceScreenWidthPx": DEVICE_SCREEN_WIDTH_PX,
    "StoreShot.DeviceScreenHeightPx": DEVICE_SCREEN_HEIGHT_PX,
    "StoreShot.DeviceBezelPx": DEVICE_BEZEL_PX,
    "StoreShot.DeviceCornerRadiusPx": DEVICE_CORNER_RADIUS_PX,
}


# STORE-SHOT-010: the canvas every screenshot is drawn on.
CANVAS_WIDTH_PX = 2560
CANVAS_HEIGHT_PX = 1440

# Caption colours and fonts -- the spec's "Caption style" prose (Collar & Tag).
HEADLINE_HEX = "#D64545"
SUPPORTING_HEX = "#22313F"

HERE = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.dirname(os.path.dirname(HERE))
FONT_DIR = os.path.join(REPO_ROOT, "Assets", "UI", "Fonts", "Resources")
HEADLINE_FONT_PATH = os.path.join(FONT_DIR, "LilitaOne-Regular.ttf")
SUPPORTING_FONT_PATH = os.path.join(FONT_DIR, "Nunito-Bold.ttf")

SPEC_PATH = os.path.join(REPO_ROOT, "docs", "specs", "store-listing.md")
CAPTIONS_PATH = os.path.join(REPO_ROOT, "docs", "store", "captions.md")
RAW_DIR = os.path.join(REPO_ROOT, "store", "screenshots", "raw")

# STORE-SHOT-011, 019: rendered once into phoneScreenshots, copied by name to
# the two tablet folders.
FASTLANE_IMAGES_DIR = os.path.join(
    REPO_ROOT, "fastlane", "metadata", "android", "en-US", "images")
OUTPUT_FOLDERS = ("phoneScreenshots", "sevenInchScreenshots", "tenInchScreenshots")

SHOT_ROW = re.compile(r"^\| \*\*(STORE-SHOT-\d{3})\*\* \|")

# Rendering choices that only affect edge smoothness, fixed so output is
# byte-identical run to run.
CORNER_SUPERSAMPLE = 4
FRAME_RESAMPLE = Image.Resampling.LANCZOS
MASK_RESAMPLE = Image.Resampling.BOX
PNG_COMPRESS_LEVEL = 9


def _rgb(hex_colour):
    h = hex_colour.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def device_box():
    """The tablet's outer edge (left, top, right, bottom), centred horizontally."""
    width = DEVICE_SCREEN_WIDTH_PX + 2 * DEVICE_BEZEL_PX
    height = DEVICE_SCREEN_HEIGHT_PX + 2 * DEVICE_BEZEL_PX
    left = (CANVAS_WIDTH_PX - width) // 2
    return (left, DEVICE_TOP_PX, left + width, DEVICE_TOP_PX + height)


def screen_box():
    """The game's screen inside the bezel (left, top, right, bottom)."""
    left, top, _, _ = device_box()
    left += DEVICE_BEZEL_PX
    top += DEVICE_BEZEL_PX
    return (left, top, left + DEVICE_SCREEN_WIDTH_PX, top + DEVICE_SCREEN_HEIGHT_PX)


def _rounded_mask(size, radius):
    """An anti-aliased rounded-rectangle mask, drawn supersampled then reduced."""
    big = (size[0] * CORNER_SUPERSAMPLE, size[1] * CORNER_SUPERSAMPLE)
    mask = Image.new("L", big, 0)
    ImageDraw.Draw(mask).rounded_rectangle(
        (0, 0, big[0] - 1, big[1] - 1), radius=radius * CORNER_SUPERSAMPLE, fill=255)
    return mask.resize(size, MASK_RESAMPLE)


def _fonts():
    return (ImageFont.truetype(HEADLINE_FONT_PATH, HEADLINE_FONT_PX),
            ImageFont.truetype(SUPPORTING_FONT_PATH, SUPPORTING_FONT_PX))


def caption_layout():
    """Top y of the headline and of the supporting line.

    The headline's ascender line sits at CaptionTopPx; the supporting line's
    ascender line sits SupportingGapPx below the headline's descender line.
    """
    headline_font, _ = _fonts()
    ascent, descent = headline_font.getmetrics()
    return CAPTION_TOP_PX, CAPTION_TOP_PX + ascent + descent + SUPPORTING_GAP_PX


def compose(raw, headline, supporting):
    """The finished Style B screenshot for one raw capture, as an RGB image."""
    if raw.size != (CANVAS_WIDTH_PX, CANVAS_HEIGHT_PX):
        raise ValueError("raw capture is {0}x{1}, expected {2}x{3}".format(
            raw.size[0], raw.size[1], CANVAS_WIDTH_PX, CANVAS_HEIGHT_PX))
    canvas = Image.new("RGB", (CANVAS_WIDTH_PX, CANVAS_HEIGHT_PX), _rgb(BACKGROUND_HEX))

    dl, dt, dr, db = device_box()
    canvas.paste(_rgb(BEZEL_HEX), (dl, dt, dr, db),
                 _rounded_mask((dr - dl, db - dt), DEVICE_CORNER_RADIUS_PX))

    sl, st, sr, sb = screen_box()
    frame = raw.convert("RGB").resize((sr - sl, sb - st), FRAME_RESAMPLE)
    canvas.paste(frame, (sl, st), _rounded_mask(frame.size, SCREEN_CORNER_RADIUS_PX))

    headline_font, supporting_font = _fonts()
    headline_top, supporting_top = caption_layout()
    draw = ImageDraw.Draw(canvas)
    centre_x = CANVAS_WIDTH_PX // 2
    draw.text((centre_x, headline_top), headline, font=headline_font,
              fill=_rgb(HEADLINE_HEX), anchor="ma")
    draw.text((centre_x, supporting_top), supporting, font=supporting_font,
              fill=_rgb(SUPPORTING_HEX), anchor="ma")
    return canvas


def png_bytes(image):
    """Encode as an 8-bit RGB PNG with no metadata, so bytes are repeatable."""
    out = io.BytesIO()
    image.save(out, format="PNG", compress_level=PNG_COMPRESS_LEVEL)
    return out.getvalue()


def compose_png(raw, headline, supporting):
    return png_bytes(compose(raw, headline, supporting))



def read_captions(path=CAPTIONS_PATH):
    """{shot-id: (headline, supporting)} from captions.md, in file order."""
    captions = {}
    current = None
    fields = {}
    with open(path, encoding="utf-8") as f:
        lines = f.read().splitlines()
    for line in lines + ["## END"]:
        if line.startswith("## "):
            if current is not None:
                if "Headline" not in fields or "Supporting" not in fields:
                    raise ValueError("{0}: captions.md entry needs a Headline: and a "
                                     "Supporting: line".format(current))
                captions[current] = (fields["Headline"], fields["Supporting"])
            current = line[3:].strip()
            fields = {}
            continue
        for key in ("Headline", "Supporting"):
            if current is not None and line.startswith(key + ":"):
                fields[key] = line.split(":", 1)[1].strip()
    captions.pop("END", None)
    return captions


def caption_problems(shot_id, headline, supporting):
    """Why a caption does not fit its one allowed line, as rendered; [] if it fits."""
    headline_font, supporting_font = _fonts()
    problems = []
    for kind, text, font in (("headline", headline, headline_font),
                             ("supporting line", supporting, supporting_font)):
        if not text or not text.strip():
            problems.append("{0}: the {1} is empty".format(shot_id, kind))
            continue
        if "\n" in text:
            problems.append("{0}: the {1} has more than one line".format(shot_id, kind))
            continue
        width = font.getlength(text)
        if width > CANVAS_WIDTH_PX:
            problems.append("{0}: the {1} is {2:.0f} px wide as rendered, wider than the "
                            "{3} px canvas".format(shot_id, kind, width, CANVAS_WIDTH_PX))
    return problems


def read_shot_ids(path=SPEC_PATH):
    """The STORE-SHOT IDs of the spec's "The shots" table, in listing order."""
    with open(path, encoding="utf-8") as f:
        section = f.read().split("\n## The shots", 1)[1].split("\n## ", 1)[0]
    return [m.group(1) for m in map(SHOT_ROW.match, section.splitlines()) if m]


def output_name(position, shot_id):
    """`<listing position>_<shot id>.png`, so Play's order follows the spec."""
    return "{0}_{1}.png".format(position, shot_id)


def traceability_problems(spec_ids, caption_ids, file_names):
    """Mismatches between the spec's shot IDs, the captions and the files."""
    problems = []
    for shot_id in spec_ids:
        if shot_id not in caption_ids:
            problems.append("{0} has no entry in captions.md".format(shot_id))
    for shot_id in caption_ids:
        if shot_id not in spec_ids:
            problems.append("captions.md entry {0} is not a shot in the spec".format(shot_id))
    expected = [output_name(n, shot_id) for n, shot_id in enumerate(spec_ids, start=1)]
    for name in expected:
        if name not in file_names:
            problems.append("{0} has no screenshot file {1}".format(name.split("_", 1)[1][:-4], name))
    for name in file_names:
        if name not in expected:
            problems.append("{0} does not trace to a spec shot in listing order".format(name))
    return problems


def expected_outputs():
    """{file name: PNG bytes} for every spec shot, composed from its raw capture."""
    captions = read_captions()
    outputs = {}
    for position, shot_id in enumerate(read_shot_ids(), start=1):
        headline, supporting = captions[shot_id]
        with Image.open(os.path.join(RAW_DIR, shot_id + ".png")) as raw:
            raw.load()
            outputs[output_name(position, shot_id)] = compose_png(raw, headline, supporting)
    return outputs


def _preflight():
    """Caption and traceability problems that stop composing altogether."""
    spec_ids = read_shot_ids()
    captions = read_captions()
    problems = traceability_problems(spec_ids, list(captions), [
        output_name(n, s) for n, s in enumerate(spec_ids, start=1)])
    for shot_id in spec_ids:
        if shot_id in captions:
            problems += caption_problems(shot_id, *captions[shot_id])
        if not os.path.isfile(os.path.join(RAW_DIR, shot_id + ".png")):
            problems.append("{0} has no raw capture in store/screenshots/raw/".format(shot_id))
    return problems


def write_outputs():
    """Compose every shot and write it to all three fastlane folders."""
    problems = _preflight()
    if problems:
        return problems
    outputs = expected_outputs()
    for folder in OUTPUT_FOLDERS:
        path = os.path.join(FASTLANE_IMAGES_DIR, folder)
        os.makedirs(path, exist_ok=True)
        for name in os.listdir(path):
            if name.endswith(".png") and name not in outputs:
                os.remove(os.path.join(path, name))
        for name, data in outputs.items():
            with open(os.path.join(path, name), "wb") as f:
                f.write(data)
    return []


def check_outputs():
    """Verify only: recompose and compare with the committed files, byte for byte."""
    problems = _preflight()
    if problems:
        return problems
    outputs = expected_outputs()
    for folder in OUTPUT_FOLDERS:
        path = os.path.join(FASTLANE_IMAGES_DIR, folder)
        present = sorted(os.listdir(path)) if os.path.isdir(path) else []
        problems += ["{0}/{1}".format(folder, p) for p in
                     traceability_problems(read_shot_ids(), list(read_captions()), present)]
        for name, data in outputs.items():
            target = os.path.join(path, name)
            if not os.path.isfile(target):
                continue
            with open(target, "rb") as f:
                if f.read() != data:
                    problems.append("{0}/{1} is out of date: re-run "
                                    "art-source/store/compose_screenshots.py".format(folder, name))
    return problems


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n", 1)[0])
    parser.add_argument("--check", action="store_true",
                        help="verify the committed screenshots; never write")
    args = parser.parse_args(argv)
    problems = check_outputs() if args.check else write_outputs()
    for problem in problems:
        print("error: " + problem, file=sys.stderr)
    if not problems:
        print("store screenshots {0}".format("up to date" if args.check else "written"))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
