#!/usr/bin/env python3
"""Build the UI chrome kit (#842), the HUD art (#843), the world markers (#844) and the
conversation panel and onboarding coach art (#845), the dog and house profile card art
(#847), the confirmation dialog and welcome pop-up references (#846) and the Settings menu
(#848): layered SVG sources and 1x/2x PNG
exports for the shared buttons, chip, panel shell, content cards, name tag and scrim, the
HUD currency chip, Settings gear button, toast card and the Bone Coin token, the speech
bubble and the gold and grey expansion locks, and the coach bar, paw badge, gesture arrow
and the conversation-panel and coach reference renders, and the shared close button and
portrait frames, the level pips, the two profile reference renders, the five popup
reference renders, and the Settings tabs, toggle switch, theme cards and three pane
reference renders, in both UI themes
(Collar & Tag and Jelly Toybox).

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
import re
import sys
from dataclasses import dataclass, replace
from pathlib import Path

HERE = Path(__file__).resolve().parent
KIT = "kit"
HUD = "hud"
MARKERS = "markers"
ONBOARDING = "onboarding"
CONVERSATION = "conversation"
SHARED_PIECES = "shared"   # pieces several screens reuse: close button, portrait frames (#847)
PROFILES = "profiles"
POPUPS = "popups"
SETTINGS = "settings"
OUTPUT_FOLDERS = (KIT, HUD, MARKERS, ONBOARDING, CONVERSATION, SHARED_PIECES, PROFILES, POPUPS, SETTINGS)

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
    "BrassText": "#6B4C0A",
    # Both themes: the graybox portrait fill, which ThemedRim also paints the outer step
    # of the Collar & Tag two-step portrait ring in
    "PortraitFill": "#C9C1B2",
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
SELECTED_CARD_RIM = 8  # SelectedCardRimPx: the selected theme card's rim, outside the card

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
          "coin-slot", "gear-glyph", "x-glyph")


@dataclass(frozen=True)
class Style:
    shape: str            # "bone", "pill", "rect", "disc"
    top: str              # UiThemes name of the top (or flat) fill colour
    bottom: str           # UiThemes name of the bottom fill colour
    rim: int = 0
    shadow_offset: int = 0
    highlight: bool = False
    collar_band: bool = False
    rim_colour: str = "JellyRim"  # UiThemes name of the rim (ThemeCardSelected's is its own)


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
        # Onboarding coach bar (#845): UiThemes CoachCard, painted exactly like the panel.
        "coach-bar": _collar("rect", "PanelCream", shadow=SHADOW_LARGE, band=True),
        # Profile cards (#847): UiThemes CloseButton, PipFilled (brass, no paw), PipEmpty.
        "close-button": _collar("disc", "SteelLight", "SteelDark", shadow=SHADOW_SMALL),
        "pip-filled": _collar("disc", "BrassLight", "BrassDark"),
        "pip-empty": _collar("disc", "DisabledGrey"),
        # Settings (#848): UiThemes TabActive / TabInactive, the toggle switch and theme cards.
        "tab-active": _collar("bone", "CollarRed", shadow=SHADOW_SMALL),
        "tab-inactive": _collar("bone", "SteelLight", "SteelDark", shadow=SHADOW_SMALL),
        "toggle-track-on": _collar("pill", "LeafGreen"),
        "toggle-track-off": _collar("pill", "DisabledGrey"),
        "toggle-knob": _collar("disc", "TennisBall", "TennisBallDark"),
        "theme-card": _collar("rect", "RowCream"),
        "theme-card-selected": Style("rect", "RowCream", "RowCream", SELECTED_CARD_RIM, rim_colour="CollarRed"),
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
        "coach-bar": _jelly("rect", "SkyTop", "SkyBottom", SHADOW_LARGE, highlight=False),
        "close-button": _jelly("disc", "CandyNeutralTop", "CandyNeutralBottom", SHADOW_SMALL),
        "pip-filled": _jelly("disc", "GoldTop", "GoldBottom", 0, rim=0),
        "pip-empty": _jelly("disc", "JellyDisabledTop", "JellyDisabledBottom", 0, highlight=False, rim=0),
        "tab-active": _jelly("pill", "OrangeTop", "OrangeBottom"),
        "tab-inactive": _jelly("pill", "CandyNeutralTop", "CandyNeutralBottom"),
        "toggle-track-on": _jelly("pill", "LimeTop", "LimeBottom", 0, highlight=False),
        "toggle-track-off": _jelly("pill", "JellyDisabledTop", "JellyDisabledBottom", 0, highlight=False),
        "toggle-knob": _jelly("disc", "CandyNeutralTop", "CandyNeutralBottom", 0, rim=0),
        "theme-card": Style("rect", "JellyCardWhite", "JellyCardWhite"),
        "theme-card-selected": Style("rect", "JellyCardWhite", "JellyCardWhite", SELECTED_CARD_RIM,
                                     rim_colour="OrangeBottom"),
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


# --------------------------------------------------------------------------
# Onboarding coach (#845): docs/specs/ui/onboarding-overlay.md and OnboardingOverlay.cs.
# --------------------------------------------------------------------------
COACH_SIZE = (900, 88)            # CoachWidthPx (the minimum width) x CoachHeightPx
COACH_RADIUS = COACH_SIZE[1] / 2  # a pill at 88 px; growing taller stretches the middle row
COACH_PAD_X = 34                  # CoachPadXPx: content inset after the outline
COACH_OUTLINE = 6                 # OutlineThicknessPx: the layout still insets the content by it
PHASE_TITLE_LEFT_INSET = 34       # PhaseTitleLeftInsetPx
PHASE_TITLE_OFFSET = 28           # PhaseTitleOffsetPx: the tab overlaps the bar's top edge by this
PHASE_TITLE_CONTENT_TOP = 48      # PhaseTitleContentTopPaddingPx
PHASE_TITLE_CONTENT_BOTTOM = 16   # PhaseTitleContentBottomPaddingPx

# Paw badge: UiThemes Emblem, with OnboardingOverlay.DrawPawBadge's paw (one pad, three
# toes) in the emblem's text colour.
PAW_BADGE_DIAMETER = 52           # PawDiameterPx
PAW_PAD_DIAMETER = 15             # PawPadDiameterPx
PAW_TOE_DIAMETER = 9              # PawToeDiameterPx
PAW_TOE_SPREAD = 12               # PawToeSpreadPx
PAW_TOE_RISE = 11                 # PawToeRisePx
PAW_CENTRE_TOE_EXTRA_RISE = 5     # PawCenterToeExtraRisePx
PAW_PAD_DROP = 6                  # PawPadDropPx
PAW_BADGE_STYLE = {
    COLLAR: _collar("disc", "BrassLight", "BrassDark", shadow=SHADOW_SMALL),
    JELLY: _jelly("disc", "GoldTop", "GoldBottom", SHADOW_SMALL),
}
PAW_COLOUR = {COLLAR: "BrassText", JELLY: "JellyBlueDark"}  # the Emblem text colour

# Gesture arrow: one arrow for both themes (not themed), pointing right; the game rotates
# it to the four directions. The outline is the onboarding-overlay.html wireframe arrow.
ARROW_LENGTH = 200                # ArrowLengthPx: shaft + head along the axis
ARROW_THICKNESS = 22              # ArrowThicknessPx: shaft width
ARROW_HEAD_SIZE = 56              # ArrowHeadSizePx: head span; the head is as long as it is wide
ARROW_OUTLINE = 6                 # ArrowOutlineThicknessPx: ink stroke centred on the outline
ARROW_FILL = "#FFC23C"            # CandyChrome.GoldColor (GestureFillColor)
ARROW_INK = "#2E2A26"             # CandyChrome.InkColor
# ArrowFillOpacity (0.92) is not baked in: the game applies it when it draws the arrow.

# --------------------------------------------------------------------------
# Conversation panel (#845): docs/specs/ui/conversation-panel.md and ConversationPresenter.cs.
# --------------------------------------------------------------------------
CONVERSATION_PANEL_WIDTH = 1040   # PanelWidthPx
CONVERSATION_PADDING = 40         # PaddingPx
CONVERSATION_NAME_TAG_OFFSET = 28 # NameTagOffsetPx
CONVERSATION_NAME_TAG_LEFT = 36   # NameTagLeftPx
CONVERSATION_ACTION_GAP = 20      # ActionGapPx
CONVERSATION_BUTTON_HEIGHT = 96   # ButtonHeightPx
CONVERSATION_BODY_TOP_GAP = 14    # BodyTopGapPx
CONVERSATION_BODY_ACTION_GAP = 30 # BodyActionGapPx
CONVERSATION_BODY_SAMPLE_HEIGHT = 96  # the mockup's two-line request: 2 x 34 px x 1.4 line height, rounded up
# The action row of the mockup: "Not now" then the accept pill, right-aligned.
CONVERSATION_BUTTONS = ("neutral", "positive")

# --------------------------------------------------------------------------
# Profile cards (#847): docs/specs/ui/dog-profile.md, house-profile.md and their
# overlays. The close button and portrait frames are shared with the welcome pop-up
# (#846) and Settings (#848).
# --------------------------------------------------------------------------
CLOSE_BUTTON_SIZE = 72            # CloseButtonSizePx (both profiles, WelcomePopup, SettingsPanel)
CLOSE_GLYPH_COLOUR = {COLLAR: "Navy", JELLY: "JellyBlueDark"}  # the CloseButton text colour
# The x-glyph layer is a mockup only (the game sets the 38 px ✕ as live text): two
# round-capped strokes about the size of that glyph's ink.
CLOSE_GLYPH_SPAN = 22
CLOSE_GLYPH_STROKE = 5

# Portrait frame: UiThemes PortraitRing, painted by ThemedRim around the live render.
PORTRAIT_FRAME_SIZE = 220         # PortraitSizePx / ThumbnailSizePx; 9-slices down to the 96 px avatar
RESIDENT_AVATAR_SIZE = 96         # ResidentAvatarSizePx
PORTRAIT_FRAME_CORNER = 0         # CandyChromeUgui.FrameCornerRadiusPx: the render's own corners are square
PORTRAIT_RIM = {COLLAR: 6, JELLY: 6}  # CollarPortraitRimPx / JellyRimPx
PORTRAIT_RIM_COLOUR = {COLLAR: "SteelRim", JELLY: "JellyRim"}
# The two-step ring (Collar & Tag only): ThemedRim's outer step, RingWidthMultiplier x the
# rim wide, directly behind the rim band, in the style's fill colour.
PORTRAIT_RING_STEP_MULTIPLIER = 2
PORTRAIT_RING_STEP_COLOUR = {COLLAR: "PortraitFill"}
# Round frames, diameter -> rim width (WelcomePopup: the 176 px medal with its 8 px ring,
# the 72 px member chips with 5 px).
PORTRAIT_ROUND = {176: 8, 72: 5}

PIP_DIAMETER = 28                 # LevelPipDiameterPx
PIP_STATES = ("filled", "empty")

# Card layout (DogProfileOverlay, HouseProfileOverlay).
PROFILE_WIDTH = 900               # ProfileWidthPx
PROFILE_PADDING = 48              # ProfilePaddingPx
PROFILE_TEXT_GAP = 36             # PortraitNameGapPx / ThumbnailTitleGapPx
PROFILE_FOOTER_TOP = 36           # FooterTopMarginPx
DOG_NAME_CHIP_GAP = 12            # NameChipGapPx: the breed chip sits this far below the portrait's middle
DOG_STATS_TOP = 40                # StatsTopMarginPx
DOG_STAT_GAP = 18                 # StatGapPx
DOG_STAT_HEIGHT = 104             # StatTileHeightPx
DOG_HOME_SIZE = (240, 96)         # HomeButtonWidthPx x HomeButtonHeightPx
HOUSE_TITLE_ROW_GAP = 14          # TitleRowGapPx: the badge sits this far below the thumbnail's middle
HOUSE_BADGE_SIZE = (150, 56)      # LevelBadgeWidthPx x LevelBadgeHeightPx
HOUSE_BADGE_GAP = 18              # LevelBadgeGapPx
HOUSE_PIP_COUNT = 4               # LevelPipCount
HOUSE_PIP_GAP = 12                # LevelPipGapPx
HOUSE_RESIDENTS_HEADER = (40, 26, 16)  # ResidentsHeader TopMarginPx, HeightPx, BottomMarginPx
HOUSE_ROW_HEIGHT = 120            # ResidentRowHeightPx
HOUSE_ROW_GAP = 16                # ResidentRowGapPx
HOUSE_ROW_PAD_X = 26              # ResidentRowPaddingXPx
HOUSE_CHIP_SIZE = (300, 52)       # BreedChipWidthPx x BreedChipHeightPx (the resident breed chip)
HOUSE_UPGRADE_SIZE = (320, 96)    # UpgradeButtonWidthPx x UpgradeButtonHeightPx
# The mockups' representative state: a level-2 house with two residents.
HOUSE_SAMPLE_LEVEL = 2
HOUSE_SAMPLE_RESIDENTS = 2
# The mockups' .close: top/right offsets from the card's padding box, inside the card's
# 6 px outline (the game places it flush in the corner today; the reference follows the mockup).
MOCKUP_CLOSE_TOP = -24
MOCKUP_CLOSE_RIGHT = -18
MOCKUP_CARD_OUTLINE = 6

# --------------------------------------------------------------------------
# Popups (#846): docs/specs/ui/confirmation-dialog.md and welcome-popup.md, their mockups
# and ConfirmationDialog.cs / WelcomePopup.cs. Reference renders only: every piece is
# already a kit (#842), coin (#843) or shared (#847) export. The retired onboarding
# reward panel is not drawn (Derek, 2026-12-01).
# --------------------------------------------------------------------------
REFERENCE_SCREEN = (1920, 1200)   # the references are the whole screen, card centred (DialogAnchor / WelcomeAnchor)
POPUP_CARD_OUTLINE = 6            # the mockups' .card border: content sits inside it
POPUP_BUTTON_HEIGHT = 96          # ButtonHeightPx (both popups)

CONFIRM_WIDTH = 760               # DialogWidthPx
CONFIRM_PADDING = 48              # DialogPaddingPx
CONFIRM_TITLE_BODY_GAP = 20       # TitleBodyGapPx
CONFIRM_ACTION_MARGIN = 40        # ActionRowMarginPx
CONFIRM_ACTION_GAP = 20           # ActionGapPx
CONFIRM_COIN_SIZE = 40            # CostCoinDiameterPx: the #843 coin-40 export
CONFIRM_COST_GAP = 8              # CostGapPx
# Text is live; the references reserve the mockup samples' line boxes, rounded up.
CONFIRM_TITLE_SAMPLE_HEIGHT = 49  # one 44 px line at a 1.1 line height
CONFIRM_BODY_SAMPLE_HEIGHT = 45   # one 32 px line at a 1.4 line height
# The Yes button's content as the mockup measures it ("Yes" and the "100" amount), centred
# the way ConfirmationDialog.LayoutYesButtonContent centres it.
YES_LABEL_SAMPLE_WIDTH = 66
COST_AMOUNT_SAMPLE_WIDTH = 67
CONFIRM_VARIANTS = ("plain", "cost", "disabled")
CONFIRM_NAMES = {"plain": "confirmation-reference", "cost": "confirmation-cost-reference",
                 "disabled": "confirmation-disabled-reference"}

WELCOME_WIDTH = 820               # WelcomeWidthPx
WELCOME_PADDING = 56              # WelcomePaddingPx
WELCOME_MEDAL = 176               # PortraitDiameterPx: #847's portrait-ring-176
WELCOME_MEDAL_OVERLAP = 88        # PortraitOverlapPx
WELCOME_HEADROOM = 96             # the mockup's .headroom under the medal
WELCOME_HEADING_NAME_GAP = 18     # HeadingNameGapPx
WELCOME_NAME_META_GAP = 8         # NameMetaGapPx
WELCOME_ACTION_MARGIN = 40        # MetaActionMarginPx
WELCOME_ACTION_MIN_WIDTH = 320    # ActionMinWidthPx: "Say hi!" fits, so the kit's 320 px button
WELCOME_MEMBER_CHIP = 72          # MemberChipDiameterPx: #847's portrait-ring-72
WELCOME_MEMBER_GAP = 20           # MemberChipGapPx
WELCOME_MEMBER_ROW_MARGIN = 28    # MemberRowMarginPx
WELCOME_MEMBER_NAME_GAP = 8       # MemberChipNameGapPx
WELCOME_HEADING_SAMPLE_HEIGHT = 114   # "Welcome to the neighborhood!": two 54 px lines at 1.05
WELCOME_NAME_SAMPLE_HEIGHT = 44       # one 40 px line at 1.1
WELCOME_META_SAMPLE_HEIGHT = 38       # one 30 px line at 1.25
WELCOME_MEMBER_NAME_SAMPLE_HEIGHT = 30  # one 20 px line at 1.5
WELCOME_VARIANTS = (1, 2)         # dogs: a single move-in, and the mockup's two-dog household
WELCOME_NAMES = {1: "welcome-reference", 2: "welcome-household-reference"}

# --------------------------------------------------------------------------
# Settings (#848): docs/specs/ui/settings.md, its mockup and SettingsPanel.cs. New pieces:
# the tab labels, the toggle switch and the theme card; everything else is a kit (#842)
# or shared (#847) export. The debug tuning menu stays drawn in code (Derek, 2026-12-01).
# --------------------------------------------------------------------------
SETTINGS_PANEL_SIZE = (1400, 820)     # SettingsPanelWidthPx x SettingsPanelHeightPx
SETTINGS_PANEL_PADDING = 48           # SettingsPanelPaddingPx
SETTINGS_SIDEBAR_WIDTH = 360          # SidebarWidthPx: the sidebar tab's width
SETTINGS_SIDEBAR_GAP = 40             # SidebarContentGapPx
SETTINGS_TAB_HEIGHT = 96              # TabHeightPx
SETTINGS_TAB_GAP = 16                 # TabGapPx (= DebugSubTabGapPx)
SETTINGS_SUBTAB_HEIGHT = 72           # DebugSubTabHeightPx (= DebugActionHeightPx)
SETTINGS_SUBTAB_COUNT = 4             # General / Visuals / Reports / Perf (DebugSubTabRoster)
SETTINGS_ROW_HEIGHT = 96              # DebugRowHeightPx
SETTINGS_ROW_GAP = 20                 # DebugRowGapPx (= DebugSubTabBarGapPx)
SETTINGS_ROW_RADIUS = 22              # DebugRowRadiusPx
SETTINGS_ACTION_WIDTH = 200           # DebugActionWidthPx: the action pill
TOGGLE_TRACK_SIZE = (104, 56)         # ToggleTrackWidthPx x ToggleTrackHeightPx
TOGGLE_KNOB = 44                      # ToggleKnobPx
TOGGLE_KNOB_INSET = 6                 # KnobInsetPx: knob edge to track edge
THEME_CARD_TOP = 96                   # ThemeCardTopPx: the heading band above the cards
THEME_CARD_HEIGHT = 380               # ThemeCardHeightPx
THEME_CARD_RADIUS = 28                # ThemeCardRadiusPx
THEME_CARD_GAP = 32                   # ThemeCardGapPx
THEME_CARD_PADDING = 28               # ThemeCardPaddingPx
THEME_PREVIEW_BUTTON = (220, 72)      # ThemePreviewButtonWidthPx x HeightPx (a Primary button)
THEME_PREVIEW_TAG = (190, 48)         # ThemePreviewTagWidthPx x HeightPx (a name tag)
THEME_PREVIEW_GAP = 24                # ThemePreviewGapPx: sample button to name tag
# Export widths: the shares the game gives each piece (every one 9-slices). The game's pane
# is the panel less its padding, the sidebar and the gap, and insets its content by the
# panel padding again: 1400 - 96 - 360 - 40 = 904, 808 inside.
SETTINGS_GAME_PANE_INNER = (SETTINGS_PANEL_SIZE[0] - 4 * SETTINGS_PANEL_PADDING - SETTINGS_SIDEBAR_WIDTH
                            - SETTINGS_SIDEBAR_GAP)
SETTINGS_SUBTAB_WIDTH = (SETTINGS_GAME_PANE_INNER - (SETTINGS_SUBTAB_COUNT - 1) * SETTINGS_TAB_GAP) // SETTINGS_SUBTAB_COUNT
THEME_CARD_WIDTH = (SETTINGS_GAME_PANE_INNER - THEME_CARD_GAP) // 2
TAB_WIDTHS = {SETTINGS_TAB_HEIGHT: SETTINGS_SIDEBAR_WIDTH, SETTINGS_SUBTAB_HEIGHT: SETTINGS_SUBTAB_WIDTH}
TAB_STATES = ("active", "inactive")
TOGGLE_STATES = ("on", "off")
THEME_CARD_STATES = ("theme-card", "theme-card-selected")
SETTINGS_PIECE_NAMES = tuple(f"tab-{state}-{h}" for h in TAB_WIDTHS for state in TAB_STATES) + tuple(
    f"toggle-track-{state}" for state in TOGGLE_STATES) + ("toggle-knob",) + THEME_CARD_STATES

# The references follow the settings.html mockup (state 1 About, state 4 Theme, state 2
# Debug), whose pane and rows carry the old Candy Cottage outlines the content insets by.
SETTINGS_PANEL_ORIGIN = (260, 190)    # mockup .panel left / top
SETTINGS_TITLE_HEIGHT = 52            # .ptitle: one 52 px line at line-height 1
SETTINGS_TITLE_GAP = 30               # .ptitle margin-bottom
SETTINGS_PANE_OUTLINE = 5             # .pane and .drow border
SETTINGS_PANE_PADDING = 44            # .pane padding (and the .cards left inset)
SETTINGS_ROW_PAD_X = 30               # .drow side padding: the toggle and action sit inside it
SETTINGS_PANES = ("about", "theme", "debug")
SETTINGS_TABS = {"about": ("about", "theme"), "theme": ("about", "theme"), "debug": ("about", "theme", "debug")}
SETTINGS_DEBUG_ROWS = ("toggle", "action", "action")  # the General sub-tab: fences (on), Add coins, Refresh
SETTINGS_REFERENCE_NAMES = {pane: f"settings-{pane}-reference" for pane in SETTINGS_PANES}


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


def _margins(elements) -> tuple:
    """(side, top, bottom) around the tap rect: room for the widest rim and the
    deepest shadow either theme paints (for any of `elements`, the states that swap
    in place), so both themes and those states share one artboard."""
    elements = (elements,) if isinstance(elements, str) else elements
    styles = [STYLES[t][e] for t in THEMES for e in elements if e in STYLES[t]]
    side = max(s.rim for s in styles)
    bottom = max(s.rim + s.shadow_offset for s in styles)
    return side, side, bottom


def _piece(theme, name, element, size, radius, pressed=False, stretch=True, folder=KIT, margin_of=None):
    style = STYLES[theme][element]
    w, h = size
    side, top, bottom = _margins(margin_of or element)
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
        body.append(f'<g id="rim"><path d="{d}" fill="{SOURCE_HEX[s.rim_colour]}"/></g>')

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

    if keep("x-glyph") and p.name == "close-button":
        # Mockup only: the game draws the ✕ as live text, so the PNG leaves this out.
        x, y, w, h = p.fill
        cx, cy, a = x + w / 2, y + h / 2, CLOSE_GLYPH_SPAN / 2
        d = (f"M{n(cx - a)} {n(cy - a)}L{n(cx + a)} {n(cy + a)}"
             f"M{n(cx + a)} {n(cy - a)}L{n(cx - a)} {n(cy + a)}")
        body.append(f'<g id="x-glyph"><path d="{d}" fill="none" stroke="{SOURCE_HEX[CLOSE_GLYPH_COLOUR[p.theme]]}" '
                    f'stroke-width="{n(CLOSE_GLYPH_STROKE)}" stroke-linecap="round"/></g>')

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
        groups.append(f'<g id="rim"><path d="{shape_path("disc", outer, r)}" fill="{SOURCE_HEX[style.rim_colour]}"/></g>')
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
# Onboarding coach and conversation panel (#845)
# --------------------------------------------------------------------------
def _doc(key: str, canvas: tuple, groups: list, defs: list, viewbox: tuple | None = None) -> str:
    W, H = canvas
    vx, vy, vw, vh = viewbox or (0, 0, W, H)
    defs_xml = f"<defs>{''.join(defs)}</defs>" if defs else ""
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{n(W)}" height="{n(H)}" '
            f'viewBox="{n(vx)} {n(vy)} {n(vw)} {n(vh)}">\n<title>{key}</title>\n{defs_xml}\n'
            + "\n".join(groups) + "\n</svg>\n")


def coach_bar_piece(theme: str, height: float = COACH_SIZE[1]) -> Piece:
    """The coach bar (UiThemes CoachCard). At the default 88 px it is the 9-slice export;
    taller, it is that export stretched (the corners keep the 44 px radius)."""
    return _normalise(_piece(theme, "coach-bar", "coach-bar", (COACH_SIZE[0], height), COACH_RADIUS,
                             folder=ONBOARDING))


def coach_bar_svg(theme: str) -> str:
    return svg_for(coach_bar_piece(theme))


def paw_badge_canvas(theme: str) -> tuple:
    shadow = max(PAW_BADGE_STYLE[t].shadow_offset for t in THEMES)
    return (PAW_BADGE_DIAMETER, PAW_BADGE_DIAMETER + shadow)


def paw_badge_svg(theme: str, only: set | None = None) -> str:
    """The coach's leading emblem: shadow, (rim,) disc, (gloss,) paw. The rim sits
    inside the 52 px disc, as ThemedGui draws it."""
    keep = (lambda layer: only is None or layer in only)
    style = PAW_BADGE_STYLE[theme]
    defs, groups = [], []
    outer = (0, 0, PAW_BADGE_DIAMETER, PAW_BADGE_DIAMETER)
    _disc_shadow(style, theme, outer, keep, groups)
    _disc_body(style, outer, "disc", keep, defs, groups)
    if keep("paw"):
        c = PAW_BADGE_DIAMETER / 2
        colour = SOURCE_HEX[PAW_COLOUR[theme]]
        pads = [(c, c + PAW_PAD_DROP, PAW_PAD_DIAMETER / 2)]
        toe = PAW_TOE_DIAMETER / 2
        pads += [(c - PAW_TOE_SPREAD, c - PAW_TOE_RISE, toe),
                 (c, c - PAW_TOE_RISE - PAW_CENTRE_TOE_EXTRA_RISE, toe),
                 (c + PAW_TOE_SPREAD, c - PAW_TOE_RISE, toe)]
        circles = "".join(f'<circle cx="{n(x)}" cy="{n(y)}" r="{n(r)}" fill="{colour}"/>' for x, y, r in pads)
        groups.append(f'<g id="paw">{circles}</g>')
    return _doc(f"{ONBOARDING}/{theme}/paw-badge", paw_badge_canvas(theme), groups, defs)


def arrow_points() -> list:
    """The right-pointing arrow outline, tail at x=0: a shaft ARROW_THICKNESS thick and
    a head ARROW_HEAD_SIZE wide and long."""
    L, span, t = ARROW_LENGTH, ARROW_HEAD_SIZE, ARROW_THICKNESS
    neck = L - ARROW_HEAD_SIZE
    y0, y1 = (span - t) / 2, (span + t) / 2
    pts = [(0, y0), (neck, y0), (neck, 0), (L, span / 2), (neck, span), (neck, y1), (0, y1)]
    return [tuple(int(v) if float(v).is_integer() else v for v in p) for p in pts]


def gesture_arrow_canvas() -> tuple:
    return (ARROW_LENGTH + ARROW_OUTLINE, ARROW_HEAD_SIZE + ARROW_OUTLINE)


def gesture_arrow_svg(only: set | None = None) -> str:
    """The gesture arrow: the gold fill, then the ink outline stroked over its edge."""
    keep = (lambda layer: only is None or layer in only)
    d = "M" + "L".join(f"{n(x)} {n(y)}" for x, y in arrow_points()) + "Z"
    groups = []
    if keep("fill"):
        groups.append(f'<g id="fill"><path d="{d}" fill="{ARROW_FILL}"/></g>')
    if keep("outline"):
        groups.append(f'<g id="outline"><path d="{d}" fill="none" stroke="{ARROW_INK}" '
                      f'stroke-width="{n(ARROW_OUTLINE)}" stroke-linejoin="round"/></g>')
    o = ARROW_OUTLINE / 2
    W, H = gesture_arrow_canvas()
    return _doc(f"{ONBOARDING}/{SHARED}/gesture-arrow", (W, H), groups, [], (-o, -o, W, H))


@dataclass(frozen=True)
class Part:
    """One piece placed in a reference render."""
    group: str            # the part's top-level group id
    piece: Piece | None   # the kit piece (None for the paw badge, which is not a Piece)
    tap: tuple            # (x, y, w, h) of its tap rect in the composition
    origin: tuple         # where its own artboard's top-left lands
    canvas: tuple         # its own artboard size
    svg: str
    scale: tuple = (1, 1)  # drawn scaled (the coin's 100-unit box, the scrim swatch)


def _place(group: str, p: Piece, x: float, y: float, svg: str | None = None) -> Part:
    return Part(group, p, (x, y, p.tap[2], p.tap[3]), (x - p.tap[0], y - p.tap[1]), p.canvas,
                svg_for(p) if svg is None else svg)


def _embed(part: Part) -> str:
    """A part's layers inside one translated group, every id prefixed `<group>--`."""
    inner = part.svg.split("</title>\n", 1)[1].rsplit("</svg>", 1)[0].strip()
    inner = re.sub(r'id="([^"]+)"', lambda m: f'id="{part.group}--{m.group(1)}"', inner)
    inner = re.sub(r'url\(#([^)]+)\)', lambda m: f'url(#{part.group}--{m.group(1)})', inner)
    x, y = part.origin
    sx, sy = part.scale
    scale = "" if part.scale == (1, 1) else f" scale({n(sx)} {n(sy)})"
    return f'<g id="{part.group}" transform="translate({n(x)} {n(y)}){scale}">\n{inner}\n</g>'


def _name_tag(theme: str) -> Piece:
    return piece(theme, f"name-tag-{NAME_TAG_SIZE[1]}")


def conversation_panel_height() -> int:
    return (CONVERSATION_PADDING + CONVERSATION_BODY_TOP_GAP + CONVERSATION_BODY_SAMPLE_HEIGHT
            + CONVERSATION_BODY_ACTION_GAP + CONVERSATION_BUTTON_HEIGHT + CONVERSATION_PADDING)


def conversation_parts(theme: str) -> list:
    """The conversation panel as ConversationPresenter lays it out, from kit pieces only:
    the kit panel stretched to 1040 px, the kit name tag and two kit 96 px buttons."""
    w, h = CONVERSATION_PANEL_WIDTH, conversation_panel_height()
    panel = _piece(theme, "panel", "panel", (w, h), PANEL_RADIUS)
    tag = _name_tag(theme)
    px, py = panel.tap[0], CONVERSATION_NAME_TAG_OFFSET + tag.tap[1]
    parts = [_place("panel", panel, px, py),
             _place("name-tag", tag, px + CONVERSATION_NAME_TAG_LEFT, py - CONVERSATION_NAME_TAG_OFFSET)]
    buttons = [piece(theme, f"button-{role}-{CONVERSATION_BUTTON_HEIGHT}") for role in CONVERSATION_BUTTONS]
    top = py + h - CONVERSATION_PADDING - CONVERSATION_BUTTON_HEIGHT
    x = px + w - CONVERSATION_PADDING - sum(b.tap[2] for b in buttons) - CONVERSATION_ACTION_GAP * (len(buttons) - 1)
    for role, b in zip(CONVERSATION_BUTTONS, buttons):
        parts.append(_place(f"button-{role}", b, x, top))
        x += b.tap[2] + CONVERSATION_ACTION_GAP
    return parts


def conversation_reference_canvas() -> tuple:
    panel = conversation_parts(COLLAR)[0]
    return (panel.canvas[0], panel.origin[1] + panel.canvas[1])


def conversation_reference_svg(theme: str) -> str:
    return _doc(f"{CONVERSATION}/{theme}/conversation-panel-reference", conversation_reference_canvas(),
                [_embed(p) for p in conversation_parts(theme)], [])


def coach_parts(theme: str) -> list:
    """The coach as OnboardingOverlay lays it out with the phase-title tab shown: the bar
    grown to 88 + 48 + 16 px, the kit name tag as the tab, and the paw badge."""
    h = COACH_SIZE[1] + PHASE_TITLE_CONTENT_TOP + PHASE_TITLE_CONTENT_BOTTOM
    bar = coach_bar_piece(theme, h)
    tag = _name_tag(theme)
    bx, by = bar.tap[0], PHASE_TITLE_OFFSET + tag.tap[1]
    parts = [_place("coach-bar", bar, bx, by),
             _place("phase-title-tab", tag, bx + PHASE_TITLE_LEFT_INSET, by - PHASE_TITLE_OFFSET)]
    centre_y = by + (PHASE_TITLE_CONTENT_TOP + h - PHASE_TITLE_CONTENT_BOTTOM) / 2
    d = PAW_BADGE_DIAMETER
    x, y = bx + COACH_OUTLINE + COACH_PAD_X, centre_y - d / 2
    parts.append(Part("paw-badge", None, (x, y, d, d), (x, y), paw_badge_canvas(theme), paw_badge_svg(theme)))
    return parts


def coach_reference_canvas() -> tuple:
    bar = coach_parts(COLLAR)[0]
    return (bar.canvas[0], bar.origin[1] + bar.canvas[1])


def coach_reference_svg(theme: str) -> str:
    return _doc(f"{ONBOARDING}/{theme}/coach-reference", coach_reference_canvas(),
                [_embed(p) for p in coach_parts(theme)], [])


# --------------------------------------------------------------------------
# Profile cards (#847): shared close button and portrait frames, level pips, references
# --------------------------------------------------------------------------
def close_button_piece(theme: str) -> Piece:
    """The 72 px close disc (UiThemes CloseButton), not stretched. Shared by both
    profiles, the welcome pop-up and Settings."""
    return _piece(theme, "close-button", "close-button", (CLOSE_BUTTON_SIZE, CLOSE_BUTTON_SIZE),
                  CLOSE_BUTTON_SIZE / 2, stretch=False, folder=SHARED_PIECES)


def pip_piece(theme: str, state: str) -> Piece:
    """One level pip (UiThemes PipFilled / PipEmpty): a 28 px disc, no shadow."""
    return _piece(theme, f"pip-{state}", f"pip-{state}", (PIP_DIAMETER, PIP_DIAMETER), PIP_DIAMETER / 2,
                  stretch=False, folder=PROFILES)


def _portrait_bands(theme: str, rim: float) -> list:
    """(layer, colour name, width) of each band around the opening, back to front."""
    bands = []
    if theme in PORTRAIT_RING_STEP_COLOUR:
        bands.append(("ring-step", PORTRAIT_RING_STEP_COLOUR[theme], rim * PORTRAIT_RING_STEP_MULTIPLIER))
    bands.append(("rim", PORTRAIT_RIM_COLOUR[theme], rim))
    return bands


def _portrait_reach(rim_for) -> float:
    """How far the widest band either theme paints reaches out from the opening."""
    return max(width for t in THEMES for _, _, width in _portrait_bands(t, rim_for(t)))


def portrait_frame_margin() -> float:
    return _portrait_reach(lambda t: PORTRAIT_RIM[t])


def portrait_frame_canvas(size: float = PORTRAIT_FRAME_SIZE) -> tuple:
    m = portrait_frame_margin()
    return (size + 2 * m, size + 2 * m)


def portrait_frame_opening(size: float = PORTRAIT_FRAME_SIZE) -> tuple:
    m = portrait_frame_margin()
    return (m, m, size, size)


def portrait_frame_nine_slice() -> tuple:
    border = portrait_frame_margin() + PORTRAIT_FRAME_CORNER
    return (border,) * 4


def portrait_frame_svg(theme: str, size: float = PORTRAIT_FRAME_SIZE) -> str:
    """The square portrait frame: each band is the opening inflated by its width with the
    corner radius grown by the same (#616), with the opening cut out so the live render
    shows through."""
    x, y, w, h = portrait_frame_opening(size)
    hole = rounded_rect_path(x, y, w, h, PORTRAIT_FRAME_CORNER)
    groups = []
    for layer, colour, width in _portrait_bands(theme, PORTRAIT_RIM[theme]):
        outer = rounded_rect_path(x - width, y - width, w + 2 * width, h + 2 * width, PORTRAIT_FRAME_CORNER + width)
        groups.append(f'<g id="{layer}"><path d="{outer}{hole}" fill="{SOURCE_HEX[colour]}" '
                      f'fill-rule="evenodd"/></g>')
    return _doc(f"{SHARED_PIECES}/{theme}/portrait-frame", portrait_frame_canvas(size), groups, [])


def portrait_ring_canvas(diameter: int) -> tuple:
    m = _portrait_reach(lambda t: PORTRAIT_ROUND[diameter])
    return (diameter + 2 * m, diameter + 2 * m)


def portrait_ring_svg(theme: str, diameter: int) -> str:
    """The round portrait frame (welcome medal, member chips): the same bands as
    annuli around a round opening."""
    W, _ = portrait_ring_canvas(diameter)
    c, r = W / 2, diameter / 2
    groups = []
    for layer, colour, width in _portrait_bands(theme, PORTRAIT_ROUND[diameter]):
        d = _circle_subpath(c, c, r + width) + _circle_subpath(c, c, r)
        groups.append(f'<g id="{layer}"><path d="{d}" fill="{SOURCE_HEX[colour]}" fill-rule="evenodd"/></g>')
    return _doc(f"{SHARED_PIECES}/{theme}/portrait-ring-{diameter}", (W, W), groups, [])


def _frame_part(group: str, theme: str, x: float, y: float, size: float) -> Part:
    m = portrait_frame_margin()
    return Part(group, None, (x, y, size, size), (x - m, y - m), portrait_frame_canvas(size),
                portrait_frame_svg(theme, size))


def _close_part(theme: str, card_w: float, top: float = MOCKUP_CLOSE_TOP, right: float = MOCKUP_CLOSE_RIGHT,
                card_x: float = 0, card_y: float = 0) -> Part:
    p = close_button_piece(theme)
    x = card_x + card_w - MOCKUP_CARD_OUTLINE - right - CLOSE_BUTTON_SIZE
    y = card_y + MOCKUP_CARD_OUTLINE + top
    return _place("close-button", p, x, y, svg_for(p, only=set(LAYERS) - {"x-glyph"}))


def _shift_to_origin(parts: list) -> list:
    """Laid out with the card's tap rect at (0, 0); moved so the artboard starts at 0."""
    dx = -min(p.origin[0] for p in parts)
    dy = -min(p.origin[1] for p in parts)
    return [replace(p, tap=(p.tap[0] + dx, p.tap[1] + dy, p.tap[2], p.tap[3]),
                    origin=(p.origin[0] + dx, p.origin[1] + dy)) for p in parts]


def _parts_canvas(parts: list) -> tuple:
    return (max(p.origin[0] + p.canvas[0] for p in parts), max(p.origin[1] + p.canvas[1] for p in parts))


def dog_profile_height() -> float:
    return (PROFILE_PADDING * 2 + PORTRAIT_FRAME_SIZE + DOG_STATS_TOP + DOG_STAT_HEIGHT
            + PROFILE_FOOTER_TOP + DOG_HOME_SIZE[1])


def dog_profile_parts(theme: str) -> list:
    """The dog profile as DogProfileOverlay lays it out, from kit pieces and the pieces
    above: the panel, portrait frame, breed chip, two stat tiles, Home and the close."""
    w, h = PROFILE_WIDTH, dog_profile_height()
    pad, s = PROFILE_PADDING, PORTRAIT_FRAME_SIZE
    text_x = pad + s + PROFILE_TEXT_GAP
    tile_w = (w - 2 * pad - DOG_STAT_GAP) / 2
    tiles_y = pad + s + DOG_STATS_TOP
    tile = _piece(theme, "stat-tile", "stat-tile", (tile_w, DOG_STAT_HEIGHT), STAT_TILE_RADIUS)
    home = _piece(theme, "button-positive", "button-positive", DOG_HOME_SIZE, DOG_HOME_SIZE[1] / 2)
    parts = [
        _place("panel", _piece(theme, "panel", "panel", (w, h), PANEL_RADIUS), 0, 0),
        _frame_part("portrait-frame", theme, pad, pad, s),
        _place("breed-chip", piece(theme, f"chip-{CHIP_SIZE[1]}"), text_x, pad + s / 2 + DOG_NAME_CHIP_GAP),
        _place("stat-tile-age", tile, pad, tiles_y),
        _place("stat-tile-personality", tile, pad + tile_w + DOG_STAT_GAP, tiles_y),
        _place("button-home", home, w - pad - DOG_HOME_SIZE[0], h - pad - DOG_HOME_SIZE[1]),
        _close_part(theme, w),
    ]
    return _shift_to_origin(parts)


def house_residents_top() -> float:
    return PROFILE_PADDING + PORTRAIT_FRAME_SIZE + sum(HOUSE_RESIDENTS_HEADER)


def house_profile_height(rows: int = HOUSE_SAMPLE_RESIDENTS) -> float:
    block = rows * HOUSE_ROW_HEIGHT + max(rows - 1, 0) * HOUSE_ROW_GAP
    return house_residents_top() + block + PROFILE_FOOTER_TOP + HOUSE_UPGRADE_SIZE[1] + PROFILE_PADDING


def house_profile_parts(theme: str) -> list:
    """The house profile as HouseProfileOverlay lays it out, in the mockups' sample state
    (level 2, two residents): the panel, thumbnail frame, level badge and pips, resident
    rows with avatar frames and breed chips, Upgrade and the close."""
    w, h = PROFILE_WIDTH, house_profile_height()
    pad, s = PROFILE_PADDING, PORTRAIT_FRAME_SIZE
    text_x = pad + s + PROFILE_TEXT_GAP
    badge_y = pad + s / 2 + HOUSE_TITLE_ROW_GAP
    bw, bh = HOUSE_BADGE_SIZE
    parts = [
        _place("panel", _piece(theme, "panel", "panel", (w, h), PANEL_RADIUS), 0, 0),
        _frame_part("thumbnail-frame", theme, pad, pad, s),
        _place("level-badge", _piece(theme, "chip", "chip", HOUSE_BADGE_SIZE, bh / 2), text_x, badge_y),
    ]
    pips_x = text_x + bw + HOUSE_BADGE_GAP
    for i in range(HOUSE_PIP_COUNT):
        state = PIP_STATES[0] if i < HOUSE_SAMPLE_LEVEL else PIP_STATES[1]
        parts.append(_place(f"pip-{i + 1}", pip_piece(theme, state), pips_x + i * (PIP_DIAMETER + HOUSE_PIP_GAP),
                            badge_y + (bh - PIP_DIAMETER) / 2))
    inner = w - 2 * pad
    row = _piece(theme, "row", "row", (inner, HOUSE_ROW_HEIGHT), ROW_RADIUS)
    cw, ch = HOUSE_CHIP_SIZE
    chip = _piece(theme, "chip", "chip", HOUSE_CHIP_SIZE, ch / 2)
    for i in range(HOUSE_SAMPLE_RESIDENTS):
        y = house_residents_top() + i * (HOUSE_ROW_HEIGHT + HOUSE_ROW_GAP)
        a = RESIDENT_AVATAR_SIZE
        parts += [
            _place(f"resident-row-{i + 1}", row, pad, y),
            _frame_part(f"avatar-frame-{i + 1}", theme, pad + HOUSE_ROW_PAD_X, y + (HOUSE_ROW_HEIGHT - a) / 2, a),
            _place(f"breed-chip-{i + 1}", chip, pad + inner - HOUSE_ROW_PAD_X - cw, y + (HOUSE_ROW_HEIGHT - ch) / 2),
        ]
    upgrade = piece(theme, f"button-primary-{HOUSE_UPGRADE_SIZE[1]}")
    parts += [
        _place("button-upgrade", upgrade, w - pad - HOUSE_UPGRADE_SIZE[0], h - pad - HOUSE_UPGRADE_SIZE[1]),
        _close_part(theme, w),
    ]
    return _shift_to_origin(parts)


def dog_profile_reference_canvas() -> tuple:
    return _parts_canvas(dog_profile_parts(COLLAR))


def house_profile_reference_canvas() -> tuple:
    return _parts_canvas(house_profile_parts(COLLAR))


def dog_profile_reference_svg(theme: str) -> str:
    return _doc(f"{PROFILES}/{theme}/dog-profile-reference", dog_profile_reference_canvas(),
                [_embed(p) for p in dog_profile_parts(theme)], [])


def house_profile_reference_svg(theme: str) -> str:
    return _doc(f"{PROFILES}/{theme}/house-profile-reference", house_profile_reference_canvas(),
                [_embed(p) for p in house_profile_parts(theme)], [])


# --------------------------------------------------------------------------
# Popups (#846): confirmation dialog and welcome pop-up reference renders
# --------------------------------------------------------------------------
def _scrim_part() -> Part:
    """The kit's scrim swatch stretched over the whole reference screen."""
    W, H = REFERENCE_SCREEN
    s = SCRIM_SWATCH
    return Part("scrim", None, (0, 0, W, H), (0, 0), (s, s), scrim_svg(), (W / s, H / s))


def _centred_card(w: float, h: float) -> tuple:
    W, H = REFERENCE_SCREEN
    return (W - w) / 2, (H - h) / 2


def _ring_part(group: str, theme: str, x: float, y: float, diameter: int) -> Part:
    """#847's round portrait frame with its opening at (x, y)."""
    m = (portrait_ring_canvas(diameter)[0] - diameter) / 2
    return Part(group, None, (x, y, diameter, diameter), (x - m, y - m), portrait_ring_canvas(diameter),
                portrait_ring_svg(theme, diameter))


def confirmation_height() -> float:
    inset = POPUP_CARD_OUTLINE + CONFIRM_PADDING
    return (2 * inset + CONFIRM_TITLE_SAMPLE_HEIGHT + CONFIRM_TITLE_BODY_GAP + CONFIRM_BODY_SAMPLE_HEIGHT
            + CONFIRM_ACTION_MARGIN + POPUP_BUTTON_HEIGHT)


def confirmation_parts(theme: str, variant: str) -> list:
    """The confirmation dialog as the mockup lays it out, centred on the screen over the
    scrim: the kit panel at 760 px, No (Neutral) and Yes (Positive, or Disabled when the
    spend can't succeed) sharing the action row, and the 40 px coin on Yes when it costs."""
    w, h = CONFIRM_WIDTH, confirmation_height()
    cx, cy = _centred_card(w, h)
    inset = POPUP_CARD_OUTLINE + CONFIRM_PADDING
    inner = w - 2 * inset
    bw = (inner - CONFIRM_ACTION_GAP) / 2
    top = cy + inset + CONFIRM_TITLE_SAMPLE_HEIGHT + CONFIRM_TITLE_BODY_GAP + CONFIRM_BODY_SAMPLE_HEIGHT \
        + CONFIRM_ACTION_MARGIN
    radius = POPUP_BUTTON_HEIGHT / 2
    yes_role = "button-disabled" if variant == "disabled" else "button-positive"
    no = _piece(theme, "button-neutral", "button-neutral", (bw, POPUP_BUTTON_HEIGHT), radius)
    yes = _piece(theme, yes_role, yes_role, (bw, POPUP_BUTTON_HEIGHT), radius)
    yes_x = cx + inset + bw + CONFIRM_ACTION_GAP
    parts = [
        _scrim_part(),
        _place("panel", _piece(theme, "panel", "panel", (w, h), PANEL_RADIUS), cx, cy),
        _place("button-no", no, cx + inset, top),
        _place("button-yes", yes, yes_x, top),
    ]
    if variant != "plain":
        total = YES_LABEL_SAMPLE_WIDTH + BUTTON_ICON_GAP + CONFIRM_COIN_SIZE + CONFIRM_COST_GAP + COST_AMOUNT_SAMPLE_WIDTH
        start = max(BUTTON_PADDING_X, (bw - total) / 2)
        x = yes_x + start + YES_LABEL_SAMPLE_WIDTH + BUTTON_ICON_GAP
        y = top + (POPUP_BUTTON_HEIGHT - CONFIRM_COIN_SIZE) / 2
        s = CONFIRM_COIN_SIZE / COIN_BOX
        parts.append(Part("cost-coin", None, (x, y, CONFIRM_COIN_SIZE, CONFIRM_COIN_SIZE), (x, y),
                          (COIN_BOX, COIN_BOX), coin_svg(theme, CONFIRM_COIN_SIZE), (s, s)))
    return parts


def _welcome_text_bottom() -> float:
    """From the card's top to the bottom of the meta line."""
    return (POPUP_CARD_OUTLINE + WELCOME_PADDING + WELCOME_HEADROOM + WELCOME_HEADING_SAMPLE_HEIGHT
            + WELCOME_HEADING_NAME_GAP + WELCOME_NAME_SAMPLE_HEIGHT + WELCOME_NAME_META_GAP
            + WELCOME_META_SAMPLE_HEIGHT)


def _welcome_member_row_height() -> float:
    return WELCOME_MEMBER_CHIP + WELCOME_MEMBER_NAME_GAP + WELCOME_MEMBER_NAME_SAMPLE_HEIGHT


def _welcome_action_top(dogs: int) -> float:
    top = _welcome_text_bottom()
    if dogs > 1:
        top += WELCOME_MEMBER_ROW_MARGIN + _welcome_member_row_height()
    return top + WELCOME_ACTION_MARGIN


def welcome_height(dogs: int) -> float:
    return _welcome_action_top(dogs) + POPUP_BUTTON_HEIGHT + WELCOME_PADDING + POPUP_CARD_OUTLINE


def welcome_parts(theme: str, dogs: int) -> list:
    """The welcome pop-up as the mockup lays it out, centred on the screen over the scrim:
    the kit panel at 820 px, a member-chip ring per dog (households only), the kit Positive
    Say hi! button, the 176 px portrait medal over the top edge and the flush close."""
    w, h = WELCOME_WIDTH, welcome_height(dogs)
    cx, cy = _centred_card(w, h)
    parts = [_scrim_part(), _place("panel", _piece(theme, "panel", "panel", (w, h), PANEL_RADIUS), cx, cy)]
    if dogs > 1:
        d = WELCOME_MEMBER_CHIP
        row_w = dogs * d + (dogs - 1) * WELCOME_MEMBER_GAP
        y = cy + _welcome_text_bottom() + WELCOME_MEMBER_ROW_MARGIN
        for i in range(dogs):
            x = cx + (w - row_w) / 2 + i * (d + WELCOME_MEMBER_GAP)
            parts.append(_ring_part(f"member-chip-{i + 1}", theme, x, y, d))
    button = piece(theme, f"button-positive-{POPUP_BUTTON_HEIGHT}")
    parts.append(_place("button-say-hi", button, cx + (w - button.tap[2]) / 2, cy + _welcome_action_top(dogs)))
    parts.append(_ring_part("portrait-medal", theme, cx + (w - WELCOME_MEDAL) / 2,
                            cy + POPUP_CARD_OUTLINE - WELCOME_MEDAL_OVERLAP, WELCOME_MEDAL))
    parts.append(_close_part(theme, w, top=0, right=0, card_x=cx, card_y=cy))
    return parts


def confirmation_reference_svg(theme: str, variant: str) -> str:
    return _doc(f"{POPUPS}/{theme}/{CONFIRM_NAMES[variant]}", REFERENCE_SCREEN,
                [_embed(p) for p in confirmation_parts(theme, variant)], [])


def welcome_reference_svg(theme: str, dogs: int) -> str:
    return _doc(f"{POPUPS}/{theme}/{WELCOME_NAMES[dogs]}", REFERENCE_SCREEN,
                [_embed(p) for p in welcome_parts(theme, dogs)], [])


# --------------------------------------------------------------------------
# Settings (#848): tabs, toggle switch, theme cards and the three pane references
# --------------------------------------------------------------------------
def _tab_piece(theme: str, state: str, size: tuple, name: str | None = None) -> Piece:
    """A sidebar or Debug sub-tab label (UiThemes TabActive / TabInactive), shaped at its
    height (ThemedElement.ApplyShaped): a bone or a full pill. The label is live text."""
    w, h = size
    return _normalise(_piece(theme, name or f"tab-{state}-{h}", f"tab-{state}", size, h / 2, folder=SETTINGS,
                             margin_of=tuple(f"tab-{s}" for s in TAB_STATES)))


def _theme_card_piece(theme: str, element: str, size: tuple) -> Piece:
    """The Theme tab's card (UiThemes ThemeCard / ThemeCardSelected). Both states share
    one artboard with room for the selected rim, so selecting a card never moves it."""
    return _normalise(_piece(theme, element, element, size, THEME_CARD_RADIUS, folder=SETTINGS,
                             margin_of=THEME_CARD_STATES))


def settings_pieces() -> list:
    out = []
    for theme in THEMES:
        for h, w in TAB_WIDTHS.items():
            out += [_tab_piece(theme, state, (w, h)) for state in TAB_STATES]
        r = TOGGLE_TRACK_SIZE[1] / 2
        out += [_normalise(_piece(theme, f"toggle-track-{state}", f"toggle-track-{state}", TOGGLE_TRACK_SIZE, r,
                                  folder=SETTINGS, margin_of=tuple(f"toggle-track-{s}" for s in TOGGLE_STATES)))
                for state in TOGGLE_STATES]
        out.append(_piece(theme, "toggle-knob", "toggle-knob", (TOGGLE_KNOB, TOGGLE_KNOB), TOGGLE_KNOB / 2,
                          stretch=False, folder=SETTINGS))
        out += [_theme_card_piece(theme, e, (THEME_CARD_WIDTH, THEME_CARD_HEIGHT)) for e in THEME_CARD_STATES]
    return out


def settings_piece(theme: str, name: str) -> Piece:
    for p in settings_pieces():
        if p.theme == theme and p.name == name:
            return p
    raise KeyError(f"{SETTINGS}/{theme}/{name}")


def settings_parts(theme: str, pane: str) -> list:
    """One Settings pane as the mockup lays it out, over the scrim: the kit panel at
    1400x820, the sidebar tabs, the kit pane, the pane's content and #847's close."""
    px, py = SETTINGS_PANEL_ORIGIN
    pw, ph = SETTINGS_PANEL_SIZE
    inset = MOCKUP_CARD_OUTLINE + SETTINGS_PANEL_PADDING
    cx = px + inset
    body_y = py + inset + SETTINGS_TITLE_HEIGHT + SETTINGS_TITLE_GAP
    body_h = ph - 2 * inset - SETTINGS_TITLE_HEIGHT - SETTINGS_TITLE_GAP
    parts = [_scrim_part(), _place("panel", _piece(theme, "panel", "panel", (pw, ph), PANEL_RADIUS), px, py)]
    for i, tab in enumerate(SETTINGS_TABS[pane]):
        state = TAB_STATES[0] if tab == pane else TAB_STATES[1]
        parts.append(_place(f"tab-{tab}", _tab_piece(theme, state, (SETTINGS_SIDEBAR_WIDTH, SETTINGS_TAB_HEIGHT)),
                            cx, body_y + i * (SETTINGS_TAB_HEIGHT + SETTINGS_TAB_GAP)))
    pane_x = cx + SETTINGS_SIDEBAR_WIDTH + SETTINGS_SIDEBAR_GAP
    pane_w = pw - 2 * inset - SETTINGS_SIDEBAR_WIDTH - SETTINGS_SIDEBAR_GAP
    parts.append(_place("pane", _piece(theme, "pane", "pane", (pane_w, body_h), PANE_RADIUS), pane_x, body_y))
    pane_inset = SETTINGS_PANE_OUTLINE + SETTINGS_PANE_PADDING
    ix, iy, iw = pane_x + pane_inset, body_y + pane_inset, pane_w - 2 * pane_inset
    if pane == "theme":
        parts += _theme_cards(theme, ix, body_y + SETTINGS_PANE_OUTLINE + THEME_CARD_TOP, iw)
    elif pane == "debug":
        parts += _debug_content(theme, ix, iy, iw)
    parts.append(_close_part(theme, pw, card_x=px, card_y=py))
    return parts


def _theme_cards(theme: str, x0: float, y: float, width: float) -> list:
    """One card per theme, side by side. The card chrome is the active theme's (selected
    on the active theme); the sample button and name tag are pinned to the card's theme."""
    w = (width - THEME_CARD_GAP * (len(THEMES) - 1)) / len(THEMES)
    parts = []
    for i, card_theme in enumerate(THEMES):
        x = x0 + i * (w + THEME_CARD_GAP)
        element = THEME_CARD_STATES[1] if card_theme == theme else THEME_CARD_STATES[0]
        parts.append(_place(f"theme-card-{card_theme}", _theme_card_piece(theme, element, (w, THEME_CARD_HEIGHT)), x, y))
        bx, by = x + MOCKUP_CARD_OUTLINE + THEME_CARD_PADDING, y + MOCKUP_CARD_OUTLINE + THEME_CARD_PADDING
        bw, bh = THEME_PREVIEW_BUTTON
        tw, th = THEME_PREVIEW_TAG
        parts += [
            _place(f"preview-button-{card_theme}",
                   _piece(card_theme, "button-primary", "button-primary", THEME_PREVIEW_BUTTON, bh / 2), bx, by),
            _place(f"preview-tag-{card_theme}",
                   _piece(card_theme, "name-tag", "name-tag", THEME_PREVIEW_TAG, th / 2), bx, by + bh + THEME_PREVIEW_GAP),
        ]
    return parts


def _debug_content(theme: str, x: float, y: float, width: float) -> list:
    """The Debug pane on its General sub-tab: the sub-tab bar, then the kit rows holding
    the fence switch (on) and the two action pills, right-aligned inside each row."""
    sw = (width - SETTINGS_TAB_GAP * (SETTINGS_SUBTAB_COUNT - 1)) / SETTINGS_SUBTAB_COUNT
    parts = [_place(f"sub-tab-{i + 1}", _tab_piece(theme, TAB_STATES[0] if i == 0 else TAB_STATES[1],
                                                   (sw, SETTINGS_SUBTAB_HEIGHT)),
                    x + i * (sw + SETTINGS_TAB_GAP), y) for i in range(SETTINGS_SUBTAB_COUNT)]
    row = _piece(theme, "row", "row", (width, SETTINGS_ROW_HEIGHT), SETTINGS_ROW_RADIUS)
    right = x + width - SETTINGS_PANE_OUTLINE - SETTINGS_ROW_PAD_X
    top = y + SETTINGS_SUBTAB_HEIGHT + SETTINGS_ROW_GAP
    aw, ah = SETTINGS_ACTION_WIDTH, SETTINGS_SUBTAB_HEIGHT
    action = _piece(theme, "button-primary", "button-primary", (aw, ah), ah / 2)
    for i, kind in enumerate(SETTINGS_DEBUG_ROWS):
        ry = top + i * (SETTINGS_ROW_HEIGHT + SETTINGS_ROW_GAP)
        parts.append(_place(f"row-{i + 1}", row, x, ry))
        if kind == "toggle":
            tw, th = TOGGLE_TRACK_SIZE
            tx, ty = right - tw, ry + (SETTINGS_ROW_HEIGHT - th) / 2
            parts += [
                _place("toggle-track", settings_piece(theme, f"toggle-track-{TOGGLE_STATES[0]}"), tx, ty),
                _place("toggle-knob", settings_piece(theme, "toggle-knob"), tx + tw - TOGGLE_KNOB_INSET - TOGGLE_KNOB,
                       ry + (SETTINGS_ROW_HEIGHT - TOGGLE_KNOB) / 2),
            ]
        else:
            parts.append(_place(f"action-{i + 1}", action, right - aw, ry + (SETTINGS_ROW_HEIGHT - ah) / 2))
    return parts


def settings_reference_svg(theme: str, pane: str) -> str:
    return _doc(f"{SETTINGS}/{theme}/{SETTINGS_REFERENCE_NAMES[pane]}", REFERENCE_SCREEN,
                [_embed(p) for p in settings_parts(theme, pane)], [])


# --------------------------------------------------------------------------
# Exports and self-check
# --------------------------------------------------------------------------
SCALES = {"1x": 1, "2x": 2}
# Layers kept in the SVG but left out of the PNG export: the studs sit at fixed
# shares of the band, so a 9-sliced panel would smear them; collar-stud exports one.
PNG_OMITS = {"studs", "x-glyph"}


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
    for theme in THEMES:
        bar = coach_bar_piece(theme)
        sources += [
            (f"{ONBOARDING}/{theme}", "coach-bar", svg_for(bar), svg_for(bar, only=set(LAYERS) - PNG_OMITS)),
            (f"{ONBOARDING}/{theme}", "paw-badge", paw_badge_svg(theme), paw_badge_svg(theme)),
            (f"{ONBOARDING}/{theme}", "coach-reference", coach_reference_svg(theme), coach_reference_svg(theme)),
            (f"{CONVERSATION}/{theme}", "conversation-panel-reference", conversation_reference_svg(theme),
             conversation_reference_svg(theme)),
        ]
    sources.append((f"{ONBOARDING}/{SHARED}", "gesture-arrow", gesture_arrow_svg(), gesture_arrow_svg()))
    for theme in THEMES:
        close = close_button_piece(theme)
        sources.append((f"{SHARED_PIECES}/{theme}", "close-button", svg_for(close),
                        svg_for(close, only=set(LAYERS) - PNG_OMITS)))
        sources.append((f"{SHARED_PIECES}/{theme}", "portrait-frame", portrait_frame_svg(theme),
                        portrait_frame_svg(theme)))
        sources += [(f"{SHARED_PIECES}/{theme}", f"portrait-ring-{d}", portrait_ring_svg(theme, d),
                     portrait_ring_svg(theme, d)) for d in PORTRAIT_ROUND]
        for state in PIP_STATES:
            pip = pip_piece(theme, state)
            sources.append((f"{PROFILES}/{theme}", pip.name, svg_for(pip), svg_for(pip)))
        sources += [
            (f"{PROFILES}/{theme}", "dog-profile-reference", dog_profile_reference_svg(theme),
             dog_profile_reference_svg(theme)),
            (f"{PROFILES}/{theme}", "house-profile-reference", house_profile_reference_svg(theme),
             house_profile_reference_svg(theme)),
        ]
    for theme in THEMES:
        sources += [(f"{POPUPS}/{theme}", CONFIRM_NAMES[v], confirmation_reference_svg(theme, v),
                     confirmation_reference_svg(theme, v)) for v in CONFIRM_VARIANTS]
        sources += [(f"{POPUPS}/{theme}", WELCOME_NAMES[d], welcome_reference_svg(theme, d),
                     welcome_reference_svg(theme, d)) for d in WELCOME_VARIANTS]
    sources += [(f"{SETTINGS}/{p.theme}", p.name, svg_for(p), svg_for(p, only=set(LAYERS) - PNG_OMITS))
                for p in settings_pieces()]
    sources += [(f"{SETTINGS}/{theme}", SETTINGS_REFERENCE_NAMES[pane], settings_reference_svg(theme, pane),
                 settings_reference_svg(theme, pane)) for theme in THEMES for pane in SETTINGS_PANES]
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
