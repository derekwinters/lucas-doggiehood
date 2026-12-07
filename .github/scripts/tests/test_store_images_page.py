"""Guard test for the "Store images" docs page (docs/specs/store-listing.md#store-images-page, #988).

The page shows every committed Play store image in one place. It links each image by its real
path under `fastlane/metadata/android/en-US/images/`, so it renders on github.com, and the MkDocs
hook `hooks/store_images.py` rewrites those links onto `docs/store/images`, a committed symlink to
the same folder, so the docs site shows the same files. These checks cover the hook's pure rewrite
(STORE-DOCS-002), the page's completeness and order (STORE-DOCS-001), the docs workflows' path
triggers (STORE-DOCS-003) and the invariant that the page shows the committed files, never copies.
Standard library plus PyYAML; it runs in the docs-test `gate-tests` job's full discover.
"""

import hashlib
import importlib.util
import os
import re
import unittest

import yaml

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
DOCS = os.path.join(REPO, "docs")
IMAGES_REL = "fastlane/metadata/android/en-US/images"
IMAGES = os.path.join(REPO, IMAGES_REL)
SYMLINK = os.path.join(DOCS, "store", "images")
PAGE = os.path.join(DOCS, "store", "images.md")
PAGE_SRC_URI = "store/images.md"
PAGE_LINK_PREFIX = "../../" + IMAGES_REL + "/"
HOOK = os.path.join(REPO, "hooks", "store_images.py")
MKDOCS = os.path.join(REPO, "mkdocs.yml")
DOCS_PUBLISH = os.path.join(REPO, ".github", "workflows", "docs-publish.yml")
DOCS_TEST = os.path.join(REPO, ".github", "workflows", "docs-test.yml")

# Listing order (STORE-DOCS-001): the screenshot slots, then the icon, then the feature graphic.
SCREENSHOT_SLOTS = ["phoneScreenshots", "sevenInchScreenshots", "tenInchScreenshots"]
SINGLE_IMAGES = ["icon.png", "featureGraphic.png"]
IMAGE_EXTENSIONS = (".png", ".jpg", ".jpeg", ".webp")
IMAGE_LINK = re.compile(r"!\[[^\]]*\]\(([^)\s]+)\)")


def load_hook():
    spec = importlib.util.spec_from_file_location("store_images_hook", HOOK)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def listing_position(name):
    return int(name.split("_", 1)[0])


def expected_listing_order():
    """Every committed store image, relative to the images folder, in listing order."""
    ordered = []
    for slot in SCREENSHOT_SLOTS:
        names = [n for n in os.listdir(os.path.join(IMAGES, slot)) if n.lower().endswith(IMAGE_EXTENSIONS)]
        ordered += [slot + "/" + n for n in sorted(names, key=listing_position)]
    ordered += [n for n in SINGLE_IMAGES if os.path.isfile(os.path.join(IMAGES, n))]
    return ordered


def all_committed_images():
    found = []
    for root, _dirs, files in os.walk(IMAGES):
        for name in files:
            if name.lower().endswith(IMAGE_EXTENSIONS):
                found.append(os.path.relpath(os.path.join(root, name), IMAGES).replace(os.sep, "/"))
    return found


def digest(path):
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


class HookRewriteTests(unittest.TestCase):
    """STORE-DOCS-002: the rewrite moves store image links onto the symlink and nothing else."""

    @classmethod
    def setUpClass(cls):
        cls.hook = load_hook()

    def rewrite(self, markdown, src_uri=PAGE_SRC_URI):
        return self.hook.rewrite_store_image_links(markdown, src_uri)

    def test_store_image_link_is_rewritten_onto_the_symlink(self):
        md = "![Shot](../../fastlane/metadata/android/en-US/images/phoneScreenshots/1_STORE-SHOT-001.png)"
        self.assertEqual(self.rewrite(md), "![Shot](images/phoneScreenshots/1_STORE-SHOT-001.png)")

    def test_rewrite_is_relative_to_the_page_that_links(self):
        md = "![Icon](../fastlane/metadata/android/en-US/images/icon.png)"
        self.assertEqual(self.rewrite(md, "index.md"), "![Icon](store/images/icon.png)")
        md = "![Icon](../../../fastlane/metadata/android/en-US/images/icon.png)"
        self.assertEqual(self.rewrite(md, "specs/world/world.md"), "![Icon](../../store/images/icon.png)")

    def test_unrelated_links_are_untouched(self):
        md = "\n".join([
            "![Coin](../specs/world/images/coin-bone.png)",
            "[Spec](../specs/store-listing.md#store-images-page)",
            "![Raw](https://raw.githubusercontent.com/derekwinters/lucas-doggiehood/main/"
            "fastlane/metadata/android/en-US/images/icon.png)",
            "[Listing](../../fastlane/metadata/android/en-US/title.txt)",
            "Plain text naming fastlane/metadata/android/en-US/images/icon.png.",
        ])
        self.assertEqual(self.rewrite(md), md)

    def test_rewrite_never_changes_the_file_name(self):
        for rel in expected_listing_order():
            with self.subTest(image=rel):
                out = self.rewrite("![x](" + PAGE_LINK_PREFIX + rel + ")")
                target = IMAGE_LINK.search(out).group(1)
                self.assertEqual(target, "images/" + rel)
                self.assertTrue(os.path.isfile(os.path.join(DOCS, "store", target)), target)


class NoCopiesInvariantTests(unittest.TestCase):
    """Invariant: the page shows the committed files, never copies of them."""

    def test_docs_reaches_the_images_through_one_relative_symlink(self):
        self.assertTrue(os.path.islink(SYMLINK), "docs/store/images must be a symlink")
        target = os.readlink(SYMLINK)
        self.assertFalse(os.path.isabs(target), "the symlink must be relative so it works in any checkout")
        self.assertEqual(os.path.realpath(SYMLINK), os.path.realpath(IMAGES))

    def test_no_regular_file_under_docs_is_a_copy_of_a_store_image(self):
        store_digests = {digest(os.path.join(IMAGES, rel)): rel for rel in all_committed_images()}
        copies = []
        for root, _dirs, files in os.walk(DOCS, followlinks=False):
            for name in files:
                path = os.path.join(root, name)
                if os.path.islink(path):
                    continue
                if digest(path) in store_digests:
                    copies.append(os.path.relpath(path, REPO))
        self.assertEqual(copies, [], "store images copied into docs/ instead of reached through the symlink")


class PageTests(unittest.TestCase):
    """STORE-DOCS-001 and 002: every committed image, in listing order, by its real path."""

    @classmethod
    def setUpClass(cls):
        with open(PAGE, encoding="utf-8") as f:
            cls.targets = IMAGE_LINK.findall(f.read())

    def test_every_link_is_the_real_committed_path(self):
        for target in self.targets:
            with self.subTest(target=target):
                self.assertTrue(target.startswith(PAGE_LINK_PREFIX), target)
                resolved = os.path.normpath(os.path.join(DOCS, "store", target))
                self.assertTrue(os.path.isfile(resolved) and not os.path.islink(resolved), target)

    def test_page_shows_every_committed_image_in_listing_order(self):
        shown = [t[len(PAGE_LINK_PREFIX):] for t in self.targets]
        self.assertEqual(sorted(all_committed_images()), sorted(expected_listing_order()),
                         "an image folder the page does not know about was committed")
        self.assertEqual(shown, expected_listing_order())


class SiteWiringTests(unittest.TestCase):
    """The hook is registered, the page is in the nav, and the workflows rebuild on change."""

    @classmethod
    def setUpClass(cls):
        with open(MKDOCS, encoding="utf-8") as f:
            cls.mkdocs = yaml.safe_load(f)

    def test_hook_is_registered(self):
        self.assertIn("hooks/store_images.py", self.mkdocs.get("hooks", []))

    def test_page_is_in_the_store_listing_nav_beside_the_listing_text(self):
        def find(nav, title):
            for item in nav:
                for key, value in item.items():
                    if key == title:
                        return value
                    if isinstance(value, list):
                        found = find(value, title)
                        if found is not None:
                            return found
            return None

        group = find(self.mkdocs["nav"], "Store Listing")
        self.assertIsNotNone(group, "Store Listing nav group missing")
        pages = [list(item.values())[0] for item in group]
        self.assertIn("store/images.md", pages)
        self.assertEqual(pages.index("store/images.md"), pages.index("store/listing.md") + 1)

    def test_docs_publish_rebuilds_on_image_or_hook_change(self):
        with open(DOCS_PUBLISH, encoding="utf-8") as f:
            workflow = yaml.safe_load(f)
        # PyYAML reads the bare `on:` key as boolean True.
        paths = workflow[True]["push"]["paths"]
        self.assertIn(IMAGES_REL + "/**", paths)
        self.assertIn("hooks/store_images.py", paths)

    def test_docs_test_treats_image_or_hook_change_as_docs(self):
        with open(DOCS_TEST, encoding="utf-8") as f:
            text = f.read()
        pattern = re.search(r"grep -qE '([^']+)'", text).group(1)
        for path in [IMAGES_REL + "/phoneScreenshots/1_STORE-SHOT-001.png", IMAGES_REL + "/icon.png",
                     "hooks/store_images.py"]:
            with self.subTest(path=path):
                self.assertRegex(path, pattern)
        self.assertNotRegex("fastlane/metadata/android/en-US/title.txt", pattern)


if __name__ == "__main__":
    unittest.main()
