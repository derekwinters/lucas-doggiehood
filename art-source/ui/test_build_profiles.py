#!/usr/bin/env python3
"""Tests for the dog and house profile card art (#847), built by build_kit.py: the shared
close button and portrait frames (square and round) that #846 and #848 reuse, the level
pips, and the dog-profile and house-profile reference renders composed from the #842 kit
pieces and these pieces, in both UI themes.

    python3 -m unittest discover -s art-source/ui -p 'test_*.py'

They pin the pieces to the shipped paint table (UiThemes.cs: CloseButton, PortraitRing,
PipFilled, PipEmpty), the paint sizes to the UGUI painter (ThemedRim, CandyChromeUgui),
the sizes and placements to the layout constants (DogProfileOverlay.cs,
HouseProfileOverlay.cs, WelcomePopup.cs) and the wireframe mockups, the compositions to
kit pieces only, the README and the byte-for-byte rebuild self-check.
"""
from __future__ import annotations

import io
import re
import sys
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import build_kit as kit  # noqa: E402

REPO = HERE.parent.parent
UNITY = REPO / "Assets" / "Scripts" / "Unity"
UI_THEMES_CS = REPO / "Assets" / "Scripts" / "Core" / "Ui" / "UiThemes.cs"
DOG_CS = UNITY / "DogProfileOverlay.cs"
HOUSE_CS = UNITY / "HouseProfileOverlay.cs"
WELCOME_CS = UNITY / "WelcomePopup.cs"
THEMED_RIM_CS = UNITY / "ThemedRim.cs"
CHROME_CS = UNITY / "CandyChromeUgui.cs"
DOG_MOCKUP = REPO / "docs" / "specs" / "ui" / "mockups" / "dog-profile.html"
HOUSE_MOCKUP = REPO / "docs" / "specs" / "ui" / "mockups" / "house-profile.html"
README = HERE / "README.md"

THEMES = (kit.COLLAR, kit.JELLY)


def cs_float(path: Path, name: str) -> float:
    match = re.search(rf"\b{name}\s*=\s*([0-9.]+)f?;", path.read_text(encoding="utf-8"))
    if match is None:
        raise AssertionError(f"{name} not found in {path.name}")
    return float(match.group(1))


def uithemes_constants() -> dict:
    text = UI_THEMES_CS.read_text(encoding="utf-8")
    return dict(re.findall(r'const string (\w+) = "(#[0-9A-Fa-f]{6})"', text))


def css_px(path: Path, selector: str, prop: str) -> float:
    rule = re.search(rf"\n\s*{re.escape(selector)}\{{([^}}]*)\}}", path.read_text(encoding="utf-8")).group(1)
    return float(re.search(rf"(?:^|;){prop}:(-?[0-9.]+)px", rule).group(1))


def rgba(svg: str, scale: float = 1):
    import cairosvg
    import numpy as np
    from PIL import Image
    png = cairosvg.svg2png(bytestring=svg.encode("utf-8"), scale=scale)
    return np.asarray(Image.open(io.BytesIO(png)).convert("RGBA")).astype(float)


def alpha(svg: str, scale: float = 1):
    return rgba(svg, scale)[..., 3]


def extent(mask):
    import numpy as np
    ys, xs = np.nonzero(mask)
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1


def style_tuple(s):
    return (s.shape, s.top, s.bottom, s.rim, s.shadow_offset, s.highlight, s.collar_band)


def layer(svg: str, name: str) -> str:
    return re.search(rf'<g id="{name}"[^>]*>(.*?)</g>', svg, re.S).group(1)


class SizeTest(unittest.TestCase):
    def test_sizes_are_the_overlay_constants(self):
        for path in (DOG_CS, HOUSE_CS, WELCOME_CS):
            self.assertEqual(kit.CLOSE_BUTTON_SIZE, cs_float(path, "CloseButtonSizePx"), path.name)
        self.assertEqual(kit.PORTRAIT_FRAME_SIZE, cs_float(DOG_CS, "PortraitSizePx"))
        self.assertEqual(kit.PORTRAIT_FRAME_SIZE, cs_float(HOUSE_CS, "ThumbnailSizePx"))
        self.assertEqual(kit.RESIDENT_AVATAR_SIZE, cs_float(HOUSE_CS, "ResidentAvatarSizePx"))
        self.assertEqual(kit.PIP_DIAMETER, cs_float(HOUSE_CS, "LevelPipDiameterPx"))
        # the round frames: (diameter, rim) as WelcomePopup sets them
        self.assertEqual(kit.PORTRAIT_ROUND, {
            int(cs_float(WELCOME_CS, "PortraitDiameterPx")): cs_float(WELCOME_CS, "PortraitOutlineThicknessPx"),
            int(cs_float(WELCOME_CS, "MemberChipDiameterPx")): cs_float(WELCOME_CS, "MemberChipOutlineThicknessPx"),
        })
        self.assertEqual(kit.PORTRAIT_ROUND, {176: 8, 72: 5})

    def test_portrait_paint_sizes_are_the_painter_constants(self):
        self.assertEqual(kit.PORTRAIT_RIM[kit.COLLAR], cs_float(UI_THEMES_CS, "CollarPortraitRimPx"))
        self.assertEqual(kit.PORTRAIT_RIM[kit.JELLY], cs_float(UI_THEMES_CS, "JellyRimPx"))
        self.assertEqual(kit.PORTRAIT_RING_STEP_MULTIPLIER, cs_float(THEMED_RIM_CS, "RingWidthMultiplier"))
        self.assertEqual(kit.PORTRAIT_FRAME_CORNER, cs_float(CHROME_CS, "FrameCornerRadiusPx"))

    def test_close_button_is_one_artboard_in_both_themes(self):
        buttons = [kit.close_button_piece(t) for t in THEMES]
        # 72 px disc, room for the 6 px Jelly rim and the 5 px shadow under it
        self.assertEqual({b.canvas for b in buttons}, {(84, 89)})
        self.assertEqual({b.tap for b in buttons}, {(6, 6, 72, 72)})
        self.assertEqual({b.nine_slice for b in buttons}, {None})
        for b in buttons:
            fill = alpha(kit.svg_for(b, only={"fill"})) > 127
            self.assertEqual(extent(fill), (6, 6, 78, 78), b.theme)

    def test_pips_are_28_px_discs_in_both_themes(self):
        for state in kit.PIP_STATES:
            self.assertEqual({kit.pip_piece(t, state).canvas for t in THEMES}, {(28, 28)}, state)
            for theme in THEMES:
                p = kit.pip_piece(theme, state)
                self.assertEqual(extent(alpha(kit.svg_for(p)) > 127), (0, 0, 28, 28), p.key)

    def test_square_frame_is_one_artboard_and_nine_slices(self):
        # The outer step of the Collar & Tag ring reaches 12 px out (6 x 2), so both
        # themes share a 244 px artboard with the 220 px opening at (12, 12).
        for theme in THEMES:
            self.assertEqual(kit.portrait_frame_canvas(), (244, 244))
            self.assertEqual(kit.portrait_frame_opening(), (12, 12, 220, 220))
        self.assertEqual(kit.portrait_frame_nine_slice(), (12, 12, 12, 12))

    def test_round_frames_share_one_artboard_per_size(self):
        self.assertEqual(kit.portrait_ring_canvas(176), (208, 208))
        self.assertEqual(kit.portrait_ring_canvas(72), (92, 92))


class PaintTest(unittest.TestCase):
    def test_close_button_is_the_close_button_paint(self):
        expected = {
            kit.COLLAR: ("disc", "SteelLight", "SteelDark", 0, 5, False, False),
            kit.JELLY: ("disc", "CandyNeutralTop", "CandyNeutralBottom", 6, 5, True, False),
        }
        for theme, style in expected.items():
            self.assertEqual(style_tuple(kit.STYLES[theme]["close-button"]), style, theme)
        self.assertEqual(kit.CLOSE_GLYPH_COLOUR, {kit.COLLAR: "Navy", kit.JELLY: "JellyBlueDark"})
        for theme in THEMES:
            svg = kit.svg_for(kit.close_button_piece(theme))
            self.assertIn(f'stroke="{kit.SOURCE_HEX[kit.CLOSE_GLYPH_COLOUR[theme]]}"', layer(svg, "x-glyph"))

    def test_pips_are_the_pip_paint(self):
        expected = {
            (kit.COLLAR, "filled"): ("disc", "BrassLight", "BrassDark", 0, 0, False, False),
            (kit.COLLAR, "empty"): ("disc", "DisabledGrey", "DisabledGrey", 0, 0, False, False),
            (kit.JELLY, "filled"): ("disc", "GoldTop", "GoldBottom", 0, 0, True, False),
            (kit.JELLY, "empty"): ("disc", "JellyDisabledTop", "JellyDisabledBottom", 0, 0, False, False),
        }
        for (theme, state), style in expected.items():
            self.assertEqual(style_tuple(kit.pip_piece(theme, state).style), style, (theme, state))

    def test_portrait_frame_paint(self):
        # Collar & Tag: SteelRim band, with ThemedRim's outer step in the style's fill
        # colour (PortraitFill) behind it. Jelly Toybox: a white band only.
        self.assertEqual(kit.PORTRAIT_RIM_COLOUR, {kit.COLLAR: "SteelRim", kit.JELLY: "JellyRim"})
        self.assertEqual(kit.PORTRAIT_RING_STEP_COLOUR, {kit.COLLAR: "PortraitFill"})
        self.assertEqual(kit.SOURCE_HEX["PortraitFill"], "#C9C1B2")
        collar = kit.portrait_frame_svg(kit.COLLAR)
        self.assertEqual(re.findall(r'<g id="([\w-]+)"', collar), ["ring-step", "rim"])
        self.assertIn('fill="#8896A3"', layer(collar, "rim"))
        self.assertIn('fill="#C9C1B2"', layer(collar, "ring-step"))
        jelly = kit.portrait_frame_svg(kit.JELLY)
        self.assertEqual(re.findall(r'<g id="([\w-]+)"', jelly), ["rim"])
        self.assertIn('fill="#FFFFFF"', layer(jelly, "rim"))
        for theme in THEMES:
            for svg in (kit.portrait_frame_svg(theme), kit.portrait_ring_svg(theme, 176)):
                self.assertNotIn("shadow", svg, theme)
                self.assertNotIn("<text", svg, theme)

    def test_every_new_colour_is_a_uithemes_constant(self):
        shipped = uithemes_constants()
        used = set(kit.CLOSE_GLYPH_COLOUR.values()) | set(kit.PORTRAIT_RIM_COLOUR.values())
        used |= set(kit.PORTRAIT_RING_STEP_COLOUR.values())
        for theme in THEMES:
            used |= {kit.STYLES[theme]["close-button"].top, kit.STYLES[theme]["close-button"].bottom}
            for state in kit.PIP_STATES:
                s = kit.pip_piece(theme, state).style
                used |= {s.top, s.bottom}
        for name in used:
            self.assertIn(name, shipped, f"{name} is not a UiThemes constant")
            self.assertEqual(shipped[name].upper(), kit.SOURCE_HEX[name].upper(), name)


class FrameGeometryTest(unittest.TestCase):
    def test_square_frame_is_hollow_with_constant_width_bands(self):
        for theme in THEMES:
            a = rgba(kit.portrait_frame_svg(theme))
            ink = a[..., 3] > 127
            # the opening is fully transparent: the live render shows through
            self.assertEqual(int(a[12:232, 12:232, 3].max()), 0, theme)
            # down the middle of each side: rim 6 px, then (Collar & Tag) the 6 px outer step
            mid = 122
            width = 12 if theme == kit.COLLAR else 6
            self.assertEqual(int(ink[mid, :12].sum()), width, theme)
            self.assertEqual(int(ink[:12, mid].sum()), width, theme)
            self.assertEqual(int(ink[mid, 232:].sum()), width, theme)
            self.assertEqual(int(ink[232:, mid].sum()), width, theme)
        collar = rgba(kit.portrait_frame_svg(kit.COLLAR))
        # inner 6 px is steel, outer 6 px is the step colour
        self.assertEqual(tuple(int(v) for v in collar[122, 9, :3]), (0x88, 0x96, 0xA3))
        self.assertEqual(tuple(int(v) for v in collar[122, 3, :3]), (0xC9, 0xC1, 0xB2))

    def test_square_frame_band_is_constant_width_around_the_corner(self):
        # #616: the band is the opening inflated, its corner radius grown by the width,
        # so the diagonal at the corner is as thick as the sides (rounded, not mitred).
        import math
        for theme in THEMES:
            ink = alpha(kit.portrait_frame_svg(theme), 4) > 127
            reach = 12 if theme == kit.COLLAR else 6
            # walk out from the opening's corner along the diagonal
            steps = 0
            for i in range(1, 4 * 12 + 1):  # stay inside the 12 px margin
                if ink[4 * 12 - i, 4 * 12 - i]:
                    steps = i
            self.assertAlmostEqual(steps / 4 * math.sqrt(2), reach, delta=0.75, msg=theme)

    def test_round_frames_are_annuli(self):
        for size, rim in kit.PORTRAIT_ROUND.items():
            for theme in THEMES:
                a = alpha(kit.portrait_ring_svg(theme, size), 2) > 127
                W, _ = kit.portrait_ring_canvas(size)
                c = W  # centre at 2x
                row = a[c, :]
                reach = rim * (2 if theme == kit.COLLAR else 1)
                # inner hole is the opening; the band reaches `reach` out from it
                self.assertFalse(row[c - size + 2: c + size - 2].any(), (theme, size))
                self.assertAlmostEqual(int(row[:c].sum()) / 2, reach, delta=0.5, msg=(theme, size))


class LayersTest(unittest.TestCase):
    def test_pieces_have_named_layers_and_no_text(self):
        expected = {
            kit.svg_for(kit.close_button_piece(kit.COLLAR)): ("shadow", "fill", "x-glyph"),
            kit.svg_for(kit.close_button_piece(kit.JELLY)): ("shadow", "rim", "fill", "highlight", "x-glyph"),
            kit.svg_for(kit.pip_piece(kit.COLLAR, "filled")): ("fill",),
            kit.svg_for(kit.pip_piece(kit.JELLY, "filled")): ("fill", "highlight"),
            kit.svg_for(kit.pip_piece(kit.JELLY, "empty")): ("fill",),
            kit.portrait_ring_svg(kit.COLLAR, 72): ("ring-step", "rim"),
            kit.portrait_ring_svg(kit.JELLY, 72): ("rim",),
        }
        for svg, layers in expected.items():
            self.assertNotIn("<text", svg)
            self.assertEqual(re.findall(r'<g id="([\w-]+)"', svg), list(layers))

    def test_x_glyph_is_a_mockup_layer_left_out_of_the_png(self):
        self.assertIn("x-glyph", kit.PNG_OMITS)
        for theme in THEMES:
            p = kit.close_button_piece(theme)
            with_glyph = alpha(kit.svg_for(p))
            exported = kit.expected_outputs()[f"{kit.SHARED_PIECES}/{theme}/png/close-button@1x.png"]
            from PIL import Image
            import numpy as np
            png = np.asarray(Image.open(io.BytesIO(exported)).convert("RGBA")).astype(float)
            bare = rgba(kit.svg_for(p, only=set(kit.LAYERS) - {"x-glyph"}))
            self.assertTrue((png == bare).all(), theme)
            self.assertFalse((rgba(kit.svg_for(p)) == bare).all(), theme)
            self.assertEqual(with_glyph.shape, png.shape[:2])


class CompositionTest(unittest.TestCase):
    def check_kit_part(self, theme, part, element, size):
        """A kit element, at its layout size: the kit's paint, and the kit piece itself
        when the layout size is the kit's own."""
        self.assertEqual(part.piece.style, kit.STYLES[theme][element], part.group)
        self.assertEqual(tuple(part.tap[2:]), size, part.group)

    def test_dog_profile_lays_out_like_the_overlay(self):
        for theme in THEMES:
            parts = {p.group: p for p in kit.dog_profile_parts(theme)}
            self.assertEqual(list(parts), ["panel", "portrait-frame", "breed-chip", "stat-tile-age",
                                           "stat-tile-personality", "button-home", "close-button"], theme)
            px, py, pw, ph = parts["panel"].tap
            self.check_kit_part(theme, parts["panel"], "panel", (900, 48 * 2 + 220 + 40 + 104 + 36 + 96))
            self.assertEqual(parts["panel"].piece.fill_radius, kit.PANEL_RADIUS)
            self.assertEqual(parts["portrait-frame"].tap, (px + 48, py + 48, 220, 220))
            self.check_kit_part(theme, parts["breed-chip"], "chip", (160, 56))
            self.assertEqual(parts["breed-chip"].piece, kit.piece(theme, "chip-56"))
            self.assertEqual(parts["breed-chip"].tap[:2], (px + 48 + 220 + 36, py + 48 + 110 + 12))
            tile_w = (900 - 96 - 18) / 2
            for group, x in (("stat-tile-age", 48), ("stat-tile-personality", 48 + tile_w + 18)):
                self.check_kit_part(theme, parts[group], "stat-tile", (tile_w, 104))
                self.assertEqual(parts[group].piece.fill_radius, kit.STAT_TILE_RADIUS)
                self.assertEqual(parts[group].tap[:2], (px + x, py + 48 + 220 + 40))
            self.check_kit_part(theme, parts["button-home"], "button-positive", (240, 96))
            self.assertEqual(parts["button-home"].tap[:2], (px + pw - 48 - 240, py + ph - 48 - 96))
            self.check_close(theme, parts, px, py, pw, DOG_MOCKUP)

    def check_close(self, theme, parts, px, py, pw, mockup):
        # The mockup's .close: top/right offsets from the card's padding box (inside its
        # 6 px outline), 72 px across.
        top, right = css_px(mockup, ".close", "top"), css_px(mockup, ".close", "right")
        outline = css_px(mockup, ".card", "border")
        self.assertEqual((top, right, outline), (-24, -18, 6))
        close = parts["close-button"]
        self.assertEqual(close.piece, kit.close_button_piece(theme))
        self.assertEqual(close.tap, (px + pw - outline - right - 72, py + outline + top, 72, 72))
        self.assertNotIn("x-glyph", close.svg, "references carry no glyph")

    def test_house_profile_lays_out_like_the_overlay(self):
        for theme in THEMES:
            parts = {p.group: p for p in kit.house_profile_parts(theme)}
            rows = kit.HOUSE_SAMPLE_RESIDENTS
            self.assertEqual(rows, 2)
            self.assertEqual(kit.HOUSE_SAMPLE_LEVEL, 2)
            expected = (["panel", "thumbnail-frame", "level-badge"] + [f"pip-{i}" for i in range(1, 5)]
                        + [g for i in range(1, rows + 1)
                           for g in (f"resident-row-{i}", f"avatar-frame-{i}", f"breed-chip-{i}")]
                        + ["button-upgrade", "close-button"])
            self.assertEqual(list(parts), expected, theme)
            residents_top = 48 + 220 + 40 + 26 + 16
            footer_top = residents_top + rows * 120 + (rows - 1) * 16 + 36
            px, py, pw, ph = parts["panel"].tap
            self.check_kit_part(theme, parts["panel"], "panel", (900, footer_top + 96 + 48))
            self.assertEqual(parts["thumbnail-frame"].tap, (px + 48, py + 48, 220, 220))
            text_x, badge_y = 48 + 220 + 36, 48 + 110 + 14
            self.check_kit_part(theme, parts["level-badge"], "chip", (150, 56))
            self.assertEqual(parts["level-badge"].tap[:2], (px + text_x, py + badge_y))
            for i in range(4):
                pip = parts[f"pip-{i + 1}"]
                state = "filled" if i < kit.HOUSE_SAMPLE_LEVEL else "empty"
                self.assertEqual(pip.piece, kit.pip_piece(theme, state), pip.group)
                self.assertEqual(pip.tap, (px + text_x + 150 + 18 + i * 40, py + badge_y + 14, 28, 28))
            for i in range(rows):
                row_y = py + residents_top + i * 136
                row = parts[f"resident-row-{i + 1}"]
                self.check_kit_part(theme, row, "row", (804, 120))
                self.assertEqual(row.piece.fill_radius, kit.ROW_RADIUS)
                self.assertEqual(row.tap[:2], (px + 48, row_y))
                self.assertEqual(parts[f"avatar-frame-{i + 1}"].tap, (px + 48 + 26, row_y + 12, 96, 96))
                chip = parts[f"breed-chip-{i + 1}"]
                self.check_kit_part(theme, chip, "chip", (300, 52))
                self.assertEqual(chip.tap[:2], (px + 48 + 804 - 26 - 300, row_y + 34))
            self.check_kit_part(theme, parts["button-upgrade"], "button-primary", (320, 96))
            self.assertEqual(parts["button-upgrade"].piece, kit.piece(theme, "button-primary-96"))
            self.assertEqual(parts["button-upgrade"].tap[:2], (px + 900 - 48 - 320, py + footer_top))
            self.check_close(theme, parts, px, py, pw, HOUSE_MOCKUP)

    def test_layout_constants_are_the_overlay_constants(self):
        for name, value in (("ProfileWidthPx", kit.PROFILE_WIDTH), ("ProfilePaddingPx", kit.PROFILE_PADDING),
                            ("PortraitNameGapPx", kit.PROFILE_TEXT_GAP), ("NameChipGapPx", kit.DOG_NAME_CHIP_GAP),
                            ("BreedChipHeightPx", kit.CHIP_SIZE[1]), ("StatsTopMarginPx", kit.DOG_STATS_TOP),
                            ("StatGapPx", kit.DOG_STAT_GAP), ("StatTileHeightPx", kit.DOG_STAT_HEIGHT),
                            ("FooterTopMarginPx", kit.PROFILE_FOOTER_TOP), ("HomeButtonWidthPx", kit.DOG_HOME_SIZE[0]),
                            ("HomeButtonHeightPx", kit.DOG_HOME_SIZE[1]), ("StatTileRadiusPx", kit.STAT_TILE_RADIUS)):
            self.assertEqual(value, cs_float(DOG_CS, name), name)
        for name, value in (("ProfileWidthPx", kit.PROFILE_WIDTH), ("ProfilePaddingPx", kit.PROFILE_PADDING),
                            ("ThumbnailTitleGapPx", kit.PROFILE_TEXT_GAP), ("TitleRowGapPx", kit.HOUSE_TITLE_ROW_GAP),
                            ("LevelBadgeWidthPx", kit.HOUSE_BADGE_SIZE[0]), ("LevelBadgeHeightPx", kit.HOUSE_BADGE_SIZE[1]),
                            ("LevelBadgeGapPx", kit.HOUSE_BADGE_GAP), ("LevelPipCount", kit.HOUSE_PIP_COUNT),
                            ("LevelPipGapPx", kit.HOUSE_PIP_GAP),
                            ("ResidentsHeaderTopMarginPx", kit.HOUSE_RESIDENTS_HEADER[0]),
                            ("ResidentsHeaderHeightPx", kit.HOUSE_RESIDENTS_HEADER[1]),
                            ("ResidentsHeaderBottomMarginPx", kit.HOUSE_RESIDENTS_HEADER[2]),
                            ("ResidentRowHeightPx", kit.HOUSE_ROW_HEIGHT), ("ResidentRowGapPx", kit.HOUSE_ROW_GAP),
                            ("ResidentRowPaddingXPx", kit.HOUSE_ROW_PAD_X), ("ResidentRowRadiusPx", kit.ROW_RADIUS),
                            ("BreedChipWidthPx", kit.HOUSE_CHIP_SIZE[0]), ("BreedChipHeightPx", kit.HOUSE_CHIP_SIZE[1]),
                            ("FooterTopMarginPx", kit.PROFILE_FOOTER_TOP),
                            ("UpgradeButtonWidthPx", kit.HOUSE_UPGRADE_SIZE[0]),
                            ("UpgradeButtonHeightPx", kit.HOUSE_UPGRADE_SIZE[1])):
            self.assertEqual(value, cs_float(HOUSE_CS, name), name)

    def test_compositions_have_one_group_per_piece_unique_ids_and_no_text(self):
        for theme in THEMES:
            for parts, svg in ((kit.dog_profile_parts(theme), kit.dog_profile_reference_svg(theme)),
                               (kit.house_profile_parts(theme), kit.house_profile_reference_svg(theme))):
                self.assertNotIn("<text", svg)
                top = [g for g in re.findall(r'<g id="([\w-]+)"', svg) if "--" not in g]
                self.assertEqual(top, [p.group for p in parts], theme)
                ids = re.findall(r'id="([^"]+)"', svg)
                self.assertEqual(len(ids), len(set(ids)), f"{theme}: duplicate ids")

    def test_every_part_fits_inside_its_composition(self):
        for theme in THEMES:
            for parts, (cw, ch) in ((kit.dog_profile_parts(theme), kit.dog_profile_reference_canvas()),
                                    (kit.house_profile_parts(theme), kit.house_profile_reference_canvas())):
                xs = [p.origin[0] for p in parts]
                ys = [p.origin[1] for p in parts]
                self.assertEqual(min(min(xs), min(ys)), 0, theme)
                for part in parts:
                    x, y = part.origin
                    w, h = part.canvas
                    self.assertGreaterEqual(min(x, y), 0, f"{theme} {part.group}")
                    self.assertLessEqual(x + w, cw, f"{theme} {part.group}")
                    self.assertLessEqual(y + h, ch, f"{theme} {part.group}")


class DocsTest(unittest.TestCase):
    def test_readme_lists_the_pieces_their_sources_and_borders(self):
        text = README.read_text(encoding="utf-8")
        for name in ("close-button", "portrait-frame", "portrait-ring-176", "portrait-ring-72",
                     "pip-filled", "pip-empty", "dog-profile-reference", "house-profile-reference", "x-glyph"):
            self.assertIn(f"`{name}`", text, name)
        for name in ("CloseButton", "PortraitRing", "PipFilled", "PipEmpty", "PortraitFill"):
            self.assertIn(f"`{name}`", text, name)
        l, t, r, b = kit.portrait_frame_nine_slice()
        for theme in THEMES:
            self.assertIn(f"| `{kit.SHARED_PIECES}/{theme}/portrait-frame` | {l} | {t} | {r} | {b} |", text, theme)


class RebuildTest(unittest.TestCase):
    def expected_files(self):
        files = {}
        for theme in THEMES:
            files[f"{kit.SHARED_PIECES}/{theme}/close-button"] = (84, 89)
            files[f"{kit.SHARED_PIECES}/{theme}/portrait-frame"] = (244, 244)
            files[f"{kit.SHARED_PIECES}/{theme}/portrait-ring-176"] = (208, 208)
            files[f"{kit.SHARED_PIECES}/{theme}/portrait-ring-72"] = (92, 92)
            files[f"{kit.PROFILES}/{theme}/pip-filled"] = (28, 28)
            files[f"{kit.PROFILES}/{theme}/pip-empty"] = (28, 28)
            files[f"{kit.PROFILES}/{theme}/dog-profile-reference"] = kit.dog_profile_reference_canvas()
            files[f"{kit.PROFILES}/{theme}/house-profile-reference"] = kit.house_profile_reference_canvas()
        return files

    def test_every_piece_exports_svg_and_1x_2x_pngs_at_the_right_size(self):
        from PIL import Image
        outputs = kit.expected_outputs()
        for stem, (w, h) in self.expected_files().items():
            folder, name = stem.rsplit("/", 1)
            self.assertIn(f"{stem}.svg", outputs)
            for label, scale in (("1x", 1), ("2x", 2)):
                img = Image.open(io.BytesIO(outputs[f"{folder}/png/{name}@{label}.png"]))
                self.assertEqual(img.size, (w * scale, h * scale), f"{stem}@{label}")
                self.assertEqual(img.mode, "RGBA")
                self.assertEqual(img.getpixel((0, 0))[3], 0, f"{stem}@{label}")

    def test_self_check_covers_the_new_folders(self):
        for folder in (kit.SHARED_PIECES, kit.PROFILES):
            self.assertIn(folder, kit.OUTPUT_FOLDERS)
            fake = f"{folder}/{kit.COLLAR}/png/not-built@1x.png"
            self.assertIn(f"missing: {fake}", kit.check(dict(kit.expected_outputs(), **{fake: b""})))

    def test_committed_exports_match_a_fresh_build_byte_for_byte(self):
        problems = [p for p in kit.check()
                    if f" {kit.SHARED_PIECES}/" in p or f" {kit.PROFILES}/" in p]
        self.assertEqual(problems, [], "\n".join(problems[:20]))
        for stem in self.expected_files():
            self.assertTrue((HERE / f"{stem}.svg").exists(), stem)


if __name__ == "__main__":
    unittest.main()
