"""Tests for the feature graphic composer (#871, docs/specs/store-listing.md).

Run: python3 -m unittest discover -s art-source/store -p "test_*.py"
"""
import io
import os
import re
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import compose_feature_graphic as fg  # noqa: E402
import compose_screenshots as cs  # noqa: E402

REPO_ROOT = os.path.dirname(os.path.dirname(HERE))
SPEC_PATH = os.path.join(REPO_ROOT, "docs", "specs", "store-listing.md")

FIXTURE_HEADLINE = "Fixture headline"
FIXTURE_SUPPORTING = "Fixture supporting line."


def _hex(rgb_hex):
    h = rgb_hex.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def _spec_constants_table():
    """The FeatureGraphic constants table of the spec, as {name: value-string}."""
    with open(SPEC_PATH, encoding="utf-8") as f:
        text = f.read()
    section = text.split("### Composing the feature graphic", 1)[1].split("\n### ", 1)[0]
    table = {}
    extras = ""
    for line in section.splitlines():
        if not line.startswith("| `FeatureGraphic."):
            continue
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        names = re.findall(r"`([^`]+)`", cells[0])
        values = re.findall(r"`([^`]+)`", cells[1])
        assert len(names) == len(values), line
        for name, value in zip(names, values):
            if not name.startswith("FeatureGraphic."):
                name = "FeatureGraphic." + name
            table[name] = value
        extras += cells[2] + "\n"
    return table, extras


def _fixture_raw(colour):
    from PIL import Image
    return Image.new("RGB", (cs.CANVAS_WIDTH_PX, cs.CANVAS_HEIGHT_PX), colour)


BACK_FIXTURE = (0, 0, 220)
FRONT_FIXTURE = (0, 160, 0)


def _compose(layout=None, headline=FIXTURE_HEADLINE, supporting=FIXTURE_SUPPORTING):
    return fg.compose(_fixture_raw(BACK_FIXTURE), _fixture_raw(FRONT_FIXTURE),
                      headline, supporting, layout or fg.LAYOUT)


class SpecConstantsTest(unittest.TestCase):
    """The script's named constants mirror the spec's FeatureGraphic table one for one."""

    def test_script_declares_exactly_the_spec_constants(self):
        table, _ = _spec_constants_table()
        self.assertTrue(table, "no FeatureGraphic constants found in the spec table")
        self.assertEqual(sorted(table), sorted(fg.SPEC_CONSTANTS))

    def test_script_constant_values_match_the_spec(self):
        table, _ = _spec_constants_table()
        for name, value in table.items():
            self.assertEqual(str(value), str(fg.SPEC_CONSTANTS.get(name)), name)

    def test_screen_corner_radius_and_bezel_colour_match_the_spec(self):
        _, extras = _spec_constants_table()
        self.assertEqual(int(re.search(r"screen corners (\d+)", extras).group(1)),
                         fg.SCREEN_CORNER_RADIUS_PX)
        self.assertEqual(re.search(r"`(#[0-9A-Fa-f]{6})`", extras).group(1).upper(),
                         cs.BEZEL_HEX.upper())

    def test_screens_are_16_by_9(self):
        for screen in fg.LAYOUT:
            self.assertEqual(screen.screen_width * 9, screen.screen_height * 16, screen.name)


class FormatTest(unittest.TestCase):
    """1024 x 500, RGB PNG, no alpha, byte-identical (STORE-GRAPHIC-001, 007)."""

    @classmethod
    def setUpClass(cls):
        from PIL import Image
        cls.png = fg.png_bytes(_compose())
        cls.img = Image.open(io.BytesIO(cls.png))
        cls.img.load()

    def test_is_a_1024x500_rgb_png_without_alpha(self):
        self.assertEqual(self.img.format, "PNG")
        self.assertEqual(self.img.size, (1024, 500))
        self.assertEqual(self.img.mode, "RGB")

    def test_two_compositions_are_byte_identical(self):
        self.assertEqual(self.png, fg.png_bytes(_compose()))

    def test_raw_frame_of_wrong_size_is_rejected(self):
        from PIL import Image
        with self.assertRaises(ValueError):
            fg.compose(Image.new("RGB", (1920, 1200)), _fixture_raw(FRONT_FIXTURE),
                       "a", "b", fg.LAYOUT)


class LayoutTest(unittest.TestCase):
    """Background, draw order and the two screens (STORE-GRAPHIC-002, 005)."""

    @classmethod
    def setUpClass(cls):
        cls.img = _compose()

    def test_background_is_cream_in_every_corner(self):
        cream = _hex(cs.BACKGROUND_HEX)
        for xy in [(0, 0), (1023, 0), (0, 499), (1023, 499)]:
            self.assertEqual(self.img.getpixel(xy), cream, xy)

    def test_each_screen_shows_its_own_capture(self):
        back, front = fg.LAYOUT
        self.assertEqual(back.shot_id, "STORE-SHOT-002")
        self.assertEqual(front.shot_id, "STORE-SHOT-001")
        # The front screen's centre shows the front capture.
        fx, fy = front.left + front.outer_width // 2, front.top + front.outer_height // 2
        self.assertEqual(self.img.getpixel((fx, fy)), FRONT_FIXTURE)
        # The back screen's top-right quarter is not covered by the front one.
        bx = back.left + 3 * back.outer_width // 4
        by = back.top + back.outer_height // 4
        self.assertEqual(self.img.getpixel((bx, by)), BACK_FIXTURE)

    def test_front_screen_covers_the_back_one_where_they_overlap(self):
        layers = dict(fg.compose_layers(_fixture_raw(BACK_FIXTURE), _fixture_raw(FRONT_FIXTURE),
                                        FIXTURE_HEADLINE, FIXTURE_SUPPORTING, fg.LAYOUT))
        back = layers["back screen"].getchannel("A")
        front = layers["front screen"].getchannel("A")
        from PIL import ImageChops
        overlap = ImageChops.multiply(back, front).point(lambda v: 255 if v == 255 else 0)
        box = overlap.getbbox()
        self.assertIsNotNone(box, "the screens do not overlap")
        found = False
        for x in range(box[0], box[2]):
            for y in range(box[1], box[3]):
                if overlap.getpixel((x, y)) == 255 and \
                        front.getpixel((x, y)) == 255:
                    self.assertNotEqual(self.img.getpixel((x, y)), BACK_FIXTURE, (x, y))
                    found = True
        self.assertTrue(found)

    def test_text_is_drawn_in_the_text_block(self):
        red, navy = _hex(cs.HEADLINE_HEX), _hex(cs.SUPPORTING_HEX)
        left = fg.SAFE_MARGIN_X_PX
        block = self.img.crop((left, 0, left + fg.TEXT_WIDTH_PX, 500))
        colours = {c for _, c in block.getcolors(maxcolors=1 << 20)}
        self.assertIn(red, colours)
        self.assertIn(navy, colours)

    def test_text_block_is_centred_in_the_safe_area(self):
        top, supporting_top, height = fg.text_layout()
        self.assertEqual(top, fg.SAFE_MARGIN_Y_PX + (fg.SAFE_HEIGHT_PX - height) // 2)
        self.assertGreater(supporting_top, top)


class SafeAreaTest(unittest.TestCase):
    """Nothing enters the cut-off zones, on the rendered geometry (STORE-GRAPHIC-006)."""

    def _layers(self, layout, headline=FIXTURE_HEADLINE):
        return fg.compose_layers(_fixture_raw(BACK_FIXTURE), _fixture_raw(FRONT_FIXTURE),
                                 headline, FIXTURE_SUPPORTING, layout)

    def test_committed_layout_stays_inside_the_safe_area(self):
        self.assertEqual([], fg.safe_area_problems(self._layers(fg.LAYOUT)))

    def test_screen_corner_crossing_the_margin_fails_and_names_it(self):
        back, front = fg.LAYOUT
        # Same size and tilt, nudged so the back screen's top-right corner crosses.
        moved = (back._replace(left=back.left + 20, top=back.top - 20), front)
        problems = fg.safe_area_problems(self._layers(moved))
        self.assertTrue(problems)
        self.assertTrue(all("back screen" in p for p in problems), problems)

    def test_front_screen_crossing_the_bottom_margin_fails_and_names_it(self):
        back, front = fg.LAYOUT
        moved = (back, front._replace(top=front.top + 40))
        problems = fg.safe_area_problems(self._layers(moved))
        self.assertTrue(any("front screen" in p for p in problems), problems)
        self.assertFalse(any("back screen" in p for p in problems), problems)

    def test_finished_graphic_leaves_the_cut_off_zones_as_background(self):
        img = _compose()
        cream = _hex(cs.BACKGROUND_HEX)
        mx, my = fg.SAFE_MARGIN_X_PX, fg.SAFE_MARGIN_Y_PX
        for box in [(0, 0, 1024, my), (0, 500 - my, 1024, 500),
                    (0, 0, mx, 500), (1024 - mx, 0, 1024, 500)]:
            region = img.crop(box)
            self.assertEqual(region.getcolors(), [(region.size[0] * region.size[1], cream)], box)


class CaptionTest(unittest.TestCase):
    """The caption is STORE-SHOT-001's, read by ID, and fits (STORE-GRAPHIC-003, 004)."""

    def _captions_file(self, headline, supporting):
        tmp = tempfile.NamedTemporaryFile("w", suffix=".md", delete=False, encoding="utf-8")
        tmp.write("# Captions\n\n## STORE-SHOT-001\n\nHeadline: {0}\n\nSupporting: {1}\n\n"
                  "## STORE-SHOT-002\n\nHeadline: Other\n\nSupporting: Other.\n".format(
                      headline, supporting))
        tmp.close()
        self.addCleanup(os.remove, tmp.name)
        return tmp.name

    def test_caption_comes_from_store_shot_001(self):
        self.assertEqual(fg.CAPTION_SHOT_ID, "STORE-SHOT-001")
        self.assertEqual(cs.read_captions()["STORE-SHOT-001"], fg.read_caption())

    def test_changing_the_store_shot_001_entry_changes_the_output(self):
        a = fg.read_caption(self._captions_file("Dogs everywhere", "Fixture one."))
        b = fg.read_caption(self._captions_file("Dogs all over", "Fixture two."))
        self.assertEqual(("Dogs everywhere", "Fixture one."), a)
        self.assertNotEqual(fg.png_bytes(_compose(headline=a[0], supporting=a[1])),
                            fg.png_bytes(_compose(headline=b[0], supporting=b[1])))

    def test_over_long_headline_fails_the_fit_check(self):
        problems = fg.caption_problems(
            "A whole neighborhood of dogs and then some more dogs", "Short.")
        self.assertTrue(any("headline" in p for p in problems), problems)

    def test_over_long_supporting_line_fails_the_fit_check(self):
        problems = fg.caption_problems(
            "Short", "Watch them wander the streets and play in their yards all day long.")
        self.assertTrue(any("supporting line" in p for p in problems), problems)

    def test_a_second_line_or_an_empty_line_is_not_allowed(self):
        self.assertTrue(fg.caption_problems("Two\nlines", "Fine."))
        self.assertTrue(fg.caption_problems("Fine", ""))

    def test_the_approved_caption_fits(self):
        self.assertEqual([], fg.caption_problems(*fg.read_caption()))


class TraceabilityTest(unittest.TestCase):
    """The caption and both screens resolve to spec shot IDs (STORE-GRAPHIC-007)."""

    def test_committed_ids_trace_to_the_spec(self):
        self.assertEqual([], fg.traceability_problems())

    def test_unknown_screen_id_fails(self):
        back, front = fg.LAYOUT
        problems = fg.traceability_problems(layout=(back._replace(shot_id="STORE-SHOT-099"), front))
        self.assertTrue(any("STORE-SHOT-099" in p for p in problems), problems)

    def test_unknown_caption_id_fails(self):
        problems = fg.traceability_problems(caption_shot_id="STORE-SHOT-098")
        self.assertTrue(any("STORE-SHOT-098" in p for p in problems), problems)


class CommittedGraphicTest(unittest.TestCase):
    """The committed featureGraphic.png (STORE-GRAPHIC-001, 007)."""

    def test_committed_graphic_is_a_1024x500_rgb_png(self):
        from PIL import Image
        self.assertTrue(os.path.isfile(fg.OUTPUT_PATH), fg.OUTPUT_PATH)
        with Image.open(fg.OUTPUT_PATH) as img:
            self.assertEqual(img.format, "PNG")
            self.assertEqual(img.size, (1024, 500))
            self.assertEqual(img.mode, "RGB")

    def test_committed_graphic_is_up_to_date(self):
        self.assertEqual([], fg.check_output())


class CiWorkflowTest(unittest.TestCase):
    """CI verifies the feature graphic on every PR and never writes (STORE-GRAPHIC-008)."""

    WORKFLOW = os.path.join(REPO_ROOT, ".github", "workflows", "ci-tests.yml")

    def _job(self):
        with open(self.WORKFLOW, encoding="utf-8") as f:
            text = f.read()
        job = text.split("\n  store-screenshot-compose:\n", 1)[1]
        return re.split(r"\n  [A-Za-z0-9_-]+:\n", job, 1)[0]

    def test_job_checks_the_feature_graphic(self):
        self.assertIn("art-source/store/compose_feature_graphic.py --check", self._job())

    def test_feature_graphic_composer_only_runs_in_verify_mode(self):
        for line in self._job().splitlines():
            if "compose_feature_graphic.py" in line:
                self.assertIn("--check", line)


if __name__ == "__main__":
    unittest.main()
