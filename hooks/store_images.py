"""MkDocs hook: show the committed Play store images on the docs site (#988, STORE-DOCS-002).

`docs/store/images.md` links each store image by its real committed path,
`../../fastlane/metadata/android/en-US/images/...`, so the page renders on github.com. MkDocs only
serves files inside `docs/`, so this hook rewrites those links onto `docs/store/images`, a committed
relative symlink to the same folder. Nothing is copied or generated: the site shows the committed
files themselves. Only Markdown link targets that resolve into the images folder change, and only
their folder part; the file name is never touched.

Specified in docs/specs/store-listing.md#store-images-page; tested by
.github/scripts/tests/test_store_images_page.py.
"""

import posixpath
import re

# Paths relative to the repository root.
DOCS_DIR = "docs"
IMAGES_DIR = "fastlane/metadata/android/en-US/images"
# The committed symlink inside the docs folder that points at IMAGES_DIR.
SYMLINK_DIR = DOCS_DIR + "/store/images"

# The target of a Markdown link or image: `](target)` or `](target "title")`.
LINK_TARGET = re.compile(r"(\]\()([^)\s]+)")
URL_SCHEME = re.compile(r"^[a-zA-Z][a-zA-Z0-9+.-]*:")


def _rewrite_target(target, page_dir):
    if URL_SCHEME.match(target) or target.startswith(("/", "#")):
        return target
    resolved = posixpath.normpath(posixpath.join(page_dir, target))
    prefix = IMAGES_DIR + "/"
    if not resolved.startswith(prefix):
        return target
    return posixpath.relpath(SYMLINK_DIR + "/" + resolved[len(prefix):], page_dir)


def rewrite_store_image_links(markdown, page_src_uri):
    """Rewrite links into the store images folder onto the docs symlink.

    `page_src_uri` is the page's path inside the docs folder, as MkDocs gives it (`store/images.md`).
    """
    page_dir = posixpath.join(DOCS_DIR, posixpath.dirname(page_src_uri))
    return LINK_TARGET.sub(lambda m: m.group(1) + _rewrite_target(m.group(2), page_dir), markdown)


def on_page_markdown(markdown, page, config, files):  # noqa: ARG001 - MkDocs hook signature
    return rewrite_store_image_links(markdown, page.file.src_uri)
