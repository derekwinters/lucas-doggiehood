#!/usr/bin/env python3
"""Build the UI chrome kit (#842): layered SVG sources and 1x/2x PNG exports for the
shared buttons, chip, panel shell, content cards, name tag and scrim, in both UI
themes (Collar & Tag and Jelly Toybox).

Deterministic: every output is written from scratch from the constants below, and
`--check` re-renders everything in memory and compares it byte for byte with the files
on disk, failing on any missing, stale or unexpected export.

    pip install cairosvg
    python3 art-source/ui/build_kit.py           # build, then self-check
    python3 art-source/ui/build_kit.py --check   # self-check only (exit 1 on drift)

Every colour is read from the shipped paint table (Assets/Scripts/Core/Ui/UiThemes.cs)
and every paint size from the UGUI painter (Assets/Scripts/Unity/ThemedElement.cs);
test_build_kit.py holds the kit to both. Coordinates are pixels at the 1920x1200
reference.
"""
from __future__ import annotations

import argparse
import sys
from dataclasses import dataclass, replace
from pathlib import Path

HERE = Path(__file__).resolve().parent
KIT = "kit"

COLLAR = "collar-and-tag"
JELLY = "jelly-toybox"
SHARED = "shared"
THEMES = (COLLAR, JELLY)

# --------------------------------------------------------------------------
# Colours: UiThemes.cs constant name -> hex (checked against the C# source)
# --------------------------------------------------------------------------
SOURCE_HEX = {
    # Collar & Tag
    "LeafGreen": "#78AE34",
    "CollarRed": "#D64545",
    "BoneCream": "#EFE0C2",
    "DisabledGrey": "#DCD6CB",
    "PanelCream": "#FFF6E5",
    "PaneCream": "#F6EAD0",
    "RowCream": "#FFFBF1",
    "SteelLight": "#F4F7F9",
    "SteelDark": "#AEB9C4",
    "CollarBandHex": "#D64545",
    "CollarStudHex": "#F4F7F9",
    "ShadowNavy": "#22313F",
    # Jelly Toybox
    "SkyTop": "#6CCBFF",
    "SkyBottom": "#2F87E6",
    "LimeTop": "#A2EE62",
    "LimeBottom": "#3FAD27",
    "OrangeTop": "#FFC861",
    "OrangeBottom": "#FF7A1A",
    "CandyNeutralTop": "#F6F8FC",
    "CandyNeutralBottom": "#BCC8DB",
    "PinkTop": "#FF8CD9",
    "PinkBottom": "#D63AA8",
    "JellyDisabledTop": "#E4E8EE",
    "JellyDisabledBottom": "#BFC6D1",
    "JellyCardWhite": "#FFFFFF",
    "JellyCardTint": "#EAF5FF",
    "JellyRim": "#FFFFFF",
    "JellyShadow": "#12306B",
    "White": "#FFFFFF",
    # Not themed: the one scrim every centred modal uses (ConfirmationDialog.ScrimColor)
    "ScrimColor": "#2E2A26",
}
SHARED_NON_THEME_HEX = {"ScrimColor"}

# Shadow colour and opacity per theme (UiThemes ShadowNavy/CollarShadowAlpha,
# JellyShadow/JellyShadowAlpha). No blur in either theme.
THEME_SHADOW = {
    COLLAR: (SOURCE_HEX["ShadowNavy"], 0.28),
    JELLY: (SOURCE_HEX["JellyShadow"], 0.45),
}
SHADOW_LARGE = 8   # CollarShadowOffsetPx / JellyShadowOffsetPx
SHADOW_SMALL = 5   # CollarSmallShadowOffsetPx / JellySmallShadowOffsetPx
JELLY_RIM = 6      # JellyRimPx

# Gloss highlight (ThemedElement Highlight* constants)
HIGHLIGHT_ALPHA = 0.38
HIGHLIGHT_INSET = 8
HIGHLIGHT_TOP_INSET = 6
HIGHLIGHT_BOTTOM_SHARE = 0.5
HIGHLIGHT_RADIUS_SHARE = 0.3

# Collar band and studs (ThemedElement CollarBand* / Stud* constants)
COLLAR_BAND_TOP_INSET = 12
COLLAR_BAND_HEIGHT = 16
COLLAR_BAND_SIDE_INSET = 18
COLLAR_BAND_RADIUS = 8
STUD_COUNT = 5
STUD_DIAMETER = 8

# Dog bone (BoneGeometry.BarToButtonRatio)
BONE_BAR_RATIO = 56 / 96

# Scrim (ConfirmationDialog / DogProfileOverlay / SettingsPanel ScrimColor)
SCRIM_ALPHA = 0.46
SCRIM_SWATCH = 16

# --------------------------------------------------------------------------
# Layout sizes (shared by both themes; docs/specs/ui/shared-components.md and the
# screens' layout constants). Widths are representative: every piece is 9-sliced.
# --------------------------------------------------------------------------
PANEL_RADIUS = 40                 # PanelRadiusPx
PANEL_SIZE = (640, 360)
BUTTON_HEIGHTS = (96, 72, 56)     # PillButton HeightPx; CloseButtonSizePx/DebugActionHeightPx; 56 px reset buttons
BUTTON_WIDTHS = {96: 320, 72: 240, 56: 192}
BUTTON_PADDING_X = 48             # PillButton PaddingXPx (leading-icon slot inset)
BUTTON_ICON_GAP = 16              # PillButton IconGapPx
CHIP_SIZE = (160, 56)             # breed chip / level badge height
NAME_TAG_SIZE = (200, 56)         # ConversationPresenter NameTagHeightPx
PANE_SIZE, PANE_RADIUS = (320, 200), 28            # SettingsPanel PaneRadiusPx
ROW_SIZE, ROW_RADIUS = (480, 96), 24               # ResidentRowRadiusPx
STAT_TILE_SIZE, STAT_TILE_RADIUS = (200, 120), 24  # StatTileRadiusPx

ROLES = ("positive", "primary", "neutral", "disabled")
PRESSABLE_ROLES = ("positive", "primary", "neutral")
THEME_ONLY = {"collar-stud"}

LAYERS = ("shadow", "rim", "fill", "highlight", "collar-band", "studs", "icon-slot")


@dataclass(frozen=True)
class Style:
    shape: str            # "bone", "pill", "rect", "disc"
    top: str              # UiThemes name of the top (or flat) fill colour
    bottom: str           # UiThemes name of the bottom fill colour
    rim: int = 0
    shadow_offset: int = 0
    highlight: bool = False
    collar_band: bool = False


def _collar(shape, top, bottom=None, shadow=0, band=False):
    return Style(shape, top, bottom or top, 0, shadow, False, band)


def _jelly(shape, top, bottom, shadow=SHADOW_LARGE, highlight=True, rim=JELLY_RIM):
    return Style(shape, top, bottom, rim, shadow, highlight)


# The paint table, per theme, for the elements this kit draws (UiThemes.cs).
STYLES = {
    COLLAR: {
        "panel": _collar("rect", "PanelCream", shadow=SHADOW_LARGE, band=True),
        "pane": _collar("rect", "PaneCream"),
        "row": _collar("rect", "RowCream"),
        "stat-tile": _collar("rect", "PaneCream"),
        "button-positive": _collar("bone", "LeafGreen", shadow=SHADOW_SMALL),
        "button-primary": _collar("bone", "CollarRed", shadow=SHADOW_SMALL),
        "button-neutral": _collar("bone", "BoneCream", shadow=SHADOW_SMALL),
        "button-disabled": _collar("bone", "DisabledGrey"),
        "name-tag": _collar("bone", "SteelLight", "SteelDark", shadow=SHADOW_SMALL),
        "chip": _collar("pill", "SteelLight", "SteelDark"),
        "collar-stud": _collar("disc", "CollarStudHex"),
    },
    JELLY: {
        "panel": _jelly("rect", "SkyTop", "SkyBottom", SHADOW_LARGE, highlight=False),
        "pane": Style("rect", "JellyCardWhite", "JellyCardWhite"),
        "row": Style("rect", "JellyCardWhite", "JellyCardWhite"),
        "stat-tile": Style("rect", "JellyCardTint", "JellyCardTint"),
        "button-positive": _jelly("pill", "LimeTop", "LimeBottom"),
        "button-primary": _jelly("pill", "OrangeTop", "OrangeBottom"),
        "button-neutral": _jelly("pill", "CandyNeutralTop", "CandyNeutralBottom"),
        "button-disabled": _jelly("pill", "JellyDisabledTop", "JellyDisabledBottom",
                                  SHADOW_SMALL, highlight=False),
        "name-tag": _jelly("pill", "PinkTop", "PinkBottom", SHADOW_SMALL),
        "chip": _jelly("pill", "CandyNeutralTop", "CandyNeutralBottom", 0),
    },
}


@dataclass(frozen=True)
class Piece:
    theme: str
    name: str
    style: Style
    canvas: tuple         # (w, h) of the artboard
    tap: tuple            # (x, y, w, h): the tap rect, identical in both themes
    fill: tuple           # (x, y, w, h): where the fill sits (moved down when pressed)
    fill_radius: float
    pressed: bool
    nine_slice: tuple | None  # (left, top, right, bottom) borders, px at 1x

    @property
    def key(self) -> str:
        return f"{self.theme}/{self.name}"

    @property
    def rim_rect(self) -> tuple:
        x, y, w, h = self.fill
        r = self.style.rim
        return (x - r, y - r, w + 2 * r, h + 2 * r)

    @property
    def rim_radius(self) -> float:
        return self.fill_radius + self.style.rim


def bone_bar(height: float) -> float:
    return height * BONE_BAR_RATIO


def _margins(element: str) -> tuple:
    """(side, top, bottom) around the tap rect: room for the widest rim and the
    deepest shadow either theme paints, so both themes share one artboard."""
    styles = [STYLES[t][element] for t in THEMES if element in STYLES[t]]
    side = max(s.rim for s in styles)
    bottom = max(s.rim + s.shadow_offset for s in styles)
    return side, side, bottom


def _piece(theme, name, element, size, radius, pressed=False, stretch=True):
    style = STYLES[theme][element]
    w, h = size
    side, top, bottom = _margins(element)
    tap = (side, top, w, h)
    drop = style.shadow_offset if pressed else 0
    fill = (side, top + drop, w, h)
    canvas = (w + 2 * side, h + top + bottom)
    nine = None
    if stretch:
        corner = radius
        t = top + corner
        nine = (side + corner, t, side + corner, canvas[1] - t if style.shape != "rect" else bottom + corner)
    return Piece(theme, name, style, canvas, tap, fill, radius, pressed, nine)


def pieces() -> list:
    out = []
    for theme in THEMES:
        for h in BUTTON_HEIGHTS:
            size = (BUTTON_WIDTHS[h], h)
            for role in ROLES:
                element = f"button-{role}"
                out.append(_piece(theme, f"{element}-{h}", element, size, h / 2))
                if role in PRESSABLE_ROLES:
                    out.append(_piece(theme, f"{element}-{h}-pressed", element, size, h / 2, pressed=True))
        out.append(_piece(theme, f"chip-{CHIP_SIZE[1]}", "chip", CHIP_SIZE, CHIP_SIZE[1] / 2))
        out.append(_piece(theme, f"name-tag-{NAME_TAG_SIZE[1]}", "name-tag", NAME_TAG_SIZE, NAME_TAG_SIZE[1] / 2))
        out.append(_piece(theme, "panel", "panel", PANEL_SIZE, PANEL_RADIUS))
        out.append(_piece(theme, "pane", "pane", PANE_SIZE, PANE_RADIUS))
        out.append(_piece(theme, "row", "row", ROW_SIZE, ROW_RADIUS))
        out.append(_piece(theme, "stat-tile", "stat-tile", STAT_TILE_SIZE, STAT_TILE_RADIUS))
        if "collar-stud" in STYLES[theme]:
            out.append(_piece(theme, "collar-stud", "collar-stud", (STUD_DIAMETER, STUD_DIAMETER),
                              STUD_DIAMETER / 2, stretch=False))
    return [_normalise(p) for p in out]


def _normalise(p: Piece) -> Piece:
    """Integer borders where they are whole numbers (README and Unity use ints)."""
    if p.nine_slice is None:
        return p
    return replace(p, nine_slice=tuple(int(v) if float(v).is_integer() else v for v in p.nine_slice))


def piece(theme: str, name: str) -> Piece:
    for p in pieces():
        if p.theme == theme and p.name == name:
            return p
    raise KeyError(f"{theme}/{name}")


# --------------------------------------------------------------------------
# SVG
# --------------------------------------------------------------------------
def n(v: float) -> str:
    """Deterministic, compact number formatting."""
    s = f"{v:.3f}".rstrip("0").rstrip(".")
    return "0" if s in ("-0", "") else s


def rounded_rect_path(x, y, w, h, r, ry=None) -> str:
    """Rounded rect; `ry` (default `r`) gives elliptical corners, as Unity draws a
    sliced sprite whose border is taller than half the rect."""
    rx = min(r, w / 2)
    ry = min(r if ry is None else ry, h / 2)
    if rx <= 0 or ry <= 0:
        return f"M{n(x)} {n(y)}H{n(x + w)}V{n(y + h)}H{n(x)}Z"
    a = f"A{n(rx)} {n(ry)} 0 0 1"
    return (f"M{n(x + rx)} {n(y)}H{n(x + w - rx)}"
            f"{a} {n(x + w)} {n(y + ry)}V{n(y + h - ry)}"
            f"{a} {n(x + w - rx)} {n(y + h)}H{n(x + rx)}"
            f"{a} {n(x)} {n(y + h - ry)}V{n(y + ry)}"
            f"{a} {n(x + rx)} {n(y)}Z")


def bone_path(x, y, w, h) -> str:
    """One closed outline: the bar (BoneGeometry.Layout) united with its four knobs.
    Knobs of radius k sit centred on the bar's top and bottom edges at each end."""
    k = (h - bone_bar(h)) / 2
    L, R, T, B = x, x + w, y, y + h
    big = f"A{n(k)} {n(k)} 0 1 1"
    return (f"M{n(L + 2 * k)} {n(T + k)}H{n(R - 2 * k)}"
            f"{big} {n(R - k)} {n(T + 2 * k)}V{n(B - 2 * k)}"
            f"{big} {n(R - 2 * k)} {n(B - k)}H{n(L + 2 * k)}"
            f"{big} {n(L + k)} {n(B - 2 * k)}V{n(T + 2 * k)}"
            f"{big} {n(L + 2 * k)} {n(T + k)}Z")


def shape_path(shape, rect, radius) -> str:
    x, y, w, h = rect
    if shape == "bone":
        return bone_path(x, y, w, h)
    return rounded_rect_path(x, y, w, h, radius)


def _paint(style: Style, rect, gid: str):
    top, bottom = SOURCE_HEX[style.top], SOURCE_HEX[style.bottom]
    if top == bottom:
        return top, ""
    _, y, _, h = rect
    grad = (f'<linearGradient id="{gid}" gradientUnits="userSpaceOnUse" x1="0" y1="{n(y)}" '
            f'x2="0" y2="{n(y + h)}"><stop offset="0" stop-color="{top}"/>'
            f'<stop offset="1" stop-color="{bottom}"/></linearGradient>')
    return f"url(#{gid})", grad


def svg_for(p: Piece, only: set | None = None) -> str:
    keep = (lambda layer: only is None or layer in only)
    s = p.style
    W, H = p.canvas
    defs = []
    body = []
    outer_rect = p.rim_rect if s.rim > 0 else p.fill
    outer_radius = p.rim_radius if s.rim > 0 else p.fill_radius

    if keep("shadow") and s.shadow_offset > 0 and not p.pressed:
        colour, opacity = THEME_SHADOW[p.theme]
        x, y, w, h = outer_rect
        d = shape_path(s.shape, (x, y + s.shadow_offset, w, h), outer_radius)
        body.append(f'<g id="shadow"><path d="{d}" fill="{colour}" fill-opacity="{n(opacity)}"/></g>')

    if keep("rim") and s.rim > 0:
        d = shape_path(s.shape, p.rim_rect, p.rim_radius)
        body.append(f'<g id="rim"><path d="{d}" fill="{SOURCE_HEX["JellyRim"]}"/></g>')

    fill_d = shape_path(s.shape, p.fill, p.fill_radius)
    if keep("fill"):
        paint, grad = _paint(s, p.fill, "fill-gradient")
        if grad:
            defs.append(grad)
        body.append(f'<g id="fill"><path d="{fill_d}" fill="{paint}"/></g>')

    if keep("highlight") and s.highlight:
        x, y, w, h = p.fill
        hx, hy = x + HIGHLIGHT_INSET, y + HIGHLIGHT_TOP_INSET
        hw, hh = w - 2 * HIGHLIGHT_INSET, h * HIGHLIGHT_BOTTOM_SHARE - HIGHLIGHT_TOP_INSET
        # ThemedElement: corner radius min(fill radius, height x 0.3); the sliced
        # sprite then squashes that border to the gloss's own half-height.
        hr = min(p.fill_radius, h * HIGHLIGHT_RADIUS_SHARE)
        defs.append(f'<clipPath id="fill-clip"><path d="{fill_d}"/></clipPath>')
        body.append(f'<g id="highlight" clip-path="url(#fill-clip)"><path d="{rounded_rect_path(hx, hy, hw, hh, hr, min(hr, hh / 2))}" '
                    f'fill="{SOURCE_HEX["White"]}" fill-opacity="{n(HIGHLIGHT_ALPHA)}"/></g>')

    if s.collar_band:
        x, y, w, _ = p.fill
        bx, by = x + COLLAR_BAND_SIDE_INSET, y + COLLAR_BAND_TOP_INSET
        bw = w - 2 * COLLAR_BAND_SIDE_INSET
        if keep("collar-band"):
            body.append(f'<g id="collar-band"><path d="{rounded_rect_path(bx, by, bw, COLLAR_BAND_HEIGHT, COLLAR_BAND_RADIUS)}" '
                        f'fill="{SOURCE_HEX["CollarBandHex"]}"/></g>')
        if keep("studs"):
            studs = []
            for i in range(STUD_COUNT):
                cx = bx + bw * (i + 1) / (STUD_COUNT + 1)
                cy = by + COLLAR_BAND_HEIGHT / 2
                studs.append(f'<circle class="stud" cx="{n(cx)}" cy="{n(cy)}" r="{n(STUD_DIAMETER / 2)}" '
                             f'fill="{SOURCE_HEX["CollarStudHex"]}"/>')
            body.append(f'<g id="studs">{"".join(studs)}</g>')

    if keep("icon-slot") and p.name.startswith("button-"):
        x, y, _, h = p.fill
        # Empty on purpose: icons are per-screen art and the label is live text.
        # The slot starts PaddingXPx in from the left; IconGapPx separates it from the label.
        body.append(f'<g id="icon-slot" data-x="{n(x + BUTTON_PADDING_X)}" data-center-y="{n(y + h / 2)}" '
                    f'data-gap="{BUTTON_ICON_GAP}"/>')

    defs_xml = f"<defs>{''.join(defs)}</defs>" if defs else ""
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{n(W)}" height="{n(H)}" '
            f'viewBox="0 0 {n(W)} {n(H)}">\n<title>{p.key}</title>\n{defs_xml}\n'
            + "\n".join(body) + "\n</svg>\n")


def scrim_svg() -> str:
    s = SCRIM_SWATCH
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{s}" height="{s}" viewBox="0 0 {s} {s}">\n'
            f'<title>shared/scrim</title>\n'
            f'<g id="scrim"><rect width="{s}" height="{s}" fill="{SOURCE_HEX["ScrimColor"]}" '
            f'fill-opacity="{n(SCRIM_ALPHA)}"/></g>\n</svg>\n')


# --------------------------------------------------------------------------
# Exports and self-check
# --------------------------------------------------------------------------
SCALES = {"1x": 1, "2x": 2}
# Layers kept in the SVG but left out of the PNG export: the studs sit at fixed
# shares of the band, so a 9-sliced panel would smear them; collar-stud exports one.
PNG_OMITS = {"studs"}


def render(svg: str, scale: float) -> bytes:
    import cairosvg
    return cairosvg.svg2png(bytestring=svg.encode("utf-8"), scale=scale)


def expected_outputs() -> dict:
    """Every file the build writes, relative to this folder -> its exact bytes."""
    out = {}
    sources = [(f"{KIT}/{p.theme}", p.name, svg_for(p), svg_for(p, only=set(LAYERS) - PNG_OMITS))
               for p in pieces()]
    sources.append((f"{KIT}/{SHARED}", "scrim", scrim_svg(), scrim_svg()))
    for folder, name, svg, png_svg in sources:
        out[f"{folder}/{name}.svg"] = svg.encode("utf-8")
        for label, scale in SCALES.items():
            out[f"{folder}/png/{name}@{label}.png"] = render(png_svg, scale)
    return out


def check(outputs: dict | None = None) -> list:
    """Problems between a fresh in-memory build and the files on disk."""
    outputs = expected_outputs() if outputs is None else outputs
    problems = []
    for rel, data in sorted(outputs.items()):
        path = HERE / rel
        if not path.exists():
            problems.append(f"missing: {rel}")
        elif path.read_bytes() != data:
            problems.append(f"stale: {rel}")
    kit_dir = HERE / KIT
    if kit_dir.exists():
        for path in sorted(kit_dir.rglob("*")):
            rel = path.relative_to(HERE).as_posix()
            if path.is_file() and rel not in outputs:
                problems.append(f"unexpected: {rel}")
    return problems


def build() -> dict:
    outputs = expected_outputs()
    for rel, data in outputs.items():
        path = HERE / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
    return outputs


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--check", action="store_true", help="only compare a fresh build with the files on disk")
    args = parser.parse_args(argv)
    if not args.check:
        written = build()
        print(f"wrote {len(written)} files under {HERE.name}/{KIT}/")
    problems = check()
    if problems:
        print(f"self-check FAILED: {len(problems)} problem(s)")
        for line in problems[:40]:
            print("  " + line)
        return 1
    print(f"self-check passed: a fresh build matches all {len(expected_outputs())} files byte for byte")
    return 0


if __name__ == "__main__":
    sys.exit(main())
