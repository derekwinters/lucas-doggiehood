#!/usr/bin/env python3
"""Tests for the HUD art (#843): the coin token, the HUD currency chip, the Settings
gear button and the toast card, in both UI themes, built by build_kit.py.

    python3 -m unittest discover -s art-source/ui -p 'test_*.py'

They pin the HUD pieces to the shipped paint table (UiThemes.cs), the toast to the
panel's colours (#1025), the gear glyph and coin slot to the HUD's layout constants
(HudOverlay.cs / ToastView.cs), the coin to the approved Bone Coin spec
(docs/specs/world/art-style.md), the "paint, never layout" invariant, the README and
the byte-for-byte rebuild self-check.
"""
from __future__ import annotations

import io
import math
import re
import sys
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import build_kit as kit  # noqa: E402

REPO = HERE.parent.parent
UI_THEMES_CS = REPO / "Assets" / "Scripts" / "Core" / "Ui" / "UiThemes.cs"
HUD_OVERLAY_CS = REPO / "Assets" / "Scripts" / "Unity" / "HudOverlay.cs"
TOAST_VIEW_CS = REPO / "Assets" / "Scripts" / "Unity" / "ToastView.cs"
ART_STYLE_MD = REPO / "docs" / "specs" / "world" / "art-style.md"
README = HERE / "README.md"

THEMES = (kit.COLLAR, kit.JELLY)
HUD_NAMES = ("hud-chip", "gear-button", "toast")


def cs_float(path: Path, name: str) -> float:
    match = re.search(rf"\b{name}\s*=\s*([0-9.]+)f?;", path.read_text(encoding="utf-8"))
    if match is None:
        raise AssertionError(f"{name} not found in {path.name}")
    return float(match.group(1))


def uithemes_constants() -> dict:
    text = UI_THEMES_CS.read_text(encoding="utf-8")
    return dict(re.findall(r'const string (\w+) = "(#[0-9A-Fa-f]{6})"', text))


def coin_section() -> str:
    text = ART_STYLE_MD.read_text(encoding="utf-8")
    start = text.index("### Coin token: Bone Coin")
    return text[start:text.index("### Fonts", start)]


def rgba(svg: str, scale: float):
    import cairosvg
    import numpy as np
    from PIL import Image
    png = cairosvg.svg2png(bytestring=svg.encode("utf-8"), scale=scale)
    return np.asarray(Image.open(io.BytesIO(png)).convert("RGBA")).astype(float)


def hud_piece(theme: str, name: str):
    for p in kit.hud_pieces():
        if p.theme == theme and p.name == name:
            return p
    raise KeyError(f"{theme}/{name}")


class HudPaintTest(unittest.TestCase):
    def test_hud_chip_and_gear_follow_the_uithemes_paint_table(self):
        # (shape, top, bottom, rim, shadow offset, gloss) per UiThemes HudChip / GearButton
        expected = {
            (kit.COLLAR, "hud-chip"): ("pill", "SteelLight", "SteelDark", 0, 5, False),
            (kit.JELLY, "hud-chip"): ("pill", "CandyNeutralTop", "CandyNeutralBottom", 6, 5, True),
            (kit.COLLAR, "gear-button"): ("disc", "TennisBall", "TennisBallDark", 0, 5, False),
            (kit.JELLY, "gear-button"): ("disc", "DiscBlueTop", "DiscBlueBottom", 6, 5, True),
        }
        for (theme, name), want in expected.items():
            s = hud_piece(theme, name).style
            self.assertEqual((s.shape, s.top, s.bottom, s.rim, s.shadow_offset, s.highlight), want,
                             f"{theme}/{name}")
            self.assertFalse(s.collar_band, f"{theme}/{name}")

    def test_toast_takes_the_panel_colours_but_stays_a_small_shadowed_pill(self):
        # #1025: every dialog-like surface takes its fill, rim and shadow colours from
        # the theme's panel style; the toast keeps its pill, its 5 px shadow, and no band.
        for theme in THEMES:
            toast = hud_piece(theme, "toast").style
            panel = kit.STYLES[theme]["panel"]
            self.assertEqual((toast.top, toast.bottom, toast.rim, toast.highlight),
                             (panel.top, panel.bottom, panel.rim, panel.highlight), theme)
            self.assertEqual(toast.shape, "pill", theme)
            self.assertEqual(toast.shadow_offset, kit.SHADOW_SMALL, theme)
            self.assertFalse(toast.collar_band, theme)

    def test_every_hud_colour_is_a_uithemes_constant(self):
        shipped = uithemes_constants()
        used = set()
        for p in kit.hud_pieces():
            used |= {p.style.top, p.style.bottom}
        used |= set(kit.GEAR_GLYPH_COLOUR.values())
        used |= {kit.COIN_FACE[t][0] for t in THEMES} | {kit.COIN_FACE[t][1] for t in THEMES}
        for name in used:
            self.assertIn(name, kit.SOURCE_HEX, name)
            self.assertIn(name, shipped, f"{name} is not a UiThemes constant")
            self.assertEqual(shipped[name].upper(), kit.SOURCE_HEX[name].upper(), name)

    def test_gear_glyph_is_the_button_text_colour(self):
        # UiThemes GearButton text colour: Navy in Collar & Tag, White in Jelly Toybox.
        self.assertEqual(kit.GEAR_GLYPH_COLOUR, {kit.COLLAR: "Navy", kit.JELLY: "White"})
        for theme in THEMES:
            svg = kit.svg_for(hud_piece(theme, "gear-button"))
            glyph = re.search(r'<g id="gear-glyph">(.*?)</g>', svg)
            self.assertIsNotNone(glyph, theme)
            self.assertIn(f'fill="{kit.SOURCE_HEX[kit.GEAR_GLYPH_COLOUR[theme]]}"', glyph.group(1), theme)


class HudLayoutTest(unittest.TestCase):
    """The pieces use the HUD's own layout constants and obey "paint, never layout"."""

    def test_heights_match_the_hud_layout_constants(self):
        self.assertEqual(kit.HUD_CHIP_SIZE[1], cs_float(HUD_OVERLAY_CS, "HeightPx"))
        self.assertEqual(kit.GEAR_SIZE, cs_float(HUD_OVERLAY_CS, "GearButtonSizePx"))
        self.assertEqual(kit.TOAST_SIZE[1], cs_float(TOAST_VIEW_CS, "ToastHeightPx"))
        for theme in THEMES:
            self.assertEqual(hud_piece(theme, "hud-chip").tap[3], 88)
            self.assertEqual(hud_piece(theme, "gear-button").tap[2:], (88, 88))
            self.assertEqual(hud_piece(theme, "toast").tap[3], 88)

    def test_sample_widths_match_the_mockups(self):
        # hud.html: the "128" chip is HudOverlay.ComputeChipWidth("128") = 205 px wide;
        # toast.html draws a 640 px toast. Both stretch sideways (9-slice).
        chip_width = (2 * cs_float(HUD_OVERLAY_CS, "OutlineThicknessPx") + cs_float(HUD_OVERLAY_CS, "PaddingLeftPx")
                      + cs_float(HUD_OVERLAY_CS, "CoinDiameterPx") + cs_float(HUD_OVERLAY_CS, "IconGapPx")
                      + 3 * cs_float(HUD_OVERLAY_CS, "DigitAdvancePx") + cs_float(HUD_OVERLAY_CS, "PaddingRightPx"))
        self.assertEqual(kit.HUD_CHIP_SIZE[0], chip_width)
        self.assertEqual(kit.TOAST_SIZE[0], 640)
        self.assertLessEqual(kit.TOAST_SIZE[0], cs_float(TOAST_VIEW_CS, "ToastMaxWidthPx"))

    def test_both_themes_share_outer_size_and_tap_rect(self):
        for name in HUD_NAMES:
            a, b = (hud_piece(t, name) for t in THEMES)
            self.assertEqual(a.canvas, b.canvas, f"{name}: outer size differs between themes")
            self.assertEqual(a.tap, b.tap, f"{name}: tap rect differs between themes")
        for size in kit.COIN_SIZES:
            self.assertEqual(*(kit.coin_canvas(t, size) for t in THEMES))

    def test_coin_slot_sits_where_the_game_draws_the_coin(self):
        # HudOverlay.DrawChip / ToastView.DrawToast: coin x = rect.x + OutlineThicknessPx
        # + PaddingLeftPx, vertically centred, CoinDiameterPx across.
        chip_inset = cs_float(HUD_OVERLAY_CS, "OutlineThicknessPx") + cs_float(HUD_OVERLAY_CS, "PaddingLeftPx")
        toast_inset = cs_float(TOAST_VIEW_CS, "OutlineThicknessPx") + cs_float(TOAST_VIEW_CS, "ToastPaddingLeftPx")
        for theme in THEMES:
            for name, inset, diameter in (
                    ("hud-chip", chip_inset, cs_float(HUD_OVERLAY_CS, "CoinDiameterPx")),
                    ("toast", toast_inset, cs_float(TOAST_VIEW_CS, "ToastCoinDiameterPx"))):
                p = hud_piece(theme, name)
                x, y, _, h = p.tap
                slot = re.search(r'<g id="coin-slot" data-x="([0-9.]+)" data-center-y="([0-9.]+)" '
                                 r'data-diameter="([0-9.]+)"/>', kit.svg_for(p))
                self.assertIsNotNone(slot, p.key)
                self.assertEqual(tuple(float(v) for v in slot.groups()), (x + inset, y + h / 2, diameter), p.key)

    def test_gear_glyph_uses_the_hud_overlay_gear_sizes(self):
        self.assertEqual(kit.GEAR_TOOTH_COUNT, cs_float(HUD_OVERLAY_CS, "GearToothCount"))
        self.assertEqual(kit.GEAR_BODY_DIAMETER, cs_float(HUD_OVERLAY_CS, "GearBodyDiameterPx"))
        self.assertEqual(kit.GEAR_TOOTH_DIAMETER, cs_float(HUD_OVERLAY_CS, "GearToothDiameterPx"))
        self.assertEqual(kit.GEAR_TOOTH_ORBIT, cs_float(HUD_OVERLAY_CS, "GearToothOrbitRadiusPx"))
        self.assertEqual(kit.GEAR_HUB_DIAMETER, cs_float(HUD_OVERLAY_CS, "GearHubDiameterPx"))

    def test_rendered_gear_glyph_has_teeth_body_and_a_hub_hole(self):
        scale = 4
        for theme in THEMES:
            p = hud_piece(theme, "gear-button")
            a = rgba(kit.svg_for(p, only={"gear-glyph"}), scale)[..., 3]
            x, y, w, h = p.fill
            cx, cy = x + w / 2, y + h / 2

            def at(r, deg):
                t = math.radians(deg)
                return a[int((cy + r * math.sin(t)) * scale), int((cx + r * math.cos(t)) * scale)]

            self.assertEqual(at(0, 0), 0, f"{theme}: the hub is a hole")
            self.assertEqual(at(15, 10), 255, f"{theme}: body")
            for i in range(kit.GEAR_TOOTH_COUNT):
                deg = 360 * i / kit.GEAR_TOOTH_COUNT
                self.assertEqual(at(31, deg), 255, f"{theme}: tooth {i}")
                self.assertEqual(at(31, deg + 180 / kit.GEAR_TOOTH_COUNT), 0, f"{theme}: gap after tooth {i}")


class HudLayersTest(unittest.TestCase):
    def test_hud_svgs_have_named_layers_and_no_baked_text(self):
        for p in kit.hud_pieces():
            svg = kit.svg_for(p)
            self.assertNotIn("<text", svg, p.key)
            self.assertIn('<g id="fill"', svg, p.key)
            self.assertIn('<g id="shadow"', svg, p.key)
            if p.style.rim:
                self.assertIn('<g id="rim"', svg, p.key)
            if p.style.highlight:
                self.assertIn('<g id="highlight"', svg, p.key)
        for theme in THEMES:
            self.assertIn('<g id="gear-glyph"', kit.svg_for(hud_piece(theme, "gear-button")))

    def test_hud_pieces_reuse_the_kit_layer_builder(self):
        # The chip in the HUD is the kit chip's paint at HUD size: same shape, same
        # layer order, same rim and shadow drawing.
        for theme in THEMES:
            chip = hud_piece(theme, "hud-chip")
            kit_chip = kit.piece(theme, "chip-56")
            self.assertEqual((chip.style.shape, chip.style.top, chip.style.bottom, chip.style.rim,
                              chip.style.highlight),
                             (kit_chip.style.shape, kit_chip.style.top, kit_chip.style.bottom,
                              kit_chip.style.rim, kit_chip.style.highlight), theme)
        order = list(kit.LAYERS)
        for p in kit.hud_pieces():
            ids = re.findall(r'<g id="([\w-]+)"', kit.svg_for(p))
            self.assertEqual(ids, sorted(ids, key=order.index), p.key)


class CoinTest(unittest.TestCase):
    """The approved Bone Coin (#1023, art-style.md)."""

    def test_coin_exports_at_every_in_game_size(self):
        self.assertEqual(kit.COIN_SIZES, (60, 56, 40))
        for theme in THEMES:
            for size in kit.COIN_SIZES:
                svg = kit.coin_svg(theme, size)
                self.assertIn(f'width="{size}" height="{size}" viewBox="0 0 100 100"', svg)
                self.assertEqual(kit.coin_canvas(theme, size), (size, size))

    def test_coin_shape_follows_the_spec(self):
        self.assertEqual((kit.COIN_CENTRE, kit.COIN_RADIUS, kit.COIN_INNER_RIM_RADIUS), (50, 46, 38))
        self.assertEqual((kit.BONE_BAR, kit.BONE_KNOB_RADIUS, kit.BONE_ANGLE), ((48, 14), 8.5, 35))
        span = kit.BONE_BAR[0] + 2 * kit.BONE_KNOB_RADIUS
        self.assertAlmostEqual(span / (2 * kit.COIN_RADIUS), 0.70, delta=0.02)

    def test_coin_has_no_numbers_or_words(self):
        for theme in THEMES:
            svg = kit.coin_svg(theme, 60)
            self.assertNotIn("<text", svg)

    def test_coin_layers_are_named(self):
        common = ("face", "inner-rim", "bone-shadow", "bone")
        per_theme = {kit.COLLAR: ("edge", "sheen", "bone-highlight"),
                     kit.JELLY: ("drop-edge", "rim", "gloss", "glint")}
        for theme in THEMES:
            svg = kit.coin_svg(theme, 60)
            for layer in common + per_theme[theme]:
                self.assertIn(f'<g id="{layer}"', svg, f"{theme}: {layer}")

    def test_coin_face_uses_the_theme_coin_gradient(self):
        self.assertEqual(kit.COIN_FACE, {kit.COLLAR: ("BrassLight", "BrassDark"),
                                         kit.JELLY: ("GoldTop", "GoldBottom")})

    def test_every_coin_detail_colour_is_in_the_bone_coin_spec(self):
        section = coin_section()
        for theme in THEMES:
            self.assertTrue(kit.COIN_HEX[theme], theme)
            for role, hex_value in kit.COIN_HEX[theme].items():
                self.assertIn(f"`{hex_value}`", section, f"{theme} {role}")
                self.assertIn(hex_value, kit.coin_svg(theme, 60), f"{theme} {role}")
        jelly = kit.COIN_HEX[kit.JELLY]
        self.assertEqual(jelly["drop-edge"], "#12306B")

    def test_jelly_rim_is_three_and_a_half_percent_of_the_diameter(self):
        self.assertAlmostEqual(kit.JELLY_COIN_RIM / (2 * kit.COIN_RADIUS), 0.035, places=3)

    def test_coin_stays_inside_its_artboard(self):
        # The Jelly Toybox drop edge is the only part below the r=46 coin; it still
        # ends inside the 100-unit box, and the round coin leaves the corners empty.
        self.assertLessEqual(kit.COIN_CENTRE + kit.COIN_RADIUS + kit.JELLY_COIN_DROP, 100)
        for theme in THEMES:
            a = rgba(kit.coin_svg(theme, 60), 1)[..., 3]
            self.assertEqual(a.shape, (60, 60))
            for y, x in ((0, 0), (0, -1), (-1, 0), (-1, -1)):
                self.assertEqual(a[y, x], 0, f"{theme}: corner {y},{x}")
            self.assertEqual(int(a[0].max()), 0, f"{theme}: nothing above the coin")

    def test_bone_still_reads_as_a_rising_bone_at_40px(self):
        # Invariant (art-style.md): the coin's emblem is a single shape that stays
        # recognisable at 40 px. The bone layer at 40 px must still be one elongated
        # shape rising 35 degrees from lower-left to upper-right, about 70% across.
        import numpy as np
        for theme in THEMES:
            a = rgba(kit.coin_svg(theme, 40, only={"bone"}), 1)[..., 3] / 255
            ys, xs = np.nonzero(a > 0.5)
            self.assertGreater(len(xs), 60, theme)
            w = a[ys, xs]
            mx, my = np.average(xs, weights=w), np.average(ys, weights=w)
            cov = np.cov(np.vstack([xs - mx, ys - my]), aweights=w)
            vals, vecs = np.linalg.eigh(cov)
            major = vecs[:, 1]
            angle = math.degrees(math.atan2(-major[1], major[0])) % 180
            self.assertAlmostEqual(angle, 35, delta=4, msg=f"{theme}: bone angle {angle:.1f}")
            self.assertGreater(vals[1] / vals[0], 3.0, f"{theme}: bone is no longer elongated")
            proj = (xs - mx) * major[0] + (ys - my) * major[1]
            span = (proj.max() - proj.min() + 1) / 40
            self.assertAlmostEqual(span, 0.65, delta=0.07, msg=f"{theme}: span {span:.2f}")

    def test_bone_has_a_dark_edge_against_the_face_at_40px(self):
        # Brass on brass would vanish at 40 px; the bone's shadow is what keeps it
        # legible, so somewhere along the bone the full coin is clearly darker than
        # the face around it.
        import numpy as np
        for theme in THEMES:
            img = rgba(kit.coin_svg(theme, 40), 1)
            lum = (0.2126 * img[..., 0] + 0.7152 * img[..., 1] + 0.0722 * img[..., 2])
            face = rgba(kit.coin_svg(theme, 40, only={"face"}), 1)
            face_lum = (0.2126 * face[..., 0] + 0.7152 * face[..., 1] + 0.0722 * face[..., 2])
            bone = rgba(kit.coin_svg(theme, 40, only={"bone", "bone-shadow"}), 1)[..., 3] > 127
            self.assertTrue(bone.any(), theme)
            contrast = float(np.max((face_lum[bone] - lum[bone]) / face_lum[bone]))
            self.assertGreater(contrast, 0.2, f"{theme}: bone edge contrast {contrast:.2f}")


class HudReadmeTest(unittest.TestCase):
    def test_readme_lists_every_hud_nine_slice_border(self):
        text = README.read_text(encoding="utf-8")
        stretched = [p for p in kit.hud_pieces() if p.nine_slice is not None]
        self.assertEqual({p.name for p in stretched}, {"hud-chip", "toast"})
        for p in stretched:
            l, t, r, b = p.nine_slice
            self.assertIn(f"| `{p.key}` | {l} | {t} | {r} | {b} |", text, p.key)

    def test_readme_lists_every_hud_piece_and_coin_colour(self):
        text = README.read_text(encoding="utf-8")
        for name in HUD_NAMES + ("coin-60", "coin-56", "coin-40"):
            self.assertIn(f"`{name}`", text, name)
        for theme in THEMES:
            for hex_value in kit.COIN_HEX[theme].values():
                self.assertIn(hex_value, text)
        for name in ("HudChip", "GearButton", "Toast", "Coin"):
            self.assertIn(f"`{name}`", text, name)


class HudRebuildTest(unittest.TestCase):
    def test_every_hud_piece_and_coin_exports_svg_and_1x_2x_pngs(self):
        outputs = kit.expected_outputs()
        names = list(HUD_NAMES) + [f"coin-{s}" for s in kit.COIN_SIZES]
        for theme in THEMES:
            for name in names:
                self.assertIn(f"{kit.HUD}/{theme}/{name}.svg", outputs)
                for s in ("1x", "2x"):
                    self.assertIn(f"{kit.HUD}/{theme}/png/{name}@{s}.png", outputs)

    def test_self_check_reports_missing_hud_exports(self):
        problems = kit.check(dict(kit.expected_outputs(), **{f"{kit.HUD}/{kit.COLLAR}/png/not-built@1x.png": b""}))
        self.assertIn(f"missing: {kit.HUD}/{kit.COLLAR}/png/not-built@1x.png", problems)

    def test_self_check_flags_unexpected_files_in_the_hud_folder(self):
        outputs = kit.expected_outputs()
        some_hud = next(rel for rel in outputs if rel.startswith(f"{kit.HUD}/"))
        trimmed = {k: v for k, v in outputs.items() if k != some_hud}
        self.assertIn(f"unexpected: {some_hud}", kit.check(trimmed))

    def test_committed_hud_exports_match_a_fresh_build_byte_for_byte(self):
        problems = [p for p in kit.check() if f" {kit.HUD}/" in p]
        self.assertEqual(problems, [], "\n".join(problems[:20]))

    def test_pngs_are_transparent(self):
        from PIL import Image
        outputs = kit.expected_outputs()
        for rel, data in outputs.items():
            if rel.startswith(f"{kit.HUD}/") and rel.endswith(".png"):
                img = Image.open(io.BytesIO(data))
                self.assertEqual(img.mode, "RGBA", rel)
                self.assertEqual(img.getpixel((0, 0))[3], 0, rel)


if __name__ == "__main__":
    unittest.main()
