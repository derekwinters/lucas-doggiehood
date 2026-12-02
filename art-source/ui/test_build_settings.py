#!/usr/bin/env python3
"""Tests for the Settings menu art (#848), built by build_kit.py: the sidebar and Debug
sub-tab labels (active and inactive), the toggle switch (track on, track off, knob) and
the Theme tab's card (plain and selected), in both UI themes, plus reference renders of
the About, Theme and Debug panes composed only from the #842 kit, #847's close button and
these pieces. The debug tuning menu stays drawn in code, so none of its art is drawn here
(Derek, 2026-12-01).

    python3 -m unittest discover -s art-source/ui -p 'test_*.py'

They pin the pieces to the shipped paint table (UiThemes.cs: TabActive, TabInactive,
ToggleTrackOn, ToggleTrackOff, ToggleKnob, ThemeCard, ThemeCardSelected), the sizes to
SettingsPanel.cs, the compositions to the settings.html mockup, the README and the
byte-for-byte rebuild self-check.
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
UI_THEMES_CS = REPO / "Assets" / "Scripts" / "Core" / "Ui" / "UiThemes.cs"
SETTINGS_CS = REPO / "Assets" / "Scripts" / "Unity" / "SettingsPanel.cs"
MOCKUP = REPO / "docs" / "specs" / "ui" / "mockups" / "settings.html"
README = HERE / "README.md"

THEMES = (kit.COLLAR, kit.JELLY)
PIECES = ("tab-active-96", "tab-inactive-96", "tab-active-72", "tab-inactive-72",
          "toggle-track-on", "toggle-track-off", "toggle-knob", "theme-card", "theme-card-selected")
REFERENCES = ("settings-about-reference", "settings-theme-reference", "settings-debug-reference")
REFERENCE = (1920, 1200)


def cs_float(path: Path, name: str) -> float:
    match = re.search(rf"\b{name}\s*=\s*([0-9.]+)f?;", path.read_text(encoding="utf-8"))
    if match is None:
        raise AssertionError(f"{name} not found in {path.name}")
    return float(match.group(1))


def uithemes_constants() -> dict:
    text = UI_THEMES_CS.read_text(encoding="utf-8")
    return dict(re.findall(r'const string (\w+) = "(#[0-9A-Fa-f]{6})"', text))


def css(selector: str, prop: str) -> str:
    text = MOCKUP.read_text(encoding="utf-8")
    rule = re.search(rf"\n\s*{re.escape(selector)}\{{([^}}]*)\}}", text).group(1)
    return re.search(rf"(?:^|;|\s){prop}:([^;]+)", rule).group(1).strip()


def css_px(selector: str, prop: str) -> float:
    return float(re.match(r"(-?[0-9.]+)(?:px)?", css(selector, prop)).group(1))


def rgba(svg: str, scale: float = 1):
    import cairosvg
    import numpy as np
    from PIL import Image
    png = cairosvg.svg2png(bytestring=svg.encode("utf-8"), scale=scale)
    return np.asarray(Image.open(io.BytesIO(png)).convert("RGBA")).astype(float)


def style_tuple(s):
    return (s.shape, s.top, s.bottom, s.rim, s.shadow_offset, s.highlight, s.collar_band)


def hex_rgb(h: str) -> tuple:
    return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))


class PaintTest(unittest.TestCase):
    """The #1022 look exactly (UiThemes.cs), per theme."""
    EXPECTED = {
        kit.COLLAR: {
            "tab-active": ("bone", "CollarRed", "CollarRed", 0, 5, False, False),
            "tab-inactive": ("bone", "SteelLight", "SteelDark", 0, 5, False, False),
            "toggle-track-on": ("pill", "LeafGreen", "LeafGreen", 0, 0, False, False),
            "toggle-track-off": ("pill", "DisabledGrey", "DisabledGrey", 0, 0, False, False),
            "toggle-knob": ("disc", "TennisBall", "TennisBallDark", 0, 0, False, False),
            "theme-card": ("rect", "RowCream", "RowCream", 0, 0, False, False),
            "theme-card-selected": ("rect", "RowCream", "RowCream", 8, 0, False, False),
        },
        kit.JELLY: {
            "tab-active": ("pill", "OrangeTop", "OrangeBottom", 6, 8, True, False),
            "tab-inactive": ("pill", "CandyNeutralTop", "CandyNeutralBottom", 6, 8, True, False),
            "toggle-track-on": ("pill", "LimeTop", "LimeBottom", 6, 0, False, False),
            "toggle-track-off": ("pill", "JellyDisabledTop", "JellyDisabledBottom", 6, 0, False, False),
            "toggle-knob": ("disc", "CandyNeutralTop", "CandyNeutralBottom", 0, 0, True, False),
            "theme-card": ("rect", "JellyCardWhite", "JellyCardWhite", 0, 0, False, False),
            "theme-card-selected": ("rect", "JellyCardWhite", "JellyCardWhite", 8, 0, False, False),
        },
    }

    def test_every_piece_is_its_uithemes_paint(self):
        for theme, table in self.EXPECTED.items():
            for element, style in table.items():
                self.assertEqual(style_tuple(kit.STYLES[theme][element]), style, (theme, element))

    def test_selected_card_rim_is_collar_red_or_orange(self):
        self.assertEqual(kit.STYLES[kit.COLLAR]["theme-card-selected"].rim_colour, "CollarRed")
        self.assertEqual(kit.STYLES[kit.JELLY]["theme-card-selected"].rim_colour, "OrangeBottom")
        for theme in THEMES:
            p = kit.settings_piece(theme, "theme-card-selected")
            a = rgba(kit.svg_for(p))
            y = int(p.tap[1] + p.tap[3] / 2)
            rim = hex_rgb(kit.SOURCE_HEX[p.style.rim_colour])
            for got, want in zip(a[y, 3, :3], rim):
                self.assertAlmostEqual(got, want, delta=1, msg=theme)
            plain = rgba(kit.svg_for(kit.settings_piece(theme, "theme-card")))
            self.assertEqual(plain[y, 3, 3], 0, f"{theme}: the plain card has no rim")

    def test_other_rims_stay_the_jelly_white(self):
        for theme in THEMES:
            for element, style in kit.STYLES[theme].items():
                if element != "theme-card-selected" and style.rim:
                    self.assertEqual(style.rim_colour, "JellyRim", (theme, element))

    def test_every_colour_is_a_uithemes_constant(self):
        consts = uithemes_constants()
        for theme in THEMES:
            for element in self.EXPECTED[theme]:
                s = kit.STYLES[theme][element]
                for name in {s.top, s.bottom, s.rim_colour}:
                    self.assertEqual(kit.SOURCE_HEX[name], consts[name], name)


class SizeTest(unittest.TestCase):
    def test_sizes_are_the_settings_panel_constants(self):
        for name, value in (("TabHeightPx", kit.SETTINGS_TAB_HEIGHT), ("SidebarWidthPx", kit.SETTINGS_SIDEBAR_WIDTH),
                            ("DebugActionHeightPx", kit.SETTINGS_SUBTAB_HEIGHT),
                            ("ToggleTrackWidthPx", kit.TOGGLE_TRACK_SIZE[0]),
                            ("ToggleTrackHeightPx", kit.TOGGLE_TRACK_SIZE[1]), ("ToggleKnobPx", kit.TOGGLE_KNOB),
                            ("KnobInsetPx", kit.TOGGLE_KNOB_INSET), ("ThemeCardHeightPx", kit.THEME_CARD_HEIGHT),
                            ("ThemeCardRadiusPx", kit.THEME_CARD_RADIUS), ("ThemeCardGapPx", kit.THEME_CARD_GAP),
                            ("ThemePreviewButtonWidthPx", kit.THEME_PREVIEW_BUTTON[0]),
                            ("ThemePreviewButtonHeightPx", kit.THEME_PREVIEW_BUTTON[1]),
                            ("ThemePreviewTagWidthPx", kit.THEME_PREVIEW_TAG[0]),
                            ("ThemePreviewTagHeightPx", kit.THEME_PREVIEW_TAG[1]),
                            ("SettingsPanelWidthPx", kit.SETTINGS_PANEL_SIZE[0]),
                            ("SettingsPanelHeightPx", kit.SETTINGS_PANEL_SIZE[1]),
                            ("SettingsPanelPaddingPx", kit.SETTINGS_PANEL_PADDING),
                            ("SidebarContentGapPx", kit.SETTINGS_SIDEBAR_GAP), ("TabGapPx", kit.SETTINGS_TAB_GAP),
                            ("DebugRowHeightPx", kit.SETTINGS_ROW_HEIGHT), ("DebugRowGapPx", kit.SETTINGS_ROW_GAP),
                            ("DebugActionWidthPx", kit.SETTINGS_ACTION_WIDTH),
                            ("DebugRowRadiusPx", kit.SETTINGS_ROW_RADIUS), ("PaneRadiusPx", kit.PANE_RADIUS),
                            ("CloseButtonSizePx", kit.CLOSE_BUTTON_SIZE)):
            self.assertEqual(value, cs_float(SETTINGS_CS, name), name)
        self.assertIn("DebugSubTabHeightPx = DebugActionHeightPx", SETTINGS_CS.read_text(encoding="utf-8"))

    def test_export_widths_are_the_in_game_shares(self):
        # pane 1400 - 2x48 - 360 - 40 = 904, inset 48 each side: 808 inside.
        # Four sub-tabs with three 16 px gaps: 190. Two cards with one 32 px gap: 388.
        self.assertEqual(kit.settings_piece(kit.COLLAR, "tab-active-96").tap[2:], (360, 96))
        self.assertEqual(kit.settings_piece(kit.COLLAR, "tab-active-72").tap[2:], (190, 72))
        self.assertEqual(kit.settings_piece(kit.COLLAR, "toggle-track-on").tap[2:], (104, 56))
        self.assertEqual(kit.settings_piece(kit.COLLAR, "toggle-knob").tap[2:], (44, 44))
        self.assertEqual(kit.settings_piece(kit.COLLAR, "theme-card").tap[2:], (388, 380))

    def test_both_themes_share_outer_size_and_tap_rect(self):
        for name in PIECES:
            a, b = (kit.settings_piece(t, name) for t in THEMES)
            self.assertEqual((a.canvas, a.tap), (b.canvas, b.tap), name)

    def test_paired_states_share_one_artboard(self):
        # swapping state never moves or resizes the art
        for pair in (("tab-active-96", "tab-inactive-96"), ("tab-active-72", "tab-inactive-72"),
                     ("toggle-track-on", "toggle-track-off"), ("theme-card", "theme-card-selected")):
            for theme in THEMES:
                a, b = (kit.settings_piece(theme, n) for n in pair)
                self.assertEqual((a.canvas, a.tap, a.nine_slice), (b.canvas, b.tap, b.nine_slice), (theme, pair))

    def test_artboards_and_nine_slice_borders(self):
        expected = {
            "tab-active-96": ((372, 116), (6, 6), (54, 54, 54, 62)),
            "tab-active-72": ((202, 92), (6, 6), (42, 42, 42, 50)),
            "toggle-track-on": ((116, 68), (6, 6), (34, 34, 34, 34)),
            "toggle-knob": ((44, 44), (0, 0), None),
            "theme-card": ((404, 396), (8, 8), (36, 36, 36, 36)),
        }
        for name, (canvas, origin, nine) in expected.items():
            p = kit.settings_piece(kit.JELLY, name)
            self.assertEqual((p.canvas, p.tap[:2], p.nine_slice), (canvas, origin, nine), name)


class LayerTest(unittest.TestCase):
    def test_named_layers_no_text_no_icon(self):
        for theme in THEMES:
            for name in PIECES:
                p = kit.settings_piece(theme, name)
                svg = kit.svg_for(p)
                self.assertNotIn("<text", svg)
                self.assertNotIn("icon", svg, (theme, name))
                groups = re.findall(r'<g id="([\w-]+)"', svg)
                self.assertIn("fill", groups, (theme, name))
                self.assertTrue(set(groups) <= set(kit.LAYERS), (theme, name, groups))
                if p.style.rim:
                    self.assertIn("rim", groups)
                if p.style.shadow_offset:
                    self.assertIn("shadow", groups)
                if p.style.highlight:
                    self.assertIn("highlight", groups)


class CompositionTest(unittest.TestCase):
    def parts(self, theme, pane):
        return {p.group: p for p in kit.settings_parts(theme, pane)}

    def test_layout_constants_are_the_mockup_css(self):
        self.assertEqual((css_px(".panel", "left"), css_px(".panel", "top")), kit.SETTINGS_PANEL_ORIGIN)
        self.assertEqual((css_px(".panel", "width"), css_px(".panel", "height")), kit.SETTINGS_PANEL_SIZE)
        self.assertEqual(css_px(".panel", "padding"), kit.SETTINGS_PANEL_PADDING)
        self.assertEqual(css(".panel", "border"), f"{kit.MOCKUP_CARD_OUTLINE}px solid var(--ink)")
        self.assertEqual((css_px(".close", "top"), css_px(".close", "right")), (kit.MOCKUP_CLOSE_TOP, kit.MOCKUP_CLOSE_RIGHT))
        self.assertEqual(css_px(".ptitle", "font-size"), kit.SETTINGS_TITLE_HEIGHT)
        self.assertEqual(css(".ptitle", "margin"), f"0 0 {kit.SETTINGS_TITLE_GAP}px")
        self.assertEqual(css_px(".rail", "width"), kit.SETTINGS_SIDEBAR_WIDTH)
        self.assertEqual(css_px(".rail", "gap"), kit.SETTINGS_TAB_GAP)
        self.assertEqual(css_px(".pbody", "gap"), kit.SETTINGS_SIDEBAR_GAP)
        self.assertEqual(css_px(".tab", "height"), kit.SETTINGS_TAB_HEIGHT)
        self.assertEqual(css(".pane", "border"), f"{kit.SETTINGS_PANE_OUTLINE}px solid var(--ink)")
        self.assertEqual(css_px(".pane", "padding"), kit.SETTINGS_PANE_PADDING)
        self.assertEqual(css_px(".pane", "border-radius"), kit.PANE_RADIUS)
        self.assertEqual(css_px(".subbar", "height"), kit.SETTINGS_SUBTAB_HEIGHT)
        self.assertEqual(css_px(".subbar", "gap"), kit.SETTINGS_TAB_GAP)
        self.assertEqual(css_px(".subbar", "margin-bottom"), kit.SETTINGS_ROW_GAP)
        self.assertEqual(css_px(".drow", "height"), kit.SETTINGS_ROW_HEIGHT)
        self.assertEqual(css_px(".drow", "margin-bottom"), kit.SETTINGS_ROW_GAP)
        self.assertEqual(css_px(".drow", "border-radius"), kit.SETTINGS_ROW_RADIUS)
        self.assertEqual(css(".drow", "padding"), f"0 {kit.SETTINGS_ROW_PAD_X}px")
        self.assertEqual(css(".drow", "border"), f"{kit.SETTINGS_PANE_OUTLINE}px solid var(--ink)")
        self.assertEqual((css_px(".toggle", "width"), css_px(".toggle", "height")), kit.TOGGLE_TRACK_SIZE)
        self.assertEqual(css_px(".knob", "width"), kit.TOGGLE_KNOB)
        self.assertEqual(css_px(".action", "height"), kit.SETTINGS_SUBTAB_HEIGHT)
        self.assertEqual((css_px(".cards", "left"), css_px(".cards", "top")),
                         (kit.SETTINGS_PANE_PADDING, kit.THEME_CARD_TOP))
        self.assertEqual(css_px(".cards", "gap"), kit.THEME_CARD_GAP)
        self.assertEqual(css_px(".tcard", "height"), kit.THEME_CARD_HEIGHT)
        self.assertEqual(css_px(".tcard", "border-radius"), kit.THEME_CARD_RADIUS)
        self.assertEqual(css(".tcard", "border"), f"{kit.MOCKUP_CARD_OUTLINE}px solid var(--ink)")
        self.assertEqual(css_px(".tcard", "padding"), kit.THEME_CARD_PADDING)
        self.assertEqual((css_px(".tcard .pbtn", "width"), css_px(".tcard .pbtn", "height")), kit.THEME_PREVIEW_BUTTON)
        self.assertEqual((css_px(".tcard .ptag", "width"), css_px(".tcard .ptag", "height")), kit.THEME_PREVIEW_TAG)
        self.assertEqual(css_px(".tcard .ptag", "margin-top"), kit.THEME_PREVIEW_GAP)

    def check_frame(self, theme, parts, tabs, active):
        # panel 1400 x 820 at (260, 190); content at 260 + 6 + 48 = 314, 190 + 54 = 244;
        # title 52 + 30 below it: the body starts at 326
        panel = parts["panel"]
        self.assertEqual(panel.tap, (260, 190, 1400, 820))
        self.assertEqual(panel.piece.style, kit.STYLES[theme]["panel"])
        self.assertEqual(panel.piece.fill_radius, kit.PANEL_RADIUS)
        for i, tab in enumerate(tabs):
            part = parts[f"tab-{tab}"]
            self.assertEqual(part.tap, (314, 326 + i * 112, 360, 96), tab)
            state = "active" if tab == active else "inactive"
            self.assertEqual(part.piece.style, kit.STYLES[theme][f"tab-{state}"], tab)
        pane = parts["pane"]
        self.assertEqual(pane.tap, (714, 326, 892, 630))
        self.assertEqual(pane.piece.style, kit.STYLES[theme]["pane"])
        self.assertEqual(pane.piece.fill_radius, kit.PANE_RADIUS)
        close = parts["close-button"]
        self.assertEqual(close.piece, kit.close_button_piece(theme))
        self.assertEqual(close.tap, (1600, 172, 72, 72))
        self.assertNotIn("x-glyph", close.svg)
        self.assertEqual(list(parts)[:2], ["scrim", "panel"])
        self.assertEqual(list(parts)[-1], "close-button")
        self.assertEqual(parts["scrim"].svg, kit.scrim_svg())

    def test_about_pane(self):
        for theme in THEMES:
            parts = self.parts(theme, "about")
            self.assertEqual(list(parts), ["scrim", "panel", "tab-about", "tab-theme", "pane", "close-button"])
            self.check_frame(theme, parts, ("about", "theme"), "about")

    def test_theme_pane_cards_and_previews(self):
        # cards at pane + 5 + 44 = 763 across, pane + 5 + 96 = 427 down; (794 - 32) / 2 = 381 wide
        for theme in THEMES:
            parts = self.parts(theme, "theme")
            self.check_frame(theme, parts, ("about", "theme"), "theme")
            for i, card_theme in enumerate(THEMES):
                x = 763 + i * (381 + 32)
                card = parts[f"theme-card-{card_theme}"]
                self.assertEqual(card.tap, (x, 427, 381, 380), card_theme)
                state = "theme-card-selected" if card_theme == theme else "theme-card"
                # the card chrome is the active theme's; only the previews are pinned
                self.assertEqual(card.piece.style, kit.STYLES[theme][state], (theme, card_theme))
                self.assertEqual(card.piece.fill_radius, kit.THEME_CARD_RADIUS)
                button = parts[f"preview-button-{card_theme}"]
                self.assertEqual(button.tap, (x + 34, 461, 220, 72))
                self.assertEqual(button.piece.style, kit.STYLES[card_theme]["button-primary"])
                self.assertEqual(button.piece.fill_radius, 36)
                tag = parts[f"preview-tag-{card_theme}"]
                self.assertEqual(tag.tap, (x + 34, 461 + 72 + 24, 190, 48))
                self.assertEqual(tag.piece.style, kit.STYLES[card_theme]["name-tag"])
                self.assertEqual(tag.piece.fill_radius, 24)

    def test_debug_pane_sub_tabs_rows_toggle_and_actions(self):
        for theme in THEMES:
            parts = self.parts(theme, "debug")
            self.check_frame(theme, parts, ("about", "theme", "debug"), "debug")
            # sub-tabs at the pane's content box (763, 375), (794 - 3 x 16) / 4 = 186.5 wide
            for i in range(4):
                sub = parts[f"sub-tab-{i + 1}"]
                self.assertEqual(sub.tap, (763 + i * 202.5, 375, 186.5, 72))
                self.assertEqual(sub.piece.style, kit.STYLES[theme]["tab-active" if i == 0 else "tab-inactive"])
            for i in range(3):
                row = parts[f"row-{i + 1}"]
                y = 375 + 92 + i * 116
                self.assertEqual(row.tap, (763, y, 794, 96))
                self.assertEqual(row.piece.style, kit.STYLES[theme]["row"])
                self.assertEqual(row.piece.fill_radius, kit.SETTINGS_ROW_RADIUS)
            # row content ends at 763 + 794 - 5 - 30 = 1522
            track = parts["toggle-track"]
            self.assertEqual(track.tap, (1418, 487, 104, 56))
            self.assertEqual(track.piece, kit.settings_piece(theme, "toggle-track-on"))
            knob = parts["toggle-knob"]
            self.assertEqual(knob.tap, (1418 + 104 - 6 - 44, 493, 44, 44))
            self.assertEqual(knob.piece, kit.settings_piece(theme, "toggle-knob"))
            for i in (2, 3):
                action = parts[f"action-{i}"]
                self.assertEqual(action.tap, (1322, 375 + 92 + (i - 1) * 116 + 12, 200, 72))
                self.assertEqual(action.piece.style, kit.STYLES[theme]["button-primary"])

    def test_one_group_per_part_unique_ids_no_text_inside_the_screen(self):
        for theme in THEMES:
            for pane in kit.SETTINGS_PANES:
                parts = kit.settings_parts(theme, pane)
                svg = kit.settings_reference_svg(theme, pane)
                self.assertNotIn("<text", svg)
                self.assertIn(f'width="{REFERENCE[0]}" height="{REFERENCE[1]}"', svg)
                top = [g for g in re.findall(r'<g id="([\w-]+)"', svg) if "--" not in g]
                self.assertEqual(top, [p.group for p in parts], (theme, pane))
                ids = re.findall(r'id="([^"]+)"', svg)
                self.assertEqual(len(ids), len(set(ids)), f"{theme} {pane}: duplicate ids")
                for part in parts:
                    x, y = part.origin
                    sx, sy = part.scale
                    self.assertGreaterEqual(min(x, y), 0, f"{theme} {part.group}")
                    self.assertLessEqual(x + part.canvas[0] * sx, REFERENCE[0], f"{theme} {part.group}")
                    self.assertLessEqual(y + part.canvas[1] * sy, REFERENCE[1], f"{theme} {part.group}")

    def test_no_debug_tuning_menu_art_is_drawn(self):
        # Derek, 2026-12-01: the tuning menu stays drawn in code.
        for rel in kit.expected_outputs():
            self.assertNotRegex(rel, r"slider|tuning|reset", rel)


class DocsTest(unittest.TestCase):
    def test_readme_lists_the_pieces_sources_and_borders(self):
        text = README.read_text(encoding="utf-8")
        for name in PIECES + REFERENCES + ("close-button", "row", "pane", "panel", "button-primary-72"):
            self.assertIn(f"`{name}`", text, name)
        for name in ("TabActive", "TabInactive", "ToggleTrackOn", "ToggleTrackOff", "ToggleKnob",
                     "ThemeCard", "ThemeCardSelected"):
            self.assertIn(f"`{name}`", text, name)
        self.assertIn(f"`{kit.SETTINGS}/`", text)
        for theme in THEMES:
            for name in PIECES:
                p = kit.settings_piece(theme, name)
                if p.nine_slice is None:
                    continue
                l, t, r, b = p.nine_slice
                self.assertIn(f"| `{kit.SETTINGS}/{theme}/{name}` | {l} | {t} | {r} | {b} |", text, (theme, name))


class RebuildTest(unittest.TestCase):
    def test_every_piece_and_reference_exports_svg_and_1x_2x_pngs(self):
        from PIL import Image
        outputs = kit.expected_outputs()
        for theme in THEMES:
            for name in PIECES + REFERENCES:
                size = REFERENCE if name in REFERENCES else kit.settings_piece(theme, name).canvas
                self.assertIn(f"{kit.SETTINGS}/{theme}/{name}.svg", outputs)
                for label, scale in (("1x", 1), ("2x", 2)):
                    img = Image.open(io.BytesIO(outputs[f"{kit.SETTINGS}/{theme}/png/{name}@{label}.png"]))
                    self.assertEqual(img.size, (size[0] * scale, size[1] * scale), (theme, name, label))
                    self.assertEqual(img.mode, "RGBA")
                    self.assertLess(img.getpixel((0, 0))[3], 255, (theme, name, label))
        ours = [rel for rel in outputs if rel.startswith(f"{kit.SETTINGS}/")]
        self.assertEqual(len(ours), len(THEMES) * (len(PIECES) + len(REFERENCES)) * 3)

    def test_self_check_covers_the_settings_folder(self):
        self.assertIn(kit.SETTINGS, kit.OUTPUT_FOLDERS)
        fake = f"{kit.SETTINGS}/{kit.COLLAR}/png/not-built@1x.png"
        self.assertIn(f"missing: {fake}", kit.check(dict(kit.expected_outputs(), **{fake: b""})))

    def test_committed_exports_match_a_fresh_build_byte_for_byte(self):
        problems = [p for p in kit.check() if f" {kit.SETTINGS}/" in p]
        self.assertEqual(problems, [], "\n".join(problems[:20]))
        for theme in THEMES:
            for name in PIECES + REFERENCES:
                self.assertTrue((HERE / kit.SETTINGS / theme / f"{name}.svg").exists(), name)


if __name__ == "__main__":
    unittest.main()
