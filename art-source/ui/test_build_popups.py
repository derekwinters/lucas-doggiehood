#!/usr/bin/env python3
"""Tests for the popup art (#846), built by build_kit.py: reference renders of the Yes/No
confirmation dialog (no cost, with a cost, and with Yes disabled) and the welcome pop-up
(one dog, and a two-dog household with member chips), in both UI themes, composed only
from the #842 kit (panel, buttons, scrim), the #843 coin and #847's close button and round
portrait frames. The retired onboarding reward panel is not drawn.

    python3 -m unittest discover -s art-source/ui -p 'test_*.py'

They pin the layout to the overlays' constants (ConfirmationDialog.cs, WelcomePopup.cs) and
to the wireframe mockups' CSS, the compositions to existing pieces only, the README and the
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
UNITY = REPO / "Assets" / "Scripts" / "Unity"
CONFIRM_CS = UNITY / "ConfirmationDialog.cs"
WELCOME_CS = UNITY / "WelcomePopup.cs"
MOCKUPS = REPO / "docs" / "specs" / "ui" / "mockups"
CONFIRM_MOCKUP = MOCKUPS / "confirmation-dialog.html"
WELCOME_MOCKUP = MOCKUPS / "welcome-popup.html"
README = HERE / "README.md"

THEMES = (kit.COLLAR, kit.JELLY)
CONFIRM_VARIANTS = ("confirmation-reference", "confirmation-cost-reference", "confirmation-disabled-reference")
WELCOME_VARIANTS = ("welcome-reference", "welcome-household-reference")
REFERENCE = (1920, 1200)


def cs_float(path: Path, name: str) -> float:
    match = re.search(rf"\b{name}\s*=\s*([0-9.]+)f?;", path.read_text(encoding="utf-8"))
    if match is None:
        raise AssertionError(f"{name} not found in {path.name}")
    return float(match.group(1))


def css(path: Path, selector: str, prop: str) -> str:
    text = path.read_text(encoding="utf-8")
    rule = re.search(rf"\n\s*{re.escape(selector)}\{{([^}}]*)\}}", text).group(1)
    return re.search(rf"(?:^|;|\s){prop}:([^;]+)", rule).group(1).strip()


def css_px(path: Path, selector: str, prop: str) -> float:
    return float(re.fullmatch(r"(-?[0-9.]+)(?:px)?", css(path, selector, prop)).group(1))


def rgba(svg: str, scale: float = 1):
    import cairosvg
    import numpy as np
    from PIL import Image
    png = cairosvg.svg2png(bytestring=svg.encode("utf-8"), scale=scale)
    return np.asarray(Image.open(io.BytesIO(png)).convert("RGBA")).astype(float)


def parts_by_group(parts) -> dict:
    return {p.group: p for p in parts}


class ConstantsTest(unittest.TestCase):
    def test_confirmation_constants_are_the_dialog_constants(self):
        for name, value in (("DialogWidthPx", kit.CONFIRM_WIDTH), ("DialogPaddingPx", kit.CONFIRM_PADDING),
                            ("TitleBodyGapPx", kit.CONFIRM_TITLE_BODY_GAP),
                            ("ActionRowMarginPx", kit.CONFIRM_ACTION_MARGIN), ("ActionGapPx", kit.CONFIRM_ACTION_GAP),
                            ("CostCoinDiameterPx", kit.CONFIRM_COIN_SIZE), ("CostGapPx", kit.CONFIRM_COST_GAP),
                            ("ButtonHeightPx", kit.POPUP_BUTTON_HEIGHT), ("ButtonPaddingXPx", kit.BUTTON_PADDING_X),
                            ("IconGapPx", kit.BUTTON_ICON_GAP)):
            self.assertEqual(value, cs_float(CONFIRM_CS, name), name)
        self.assertIn(kit.CONFIRM_COIN_SIZE, kit.COIN_SIZES, "the cost token is an existing #843 coin export")

    def test_welcome_constants_are_the_popup_constants(self):
        for name, value in (("WelcomeWidthPx", kit.WELCOME_WIDTH), ("WelcomePaddingPx", kit.WELCOME_PADDING),
                            ("PortraitDiameterPx", kit.WELCOME_MEDAL), ("PortraitOverlapPx", kit.WELCOME_MEDAL_OVERLAP),
                            ("HeadingNameGapPx", kit.WELCOME_HEADING_NAME_GAP),
                            ("NameMetaGapPx", kit.WELCOME_NAME_META_GAP),
                            ("MetaActionMarginPx", kit.WELCOME_ACTION_MARGIN),
                            ("ActionMinWidthPx", kit.WELCOME_ACTION_MIN_WIDTH),
                            ("MemberChipDiameterPx", kit.WELCOME_MEMBER_CHIP), ("MemberChipGapPx", kit.WELCOME_MEMBER_GAP),
                            ("MemberRowMarginPx", kit.WELCOME_MEMBER_ROW_MARGIN),
                            ("MemberChipNameGapPx", kit.WELCOME_MEMBER_NAME_GAP),
                            ("CloseButtonSizePx", kit.CLOSE_BUTTON_SIZE), ("ButtonHeightPx", kit.POPUP_BUTTON_HEIGHT)):
            self.assertEqual(value, cs_float(WELCOME_CS, name), name)
        # the two round frames are #847's exports at the two sizes WelcomePopup uses
        self.assertIn(kit.WELCOME_MEDAL, kit.PORTRAIT_ROUND)
        self.assertIn(kit.WELCOME_MEMBER_CHIP, kit.PORTRAIT_ROUND)

    def test_layout_constants_are_the_mockup_css(self):
        self.assertEqual(css_px(CONFIRM_MOCKUP, ".card", "width"), kit.CONFIRM_WIDTH)
        self.assertEqual(css_px(CONFIRM_MOCKUP, ".card", "padding"), kit.CONFIRM_PADDING)
        self.assertEqual(css(CONFIRM_MOCKUP, ".card", "border"), f"{kit.POPUP_CARD_OUTLINE}px solid var(--ink)")
        self.assertEqual(css_px(CONFIRM_MOCKUP, ".actions", "gap"), kit.CONFIRM_ACTION_GAP)
        self.assertEqual(css_px(CONFIRM_MOCKUP, ".actions", "margin-top"), kit.CONFIRM_ACTION_MARGIN)
        self.assertEqual(css_px(CONFIRM_MOCKUP, ".cost .coin", "width"), kit.CONFIRM_COIN_SIZE)
        self.assertEqual(css_px(CONFIRM_MOCKUP, ".cost", "gap"), kit.CONFIRM_COST_GAP)
        self.assertEqual(css_px(WELCOME_MOCKUP, ".card", "width"), kit.WELCOME_WIDTH)
        self.assertEqual(css(WELCOME_MOCKUP, ".card", "border"), f"{kit.POPUP_CARD_OUTLINE}px solid var(--ink)")
        self.assertEqual(css_px(WELCOME_MOCKUP, ".card", "padding"), kit.WELCOME_PADDING)
        self.assertEqual(css_px(WELCOME_MOCKUP, ".headroom", "height"), kit.WELCOME_HEADROOM)
        self.assertEqual(css_px(WELCOME_MOCKUP, ".portrait", "top"), -kit.WELCOME_MEDAL_OVERLAP)
        self.assertEqual(css_px(WELCOME_MOCKUP, ".close", "top"), 0)
        self.assertEqual(css_px(WELCOME_MOCKUP, ".close", "right"), 0)
        self.assertEqual(css_px(WELCOME_MOCKUP, ".members", "margin-top"), kit.WELCOME_MEMBER_ROW_MARGIN)
        self.assertEqual(css_px(WELCOME_MOCKUP, ".members", "gap"), kit.WELCOME_MEMBER_GAP)
        self.assertEqual(css_px(WELCOME_MOCKUP, ".member", "gap"), kit.WELCOME_MEMBER_NAME_GAP)
        self.assertEqual(css_px(WELCOME_MOCKUP, ".actions", "margin-top"), kit.WELCOME_ACTION_MARGIN)
        self.assertEqual(css_px(WELCOME_MOCKUP, ".cc-btn", "min-width"), kit.WELCOME_ACTION_MIN_WIDTH)

    def test_sample_text_heights_are_the_mockup_lines_rounded_up(self):
        # Text is live; the references reserve the mockup samples' line boxes, rounded up.
        self.assertEqual(kit.CONFIRM_TITLE_SAMPLE_HEIGHT, 49)    # one 44 px line x 1.1
        self.assertEqual(kit.CONFIRM_BODY_SAMPLE_HEIGHT, 45)     # one 32 px line x 1.4
        self.assertEqual(kit.WELCOME_HEADING_SAMPLE_HEIGHT, 114) # two 54 px lines x 1.05
        self.assertEqual(kit.WELCOME_NAME_SAMPLE_HEIGHT, 44)     # one 40 px line x 1.1
        self.assertEqual(kit.WELCOME_META_SAMPLE_HEIGHT, 38)     # one 30 px line x 1.25
        self.assertEqual(kit.WELCOME_MEMBER_NAME_SAMPLE_HEIGHT, 30)  # one 20 px line x 1.5


class ConfirmationTest(unittest.TestCase):
    def test_card_and_buttons_lay_out_like_the_mockup(self):
        # card 760 x (6 + 48 + 49 + 20 + 45 + 40 + 96 + 48 + 6) = 358, centred on 1920 x 1200
        for theme in THEMES:
            for variant in kit.CONFIRM_VARIANTS:
                parts = parts_by_group(kit.confirmation_parts(theme, variant))
                cost = variant != "plain"
                self.assertEqual(list(parts), ["scrim", "panel", "button-no", "button-yes"] + (["cost-coin"] if cost else []),
                                 (theme, variant))
                panel = parts["panel"]
                self.assertEqual(panel.tap, (580, 421, 760, 358), (theme, variant))
                self.assertEqual(panel.piece.style, kit.STYLES[theme]["panel"])
                self.assertEqual(panel.piece.fill_radius, kit.PANEL_RADIUS)
                no, yes = parts["button-no"], parts["button-yes"]
                self.assertEqual(no.tap, (580 + 54, 421 + 208, 316, 96))
                self.assertEqual(yes.tap, (580 + 390, 421 + 208, 316, 96))
                self.assertEqual(no.piece.style, kit.STYLES[theme]["button-neutral"])
                role = "button-disabled" if variant == "disabled" else "button-positive"
                self.assertEqual(yes.piece.style, kit.STYLES[theme][role], (theme, variant))
                self.assertEqual(yes.piece.fill_radius, 48)

    def test_cost_coin_is_the_40_px_hud_coin_placed_as_the_dialog_places_it(self):
        # Yes content is centred: label 66 + IconGap 16 + coin 40 + CostGap 8 + amount 67
        # = 197 in the 316 px button, so the label starts at 59.5 and the coin at 141.5.
        for theme in THEMES:
            for variant in ("cost", "disabled"):
                coin = parts_by_group(kit.confirmation_parts(theme, variant))["cost-coin"]
                self.assertEqual(coin.tap, (970 + 141.5, 629 + 28, 40, 40), (theme, variant))
                self.assertEqual(coin.svg, kit.coin_svg(theme, 40))
                self.assertEqual(coin.scale, (40 / kit.COIN_BOX, 40 / kit.COIN_BOX))

    def test_scrim_is_the_kit_scrim_over_the_whole_screen(self):
        for theme in THEMES:
            for parts in (kit.confirmation_parts(theme, "plain"), kit.welcome_parts(theme, 1)):
                scrim = parts[0]
                self.assertEqual(scrim.group, "scrim")
                self.assertEqual(scrim.svg, kit.scrim_svg())
                self.assertEqual((scrim.origin, scrim.canvas), ((0, 0), (kit.SCRIM_SWATCH, kit.SCRIM_SWATCH)))
                self.assertEqual(scrim.scale, (1920 / kit.SCRIM_SWATCH, 1200 / kit.SCRIM_SWATCH))
            a = rgba(kit.confirmation_reference_svg(theme, "plain"))
            # a corner pixel is the scrim alone: #2E2A26 at 0.46
            # (within one level: cairo stores premultiplied alpha and rounds on the way out)
            for got, want in zip(a[0, 0, :3], (0x2E, 0x2A, 0x26)):
                self.assertAlmostEqual(got, want, delta=1)
            self.assertAlmostEqual(a[0, 0, 3] / 255, kit.SCRIM_ALPHA, delta=0.01)


class WelcomeTest(unittest.TestCase):
    def test_single_dog_lays_out_like_the_mockup(self):
        # card 820 x (6 + 56 + 96 + 114 + 18 + 44 + 8 + 38 + 40 + 96 + 56 + 6) = 578,
        # centred: left 550, top 311
        for theme in THEMES:
            parts = parts_by_group(kit.welcome_parts(theme, 1))
            self.assertEqual(list(parts), ["scrim", "panel", "button-say-hi", "portrait-medal", "close-button"], theme)
            self.assertEqual(parts["panel"].tap, (550, 311, 820, 578))
            self.assertEqual(parts["panel"].piece.style, kit.STYLES[theme]["panel"])
            self.assertEqual(parts["button-say-hi"].piece, kit.piece(theme, "button-positive-96"))
            self.assertEqual(parts["button-say-hi"].tap, (550 + 250, 311 + 420, 320, 96))
            self.check_medal_and_close(theme, parts, 550, 311)

    def test_household_adds_a_centred_row_of_member_chips(self):
        # + MemberRowMargin 28 + chip 72 + name gap 8 + name 30: card 716, top 242
        for theme in THEMES:
            parts = parts_by_group(kit.welcome_parts(theme, 2))
            self.assertEqual(list(parts), ["scrim", "panel", "member-chip-1", "member-chip-2", "button-say-hi",
                                           "portrait-medal", "close-button"], theme)
            self.assertEqual(parts["panel"].tap, (550, 242, 820, 716))
            for i, x in enumerate((328, 420), start=1):
                chip = parts[f"member-chip-{i}"]
                self.assertEqual(chip.tap, (550 + x, 242 + 408, 72, 72), chip.group)
                self.assertEqual(chip.svg, kit.portrait_ring_svg(theme, 72))
                m = (kit.portrait_ring_canvas(72)[0] - 72) / 2
                self.assertEqual(chip.origin, (550 + x - m, 242 + 408 - m))
            self.assertEqual(parts["button-say-hi"].tap, (550 + 250, 242 + 558, 320, 96))
            self.check_medal_and_close(theme, parts, 550, 242)

    def check_medal_and_close(self, theme, parts, x, y):
        medal = parts["portrait-medal"]
        # mockup .portrait: top -88 inside the 6 px outline, centred: (322, -82) from the card
        self.assertEqual(medal.tap, (x + 322, y - 82, 176, 176))
        self.assertEqual(medal.svg, kit.portrait_ring_svg(theme, 176))
        m = (kit.portrait_ring_canvas(176)[0] - 176) / 2
        self.assertEqual(medal.origin, (x + 322 - m, y - 82 - m))
        close = parts["close-button"]
        # mockup .close: top 0, right 0 inside the 6 px outline
        self.assertEqual(close.piece, kit.close_button_piece(theme))
        self.assertEqual(close.tap, (x + 820 - 6 - 72, y + 6, 72, 72))
        self.assertNotIn("x-glyph", close.svg, "references carry no glyph")

    def test_medal_and_close_draw_above_the_card(self):
        # the close sits over the medal (mockup z-index 3 over 2), both over the panel
        for theme in THEMES:
            groups = [p.group for p in kit.welcome_parts(theme, 2)]
            self.assertLess(groups.index("panel"), groups.index("portrait-medal"))
            self.assertLess(groups.index("portrait-medal"), groups.index("close-button"))


class CompositionTest(unittest.TestCase):
    def references(self):
        for theme in THEMES:
            for variant in kit.CONFIRM_VARIANTS:
                yield theme, kit.confirmation_parts(theme, variant), kit.confirmation_reference_svg(theme, variant)
            for dogs in kit.WELCOME_VARIANTS:
                yield theme, kit.welcome_parts(theme, dogs), kit.welcome_reference_svg(theme, dogs)

    def test_one_group_per_piece_unique_ids_and_no_text(self):
        for theme, parts, svg in self.references():
            self.assertNotIn("<text", svg)
            top = [g for g in re.findall(r'<g id="([\w-]+)"', svg) if "--" not in g]
            self.assertEqual(top, [p.group for p in parts], theme)
            ids = re.findall(r'id="([^"]+)"', svg)
            self.assertEqual(len(ids), len(set(ids)), f"{theme}: duplicate ids")

    def test_every_reference_is_the_reference_screen_in_both_themes(self):
        for theme, parts, svg in self.references():
            self.assertIn(f'width="{REFERENCE[0]}" height="{REFERENCE[1]}"', svg)
            for part in parts:
                x, y = part.origin
                sx, sy = part.scale
                self.assertGreaterEqual(min(x, y), 0, f"{theme} {part.group}")
                self.assertLessEqual(x + part.canvas[0] * sx, REFERENCE[0], f"{theme} {part.group}")
                self.assertLessEqual(y + part.canvas[1] * sy, REFERENCE[1], f"{theme} {part.group}")

    def test_no_onboarding_reward_art_is_drawn(self):
        # Derek, 2026-12-01: the retired reward panel and its star medal are dropped.
        for rel in kit.expected_outputs():
            self.assertNotRegex(rel, r"reward|star", rel)


class DocsTest(unittest.TestCase):
    def test_readme_lists_the_references_and_what_they_reuse(self):
        text = README.read_text(encoding="utf-8")
        for name in CONFIRM_VARIANTS + WELCOME_VARIANTS + ("portrait-ring-176", "portrait-ring-72", "close-button",
                                                          "coin-40", "scrim"):
            self.assertIn(f"`{name}`", text, name)
        for name in ("ConfirmationDialog", "WelcomePopup", "PortraitRing", "Coin"):
            self.assertIn(f"`{name}`", text, name)
        self.assertIn(f"`{kit.POPUPS}/`", text)


class RebuildTest(unittest.TestCase):
    def test_every_reference_exports_svg_and_1x_2x_pngs_at_the_reference_size(self):
        from PIL import Image
        outputs = kit.expected_outputs()
        for theme in THEMES:
            for name in CONFIRM_VARIANTS + WELCOME_VARIANTS:
                stem = f"{kit.POPUPS}/{theme}/{name}"
                self.assertIn(f"{stem}.svg", outputs)
                for label, scale in (("1x", 1), ("2x", 2)):
                    img = Image.open(io.BytesIO(outputs[f"{kit.POPUPS}/{theme}/png/{name}@{label}.png"]))
                    self.assertEqual(img.size, (REFERENCE[0] * scale, REFERENCE[1] * scale), f"{stem}@{label}")
                    self.assertEqual(img.mode, "RGBA")
                    self.assertLess(img.getpixel((0, 0))[3], 255, f"{stem}@{label}: the scrim stays see-through")
        popups = sorted(rel for rel in outputs if rel.startswith(f"{kit.POPUPS}/"))
        self.assertEqual(len(popups), len(THEMES) * 5 * 3, popups)

    def test_self_check_covers_the_popups_folder(self):
        self.assertIn(kit.POPUPS, kit.OUTPUT_FOLDERS)
        fake = f"{kit.POPUPS}/{kit.COLLAR}/png/not-built@1x.png"
        self.assertIn(f"missing: {fake}", kit.check(dict(kit.expected_outputs(), **{fake: b""})))

    def test_committed_exports_match_a_fresh_build_byte_for_byte(self):
        problems = [p for p in kit.check() if f" {kit.POPUPS}/" in p]
        self.assertEqual(problems, [], "\n".join(problems[:20]))
        for theme in THEMES:
            for name in CONFIRM_VARIANTS + WELCOME_VARIANTS:
                self.assertTrue((HERE / kit.POPUPS / theme / f"{name}.svg").exists(), name)


if __name__ == "__main__":
    unittest.main()
