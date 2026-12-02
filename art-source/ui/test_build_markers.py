#!/usr/bin/env python3
"""Tests for the world markers (#844): the speech bubble over a dog and the expansion
lock (gold when affordable, grey when not), in both UI themes, built by build_kit.py.

    python3 -m unittest discover -s art-source/ui -p 'test_*.py'

They pin the markers to the shipped paint table (UiThemes.cs: SpeechBubble, Emblem and
the disabled paint), the bubble to the SpeechBubbleIndicator sizes (shared-components.md
and HudOverlay.cs), the gold and grey locks to one shared outline, the README, the
art-style spec note and the byte-for-byte rebuild self-check.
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
HUD_OVERLAY_CS = REPO / "Assets" / "Scripts" / "Unity" / "HudOverlay.cs"
SHARED_COMPONENTS_MD = REPO / "docs" / "specs" / "ui" / "shared-components.md"
ART_STYLE_MD = REPO / "docs" / "specs" / "world" / "art-style.md"
README = HERE / "README.md"

THEMES = (kit.COLLAR, kit.JELLY)
STATES = ("gold", "grey")
MARKER_NAMES = ("speech-bubble", "lock-gold", "lock-grey")


def cs_float(path: Path, name: str) -> float:
    match = re.search(rf"\b{name}\s*=\s*([0-9.]+)f?;", path.read_text(encoding="utf-8"))
    if match is None:
        raise AssertionError(f"{name} not found in {path.name}")
    return float(match.group(1))


def uithemes_constants() -> dict:
    text = UI_THEMES_CS.read_text(encoding="utf-8")
    return dict(re.findall(r'const string (\w+) = "(#[0-9A-Fa-f]{6})"', text))


def rgba(svg: str, scale: float = 1):
    import cairosvg
    import numpy as np
    from PIL import Image
    png = cairosvg.svg2png(bytestring=svg.encode("utf-8"), scale=scale)
    return np.asarray(Image.open(io.BytesIO(png)).convert("RGBA")).astype(float)


def alpha(svg: str, scale: float = 1):
    return rgba(svg, scale)[..., 3]


def extent(mask):
    """(x0, y0, x1, y1) of the opaque pixels, x1/y1 exclusive."""
    import numpy as np
    ys, xs = np.nonzero(mask)
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1


class MarkerSizeTest(unittest.TestCase):
    def test_bubble_sizes_are_the_speech_bubble_indicator_constants(self):
        # shared-components.md -> SpeechBubbleIndicator, mirrored in HudOverlay.cs.
        table = SHARED_COMPONENTS_MD.read_text(encoding="utf-8")
        for name, value in (("DiameterPx", kit.BUBBLE_DIAMETER), ("TailSizePx", kit.BUBBLE_TAIL),
                            ("DotDiameterPx", kit.BUBBLE_DOT)):
            self.assertIn(f"| `{name}` | {value} |", table, name)
        self.assertEqual((kit.BUBBLE_DIAMETER, kit.BUBBLE_TAIL, kit.BUBBLE_DOT), (104, 24, 13))
        self.assertEqual(kit.BUBBLE_DIAMETER, cs_float(HUD_OVERLAY_CS, "SpeechBubbleDiameterPx"))
        self.assertEqual(kit.BUBBLE_TAIL, cs_float(HUD_OVERLAY_CS, "SpeechBubbleTailSizePx"))
        self.assertEqual(kit.BUBBLE_DOT, cs_float(HUD_OVERLAY_CS, "SpeechBubbleDotDiameterPx"))
        self.assertEqual(kit.BUBBLE_DOT_COUNT, cs_float(HUD_OVERLAY_CS, "SpeechBubbleDotCount"))
        self.assertEqual(kit.BUBBLE_DOT_PITCH, cs_float(HUD_OVERLAY_CS, "SpeechBubbleDotPitchDiameters"))

    def test_rendered_bubble_body_tail_and_dots_have_the_reference_sizes(self):
        for theme in THEMES:
            body = alpha(kit.bubble_svg(theme, only={"body", "rim"})) > 127
            x0, y0, x1, y1 = extent(body)
            self.assertEqual((x1 - x0, y1 - y0), (104, 104), f"{theme}: body")
            tail = alpha(kit.bubble_svg(theme, only={"tail"})) > 127
            # HudOverlay.DrawSpeechBubbleIcon: a tail-sized disc at the bubble's lower left.
            self.assertEqual(extent(tail), (0, 80, 24, 104), f"{theme}: tail")
            # Rendered at 2x so every dot edge lands on a pixel edge: three 26 px runs
            # (13 px at 1x) on the centre row, two dot diameters apart, centred.
            dots = alpha(kit.bubble_svg(theme, only={"dots"}), 2) > 127
            row = dots[2 * 52]
            starts = [i for i in range(1, len(row)) if row[i] and not row[i - 1]]
            self.assertEqual(starts, [2 * (52 - 26) - 13, 2 * 52 - 13, 2 * (52 + 26) - 13], f"{theme}: dots")
            self.assertEqual(int(row.sum()), 3 * 2 * 13, f"{theme}: 13 px dots")

    def test_both_themes_share_each_markers_outer_size(self):
        for name in MARKER_NAMES:
            sizes = {kit.marker_canvas(t, name) for t in THEMES}
            self.assertEqual(len(sizes), 1, f"{name}: outer size differs between themes")
        self.assertEqual(kit.marker_canvas(kit.COLLAR, "speech-bubble"), (104, 109))
        self.assertEqual(kit.marker_canvas(kit.COLLAR, "lock-gold"), (100, 100))
        self.assertEqual(kit.marker_canvas(kit.COLLAR, "lock-grey"), (100, 100))


class MarkerPaintTest(unittest.TestCase):
    def test_bubble_follows_the_speech_bubble_paint(self):
        # UiThemes SpeechBubble: (shape, top, bottom, rim, shadow, gloss), plus the
        # tail colour (rim colour if there is a rim, else the text colour) and the dots
        # (the text colour), as HudOverlay.DrawSpeechBubbleIcon paints them.
        expected = {
            kit.COLLAR: (("disc", "SteelLight", "SteelDark", 0, 5, False), "Navy", "Navy"),
            kit.JELLY: (("disc", "CandyNeutralTop", "CandyNeutralBottom", 6, 5, True), "JellyRim", "JellyBlueDark"),
        }
        for theme, (style, tail, dots) in expected.items():
            s = kit.BUBBLE_STYLE[theme]
            self.assertEqual((s.shape, s.top, s.bottom, s.rim, s.shadow_offset, s.highlight), style, theme)
            self.assertEqual(kit.BUBBLE_MARKS[theme], (tail, dots), theme)
            svg = kit.bubble_svg(theme)
            self.assertIn(f'fill="{kit.SOURCE_HEX[tail]}"', re.search(r'<g id="tail">(.*?)</g>', svg).group(1))
            self.assertIn(f'fill="{kit.SOURCE_HEX[dots]}"', re.search(r'<g id="dots">(.*?)</g>', svg).group(1))

    def test_locks_follow_the_emblem_and_disabled_paint(self):
        # Gold: UiThemes Emblem. Grey: the theme's disabled paint (ButtonDisabled),
        # same outline, Jelly Toybox without gloss.
        expected = {
            (kit.COLLAR, "gold"): (("disc", "BrassLight", "BrassDark", 0, 5, False), "PawHex"),
            (kit.COLLAR, "grey"): (("disc", "DisabledGrey", "DisabledGrey", 0, 5, False), "DisabledText"),
            (kit.JELLY, "gold"): (("disc", "GoldTop", "GoldBottom", 6, 5, True), "JellyBlueDark"),
            (kit.JELLY, "grey"): (("disc", "JellyDisabledTop", "JellyDisabledBottom", 6, 5, False),
                                  "JellyDisabledText"),
        }
        for (theme, state), (style, stamp) in expected.items():
            s = kit.LOCK_STYLE[(theme, state)]
            self.assertEqual((s.shape, s.top, s.bottom, s.rim, s.shadow_offset, s.highlight), style,
                             f"{theme} {state}")
            self.assertEqual(kit.LOCK_STAMP[(theme, state)], stamp, f"{theme} {state}")
            svg = kit.lock_svg(theme, state)
            self.assertIn(f'fill="{kit.SOURCE_HEX[stamp]}"',
                          re.search(r'<g id="padlock-stamp">(.*?)</g>', svg).group(1), f"{theme} {state}")

    def test_stamp_hexes_are_the_ones_derek_approved(self):
        hexes = {key: kit.SOURCE_HEX[name].upper() for key, name in kit.LOCK_STAMP.items()}
        self.assertEqual(hexes, {(kit.COLLAR, "gold"): "#8A6410", (kit.COLLAR, "grey"): "#8E949B",
                                 (kit.JELLY, "gold"): "#1A5DB5", (kit.JELLY, "grey"): "#8A93A1"})

    def test_collar_lock_hangs_from_a_steel_ring_and_jelly_has_none(self):
        for state in STATES:
            collar = kit.lock_svg(kit.COLLAR, state)
            ring = re.search(r'<g id="ring">(.*?)</g>', collar)
            self.assertIsNotNone(ring, state)
            self.assertIn(kit.SOURCE_HEX["SteelRim"], ring.group(1))
            self.assertIn(kit.SOURCE_HEX["SteelLight"], collar)
            self.assertIn(kit.SOURCE_HEX["SteelDark"], collar)
            self.assertNotIn('<g id="ring"', kit.lock_svg(kit.JELLY, state), state)
            # the ring shows above the tag
            ring_mask = alpha(kit.lock_svg(kit.COLLAR, state, only={"ring"})) > 127
            tag_mask = alpha(kit.lock_svg(kit.COLLAR, state, only={"tag"})) > 127
            self.assertLess(extent(ring_mask)[1], extent(tag_mask)[1], state)

    def test_every_marker_colour_is_a_uithemes_constant(self):
        shipped = uithemes_constants()
        used = set()
        for s in list(kit.BUBBLE_STYLE.values()) + list(kit.LOCK_STYLE.values()):
            used |= {s.top, s.bottom}
        for marks in kit.BUBBLE_MARKS.values():
            used |= set(marks)
        used |= set(kit.LOCK_STAMP.values()) | set(kit.LOCK_RING_PAINT)
        for name in used:
            self.assertIn(name, kit.SOURCE_HEX, name)
            self.assertIn(name, shipped, f"{name} is not a UiThemes constant")
            self.assertEqual(shipped[name].upper(), kit.SOURCE_HEX[name].upper(), name)


class MarkerLayersTest(unittest.TestCase):
    def test_bubble_layers_are_named_and_hold_no_text(self):
        per_theme = {kit.COLLAR: ("tail", "shadow", "body", "dots"),
                     kit.JELLY: ("tail", "shadow", "rim", "body", "highlight", "dots")}
        for theme, layers in per_theme.items():
            svg = kit.bubble_svg(theme)
            self.assertNotIn("<text", svg)
            self.assertEqual(re.findall(r'<g id="([\w-]+)"', svg), list(layers), theme)
            dots = re.search(r'<g id="dots">(.*?)</g>', svg).group(1)
            self.assertEqual(dots.count("<circle"), 3, theme)

    def test_lock_layers_are_named_and_hold_no_text(self):
        expected = {
            (kit.COLLAR, "gold"): ("shadow", "ring", "tag", "padlock-stamp"),
            (kit.COLLAR, "grey"): ("shadow", "ring", "tag", "padlock-stamp"),
            (kit.JELLY, "gold"): ("shadow", "rim", "tag", "highlight", "padlock-stamp"),
            (kit.JELLY, "grey"): ("shadow", "rim", "tag", "padlock-stamp"),
        }
        for (theme, state), layers in expected.items():
            svg = kit.lock_svg(theme, state)
            self.assertNotIn("<text", svg)
            self.assertEqual(re.findall(r'<g id="([\w-]+)"', svg), list(layers), f"{theme} {state}")


class LockShapeTest(unittest.TestCase):
    def test_gold_and_grey_share_one_outline(self):
        # Both states swap in place: the same silhouette, ring, shadow and stamp shape.
        import numpy as np
        for theme in THEMES:
            gold, grey = (alpha(kit.lock_svg(theme, s), 2) for s in STATES)
            self.assertTrue(np.array_equal(gold > 0, grey > 0), f"{theme}: outline differs")
            stamps = [alpha(kit.lock_svg(theme, s, only={"padlock-stamp"}), 2) for s in STATES]
            self.assertTrue(np.array_equal(*stamps), f"{theme}: padlock differs")

    def test_both_themes_put_the_tag_in_the_same_place(self):
        # A theme changes paint, never layout (art-style.md).
        import numpy as np
        tags = [alpha(kit.lock_svg(t, "gold", only={"tag", "rim"})) > 127 for t in THEMES]
        self.assertTrue(np.array_equal(*tags))

    def test_padlock_reads_as_shackle_body_and_keyhole(self):
        scale = 4
        for theme in THEMES:
            a = alpha(kit.lock_svg(theme, "gold", only={"padlock-stamp"}), scale)
            cx = kit.LOCK_CENTRE[0]
            body_y = kit.PADLOCK_BODY_TOP + kit.PADLOCK_BODY_SIZE[1] * 0.85
            shackle_y = kit.PADLOCK_SHACKLE_CENTRE_Y - kit.PADLOCK_SHACKLE_OUTER + kit.PADLOCK_SHACKLE_WIDTH / 2
            opening_y = kit.PADLOCK_SHACKLE_CENTRE_Y + 1

            def at(x, y):
                return a[int(y * scale), int(x * scale)]

            self.assertEqual(at(cx - kit.PADLOCK_BODY_SIZE[0] / 2 + 3, body_y), 255, f"{theme}: body")
            self.assertEqual(at(cx, shackle_y), 255, f"{theme}: shackle top")
            self.assertEqual(at(cx, opening_y), 0, f"{theme}: shackle opening")
            self.assertEqual(at(cx, kit.PADLOCK_KEYHOLE_Y), 0, f"{theme}: keyhole is a hole")
            self.assertEqual(at(cx, kit.PADLOCK_KEYHOLE_Y + kit.PADLOCK_KEYHOLE_SLOT / 2), 0,
                             f"{theme}: keyhole slot is a hole")

    def test_lock_stays_inside_its_canvas(self):
        for theme in THEMES:
            for state in STATES:
                a = alpha(kit.lock_svg(theme, state))
                self.assertEqual(a.shape, (100, 100))
                for edge in (a[0], a[-1], a[:, 0], a[:, -1]):
                    self.assertEqual(int(edge.max()), 0, f"{theme} {state}: touches the edge")


class MarkerDocsTest(unittest.TestCase):
    def test_readme_lists_the_markers_and_the_kenney_source_they_replace(self):
        text = README.read_text(encoding="utf-8")
        for name in MARKER_NAMES:
            self.assertIn(f"`{name}`", text, name)
        for name in ("SpeechBubble", "Emblem"):
            self.assertIn(f"`{name}`", text, name)
        self.assertIn("Assets/Art/UI/ExpansionIndicator/Resources/locked.png", text)
        self.assertIn("Kenney", text)

    def test_art_style_says_the_lock_carries_a_padlock_in_gold_and_grey(self):
        text = ART_STYLE_MD.read_text(encoding="utf-8")
        self.assertIn("How the spec is changing (#844)", text)
        self.assertIn("embossed padlock", text)


class MarkerRebuildTest(unittest.TestCase):
    def test_every_marker_exports_svg_and_1x_2x_pngs_at_the_right_size(self):
        from PIL import Image
        outputs = kit.expected_outputs()
        for theme in THEMES:
            for name in MARKER_NAMES:
                w, h = kit.marker_canvas(theme, name)
                self.assertIn(f"{kit.MARKERS}/{theme}/{name}.svg", outputs)
                for label, scale in (("1x", 1), ("2x", 2)):
                    data = outputs[f"{kit.MARKERS}/{theme}/png/{name}@{label}.png"]
                    img = Image.open(io.BytesIO(data))
                    self.assertEqual(img.size, (w * scale, h * scale), f"{theme}/{name}@{label}")
                    self.assertEqual(img.mode, "RGBA")
                    self.assertEqual(img.getpixel((0, 0))[3], 0, f"{theme}/{name}@{label}")

    def test_self_check_covers_the_markers_folder(self):
        self.assertIn(kit.MARKERS, kit.OUTPUT_FOLDERS)
        fake = f"{kit.MARKERS}/{kit.COLLAR}/png/not-built@1x.png"
        self.assertIn(f"missing: {fake}", kit.check(dict(kit.expected_outputs(), **{fake: b""})))

    def test_committed_marker_exports_match_a_fresh_build_byte_for_byte(self):
        problems = [p for p in kit.check() if f" {kit.MARKERS}/" in p]
        self.assertEqual(problems, [], "\n".join(problems[:20]))
        for theme in THEMES:
            for name in MARKER_NAMES:
                self.assertTrue((HERE / kit.MARKERS / theme / f"{name}.svg").exists(), f"{theme}/{name}")


if __name__ == "__main__":
    unittest.main()
