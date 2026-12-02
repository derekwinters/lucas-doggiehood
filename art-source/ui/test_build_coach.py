#!/usr/bin/env python3
"""Tests for the conversation panel and onboarding coach art (#845), built by build_kit.py:
the coach bar, the paw badge and the gesture arrow, and the conversation-panel and coach
reference renders composed from the #842 kit pieces, in both UI themes.

    python3 -m unittest discover -s art-source/ui -p 'test_*.py'

They pin the pieces to the shipped paint table (UiThemes.cs: CoachCard, Emblem, NameTag),
their sizes to the layout constants (OnboardingOverlay.cs, ConversationPresenter.cs and the
wireframes), the arrow to the wireframe mockup's outline, the compositions to kit pieces
only, the README and the byte-for-byte rebuild self-check.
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
ONBOARDING_CS = REPO / "Assets" / "Scripts" / "Unity" / "OnboardingOverlay.cs"
CONVERSATION_CS = REPO / "Assets" / "Scripts" / "Unity" / "ConversationPresenter.cs"
CANDY_CHROME_CS = REPO / "Assets" / "Scripts" / "Unity" / "CandyChrome.cs"
ONBOARDING_MOCKUP = REPO / "docs" / "specs" / "ui" / "mockups" / "onboarding-overlay.html"
README = HERE / "README.md"

THEMES = (kit.COLLAR, kit.JELLY)


def cs_float(path: Path, name: str) -> float:
    match = re.search(rf"\b{name}\s*=\s*([0-9.]+)f?;", path.read_text(encoding="utf-8"))
    if match is None:
        raise AssertionError(f"{name} not found in {path.name}")
    return float(match.group(1))


def cs_color32(path: Path, name: str) -> str:
    match = re.search(rf"\b{name}\s*=\s*new Color32\(0x(\w\w), 0x(\w\w), 0x(\w\w)", path.read_text(encoding="utf-8"))
    if match is None:
        raise AssertionError(f"{name} not found in {path.name}")
    return "#" + "".join(match.groups()).upper()


def uithemes_constants() -> dict:
    text = UI_THEMES_CS.read_text(encoding="utf-8")
    return dict(re.findall(r'const string (\w+) = "(#[0-9A-Fa-f]{6})"', text))


def alpha(svg: str, scale: float = 1):
    import cairosvg
    import numpy as np
    from PIL import Image
    png = cairosvg.svg2png(bytestring=svg.encode("utf-8"), scale=scale)
    return np.asarray(Image.open(io.BytesIO(png)).convert("RGBA")).astype(float)[..., 3]


def extent(mask):
    import numpy as np
    ys, xs = np.nonzero(mask)
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1


def style_tuple(s):
    return (s.shape, s.top, s.bottom, s.rim, s.shadow_offset, s.highlight, s.collar_band)


class SizeTest(unittest.TestCase):
    def test_onboarding_sizes_are_the_overlay_constants(self):
        for name, value in (("CoachWidthPx", kit.COACH_SIZE[0]), ("CoachHeightPx", kit.COACH_SIZE[1]),
                            ("CoachPadXPx", kit.COACH_PAD_X), ("OutlineThicknessPx", kit.COACH_OUTLINE),
                            ("PawDiameterPx", kit.PAW_BADGE_DIAMETER),
                            ("PawPadDiameterPx", kit.PAW_PAD_DIAMETER), ("PawToeDiameterPx", kit.PAW_TOE_DIAMETER),
                            ("PawToeSpreadPx", kit.PAW_TOE_SPREAD), ("PawToeRisePx", kit.PAW_TOE_RISE),
                            ("PawCenterToeExtraRisePx", kit.PAW_CENTRE_TOE_EXTRA_RISE),
                            ("PawPadDropPx", kit.PAW_PAD_DROP),
                            ("PhaseTitleLeftInsetPx", kit.PHASE_TITLE_LEFT_INSET),
                            ("PhaseTitleOffsetPx", kit.PHASE_TITLE_OFFSET),
                            ("PhaseTitleContentTopPaddingPx", kit.PHASE_TITLE_CONTENT_TOP),
                            ("PhaseTitleContentBottomPaddingPx", kit.PHASE_TITLE_CONTENT_BOTTOM),
                            ("ArrowLengthPx", kit.ARROW_LENGTH), ("ArrowThicknessPx", kit.ARROW_THICKNESS),
                            ("ArrowHeadSizePx", kit.ARROW_HEAD_SIZE),
                            ("ArrowOutlineThicknessPx", kit.ARROW_OUTLINE)):
            self.assertEqual(value, cs_float(ONBOARDING_CS, name), name)
        self.assertEqual(kit.COACH_SIZE, (900, 88))
        self.assertEqual((kit.ARROW_LENGTH, kit.ARROW_THICKNESS, kit.ARROW_HEAD_SIZE, kit.ARROW_OUTLINE),
                         (200, 22, 56, 6))

    def test_conversation_sizes_are_the_presenter_constants(self):
        for name, value in (("PanelWidthPx", kit.CONVERSATION_PANEL_WIDTH), ("PaddingPx", kit.CONVERSATION_PADDING),
                            ("NameTagOffsetPx", kit.CONVERSATION_NAME_TAG_OFFSET),
                            ("NameTagLeftPx", kit.CONVERSATION_NAME_TAG_LEFT),
                            ("NameTagHeightPx", kit.NAME_TAG_SIZE[1]),
                            ("ActionGapPx", kit.CONVERSATION_ACTION_GAP),
                            ("ButtonHeightPx", kit.CONVERSATION_BUTTON_HEIGHT),
                            ("BodyTopGapPx", kit.CONVERSATION_BODY_TOP_GAP),
                            ("BodyActionGapPx", kit.CONVERSATION_BODY_ACTION_GAP)):
            self.assertEqual(value, cs_float(CONVERSATION_CS, name), name)
        self.assertEqual(kit.PANEL_RADIUS, 40)

    def test_coach_bar_is_one_artboard_in_both_themes_and_nine_slices(self):
        bars = [kit.coach_bar_piece(t) for t in THEMES]
        self.assertEqual({b.canvas for b in bars}, {(912, 108)})
        self.assertEqual({b.tap for b in bars}, {(6, 6, 900, 88)})
        # corner = half the 88 px height; the bar grows taller by stretching the middle row
        self.assertEqual({b.nine_slice for b in bars}, {(50, 50, 50, 58)})

    def test_paw_badge_is_one_artboard_in_both_themes(self):
        self.assertEqual({kit.paw_badge_canvas(t) for t in THEMES}, {(52, 57)})
        for theme in THEMES:
            disc = alpha(kit.paw_badge_svg(theme, only={"disc", "rim"})) > 127
            self.assertEqual(extent(disc), (0, 0, 52, 52), theme)


class PaintTest(unittest.TestCase):
    def test_coach_bar_paints_like_the_panel(self):
        # UiThemes CoachCard == Panel in both themes: Collar & Tag cream with the collar
        # band and an 8 px shadow; Jelly Toybox sky gradient, 6 px rim, 8 px shadow, no gloss.
        expected = {
            kit.COLLAR: ("rect", "PanelCream", "PanelCream", 0, 8, False, True),
            kit.JELLY: ("rect", "SkyTop", "SkyBottom", 6, 8, False, False),
        }
        for theme, style in expected.items():
            self.assertEqual(style_tuple(kit.STYLES[theme]["coach-bar"]), style, theme)
            panel = kit.STYLES[theme]["panel"]
            self.assertEqual(style_tuple(kit.STYLES[theme]["coach-bar"]), style_tuple(panel), theme)
        collar = kit.svg_for(kit.coach_bar_piece(kit.COLLAR))
        self.assertIn(kit.SOURCE_HEX["CollarBandHex"], re.search(r'<g id="collar-band">(.*?)</g>', collar).group(1))
        self.assertEqual(re.search(r'<g id="studs">(.*?)</g>', collar).group(1).count("<circle"), 5)
        jelly = kit.svg_for(kit.coach_bar_piece(kit.JELLY))
        self.assertIn(kit.SOURCE_HEX["JellyRim"], re.search(r'<g id="rim">(.*?)</g>', jelly).group(1))

    def test_paw_badge_is_the_emblem_with_the_paw_in_its_text_colour(self):
        expected = {
            kit.COLLAR: (("disc", "BrassLight", "BrassDark", 0, 5, False, False), "BrassText", "#6B4C0A"),
            kit.JELLY: (("disc", "GoldTop", "GoldBottom", 6, 5, True, False), "JellyBlueDark", "#1A5DB5"),
        }
        shipped = uithemes_constants()
        for theme, (style, paw, hex_value) in expected.items():
            self.assertEqual(style_tuple(kit.PAW_BADGE_STYLE[theme]), style, theme)
            self.assertEqual(kit.PAW_COLOUR[theme], paw, theme)
            self.assertEqual(shipped[paw].upper(), hex_value)
            self.assertEqual(kit.SOURCE_HEX[paw].upper(), hex_value)
            svg = kit.paw_badge_svg(theme)
            self.assertIn(f'fill="{kit.SOURCE_HEX[paw]}"', re.search(r'<g id="paw">(.*?)</g>', svg).group(1), theme)

    def test_gesture_arrow_is_gold_with_an_ink_outline_and_no_baked_opacity(self):
        self.assertEqual(kit.ARROW_FILL, cs_color32(CANDY_CHROME_CS, "GoldColor"))
        self.assertEqual(kit.ARROW_FILL, "#FFC23C")
        self.assertEqual(kit.ARROW_INK, cs_color32(CANDY_CHROME_CS, "InkColor"))
        self.assertEqual(kit.ARROW_INK, "#2E2A26")
        svg = kit.gesture_arrow_svg()
        self.assertIn(f'fill="{kit.ARROW_FILL}"', re.search(r'<g id="fill">(.*?)</g>', svg).group(1))
        outline = re.search(r'<g id="outline">(.*?)</g>', svg).group(1)
        self.assertIn(f'stroke="{kit.ARROW_INK}"', outline)
        self.assertIn('stroke-width="6"', outline)
        self.assertIn('stroke-linejoin="round"', outline)
        # ArrowFillOpacity (0.92) is applied by the game when it draws the arrow.
        self.assertNotIn("opacity", svg)

    def test_every_new_colour_is_a_uithemes_constant(self):
        shipped = uithemes_constants()
        used = {kit.STYLES[t]["coach-bar"].top for t in THEMES} | {kit.STYLES[t]["coach-bar"].bottom for t in THEMES}
        for s in kit.PAW_BADGE_STYLE.values():
            used |= {s.top, s.bottom}
        used |= set(kit.PAW_COLOUR.values())
        for name in used:
            self.assertIn(name, shipped, f"{name} is not a UiThemes constant")
            self.assertEqual(shipped[name].upper(), kit.SOURCE_HEX[name].upper(), name)


class LayersTest(unittest.TestCase):
    def test_pieces_have_named_layers_and_no_text(self):
        expected = {
            kit.coach_bar_svg(kit.COLLAR): ("shadow", "fill", "collar-band", "studs"),
            kit.coach_bar_svg(kit.JELLY): ("shadow", "rim", "fill"),
            kit.paw_badge_svg(kit.COLLAR): ("shadow", "disc", "paw"),
            kit.paw_badge_svg(kit.JELLY): ("shadow", "rim", "disc", "highlight", "paw"),
            kit.gesture_arrow_svg(): ("fill", "outline"),
        }
        for svg, layers in expected.items():
            self.assertNotIn("<text", svg)
            self.assertEqual(re.findall(r'<g id="([\w-]+)"', svg), list(layers))

    def test_paw_is_one_pad_and_three_toes(self):
        for theme in THEMES:
            paw = re.search(r'<g id="paw">(.*?)</g>', kit.paw_badge_svg(theme)).group(1)
            self.assertEqual(paw.count("<circle"), 4, theme)
            mask = alpha(kit.paw_badge_svg(theme, only={"paw"}), 4) > 127
            x0, y0, x1, y1 = extent(mask)
            c = kit.PAW_BADGE_DIAMETER / 2
            # pad bottom at c + drop + pad/2; centre toe top at c - rise - extra - toe/2
            self.assertAlmostEqual(y1 / 4, c + 6 + 7.5, delta=0.5)
            self.assertAlmostEqual(y0 / 4, c - 11 - 5 - 4.5, delta=0.5)
            self.assertAlmostEqual((x1 - x0) / 4, 2 * 12 + 9, delta=0.5)

    def test_compositions_have_one_group_per_kit_piece_and_no_text(self):
        for theme in THEMES:
            convo = kit.conversation_reference_svg(theme)
            self.assertNotIn("<text", convo)
            top = [g for g in re.findall(r'<g id="([\w-]+)"', convo) if "--" not in g]
            self.assertEqual(top, ["panel", "name-tag", "button-neutral", "button-positive"], theme)
            coach = kit.coach_reference_svg(theme)
            self.assertNotIn("<text", coach)
            top = [g for g in re.findall(r'<g id="([\w-]+)"', coach) if "--" not in g]
            self.assertEqual(top, ["coach-bar", "phase-title-tab", "paw-badge"], theme)
            for svg in (convo, coach):
                ids = re.findall(r'id="([^"]+)"', svg)
                self.assertEqual(len(ids), len(set(ids)), f"{theme}: duplicate ids")


class GestureArrowTest(unittest.TestCase):
    def test_arrow_is_the_wireframe_mockup_outline(self):
        # The onboarding-overlay.html arrow: our own shape, no Kenney geometry.
        html = ONBOARDING_MOCKUP.read_text(encoding="utf-8")
        d = re.search(r'<svg class="garrow"[^>]*>\s*<path d="([^"]+)"', html).group(1)
        mock = [tuple(float(v) for v in p.split()) for p in re.findall(r"[ML]\s*([-\d.]+ [-\d.]+)", d)]
        self.assertEqual([tuple(float(v) for v in p) for p in kit.arrow_points()], mock)
        self.assertEqual(kit.gesture_arrow_canvas(), (206, 62))

    def test_rendered_arrow_footprint(self):
        a = alpha(kit.gesture_arrow_svg(only={"fill"}), 2) > 127
        x0, y0, x1, y1 = extent(a)
        o = kit.ARROW_OUTLINE / 2
        self.assertEqual((x0, y0, y1), (2 * o, 2 * o, 2 * (o + 56)))
        # the head comes to a point, so its last anti-aliased pixel can fall under half cover
        self.assertAlmostEqual(x1, 2 * (o + 200), delta=1)
        # the shaft is 22 px thick, centred
        col = a[:, 2 * int(o + 50)]
        self.assertEqual(int(col.sum()), 2 * 22)
        # the whole arrow (outline included) fits its canvas: padding the canvas adds no ink
        svg = kit.gesture_arrow_svg()
        full = alpha(svg)
        self.assertEqual(full.shape, (62, 206))
        padded = (svg.replace('width="206" height="62" viewBox="-3 -3 206 62"',
                              'width="226" height="82" viewBox="-13 -13 226 82"'))
        self.assertNotEqual(padded, svg)
        self.assertAlmostEqual(full.sum(), alpha(padded).sum(), delta=255)


class CompositionTest(unittest.TestCase):
    def test_conversation_panel_is_composed_only_from_kit_pieces(self):
        kit_names = {p.name for p in kit.pieces()}
        for theme in THEMES:
            parts = {part.group: part for part in kit.conversation_parts(theme)}
            for group, part in parts.items():
                if group == "panel":
                    # the kit panel, stretched to the conversation panel's size (9-slice)
                    self.assertEqual(part.piece.style, kit.STYLES[theme]["panel"])
                    self.assertEqual(part.piece.fill_radius, kit.PANEL_RADIUS)
                else:
                    self.assertIn(part.piece.name, kit_names, group)
                    self.assertEqual(part.piece, kit.piece(theme, part.piece.name), group)
            panel = parts["panel"].tap
            px, py, pw, ph = panel
            self.assertEqual(pw, 1040)
            self.assertEqual(ph, 40 + 14 + kit.CONVERSATION_BODY_SAMPLE_HEIGHT + 30 + 96 + 40)
            tx, ty, _, th = parts["name-tag"].tap
            self.assertEqual((tx - px, ty - py, th), (36, -28, 56))
            nx, ny, nw, nh = parts["button-neutral"].tap
            ax, ay, aw, ah = parts["button-positive"].tap
            self.assertEqual((nh, ah), (96, 96))
            self.assertEqual(ax + aw, px + pw - 40, "action row is right-aligned inside the padding")
            self.assertEqual(ax - (nx + nw), 20, "action gap")
            self.assertEqual((ny, ay), (py + ph - 40 - 96,) * 2)

    def test_coach_reference_uses_the_bar_the_kit_name_tag_and_the_badge(self):
        for theme in THEMES:
            parts = {part.group: part for part in kit.coach_parts(theme)}
            bx, by, bw, bh = parts["coach-bar"].tap
            self.assertEqual((bw, bh), (900, 88 + 48 + 16))
            self.assertEqual(parts["coach-bar"].piece.style, kit.STYLES[theme]["coach-bar"])
            self.assertEqual(parts["coach-bar"].piece.fill_radius, 44)
            tab = parts["phase-title-tab"]
            self.assertEqual(tab.piece, kit.piece(theme, f"name-tag-{kit.NAME_TAG_SIZE[1]}"))
            self.assertEqual((tab.tap[0] - bx, tab.tap[1] - by), (34, -28))
            # badge: CoachPadXPx + OutlineThicknessPx in, centred in the content row
            badge = parts["paw-badge"].tap
            centre_y = by + (48 + bh - 16) / 2
            self.assertEqual(badge, (bx + 6 + 34, centre_y - 26, 52, 52))

    def test_every_part_fits_inside_its_composition(self):
        for theme in THEMES:
            for parts, (cw, ch) in ((kit.conversation_parts(theme), kit.conversation_reference_canvas()),
                                    (kit.coach_parts(theme), kit.coach_reference_canvas())):
                for part in parts:
                    x, y = part.origin
                    w, h = part.canvas
                    self.assertGreaterEqual(min(x, y), 0, f"{theme} {part.group}")
                    self.assertLessEqual(x + w, cw, f"{theme} {part.group}")
                    self.assertLessEqual(y + h, ch, f"{theme} {part.group}")


class DocsTest(unittest.TestCase):
    def test_readme_lists_the_pieces_and_the_kenney_arrow_they_replace(self):
        text = README.read_text(encoding="utf-8")
        for name in ("coach-bar", "paw-badge", "gesture-arrow", "coach-reference", "conversation-panel-reference"):
            self.assertIn(f"`{name}`", text, name)
        for name in ("CoachCard", "Emblem", "NameTag"):
            self.assertIn(f"`{name}`", text, name)
        self.assertIn("Assets/Art/UI/Onboarding/GestureArrow/Resources/arrowRight.png", text)
        for theme in THEMES:
            p = kit.coach_bar_piece(theme)
            l, t, r, b = p.nine_slice
            self.assertIn(f"| `{p.key}` | {l} | {t} | {r} | {b} |", text, p.key)


class RebuildTest(unittest.TestCase):
    def expected_files(self):
        files = {}
        for theme in THEMES:
            files[f"{kit.ONBOARDING}/{theme}/coach-bar"] = (912, 108)
            files[f"{kit.ONBOARDING}/{theme}/paw-badge"] = (52, 57)
            files[f"{kit.ONBOARDING}/{theme}/coach-reference"] = kit.coach_reference_canvas()
            files[f"{kit.CONVERSATION}/{theme}/conversation-panel-reference"] = kit.conversation_reference_canvas()
        files[f"{kit.ONBOARDING}/{kit.SHARED}/gesture-arrow"] = (206, 62)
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
        for folder in (kit.ONBOARDING, kit.CONVERSATION):
            self.assertIn(folder, kit.OUTPUT_FOLDERS)
            fake = f"{folder}/{kit.COLLAR}/png/not-built@1x.png"
            self.assertIn(f"missing: {fake}", kit.check(dict(kit.expected_outputs(), **{fake: b""})))

    def test_committed_exports_match_a_fresh_build_byte_for_byte(self):
        problems = [p for p in kit.check() if f" {kit.ONBOARDING}/" in p or f" {kit.CONVERSATION}/" in p]
        self.assertEqual(problems, [], "\n".join(problems[:20]))
        for stem in self.expected_files():
            self.assertTrue((HERE / f"{stem}.svg").exists(), stem)


if __name__ == "__main__":
    unittest.main()
