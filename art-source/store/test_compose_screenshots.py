"""Tests for the store screenshot composer (#869, docs/specs/store-listing.md).

Run: python3 -m unittest discover -s art-source/store -p "test_*.py"
"""
import io
import os
import re
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import compose_screenshots as cs  # noqa: E402

REPO_ROOT = os.path.dirname(os.path.dirname(HERE))
SPEC_PATH = os.path.join(REPO_ROOT, "docs", "specs", "store-listing.md")


def _spec_constants_table():
    """The Style B constants table of the spec, as {name: value-string}."""
    with open(SPEC_PATH, encoding="utf-8") as f:
        text = f.read()
    section = text.split("## Caption style", 1)[1].split("\n## ", 1)[0]
    table = {}
    extras = ""
    for line in section.splitlines():
        if not line.startswith("| `StoreShot."):
            continue
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        names = re.findall(r"`([^`]+)`", cells[0])
        values = re.findall(r"`([^`]+)`", cells[1])
        assert len(names) == len(values), line
        for name, value in zip(names, values):
            if not name.startswith("StoreShot."):
                name = "StoreShot." + name
            table[name] = value
        extras += cells[2] + "\n"
    return table, extras


class SpecConstantsTest(unittest.TestCase):
    """The script's named constants mirror the spec's Style B table one for one."""

    def test_script_declares_exactly_the_spec_constants(self):
        table, _ = _spec_constants_table()
        self.assertTrue(table, "no StoreShot constants found in the spec table")
        self.assertEqual(sorted(table), sorted(cs.SPEC_CONSTANTS))

    def test_script_constant_values_match_the_spec(self):
        table, _ = _spec_constants_table()
        for name, value in table.items():
            ours = cs.SPEC_CONSTANTS.get(name)
            self.assertEqual(str(value), str(ours), name)

    def test_screen_corner_radius_matches_the_spec(self):
        _, extras = _spec_constants_table()
        match = re.search(r"screen corners (\d+)", extras)
        self.assertIsNotNone(match, "spec no longer states the screen corner radius")
        self.assertEqual(int(match.group(1)), cs.SCREEN_CORNER_RADIUS_PX)

    def test_bezel_colour_matches_the_spec(self):
        _, extras = _spec_constants_table()
        match = re.search(r"Bezel on every side, `(#[0-9A-Fa-f]{6})`", extras)
        self.assertIsNotNone(match)
        self.assertEqual(match.group(1).upper(), cs.BEZEL_HEX.upper())


def _hex(rgb_hex):
    h = rgb_hex.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def _fixture_raw():
    """A 2560x1440 RGB fixture frame: left half red, right half blue."""
    from PIL import Image
    img = Image.new("RGB", (cs.CANVAS_WIDTH_PX, cs.CANVAS_HEIGHT_PX), (220, 0, 0))
    img.paste((0, 0, 220), (cs.CANVAS_WIDTH_PX // 2, 0, cs.CANVAS_WIDTH_PX, cs.CANVAS_HEIGHT_PX))
    return img


class ComposeTest(unittest.TestCase):
    """Composing a fixture raw frame follows Style B's layout (STORE-SHOT-019)."""

    @classmethod
    def setUpClass(cls):
        cls.png = cs.compose_png(_fixture_raw(), "Fixture headline", "Fixture supporting line.")
        from PIL import Image
        cls.img = Image.open(io.BytesIO(cls.png))
        cls.img.load()

    def test_canvas_is_2560x1440_rgb_png_without_alpha(self):
        self.assertEqual(self.img.format, "PNG")
        self.assertEqual(self.img.size, (2560, 1440))
        self.assertEqual(self.img.mode, "RGB")

    def test_background_is_cream_edge_to_edge(self):
        cream = _hex(cs.BACKGROUND_HEX)
        for xy in [(0, 0), (2559, 0), (0, 1439), (2559, 1439), (1280, 1439), (200, 800)]:
            self.assertEqual(self.img.getpixel(xy), cream, xy)

    def test_tablet_sits_at_the_spec_position_and_size(self):
        bezel = _hex(cs.BEZEL_HEX)
        cream = _hex(cs.BACKGROUND_HEX)
        left = (2560 - (1680 + 2 * 28)) // 2   # 412
        top, right, bottom = 364, left + 1736, 364 + 1001
        mid_y = (top + bottom) // 2
        # Bezel just inside each outer edge, cream just outside it.
        self.assertEqual(self.img.getpixel((left + 2, mid_y)), bezel)
        self.assertEqual(self.img.getpixel((left - 2, mid_y)), cream)
        self.assertEqual(self.img.getpixel((right - 3, mid_y)), bezel)
        self.assertEqual(self.img.getpixel((right + 1, mid_y)), cream)
        self.assertEqual(self.img.getpixel((1280, top + 2)), bezel)
        self.assertEqual(self.img.getpixel((1280, top - 2)), cream)
        self.assertEqual(self.img.getpixel((1280, bottom - 3)), bezel)
        self.assertEqual(self.img.getpixel((1280, bottom + 1)), cream)
        # Rounded outer corners: the very corner pixel is background.
        self.assertEqual(self.img.getpixel((left, top)), cream)
        self.assertEqual(self.img.getpixel((right - 1, bottom - 1)), cream)

    def test_frame_is_scaled_into_the_1680x945_screen(self):
        bezel = _hex(cs.BEZEL_HEX)
        sx, sy = 412 + 28, 364 + 28
        mid_y = sy + 945 // 2
        self.assertEqual(self.img.getpixel((sx + 1, mid_y)), (220, 0, 0))
        self.assertEqual(self.img.getpixel((sx + 1680 - 2, mid_y)), (0, 0, 220))
        self.assertEqual(self.img.getpixel((sx - 2, mid_y)), bezel)
        self.assertEqual(self.img.getpixel((sx + 1680 + 1, mid_y)), bezel)
        self.assertEqual(self.img.getpixel((sx + 600, sy + 1)), (220, 0, 0))
        self.assertEqual(self.img.getpixel((sx + 600, sy - 2)), bezel)
        self.assertEqual(self.img.getpixel((sx + 600, sy + 945 - 2)), (220, 0, 0))
        self.assertEqual(self.img.getpixel((sx + 600, sy + 945 + 1)), bezel)
        # Screen corners are rounded too: the corner pixel is bezel.
        self.assertEqual(self.img.getpixel((sx, sy)), bezel)

    def test_caption_is_drawn_in_the_band_above_the_tablet(self):
        red, navy = _hex(cs.HEADLINE_HEX), _hex(cs.SUPPORTING_HEX)
        band = self.img.crop((0, 0, 2560, 364))
        colours = {c for _, c in band.getcolors(maxcolors=1 << 20)}
        self.assertIn(red, colours)
        self.assertIn(navy, colours)
        # Nothing is drawn above the caption's top.
        top = self.img.crop((0, 0, 2560, 96))
        self.assertEqual(top.getcolors(), [(2560 * 96, _hex(cs.BACKGROUND_HEX))])

    def test_two_runs_are_byte_identical(self):
        again = cs.compose_png(_fixture_raw(), "Fixture headline", "Fixture supporting line.")
        self.assertEqual(self.png, again)

    def test_raw_frame_of_wrong_size_is_rejected(self):
        from PIL import Image
        with self.assertRaises(ValueError):
            cs.compose_png(Image.new("RGB", (1920, 1200)), "a", "b")


class CaptionFitTest(unittest.TestCase):
    """Each caption fits its one allowed line as rendered (STORE-SHOT-020)."""

    def test_over_long_headline_fails_and_names_the_shot(self):
        problems = cs.caption_problems(
            "STORE-SHOT-099", "A headline that goes on and on far past the edge of the canvas",
            "Short.")
        self.assertTrue(problems)
        self.assertTrue(all("STORE-SHOT-099" in p for p in problems), problems)
        self.assertTrue(any("headline" in p.lower() for p in problems), problems)

    def test_over_long_supporting_line_fails_and_names_the_shot(self):
        problems = cs.caption_problems(
            "STORE-SHOT-098", "Short",
            "A supporting line that keeps going well beyond what any single line of the "
            "store screenshot canvas could possibly hold.")
        self.assertTrue(any("STORE-SHOT-098" in p and "supporting" in p.lower()
                            for p in problems), problems)

    def test_a_second_line_is_not_allowed(self):
        problems = cs.caption_problems("STORE-SHOT-097", "Two\nlines", "Fine.")
        self.assertTrue(any("STORE-SHOT-097" in p for p in problems), problems)

    def test_an_empty_caption_line_is_not_allowed(self):
        self.assertTrue(cs.caption_problems("STORE-SHOT-096", "Headline", ""))

    def test_caption_block_stays_above_the_tablet(self):
        _, supporting_top = cs.caption_layout()
        _, supporting_font = cs._fonts()
        ascent, descent = supporting_font.getmetrics()
        self.assertLessEqual(supporting_top + ascent + descent, cs.DEVICE_TOP_PX)

    def test_all_approved_captions_fit(self):
        captions = cs.read_captions()
        self.assertTrue(captions)
        for shot_id, (headline, supporting) in captions.items():
            self.assertEqual([], cs.caption_problems(shot_id, headline, supporting))


class TraceabilityTest(unittest.TestCase):
    """Every screenshot traces to a spec shot ID, and every ID has a caption and a file."""

    SPEC = ["STORE-SHOT-001", "STORE-SHOT-002"]
    FILES = ["1_STORE-SHOT-001.png", "2_STORE-SHOT-002.png"]

    def test_matching_sets_pass(self):
        self.assertEqual([], cs.traceability_problems(self.SPEC, self.SPEC, self.FILES))

    def test_spec_id_without_a_file_fails(self):
        problems = cs.traceability_problems(self.SPEC, self.SPEC, self.FILES[:1])
        self.assertTrue(any("STORE-SHOT-002" in p for p in problems), problems)

    def test_spec_id_without_a_caption_fails(self):
        problems = cs.traceability_problems(self.SPEC, self.SPEC[:1], self.FILES)
        self.assertTrue(any("STORE-SHOT-002" in p for p in problems), problems)

    def test_file_without_a_spec_id_fails(self):
        problems = cs.traceability_problems(
            self.SPEC, self.SPEC, self.FILES + ["3_STORE-SHOT-007.png"])
        self.assertTrue(any("3_STORE-SHOT-007.png" in p for p in problems), problems)

    def test_caption_without_a_spec_id_fails(self):
        problems = cs.traceability_problems(
            self.SPEC, self.SPEC + ["STORE-SHOT-007"], self.FILES)
        self.assertTrue(any("STORE-SHOT-007" in p for p in problems), problems)

    def test_file_out_of_listing_order_fails(self):
        problems = cs.traceability_problems(
            self.SPEC, self.SPEC, ["2_STORE-SHOT-001.png", "1_STORE-SHOT-002.png"])
        self.assertTrue(problems)

    def test_spec_lists_the_six_approved_shots_in_order(self):
        self.assertEqual(["STORE-SHOT-00{0}".format(n) for n in range(1, 7)],
                         cs.read_shot_ids())

    def test_spec_and_captions_agree(self):
        self.assertEqual(cs.read_shot_ids(), list(cs.read_captions()))


class CommittedScreenshotsTest(unittest.TestCase):
    """The committed screenshots in the fastlane folders (STORE-SHOT-010..012, 019, 021)."""

    def _files(self, folder):
        path = os.path.join(cs.FASTLANE_IMAGES_DIR, folder)
        self.assertTrue(os.path.isdir(path), path)
        return sorted(n for n in os.listdir(path) if not n.startswith("."))

    def test_every_folder_traces_to_the_spec(self):
        for folder in cs.OUTPUT_FOLDERS:
            self.assertEqual([], cs.traceability_problems(
                cs.read_shot_ids(), list(cs.read_captions()), self._files(folder)), folder)

    def test_play_rules(self):
        from PIL import Image
        for folder in cs.OUTPUT_FOLDERS:
            names = self._files(folder)
            self.assertGreaterEqual(len(names), 4, folder)
            self.assertLessEqual(len(names), 8, folder)
            for name in names:
                path = os.path.join(cs.FASTLANE_IMAGES_DIR, folder, name)
                self.assertLess(os.path.getsize(path), 8 * 1024 * 1024, path)
                with Image.open(path) as img:
                    self.assertEqual(img.format, "PNG", path)
                    self.assertEqual(img.size, (2560, 1440), path)
                    self.assertEqual(img.mode, "RGB", path)

    def test_tablet_folders_are_byte_identical_copies(self):
        phone = self._files(cs.OUTPUT_FOLDERS[0])
        for folder in cs.OUTPUT_FOLDERS[1:]:
            self.assertEqual(phone, self._files(folder), folder)
            for name in phone:
                with open(os.path.join(cs.FASTLANE_IMAGES_DIR, cs.OUTPUT_FOLDERS[0], name), "rb") as a, \
                        open(os.path.join(cs.FASTLANE_IMAGES_DIR, folder, name), "rb") as b:
                    self.assertTrue(a.read() == b.read(), "{0}/{1}".format(folder, name))

    def test_committed_screenshots_are_up_to_date(self):
        self.assertEqual([], cs.check_outputs())


class CiWorkflowTest(unittest.TestCase):
    """CI runs these checks on every PR, verify-only (STORE-SHOT-022)."""

    WORKFLOW = os.path.join(REPO_ROOT, ".github", "workflows", "ci-tests.yml")

    def _job(self):
        with open(self.WORKFLOW, encoding="utf-8") as f:
            text = f.read()
        self.assertIn("\n  store-screenshot-compose:\n", text)
        job = text.split("\n  store-screenshot-compose:\n", 1)[1]
        return re.split(r"\n  [A-Za-z0-9_-]+:\n", job, 1)[0]

    def test_job_installs_the_pinned_pillow_and_runs_the_checks(self):
        job = self._job()
        self.assertIn("pip install -r art-source/store/requirements.txt", job)
        self.assertIn('unittest discover -s art-source/store -p "test_*.py"', job)
        self.assertIn("art-source/store/compose_screenshots.py --check", job)

    def test_job_never_writes_to_the_repository(self):
        job = self._job()
        self.assertRegex(job, r"permissions:\s*\n\s+contents: read")
        for forbidden in ("contents: write", "git push", "git commit"):
            self.assertNotIn(forbidden, job)
        # The composer only ever runs in verify mode here.
        for line in job.splitlines():
            if "compose_screenshots.py" in line:
                self.assertIn("--check", line)

    def test_workflow_has_no_path_filter(self):
        with open(self.WORKFLOW, encoding="utf-8") as f:
            header = f.read().split("\njobs:", 1)[0]
        self.assertNotIn("paths:", header)


if __name__ == "__main__":
    unittest.main()
