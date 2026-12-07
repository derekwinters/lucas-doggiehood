#!/usr/bin/env python3
"""Tests for the app icon rebuilt as layered vector art (#849), built by build_icon.py.

    python3 -m unittest discover -s art-source/ui/icon/tests

They pin the exports to today's icon files (names, 1024 px, opaque legacy icon on white,
flat blue adaptive background, foreground transparent around the rounded picture), the
named layers of both SVGs, the adaptive-icon safe-zone invariant (the dog's face always
sits inside the central 66/108 circle), the mask preview sheet, the closeness of the
rebuild to the original icon, the README notes and the byte-for-byte rebuild. Since #870
they also pin the 512 px Google Play store icon (STORE-ICON-001 to 004 in
docs/specs/store-listing.md): its format, its framing (the launcher's visible area) and
its copy in the fastlane listing folder.
"""
from __future__ import annotations

import io
import shutil
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path

import numpy as np
from PIL import Image

TESTS = Path(__file__).resolve().parent
ICON = TESTS.parent
sys.path.insert(0, str(ICON))

import build_icon as bi  # noqa: E402

REPO = ICON.parent.parent.parent
ORIGINAL_DIR = ICON / "original"         # the legacy raster icon the vectors were traced from
SHIPPED_DIR = REPO / "Assets" / "Art" / "Icon"
SVG_NS = "http://www.w3.org/2000/svg"
INK_NS = "http://www.inkscape.org/namespaces/inkscape"

ICON_PNGS = ("app-icon.png", "app-icon-foreground.png", "app-icon-background.png")
PREVIEW = "icon-mask-preview.png"
SCENE_LAYERS = ["sky", "clouds", "houses", "trees", "street", "lawn"]
DOG_PARTS = ["dog-fur", "dog-face-details", "dog-eyes", "dog-nose", "dog-mouth", "dog-tongue"]
FACE_PARTS = ["dog-eyes", "dog-nose", "dog-mouth", "dog-tongue"]
BACKGROUND_BLUE = (0x84, 0xC1, 0xD2)
SIZE = 1024

# The Google Play store icon (#870, STORE-ICON-001 to 004)
STORE_ICON = "play-store-icon.png"
STORE_ICON_SIZE = 512                    # Play's listing icon, px
STORE_ICON_MAX_BYTES = 1024 * 1024       # Play's file-size limit, 1 MB
LAUNCHER_VIEW = 72 / 108                 # the part of the adaptive canvas a launcher shows
LISTING_ICON = REPO / "fastlane" / "metadata" / "android" / "en-US" / "images" / "icon.png"

_BUILT: dict = {}


def built() -> Path:
    """Build once into a temporary folder shared by every test."""
    if "dir" not in _BUILT:
        out = Path(tempfile.mkdtemp(prefix="icon-build-"))
        bi.build(out)
        _BUILT["dir"] = out
    return _BUILT["dir"]


def tearDownModule():
    if "dir" in _BUILT:
        shutil.rmtree(_BUILT["dir"], ignore_errors=True)


def rgba(path: Path):
    return np.asarray(Image.open(path).convert("RGBA")).astype(int)


def render(svg_text: str, width: int = SIZE):
    import cairosvg
    png = cairosvg.svg2png(bytestring=svg_text.encode("utf-8"), output_width=width, output_height=width)
    return np.asarray(Image.open(io.BytesIO(png)).convert("RGBA")).astype(int)


def groups(root):
    return [g for g in root if g.tag == f"{{{SVG_NS}}}g"]


def ids(elems):
    return [e.get("id") for e in elems]


def keep_only(svg_path: Path, keep: set) -> str:
    """The SVG with every group whose id is not in `keep` (and has no kept descendant)
    removed, so only the kept parts render."""
    ET.register_namespace("", SVG_NS)
    ET.register_namespace("inkscape", INK_NS)
    root = ET.parse(svg_path).getroot()

    def has_kept(e):
        return e.get("id") in keep or any(has_kept(c) for c in e)

    def prune(parent):
        for child in list(parent):
            if child.tag == f"{{{SVG_NS}}}defs":
                continue
            if child.get("id") in keep:
                continue
            if has_kept(child):
                prune(child)
            else:
                parent.remove(child)

    prune(root)
    return ET.tostring(root, encoding="unicode")


def rounded_box_mask(box, radius, size=SIZE, inset=0.0):
    """Pixels whose centres lie inside the rounded rectangle `box` shrunk by `inset`."""
    x0, y0, x1, y1 = (box[0] + inset, box[1] + inset, box[2] - inset, box[3] - inset)
    r = max(radius - inset, 0.0)
    yy, xx = np.mgrid[0:size, 0:size] + 0.5
    cx = np.clip(xx, x0 + r, x1 - r)
    cy = np.clip(yy, y0 + r, y1 - r)
    inside_rect = (xx >= x0) & (xx <= x1) & (yy >= y0) & (yy <= y1)
    return inside_rect & ((xx - cx) ** 2 + (yy - cy) ** 2 <= r * r)


class Exports(unittest.TestCase):
    def test_build_writes_todays_three_icon_pngs_at_1024(self):
        for name in ICON_PNGS:
            path = built() / "png" / name
            self.assertTrue(path.is_file(), f"missing {name}")
            with Image.open(path) as im:
                self.assertEqual(im.size, (SIZE, SIZE), name)

    def test_build_writes_the_mask_preview_sheet(self):
        path = built() / "png" / PREVIEW
        self.assertTrue(path.is_file(), "missing mask preview sheet")
        with Image.open(path) as im:
            w, h = im.size
        self.assertGreater(w, h, "the three masks sit side by side")

    def test_background_png_is_the_flat_blue_field(self):
        a = rgba(built() / "png" / "app-icon-background.png")
        self.assertTrue((a[..., 3] == 255).all())
        self.assertTrue((a[..., :3] == np.array(BACKGROUND_BLUE)).all())

    def test_legacy_icon_is_opaque_with_white_corners(self):
        a = rgba(built() / "png" / "app-icon.png")
        self.assertTrue((a[..., 3] == 255).all())
        for y, x in ((0, 0), (0, SIZE - 1), (SIZE - 1, 0), (SIZE - 1, SIZE - 1)):
            self.assertEqual(tuple(a[y, x, :3]), (255, 255, 255))

    def test_foreground_is_transparent_outside_the_rounded_picture(self):
        a = rgba(built() / "png" / "app-icon-foreground.png")[..., 3]
        outside = ~rounded_box_mask(bi.PICTURE_BOX, bi.PICTURE_RADIUS, inset=-1.5)
        self.assertEqual(int((a[outside] > 0).sum()), 0)
        inside = rounded_box_mask(bi.PICTURE_BOX, bi.PICTURE_RADIUS, inset=1.5)
        self.assertTrue((a[inside] == 255).all(), "the picture itself is opaque")

    def test_picture_box_matches_todays_foreground(self):
        # today's foreground is the whole icon shrunk to 696 px at (164, 164)
        self.assertEqual(tuple(bi.PICTURE_BOX), (164, 164, 860, 860))


class StoreIcon(unittest.TestCase):
    """The 512 px Google Play store icon (#870): STORE-ICON-001 to 004."""

    def path(self):
        return built() / "png" / STORE_ICON

    def test_build_writes_a_512_px_rgba_store_icon(self):
        # STORE-ICON-001
        self.assertTrue(self.path().is_file(), f"missing {STORE_ICON}")
        with Image.open(self.path()) as im:
            self.assertEqual(im.size, (STORE_ICON_SIZE, STORE_ICON_SIZE))
            self.assertEqual(im.mode, "RGBA", "a 32-bit PNG")

    def test_store_icon_is_a_full_opaque_square_with_blue_corners(self):
        # STORE-ICON-001: no rounded mask, shadow or white corners baked in
        a = rgba(self.path())
        self.assertTrue((a[..., 3] == 255).all(), "fully opaque")
        n = STORE_ICON_SIZE - 1
        for y, x in ((0, 0), (0, n), (n, 0), (n, n)):
            self.assertEqual(tuple(a[y, x, :3]), BACKGROUND_BLUE, (y, x))

    def test_store_icon_is_at_most_1_mb(self):
        # STORE-ICON-002
        self.assertLessEqual(self.path().stat().st_size, STORE_ICON_MAX_BYTES)

    def test_store_icon_is_the_launchers_visible_area_of_the_layers(self):
        # STORE-ICON-003, invariant: rendered from the launcher icon's layers, never hand-edited.
        # Rendered independently here: the whole adaptive canvas at the size where its central
        # 72/108 is exactly 512 px, background under foreground, then that centre cropped out.
        canvas = round(STORE_ICON_SIZE / LAUNCHER_VIEW)
        lo = (canvas - STORE_ICON_SIZE) // 2
        bg = render((built() / "icon-background.svg").read_text(encoding="utf-8"), canvas)
        fg = render((built() / "icon-foreground.svg").read_text(encoding="utf-8"), canvas)
        comp = Image.fromarray(bg.astype(np.uint8), "RGBA")
        comp.alpha_composite(Image.fromarray(fg.astype(np.uint8), "RGBA"))
        want = np.asarray(comp.crop((lo, lo, lo + STORE_ICON_SIZE, lo + STORE_ICON_SIZE))).astype(int)
        want[..., 3] = 255
        self.assertTrue(np.array_equal(rgba(self.path()), want),
                        "the store icon is not the launcher's visible area of the icon layers")

    def test_named_store_icon_constants(self):
        self.assertEqual(bi.STORE_ICON_SIZE, STORE_ICON_SIZE)
        self.assertEqual(bi.STORE_ICON_MAX_BYTES, STORE_ICON_MAX_BYTES)


class Fidelity(unittest.TestCase):
    """Recreate, don't redesign: the rebuild stays close to today's pictures."""

    MAX_MEAN_DIFF = 8.0     # mean absolute RGB difference, 0-255

    def diff(self, name):
        new = rgba(built() / "png" / name)[..., :3]
        old = np.asarray(Image.open(ORIGINAL_DIR / name).convert("RGB")).astype(int)
        return float(np.abs(new - old).mean())

    def test_legacy_icon_matches_the_original(self):
        self.assertLess(self.diff("app-icon.png"), self.MAX_MEAN_DIFF)

    def test_foreground_on_background_matches_the_original_foreground(self):
        fg = Image.open(built() / "png" / "app-icon-foreground.png").convert("RGBA")
        bg = Image.open(built() / "png" / "app-icon-background.png").convert("RGBA")
        bg.alpha_composite(fg)
        new = np.asarray(bg.convert("RGB")).astype(int)
        old = np.asarray(Image.open(ORIGINAL_DIR / "app-icon-foreground.png").convert("RGB")).astype(int)
        # today's foreground has white corners around the picture; the rebuild is
        # transparent there by design, so only the rounded picture is compared
        inside = rounded_box_mask(bi.PICTURE_BOX, bi.PICTURE_RADIUS, inset=2)
        self.assertLess(float(np.abs(new - old)[inside].mean()), self.MAX_MEAN_DIFF)


class Layers(unittest.TestCase):
    def foreground(self):
        return ET.parse(built() / "icon-foreground.svg").getroot()

    def test_foreground_has_the_scene_dog_and_bandana_layers_in_order(self):
        top = groups(self.foreground())
        self.assertEqual(len(top), 1, "one picture group holds the layers")
        self.assertEqual(top[0].get("id"), "picture")
        self.assertEqual(ids(groups(top[0])), SCENE_LAYERS + ["dog", "bandana"])

    def test_dog_has_its_named_parts(self):
        dog = [g for g in groups(groups(self.foreground())[0]) if g.get("id") == "dog"][0]
        self.assertEqual(ids(groups(dog)), DOG_PARTS)

    def test_every_layer_has_artwork(self):
        root = self.foreground()
        for gid in SCENE_LAYERS + DOG_PARTS + ["bandana"]:
            g = root.find(f".//{{{SVG_NS}}}g[@id='{gid}']")
            self.assertIsNotNone(g, gid)
            self.assertTrue(g.findall(f".//{{{SVG_NS}}}path"), f"{gid} has no paths")

    def test_layers_carry_inkscape_labels(self):
        root = self.foreground()
        for gid in SCENE_LAYERS + ["dog", "bandana"]:
            g = root.find(f".//{{{SVG_NS}}}g[@id='{gid}']")
            self.assertEqual(g.get(f"{{{INK_NS}}}groupmode"), "layer", gid)
            self.assertTrue(g.get(f"{{{INK_NS}}}label"), gid)

    def test_background_svg_is_one_named_flat_blue_layer(self):
        root = ET.parse(built() / "icon-background.svg").getroot()
        top = groups(root)
        self.assertEqual(ids(top), ["background"])
        fills = {e.get("fill").lower() for e in top[0].iter() if e.get("fill")}
        self.assertEqual(fills, {"#84c1d2"})


class SafeZone(unittest.TestCase):
    """Invariant: the dog's face always sits inside the adaptive-icon safe zone."""

    def test_face_parts_lie_inside_the_safe_zone_circle(self):
        a = render(keep_only(built() / "icon-foreground.svg", set(FACE_PARTS)))[..., 3]
        self.assertGreater(int((a > 0).sum()), 1000, "the face parts render something")
        r = bi.SAFE_ZONE_DIAMETER / 2
        yy, xx = np.mgrid[0:SIZE, 0:SIZE] + 0.5
        outside = (xx - SIZE / 2) ** 2 + (yy - SIZE / 2) ** 2 > r * r
        self.assertEqual(int((a[outside] > 0).sum()), 0)

    def test_safe_zone_is_66_of_108(self):
        self.assertAlmostEqual(bi.SAFE_ZONE_DIAMETER, 66 / 108 * SIZE)


class Reproducible(unittest.TestCase):
    def test_rebuild_is_byte_identical(self):
        bi.clear_caches()
        with tempfile.TemporaryDirectory() as tmp:
            bi.build(Path(tmp))
            first = sorted(p.relative_to(built()).as_posix() for p in built().rglob("*") if p.is_file())
            second = sorted(p.relative_to(tmp).as_posix() for p in Path(tmp).rglob("*") if p.is_file())
            self.assertEqual(first, second)
            for rel in first:
                self.assertEqual((built() / rel).read_bytes(), (Path(tmp) / rel).read_bytes(), rel)

    def test_committed_outputs_are_up_to_date(self):
        for p in sorted(built().rglob("*")):
            if p.is_file():
                rel = p.relative_to(built())
                self.assertTrue((ICON / rel).is_file(), f"{rel} not committed")
                self.assertEqual((ICON / rel).read_bytes(), p.read_bytes(), f"{rel} is stale")


class TraceSource(unittest.TestCase):
    """The game ships the exports (#964), so the legacy raster the vectors are traced from
    is kept under art-source, and a rebuild never traces its own output."""

    def test_trace_source_is_the_kept_legacy_icon_not_the_shipped_one(self):
        self.assertEqual(bi.ORIGINAL, ORIGINAL_DIR / "app-icon.png")
        self.assertNotEqual(bi.ORIGINAL.parent, SHIPPED_DIR)

    def test_every_legacy_icon_png_is_kept(self):
        for name in ICON_PNGS:
            self.assertTrue((ORIGINAL_DIR / name).is_file(), f"missing legacy {name}")

    def test_game_ships_the_committed_exports(self):
        for name in ICON_PNGS:
            self.assertEqual((SHIPPED_DIR / name).read_bytes(), (ICON / "png" / name).read_bytes(),
                             f"Assets/Art/Icon/{name} is not the vector export")

    def test_play_listing_ships_the_committed_store_icon(self):
        # STORE-ICON-004
        self.assertTrue(LISTING_ICON.is_file(), "missing fastlane/metadata/android/en-US/images/icon.png")
        self.assertEqual(LISTING_ICON.read_bytes(), (ICON / "png" / STORE_ICON).read_bytes(),
                         "the listing icon is not the store icon export")


class Docs(unittest.TestCase):
    def test_ui_readme_has_an_icon_section(self):
        text = (ICON.parent / "README.md").read_text(encoding="utf-8")
        self.assertIn("## App icon", text)
        self.assertIn("build_icon.py", text)
        self.assertIn("safe zone", text)

    def test_ui_readme_says_the_shipped_icons_are_exports(self):
        text = (ICON.parent / "README.md").read_text(encoding="utf-8")
        self.assertIn("`icon/original/`", text)
        self.assertIn("are exports of", text)

    def test_ui_readme_describes_the_store_icon_export(self):
        text = (ICON.parent / "README.md").read_text(encoding="utf-8")
        self.assertIn(STORE_ICON, text)
        self.assertIn("fastlane/metadata/android/en-US/images/icon.png", text)

    def test_art_source_readme_mentions_the_icon(self):
        text = (ICON.parent.parent / "README.md").read_text(encoding="utf-8")
        self.assertIn("ui/icon/", text)


if __name__ == "__main__":
    unittest.main()
