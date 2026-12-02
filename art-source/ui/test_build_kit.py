#!/usr/bin/env python3
"""Tests for the UI chrome kit build (#842).

    python3 -m unittest discover -s art-source/ui -p 'test_*.py'

They pin the kit to the shipped paint table (Assets/Scripts/Core/Ui/UiThemes.cs and
the ThemedElement paint constants), the "paint, never layout" invariant (both themes'
versions of a piece share one outer size and tap rect), the #616 constant-width rim,
the named-layer / no-baked-text rules, the README 9-slice table, and the byte-for-byte
rebuild self-check.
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
README = HERE / "README.md"

THEMES = (kit.COLLAR, kit.JELLY)


def uithemes_constants() -> dict:
    """Every `const string Name = "#RRGGBB"` in UiThemes.cs."""
    text = UI_THEMES_CS.read_text(encoding="utf-8")
    return dict(re.findall(r'const string (\w+) = "(#[0-9A-Fa-f]{6})"', text))


def alpha(svg: str, scale: float):
    import cairosvg
    import numpy as np
    from PIL import Image
    png = cairosvg.svg2png(bytestring=svg.encode("utf-8"), scale=scale)
    return np.asarray(Image.open(io.BytesIO(png)).convert("RGBA"))[..., 3]


class PaletteTest(unittest.TestCase):
    def test_every_kit_colour_is_a_uithemes_constant_with_the_same_hex(self):
        shipped = uithemes_constants()
        self.assertTrue(kit.SOURCE_HEX, "the kit names no source colours")
        for name, hex_value in kit.SOURCE_HEX.items():
            if name in kit.SHARED_NON_THEME_HEX:
                continue
            self.assertIn(name, shipped, f"{name} is not a UiThemes constant")
            self.assertEqual(shipped[name].upper(), hex_value.upper(), name)

    def test_shadows_have_no_blur_and_the_theme_colour_and_opacity(self):
        self.assertEqual(kit.THEME_SHADOW[kit.COLLAR], ("#22313F", 0.28))
        self.assertEqual(kit.THEME_SHADOW[kit.JELLY], ("#12306B", 0.45))
        for piece in kit.pieces():
            svg = kit.svg_for(piece)
            self.assertNotIn("filter", svg, f"{piece.key}: shadows are never blurred")

    def test_shadow_offsets_follow_the_paint_table(self):
        expected = {
            (kit.COLLAR, "panel"): 8, (kit.JELLY, "panel"): 8,
            (kit.COLLAR, "name-tag-56"): 5, (kit.JELLY, "name-tag-56"): 5,
            (kit.COLLAR, "chip-56"): 0, (kit.JELLY, "chip-56"): 0,
            (kit.COLLAR, "button-positive-96"): 5, (kit.JELLY, "button-positive-96"): 8,
            (kit.COLLAR, "button-disabled-96"): 0, (kit.JELLY, "button-disabled-96"): 5,
            (kit.COLLAR, "pane"): 0, (kit.JELLY, "pane"): 0,
        }
        by_key = {(p.theme, p.name): p for p in kit.pieces()}
        for key, offset in expected.items():
            self.assertEqual(by_key[key].style.shadow_offset, offset, key)

    def test_collar_band_and_studs_use_the_themed_element_sizes(self):
        self.assertEqual(
            (kit.COLLAR_BAND_TOP_INSET, kit.COLLAR_BAND_HEIGHT, kit.COLLAR_BAND_SIDE_INSET,
             kit.COLLAR_BAND_RADIUS, kit.STUD_COUNT, kit.STUD_DIAMETER),
            (12, 16, 18, 8, 5, 8))
        self.assertEqual(kit.PANEL_RADIUS, 40)
        svg = kit.svg_for(kit.piece(kit.COLLAR, "panel"))
        self.assertEqual(svg.count('class="stud"'), kit.STUD_COUNT)

    def test_sliceable_panel_export_leaves_the_studs_to_their_own_export(self):
        # Studs sit at fixed shares of the band (ThemedElement places them as
        # children), so baking them into a 9-sliced PNG would smear them.
        import numpy as np
        from PIL import Image
        p = kit.piece(kit.COLLAR, "panel")
        png = kit.expected_outputs()[f"kit/{p.theme}/png/{p.name}@1x.png"]
        rgba = np.asarray(Image.open(io.BytesIO(png)).convert("RGBA"))
        x, y, w, _ = p.fill
        band_x = x + kit.COLLAR_BAND_SIDE_INSET
        band_w = w - 2 * kit.COLLAR_BAND_SIDE_INSET
        cx = int(band_x + band_w / (kit.STUD_COUNT + 1))
        cy = int(y + kit.COLLAR_BAND_TOP_INSET + kit.COLLAR_BAND_HEIGHT / 2)
        self.assertEqual("#%02X%02X%02X" % tuple(rgba[cy, cx, :3]), kit.SOURCE_HEX["CollarBandHex"])
        self.assertIn('<g id="studs"', kit.svg_for(p), "the source SVG keeps the studs layer")

    def test_bone_bar_is_56_of_96(self):
        self.assertAlmostEqual(kit.bone_bar(96), 56.0)
        self.assertAlmostEqual(kit.bone_bar(72), 42.0)


class LayoutInvariantTest(unittest.TestCase):
    """Invariant (art-style.md): a theme changes how a piece is painted, never its
    size or tap area."""

    def test_both_themes_draw_the_same_pieces(self):
        names = {t: {p.name for p in kit.pieces() if p.theme == t} for t in THEMES}
        self.assertEqual(names[kit.COLLAR] - kit.THEME_ONLY, names[kit.JELLY] - kit.THEME_ONLY)

    def test_both_themes_share_outer_size_and_tap_rect(self):
        by_name = {}
        for p in kit.pieces():
            by_name.setdefault(p.name, []).append(p)
        for name, group in by_name.items():
            if name in kit.THEME_ONLY:
                continue
            self.assertEqual(len(group), 2, name)
            a, b = group
            self.assertEqual(a.canvas, b.canvas, f"{name}: outer size differs between themes")
            self.assertEqual(a.tap, b.tap, f"{name}: tap rect differs between themes")

    def test_pressed_button_keeps_the_unpressed_canvas_and_tap_rect(self):
        for p in kit.pieces():
            if p.name.endswith("-pressed"):
                up = kit.piece(p.theme, p.name[: -len("-pressed")])
                self.assertEqual((p.canvas, p.tap), (up.canvas, up.tap), p.key)


class RimTest(unittest.TestCase):
    """#616: the Jelly Toybox rim is a constant-width contour band, never an
    offset-copy outline."""

    def test_rim_is_the_fill_inflated_by_the_rim_width_with_a_grown_radius(self):
        rimmed = [p for p in kit.pieces() if p.style.rim > 0]
        self.assertTrue(rimmed)
        for p in rimmed:
            self.assertEqual(p.theme, kit.JELLY)
            self.assertEqual(p.style.rim, 6)
            x, y, w, h = p.fill
            rx, ry, rw, rh = p.rim_rect
            self.assertEqual((rx, ry, rw, rh), (x - 6, y - 6, w + 12, h + 12), p.key)
            self.assertEqual(p.rim_radius, p.fill_radius + 6, p.key)

    def test_rendered_rim_band_is_even_on_edges_and_around_corners(self):
        import math
        scale = 4
        for p in kit.pieces():
            if p.style.rim <= 0 or p.name.endswith("-pressed"):
                continue
            rim = alpha(kit.svg_for(p, only={"rim"}), scale)
            fill = alpha(kit.svg_for(p, only={"fill"}), scale)
            x, y, w, h = p.fill
            r = p.fill_radius
            # sample points on the fill contour with their outward normals
            samples = [((x + w / 2, y), (0, -1)), ((x + w / 2, y + h), (0, 1))]
            if h > 2 * r:
                samples += [((x, y + h / 2), (-1, 0)), ((x + w, y + h / 2), (1, 0))]
            for cx, cy, sx, sy in ((x + r, y + r, -1, -1), (x + w - r, y + r, 1, -1),
                                   (x + r, y + h - r, -1, 1), (x + w - r, y + h - r, 1, 1)):
                for deg in (15, 45, 75):
                    a = math.radians(deg)
                    nx, ny = sx * math.cos(a), sy * math.sin(a)
                    samples.append(((cx + r * nx, cy + r * ny), (nx, ny)))
            steps_per_px = 2 * scale
            for (px, py), (nx, ny) in samples:
                band = 0
                # march along the outward normal from 3 px inside to 10 px outside
                for step in range(-3 * steps_per_px, 10 * steps_per_px):
                    t = step / steps_per_px
                    sx_ = int((px + nx * t) * scale)
                    sy_ = int((py + ny * t) * scale)
                    if 0 <= sy_ < rim.shape[0] and 0 <= sx_ < rim.shape[1]:
                        if rim[sy_, sx_] > 127 and fill[sy_, sx_] <= 127:
                            band += 1
                width = band / steps_per_px
                self.assertAlmostEqual(width, 6, delta=1.0,
                                       msg=f"{p.key}: rim band {width:.2f}px at {px:.0f},{py:.0f}")


class LayersTest(unittest.TestCase):
    def test_every_svg_has_named_layer_groups_and_no_baked_text(self):
        for p in kit.pieces():
            svg = kit.svg_for(p)
            self.assertNotIn("<text", svg, f"{p.key}: text stays live, never baked in")
            self.assertIn('<g id="fill"', svg, p.key)
            if p.style.rim > 0:
                self.assertIn('<g id="rim"', svg, p.key)
            if p.style.shadow_offset > 0 and not p.name.endswith("-pressed"):
                self.assertIn('<g id="shadow"', svg, p.key)
            if p.style.highlight:
                self.assertIn('<g id="highlight"', svg, p.key)
            if p.name.startswith("button-"):
                self.assertIn('<g id="icon-slot"', svg, p.key)

    def test_pressed_state_drops_the_shadow(self):
        for p in kit.pieces():
            if p.name.endswith("-pressed"):
                self.assertNotIn('<g id="shadow"', kit.svg_for(p), p.key)

    def test_highlight_stays_inside_the_fill(self):
        for p in kit.pieces():
            if not p.style.highlight:
                continue
            hl = alpha(kit.svg_for(p, only={"highlight"}), 2)
            fill = alpha(kit.svg_for(p, only={"fill"}), 2)
            self.assertGreater(int(hl.max()), 0, p.key)
            # The gloss is painted at HIGHLIGHT_ALPHA and clipped to the fill, so
            # its coverage never exceeds the fill's (anti-aliased edges included).
            limit = fill.astype(int) * kit.HIGHLIGHT_ALPHA + 2
            self.assertEqual(int((hl.astype(int) > limit).sum()), 0, p.key)

    def test_scrim_is_one_shared_flat_swatch(self):
        svg = kit.scrim_svg()
        self.assertIn("#2E2A26", svg)
        self.assertIn('fill-opacity="0.46"', svg)


class ReadmeTest(unittest.TestCase):
    def test_readme_lists_every_nine_slice_border(self):
        text = README.read_text(encoding="utf-8")
        for p in kit.pieces():
            if p.nine_slice is None:
                continue
            l, t, r, b = p.nine_slice
            row = f"| `{p.theme}/{p.name}` | {l} | {t} | {r} | {b} |"
            self.assertIn(row, text, f"README is missing the 9-slice row for {p.key}")

    def test_readme_lists_every_source_colour(self):
        text = README.read_text(encoding="utf-8")
        for name, hex_value in kit.SOURCE_HEX.items():
            self.assertIn(f"`{name}`", text, name)
            self.assertIn(hex_value.upper(), text, name)


class RebuildTest(unittest.TestCase):
    def test_committed_exports_match_a_fresh_build_byte_for_byte(self):
        problems = kit.check()
        self.assertEqual(problems, [], "\n".join(problems[:20]))

    def test_every_piece_exports_1x_and_2x_pngs(self):
        outputs = kit.expected_outputs()
        for p in kit.pieces():
            self.assertIn(f"kit/{p.theme}/{p.name}.svg", outputs)
            for s in ("1x", "2x"):
                self.assertIn(f"kit/{p.theme}/png/{p.name}@{s}.png", outputs)
        self.assertIn("kit/shared/scrim.svg", outputs)


if __name__ == "__main__":
    unittest.main()
