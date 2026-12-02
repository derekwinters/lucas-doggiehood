#!/usr/bin/env python3
"""Build the UI chrome kit (#842), the HUD art (#843) and the world markers (#844):
layered SVG sources and 1x/2x PNG exports for the shared buttons, chip, panel shell,
content cards, name tag and scrim, the HUD currency chip, Settings gear button, toast
card and the Bone Coin token, and the speech bubble and the gold and grey expansion
locks, in both UI themes (Collar & Tag and Jelly Toybox).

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
import math
import sys
from dataclasses import dataclass, replace
from pathlib import Path

HERE = Path(__file__).resolve().parent
KIT = "kit"
HUD = "hud"
MARKERS = "markers"
OUTPUT_FOLDERS = (KIT, HUD, MARKERS)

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
    "Navy": "#22313F",
    "TennisBall": "#CFE23E",
    "TennisBallDark": "#A9BF22",
    "BrassLight": "#F8DE90",
    "BrassDark": "#C69628",
    "SteelRim": "#8896A3",
    "DisabledText": "#8E949B",
    "PawHex": "#8A6410",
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
    "GoldTop": "#FFE27A",
    "GoldBottom": "#F2A81A",
    "DiscBlueTop": "#63C2FF",
    "DiscBlueBottom": "#1E6FD6",
    "JellyDisabledTop": "#E4E8EE",
    "JellyDisabledBottom": "#BFC6D1",
    "JellyCardWhite": "#FFFFFF",
    "JellyCardTint": "#EAF5FF",
    "JellyRim": "#FFFFFF",
    "JellyShadow": "#12306B",
    "White": "#FFFFFF",
    "JellyBlueDark": "#1A5DB5",
    "JellyDisabledText": "#8A93A1",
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

# HUD (#843): docs/specs/ui/hud.md, toast.md and shared-components.md -> CurrencyChip.
HUD_CHIP_SIZE = (205, 88)         # HeightPx 88; width = ComputeChipWidth("128"), the hud.html sample
GEAR_SIZE = 88                    # GearButtonSizePx
TOAST_SIZE = (640, 88)            # ToastHeightPx 88; the toast.html sample (stretches to ToastMaxWidthPx 1080)
COIN_SLOT_INSET = 6 + 14          # OutlineThicknessPx + PaddingLeftPx (= ToastPaddingLeftPx)
COIN_SLOT_DIAMETER = 60           # CoinDiameterPx / ToastCoinDiameterPx

# Gear glyph (HudOverlay.DrawGearIcon): tooth discs orbiting a body disc, hub hole.
GEAR_TOOTH_COUNT = 8              # GearToothCount
GEAR_BODY_DIAMETER = 46           # GearBodyDiameterPx
GEAR_TOOTH_DIAMETER = 14          # GearToothDiameterPx
GEAR_TOOTH_ORBIT = 26             # GearToothOrbitRadiusPx
GEAR_HUB_DIAMETER = 18            # GearHubDiameterPx
GEAR_GLYPH_COLOUR = {"collar-and-tag": "Navy", "jelly-toybox": "White"}  # GearButton text colour
COIN_SLOT_PIECES = {"hud-chip", "toast"}

# --------------------------------------------------------------------------
# The coin token: the approved Bone Coin (#1023; docs/specs/world/art-style.md ->
# "Coin token: Bone Coin"). Drawn in a 100x100 box, exported at each in-game size.
# --------------------------------------------------------------------------
COIN_SIZES = (60, 56, 40)         # HUD chip and toast; onboarding reward button; Yes cost badge
COIN_BOX = 100
COIN_CENTRE = 50
COIN_RADIUS = 46
COIN_INNER_RIM_RADIUS = 38
COIN_INNER_RIM_WIDTH = 2
COIN_INNER_RIM_HIGHLIGHT_GAP = 1.6   # the pale line sits just inside the rim line
COIN_INNER_RIM_HIGHLIGHT_WIDTH = 1.2
COIN_EDGE_WIDTH = 3                  # Collar & Tag outer outline, inside the r=46 circle
BONE_BAR = (48, 14)
BONE_KNOB_RADIUS = 8.5
BONE_ANGLE = 35                      # rises from lower-left to upper-right
BONE_HIGHLIGHT_OFFSET = (-1.2, -1.2) # Collar & Tag emboss: highlight copy up-left
BONE_SHADOW_OFFSET = (2, 2)          # Collar & Tag emboss: shadow copy down-right
BONE_SHADOW_ALPHA = 0.75
JELLY_BONE_SHADOW_OFFSET = (0, 3)    # Jelly Toybox: soft shadow straight below the bone
JELLY_BONE_SHADOW_ALPHA = 0.55
JELLY_COIN_RIM = 0.035 * 2 * COIN_RADIUS  # white rim, 3.5% of the coin's diameter
JELLY_COIN_DROP = 3                  # navy drop edge below the coin
SHEEN = (36, 30, 20, 11, 0.35)       # Collar & Tag pale sheen: cx, cy, rx, ry, opacity
GLOSS = (50, 27, 31, 15, 0.35)       # Jelly Toybox gloss band over the top: cx, cy, rx, ry, opacity
GLINT = (30, 31, 6, 3.6, 0.85)       # Jelly Toybox specular glint, upper-left
HIGHLIGHT_TILT = -BONE_ANGLE         # sheen and glint lean with the bone

# Face gradient per theme: UiThemes constants (the coin's existing top and bottom).
COIN_FACE = {"collar-and-tag": ("BrassLight", "BrassDark"), "jelly-toybox": ("GoldTop", "GoldBottom")}
# Every other coin colour, exactly as the Bone Coin spec gives it.
COIN_HEX = {
    "collar-and-tag": {
        "edge": "#8F6610",
        "inner-rim": "#9C7212",
        "inner-rim-highlight": "#FFF6D2",
        "bone-top": "#EDC965",
        "bone-bottom": "#B5841C",
        "bone-highlight": "#FFF6D2",
        "bone-shadow": "#8F6610",
        "sheen": "#FFF6D2",
    },
    "jelly-toybox": {
        "drop-edge": "#12306B",
        "inner-rim": "#E0900E",
        "inner-rim-highlight": "#FFF3B0",
        "bone-top": "#F08A12",
        "bone-bottom": "#C85A06",
        "bone-shadow": "#A84A00",
    },
}

ROLES = ("positive", "primary", "neutral", "disabled")
PRESSABLE_ROLES = ("positive", "primary", "neutral")
THEME_ONLY = {"collar-stud"}

LAYERS = ("shadow", "rim", "fill", "highlight", "collar-band", "studs", "icon-slot",
          "coin-slot", "gear-glyph")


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
        # HUD (#843). The toast takes the panel's colours (#1025) but stays a pill
        # with the small shadow and no collar band.
        "hud-chip": _collar("pill", "SteelLight", "SteelDark", shadow=SHADOW_SMALL),
        "gear-button": _collar("disc", "TennisBall", "TennisBallDark", shadow=SHADOW_SMALL),
        "toast": _collar("pill", "PanelCream", shadow=SHADOW_SMALL),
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
        "hud-chip": _jelly("pill", "CandyNeutralTop", "CandyNeutralBottom", SHADOW_SMALL),
        "gear-button": _jelly("disc", "DiscBlueTop", "DiscBlueBottom", SHADOW_SMALL),
        "toast": _jelly("pill", "SkyTop", "SkyBottom", SHADOW_SMALL, highlight=False),
    },
}


# --------------------------------------------------------------------------
# World markers (#844): the speech bubble over a dog and the expansion lock.
# --------------------------------------------------------------------------
# Speech bubble: shared-components.md -> SpeechBubbleIndicator (HudOverlay mirrors it).
BUBBLE_DIAMETER = 104             # DiameterPx; the outer disc, rim included (as ThemedGui draws it)
BUBBLE_TAIL = 24                  # TailSizePx: a tail-sized disc at the bubble's lower left
BUBBLE_DOT = 13                   # DotDiameterPx
BUBBLE_DOT_COUNT = 3              # SpeechBubbleDotCount
BUBBLE_DOT_PITCH = 2              # SpeechBubbleDotPitchDiameters: dot centre spacing, in dot diameters
# UiThemes SpeechBubble paint, and (tail, dots) colours as HudOverlay.DrawSpeechBubbleIcon
# paints them: the tail takes the rim colour when there is a rim, else the text colour.
BUBBLE_STYLE = {
    COLLAR: _collar("disc", "SteelLight", "SteelDark", shadow=SHADOW_SMALL),
    JELLY: _jelly("disc", "CandyNeutralTop", "CandyNeutralBottom", SHADOW_SMALL),
}
BUBBLE_MARKS = {COLLAR: ("Navy", "Navy"), JELLY: ("JellyRim", "JellyBlueDark")}

# Expansion lock: a square world sprite, exported at 100 px (1x, the size of the Kenney
# locked.png it replaces) and 200 px (2x). Gold = affordable (UiThemes Emblem); grey =
# can't afford, the same drawing in the theme's disabled paint (Derek, 2026-12-01).
LOCK_BOX = 100
LOCK_CENTRE = (50, 56)            # the tag disc; the same place in both themes
LOCK_RADIUS = 38                  # outer radius, rim included
LOCK_STATES = ("gold", "grey")
LOCK_STYLE = {
    (COLLAR, "gold"): _collar("disc", "BrassLight", "BrassDark", shadow=SHADOW_SMALL),
    (COLLAR, "grey"): _collar("disc", "DisabledGrey", shadow=SHADOW_SMALL),
    (JELLY, "gold"): _jelly("disc", "GoldTop", "GoldBottom", SHADOW_SMALL),
    (JELLY, "grey"): _jelly("disc", "JellyDisabledTop", "JellyDisabledBottom", SHADOW_SMALL, highlight=False),
}
# The padlock stamp: the paw colour on brass, the emblem's mark colour on gold, and
# each theme's disabled text colour on the grey lock.
LOCK_STAMP = {
    (COLLAR, "gold"): "PawHex",
    (COLLAR, "grey"): "DisabledText",
    (JELLY, "gold"): "JellyBlueDark",
    (JELLY, "grey"): "JellyDisabledText",
}
LOCK_RING_THEMES = {COLLAR}       # art-style.md: Collar & Tag emblems hang from a small steel ring
LOCK_RING_PAINT = ("SteelLight", "SteelDark", "SteelRim")
LOCK_RING_CENTRE = (50, 14)       # behind the tag's top edge, so the tag hangs from it
LOCK_RING_OUTER = 10
LOCK_RING_INNER = 5.5
LOCK_RING_RIM_WIDTH = 1.5
# The padlock glyph, in the 100-unit lock box: a body with a keyhole and a U shackle.
PADLOCK_BODY_SIZE = (32, 24)
PADLOCK_BODY_TOP = 52
PADLOCK_BODY_RADIUS = 4
PADLOCK_SHACKLE_CENTRE_Y = 46     # centre of the shackle's arch; its legs run down into the body
PADLOCK_SHACKLE_OUTER = 11
PADLOCK_SHACKLE_WIDTH = 5
PADLOCK_SHACKLE_OVERLAP = 1       # legs reach into the body so the two fuse
PADLOCK_KEYHOLE_Y = 61
PADLOCK_KEYHOLE_RADIUS = 4
PADLOCK_KEYHOLE_SLOT = 9          # slot length below the keyhole centre
PADLOCK_KEYHOLE_SLOT_WIDTH = 3.5
MARKER_NAMES = ("speech-bubble",) + tuple(f"lock-{state}" for state in LOCK_STATES)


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
    folder: str = KIT

    @property
    def key(self) -> str:
        prefix = "" if self.folder == KIT else f"{self.folder}/"
        return f"{prefix}{self.theme}/{self.name}"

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


def _piece(theme, name, element, size, radius, pressed=False, stretch=True, folder=KIT):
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
    return Piece(theme, name, style, canvas, tap, fill, radius, pressed, nine, folder)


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


def hud_pieces() -> list:
    """The HUD chrome (#843): built from the kit's own styles and layer builder."""
    out = []
    for theme in THEMES:
        out.append(_piece(theme, "hud-chip", "hud-chip", HUD_CHIP_SIZE, HUD_CHIP_SIZE[1] / 2, folder=HUD))
        out.append(_piece(theme, "gear-button", "gear-button", (GEAR_SIZE, GEAR_SIZE), GEAR_SIZE / 2,
                          stretch=False, folder=HUD))
        out.append(_piece(theme, "toast", "toast", TOAST_SIZE, TOAST_SIZE[1] / 2, folder=HUD))
    return [_normalise(p) for p in out]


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
        clip, group = _highlight(fill_d, p.fill, p.fill_radius)
        defs.append(clip)
        body.append(group)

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

    if keep("coin-slot") and p.name in COIN_SLOT_PIECES:
        x, y, _, h = p.fill
        # Empty on purpose: the game draws the coin token (coin-<size> exports) here.
        body.append(f'<g id="coin-slot" data-x="{n(x + COIN_SLOT_INSET)}" data-center-y="{n(y + h / 2)}" '
                    f'data-diameter="{COIN_SLOT_DIAMETER}"/>')

    if keep("gear-glyph") and p.name == "gear-button":
        x, y, w, h = p.fill
        colour = SOURCE_HEX[GEAR_GLYPH_COLOUR[p.theme]]
        body.append(f'<g id="gear-glyph"><path d="{gear_glyph_path(x + w / 2, y + h / 2)}" '
                    f'fill="{colour}" fill-rule="evenodd"/></g>')

    defs_xml = f"<defs>{''.join(defs)}</defs>" if defs else ""
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{n(W)}" height="{n(H)}" '
            f'viewBox="0 0 {n(W)} {n(H)}">\n<title>{p.key}</title>\n{defs_xml}\n'
            + "\n".join(body) + "\n</svg>\n")


def _highlight(fill_d: str, rect, radius: float) -> tuple:
    """The gloss over the top half of a fill, clipped to it: (clipPath def, group)."""
    x, y, w, h = rect
    hx, hy = x + HIGHLIGHT_INSET, y + HIGHLIGHT_TOP_INSET
    hw, hh = w - 2 * HIGHLIGHT_INSET, h * HIGHLIGHT_BOTTOM_SHARE - HIGHLIGHT_TOP_INSET
    # ThemedElement: corner radius min(fill radius, height x 0.3); the sliced
    # sprite then squashes that border to the gloss's own half-height.
    hr = min(radius, h * HIGHLIGHT_RADIUS_SHARE)
    clip = f'<clipPath id="fill-clip"><path d="{fill_d}"/></clipPath>'
    group = (f'<g id="highlight" clip-path="url(#fill-clip)"><path d="{rounded_rect_path(hx, hy, hw, hh, hr, min(hr, hh / 2))}" '
             f'fill="{SOURCE_HEX["White"]}" fill-opacity="{n(HIGHLIGHT_ALPHA)}"/></g>')
    return clip, group


def gear_glyph_path(cx: float, cy: float) -> str:
    """One outline for HudOverlay's gear: GEAR_TOOTH_COUNT tooth discs fused onto the
    body disc, plus the hub as a second subpath (an evenodd hole)."""
    body_r, tooth_r, d = GEAR_BODY_DIAMETER / 2, GEAR_TOOTH_DIAMETER / 2, GEAR_TOOTH_ORBIT
    # where a tooth circle crosses the body circle, as an angle either side of the tooth
    a = (d * d + body_r * body_r - tooth_r * tooth_r) / (2 * d)
    half = math.atan2(math.sqrt(body_r * body_r - a * a), a)

    def on_body(t):
        return f"{n(cx + body_r * math.cos(t))} {n(cy + body_r * math.sin(t))}"

    parts = []
    for i in range(GEAR_TOOTH_COUNT):
        t = 2 * math.pi * i / GEAR_TOOTH_COUNT
        nxt = 2 * math.pi * (i + 1) / GEAR_TOOTH_COUNT
        if i == 0:
            parts.append(f"M{on_body(t - half)}")
        parts.append(f"A{n(tooth_r)} {n(tooth_r)} 0 1 1 {on_body(t + half)}")
        parts.append(f"A{n(body_r)} {n(body_r)} 0 0 1 {on_body(nxt - half)}")
    parts.append("Z")
    hub = GEAR_HUB_DIAMETER / 2
    parts.append(_circle_subpath(cx, cy, hub))
    return "".join(parts)


def _circle_subpath(cx, cy, r) -> str:
    return (f"M{n(cx + r)} {n(cy)}A{n(r)} {n(r)} 0 1 1 {n(cx - r)} {n(cy)}"
            f"A{n(r)} {n(r)} 0 1 1 {n(cx + r)} {n(cy)}Z")


# --------------------------------------------------------------------------
# Coin
# --------------------------------------------------------------------------
def _rotate(x, y):
    """Rotate a point about the coin centre so the bone rises BONE_ANGLE degrees
    from lower-left to upper-right (screen y points down)."""
    t = math.radians(BONE_ANGLE)
    return (COIN_CENTRE + x * math.cos(t) + y * math.sin(t),
            COIN_CENTRE - x * math.sin(t) + y * math.cos(t))


def bone_coin_path(dx: float = 0, dy: float = 0) -> str:
    """The stamped bone as one path: the bar plus a knob centred on each corner of
    the bar, all wound the same way so the nonzero fill is their union (one shape,
    so a translucent copy never doubles up where the parts overlap)."""
    bw, bh = BONE_BAR[0] / 2, BONE_BAR[1] / 2
    corners = [(-bw, -bh), (bw, -bh), (bw, bh), (-bw, bh)]
    pts = [_rotate(x, y) for x, y in corners]
    out = "M" + "L".join(f"{n(x + dx)} {n(y + dy)}" for x, y in pts) + "Z"
    for x, y in corners:
        cx, cy = _rotate(x, y)
        out += _circle_subpath(cx + dx, cy + dy, BONE_KNOB_RADIUS)
    return out


def _bone_extent_y() -> tuple:
    bw, bh = BONE_BAR[0] / 2, BONE_BAR[1] / 2
    ys = [_rotate(x, y)[1] for x in (-bw, bw) for y in (-bh, bh)]
    return min(ys) - BONE_KNOB_RADIUS, max(ys) + BONE_KNOB_RADIUS


def _vgrad(gid, top, bottom, y0, y1) -> str:
    return (f'<linearGradient id="{gid}" gradientUnits="userSpaceOnUse" x1="0" y1="{n(y0)}" '
            f'x2="0" y2="{n(y1)}"><stop offset="0" stop-color="{top}"/>'
            f'<stop offset="1" stop-color="{bottom}"/></linearGradient>')


def _ring(r, width, colour, cy=COIN_CENTRE) -> str:
    return (f'<circle cx="{n(COIN_CENTRE)}" cy="{n(cy)}" r="{n(r)}" fill="none" '
            f'stroke="{colour}" stroke-width="{n(width)}"/>')


def _ellipse(spec, colour, clip="", tilt=HIGHLIGHT_TILT) -> str:
    cx, cy, rx, ry, opacity = spec
    turn = f'transform="rotate({n(tilt)} {n(cx)} {n(cy)})" ' if tilt else ""
    return (f'<ellipse cx="{n(cx)}" cy="{n(cy)}" rx="{n(rx)}" ry="{n(ry)}" '
            f'{turn}fill="{colour}" fill-opacity="{n(opacity)}"{clip}/>')


def coin_canvas(theme: str, size: int) -> tuple:
    return (size, size)


def coin_svg(theme: str, size: int, only: set | None = None) -> str:
    """The Bone Coin at `size` px, drawn in its 100-unit box. Every part is a named
    group; `only` keeps just those groups (used by the tests)."""
    keep = (lambda layer: only is None or layer in only)
    c, hexes = COIN_CENTRE, COIN_HEX[theme]
    top, bottom = (SOURCE_HEX[name] for name in COIN_FACE[theme])
    jelly = theme == JELLY
    face_r = COIN_RADIUS - JELLY_COIN_RIM if jelly else COIN_RADIUS
    by0, by1 = _bone_extent_y()
    defs = [
        _vgrad("coin-face", top, bottom, c - face_r, c + face_r),
        _vgrad("coin-bone", hexes["bone-top"], hexes["bone-bottom"], by0, by1),
        f'<clipPath id="coin-face-clip"><circle cx="{n(c)}" cy="{n(c)}" r="{n(face_r)}"/></clipPath>',
    ]
    clip = ' clip-path="url(#coin-face-clip)"'
    groups = []

    def add(layer, xml):
        if keep(layer):
            groups.append(f'<g id="{layer}">{xml}</g>')

    rim_line = _ring(COIN_INNER_RIM_RADIUS, COIN_INNER_RIM_WIDTH, hexes["inner-rim"])
    rim_light = _ring(COIN_INNER_RIM_RADIUS - COIN_INNER_RIM_HIGHLIGHT_GAP, COIN_INNER_RIM_HIGHLIGHT_WIDTH,
                      hexes["inner-rim-highlight"])
    face = f'<circle cx="{n(c)}" cy="{n(c)}" r="{n(face_r)}" fill="url(#coin-face)"/>'
    bone = f'<path d="{bone_coin_path()}" fill="url(#coin-bone)"/>'
    if jelly:
        white = SOURCE_HEX["White"]
        add("drop-edge", f'<circle cx="{n(c)}" cy="{n(c + JELLY_COIN_DROP)}" r="{n(COIN_RADIUS)}" '
                         f'fill="{hexes["drop-edge"]}"/>')
        add("rim", f'<circle cx="{n(c)}" cy="{n(c)}" r="{n(COIN_RADIUS)}" fill="{white}"/>')
        add("face", face)
        add("gloss", _ellipse(GLOSS, white, clip, tilt=0))  # under the bone, so the bone stays solid
        add("inner-rim", rim_line + rim_light)
        sx, sy = JELLY_BONE_SHADOW_OFFSET
        add("bone-shadow", f'<path d="{bone_coin_path(sx, sy)}" fill="{hexes["bone-shadow"]}" '
                           f'fill-opacity="{n(JELLY_BONE_SHADOW_ALPHA)}"/>')
        add("bone", bone)
        add("glint", _ellipse(GLINT, white))
    else:
        add("face", face)
        add("sheen", _ellipse(SHEEN, hexes["sheen"], clip))
        edge_r = COIN_RADIUS - COIN_EDGE_WIDTH / 2
        add("edge", _ring(edge_r, COIN_EDGE_WIDTH, hexes["edge"]))
        add("inner-rim", rim_line + rim_light)
        sx, sy = BONE_SHADOW_OFFSET
        add("bone-shadow", f'<path d="{bone_coin_path(sx, sy)}" fill="{hexes["bone-shadow"]}" '
                           f'fill-opacity="{n(BONE_SHADOW_ALPHA)}"/>')
        hx, hy = BONE_HIGHLIGHT_OFFSET
        add("bone-highlight", f'<path d="{bone_coin_path(hx, hy)}" fill="{hexes["bone-highlight"]}"/>')
        add("bone", bone)
    key = f"{HUD}/{theme}/coin-{size}"
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" '
            f'viewBox="0 0 {COIN_BOX} {COIN_BOX}">\n<title>{key}</title>\n<defs>{"".join(defs)}</defs>\n'
            + "\n".join(groups) + "\n</svg>\n")


def scrim_svg() -> str:
    s = SCRIM_SWATCH
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{s}" height="{s}" viewBox="0 0 {s} {s}">\n'
            f'<title>shared/scrim</title>\n'
            f'<g id="scrim"><rect width="{s}" height="{s}" fill="{SOURCE_HEX["ScrimColor"]}" '
            f'fill-opacity="{n(SCRIM_ALPHA)}"/></g>\n</svg>\n')


# --------------------------------------------------------------------------
# World markers (#844)
# --------------------------------------------------------------------------
def marker_canvas(theme: str, name: str) -> tuple:
    """Artboard of a marker: identical in both themes (paint, never layout)."""
    if name == "speech-bubble":
        shadow = max(BUBBLE_STYLE[t].shadow_offset for t in THEMES)
        return (BUBBLE_DIAMETER, BUBBLE_DIAMETER + shadow)
    return (LOCK_BOX, LOCK_BOX)


def _disc_rect(cx, cy, r) -> tuple:
    return (cx - r, cy - r, 2 * r, 2 * r)


def _marker_svg(theme: str, name: str, groups: list, defs: list) -> str:
    W, H = marker_canvas(theme, name)
    defs_xml = f"<defs>{''.join(defs)}</defs>" if defs else ""
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{n(W)}" height="{n(H)}" '
            f'viewBox="0 0 {n(W)} {n(H)}">\n<title>{MARKERS}/{theme}/{name}</title>\n{defs_xml}\n'
            + "\n".join(groups) + "\n</svg>\n")


def _disc_shadow(style: Style, theme: str, outer: tuple, keep, groups: list):
    """The flat shadow of a themed disc whose outer edge (rim included, as ThemedGui
    draws it) is `outer`."""
    if keep("shadow") and style.shadow_offset > 0:
        x, y, w, h = outer
        colour, opacity = THEME_SHADOW[theme]
        d = shape_path("disc", (x, y + style.shadow_offset, w, h), w / 2)
        groups.append(f'<g id="shadow"><path d="{d}" fill="{colour}" fill-opacity="{n(opacity)}"/></g>')


def _disc_body(style: Style, outer: tuple, fill_layer: str, keep, defs: list, groups: list):
    """Rim, fill (named `fill_layer`) and gloss of a themed disc; the rim sits inside
    `outer`, so the outline is the same with or without one."""
    x, y, w, _ = outer
    r = w / 2
    if keep("rim") and style.rim > 0:
        groups.append(f'<g id="rim"><path d="{shape_path("disc", outer, r)}" fill="{SOURCE_HEX["JellyRim"]}"/></g>')
    fr = r - style.rim
    fill = (x + style.rim, y + style.rim, 2 * fr, 2 * fr)
    fill_d = shape_path("disc", fill, fr)
    if keep(fill_layer):
        paint, grad = _paint(style, fill, f"{fill_layer}-gradient")
        if grad:
            defs.append(grad)
        groups.append(f'<g id="{fill_layer}"><path d="{fill_d}" fill="{paint}"/></g>')
    if keep("highlight") and style.highlight:
        clip, group = _highlight(fill_d, fill, fr)
        defs.append(clip)
        groups.append(group)


def bubble_svg(theme: str, only: set | None = None) -> str:
    """The SpeechBubbleIndicator: tail, shadow, (rim,) body, (gloss,) three dots."""
    keep = (lambda layer: only is None or layer in only)
    style = BUBBLE_STYLE[theme]
    tail_colour, dot_colour = (SOURCE_HEX[name] for name in BUBBLE_MARKS[theme])
    defs, groups = [], []
    t = BUBBLE_TAIL / 2
    if keep("tail"):
        # Under the bubble, like HudOverlay.DrawSpeechBubbleIcon draws it first.
        groups.append(f'<g id="tail"><circle cx="{n(t)}" cy="{n(BUBBLE_DIAMETER - t)}" r="{n(t)}" '
                      f'fill="{tail_colour}"/></g>')
    outer = (0, 0, BUBBLE_DIAMETER, BUBBLE_DIAMETER)
    _disc_shadow(style, theme, outer, keep, groups)
    _disc_body(style, outer, "body", keep, defs, groups)
    if keep("dots"):
        c = BUBBLE_DIAMETER / 2
        pitch = BUBBLE_DOT * BUBBLE_DOT_PITCH
        first = c - pitch * (BUBBLE_DOT_COUNT - 1) / 2
        dots = "".join(f'<circle cx="{n(first + i * pitch)}" cy="{n(c)}" r="{n(BUBBLE_DOT / 2)}" '
                       f'fill="{dot_colour}"/>' for i in range(BUBBLE_DOT_COUNT))
        groups.append(f'<g id="dots">{dots}</g>')
    return _marker_svg(theme, "speech-bubble", groups, defs)


def padlock_path() -> str:
    """The padlock stamp as one nonzero-filled path: the body and the U shackle wound
    clockwise, the keyhole (round hole plus slot, one outline) wound the other way so
    it is cut out."""
    cx = LOCK_CENTRE[0]
    bw, bh = PADLOCK_BODY_SIZE
    body = rounded_rect_path(cx - bw / 2, PADLOCK_BODY_TOP, bw, bh, PADLOCK_BODY_RADIUS)
    ro, ri = PADLOCK_SHACKLE_OUTER, PADLOCK_SHACKLE_OUTER - PADLOCK_SHACKLE_WIDTH
    cy, leg = PADLOCK_SHACKLE_CENTRE_Y, PADLOCK_BODY_TOP + PADLOCK_SHACKLE_OVERLAP
    shackle = (f"M{n(cx - ro)} {n(leg)}V{n(cy)}A{n(ro)} {n(ro)} 0 0 1 {n(cx + ro)} {n(cy)}"
               f"V{n(leg)}H{n(cx + ri)}V{n(cy)}A{n(ri)} {n(ri)} 0 0 0 {n(cx - ri)} {n(cy)}V{n(leg)}Z")
    k, hw = PADLOCK_KEYHOLE_RADIUS, PADLOCK_KEYHOLE_SLOT_WIDTH / 2
    meet = PADLOCK_KEYHOLE_Y + math.sqrt(k * k - hw * hw)
    bottom = PADLOCK_KEYHOLE_Y + PADLOCK_KEYHOLE_SLOT
    keyhole = (f"M{n(cx + hw)} {n(bottom)}V{n(meet)}A{n(k)} {n(k)} 0 1 0 {n(cx - hw)} {n(meet)}"
               f"V{n(bottom)}Z")
    return shackle + body + keyhole


def lock_svg(theme: str, state: str, only: set | None = None) -> str:
    """The expansion lock: (steel ring,) shadow, (rim,) tag, (gloss,) padlock stamp.
    Gold and grey share every outline; only the paint changes."""
    keep = (lambda layer: only is None or layer in only)
    style = LOCK_STYLE[(theme, state)]
    defs, groups = [], []
    outer = _disc_rect(*LOCK_CENTRE, LOCK_RADIUS)
    _disc_shadow(style, theme, outer, keep, groups)
    if keep("ring") and theme in LOCK_RING_THEMES:
        top, bottom, rim = (SOURCE_HEX[name] for name in LOCK_RING_PAINT)
        rx, ry = LOCK_RING_CENTRE
        defs.append(_vgrad("ring-gradient", top, bottom, ry - LOCK_RING_OUTER, ry + LOCK_RING_OUTER))
        d = _circle_subpath(rx, ry, LOCK_RING_OUTER) + _circle_subpath(rx, ry, LOCK_RING_INNER)
        groups.append(f'<g id="ring"><path d="{d}" fill="url(#ring-gradient)" fill-rule="evenodd" '
                      f'stroke="{rim}" stroke-width="{n(LOCK_RING_RIM_WIDTH)}"/></g>')
    _disc_body(style, outer, "tag", keep, defs, groups)
    if keep("padlock-stamp"):
        groups.append(f'<g id="padlock-stamp"><path d="{padlock_path()}" '
                      f'fill="{SOURCE_HEX[LOCK_STAMP[(theme, state)]]}"/></g>')
    return _marker_svg(theme, f"lock-{state}", groups, defs)


def marker_svg(theme: str, name: str) -> str:
    if name == "speech-bubble":
        return bubble_svg(theme)
    return lock_svg(theme, name[len("lock-"):])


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
    sources += [(f"{HUD}/{p.theme}", p.name, svg_for(p), svg_for(p, only=set(LAYERS) - PNG_OMITS))
                for p in hud_pieces()]
    sources += [(f"{HUD}/{theme}", f"coin-{size}", coin_svg(theme, size), coin_svg(theme, size))
                for theme in THEMES for size in COIN_SIZES]
    sources += [(f"{MARKERS}/{theme}", name, marker_svg(theme, name), marker_svg(theme, name))
                for theme in THEMES for name in MARKER_NAMES]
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
    for folder in OUTPUT_FOLDERS:
        out_dir = HERE / folder
        if not out_dir.exists():
            continue
        for path in sorted(out_dir.rglob("*")):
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
        print(f"wrote {len(written)} files under {', '.join(f'{HERE.name}/{f}/' for f in OUTPUT_FOLDERS)}")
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
