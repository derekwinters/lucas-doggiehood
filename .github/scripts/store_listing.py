#!/usr/bin/env python3
"""Store listing: compile the Google Play listing text and check it against the specs.

Why this exists. The Play listing promises what the game does, and the specs (`docs/specs/`) say
what it does. The listing is hand-written once, in `docs/store/listing.md`, one sentence per line,
each sentence ending with the spec page sections it rests on. This script turns it into fastlane's
text files and fails when the listing, the specs, the game's name and the committed files have
drifted apart (docs/specs/store-listing.md, "Listing text", #872). Adapted from Simple Stretch's
script of the same name: Doggiehood's specs have no requirement IDs, so a sentence cites a spec
page and heading anchor instead, and the sentences of the full description join into paragraphs.

What it does.

- Without `--check` it compiles `docs/store/listing.md` into
  `fastlane/metadata/android/en-US/title.txt`, `short_description.txt` and
  `full_description.txt`, with the citation comments stripped. It writes nothing when any check
  other than the comparison with the committed files fails. Run it after editing the listing and
  commit the three files with it.
- With `--check` (CI) it writes nothing and fails when:
  - a citation names a page under `docs/` that does not exist, or an anchor that no heading on
    that page produces (MkDocs' `toc` slug rule);
  - a spec page (every `docs/specs/**/*.md`) does not start with the marker line
    `<!-- store: headline -->` or `<!-- store: omit -->` followed by a blank line;
  - a `headline` spec page has no sentence citing it;
  - a compiled file is over Google Play's limit (title 30, short description 80, full
    description 4,000 characters);
  - the title differs from Unity's `productName` in `ProjectSettings/ProjectSettings.asset`, the
    name shown under the game's icon;
  - a committed file is missing or differs from what this script would write.

The listing's format. Three `##` sections, exactly these and in this order: `## Title`,
`## Short description`, `## Full description`. Anything before `## Title` is the page's own
explanation and is not compiled. The title and the short description are one line each and may
carry a citation. Every non-blank line of the full description is one sentence (or a few short
ones making one claim) followed by one comment at the very end of the line,
`<!-- specs/page.md#anchor, specs/other.md -->`: paths relative to `docs/`, each with an optional
heading anchor. Consecutive lines join with one space into a paragraph; a blank line starts a new
paragraph, and repeated blank lines collapse into one. Each compiled file ends with one newline,
which the limits do not count.

The decisions are pure functions (`parse_listing`, `compile_listing`, `slugify`, `page_anchors`,
`parse_marker`, `read_product_name`) so they unit-test without a repository; `check` and `main`
wire them to the files. Standard library only.
"""

import argparse
import glob
import html
import os
import re
import sys
import unicodedata
from collections import namedtuple

LISTING_PATH = "docs/store/listing.md"
DOCS_DIR = "docs"
SPEC_DIR = "docs/specs"
PROJECT_SETTINGS = "ProjectSettings/ProjectSettings.asset"
OUTPUT_DIR = "fastlane/metadata/android/en-US"
TITLE_FILE = OUTPUT_DIR + "/title.txt"
SHORT_FILE = OUTPUT_DIR + "/short_description.txt"
FULL_FILE = OUTPUT_DIR + "/full_description.txt"

# Google Play's limits, in characters.
LIMITS = {TITLE_FILE: 30, SHORT_FILE: 80, FULL_FILE: 4000}

SECTIONS = ("Title", "Short description", "Full description")
MARKERS = ("headline", "omit")

_TITLE = "Store listing"
_REGENERATE = "run `python3 .github/scripts/store_listing.py` and commit the result"

_MARKER_LINE = re.compile(r"^<!-- store: ({0}) -->$".format("|".join(MARKERS)))
_COMMENT_AT_END = re.compile(r"^(.*?)\s*<!--(.*?)-->\s*$")
# A citation: a Markdown page path under docs/, then an optional MkDocs heading anchor.
_CITATION = re.compile(r"^([A-Za-z0-9_./-]+\.md)(?:#([a-z0-9_-]+))?$")
_SECTION = re.compile(r"^## (.*?)\s*$")
# Python-Markdown's hash heading needs no space after the `#`s (`#583 removed` is a heading).
_HEADING = re.compile(r"^(#{1,6})(.*?)#*\s*$")
# Its underlined ("setext") heading: a block's first line, underlined with `=` or `-`.
_UNDERLINE = re.compile(r"^[=-]+[ ]*$")
_FENCE = re.compile(r"^\s*(```|~~~)")
_PRODUCT_NAME = re.compile(r"^\s*productName:\s*(.*?)\s*$", re.MULTILINE)

Claim = namedtuple("Claim", "line text citations")
Listing = namedtuple("Listing", "title short_description claims paragraphs")


class ListingError(Exception):
    """The listing cannot be read in the format this script compiles."""


# --- Pure decisions ---------------------------------------------------------


def _split_citations(line, number, required):
    """(text, citations) for one listing line, each citation a (page, anchor-or-None) pair.
    Raises `ListingError` on a malformed comment, a stray comment, or (when `required`) a line
    with no citation."""
    match = _COMMENT_AT_END.match(line)
    if match is None:
        if "<!--" in line or "-->" in line:
            raise ListingError(
                "{0} line {1}: a citation must be one `<!-- page.md#anchor -->` comment at the "
                "end of the line: {2!r}".format(LISTING_PATH, number, line))
        if required:
            raise ListingError(
                "{0} line {1}: every full description line is a claim and must end with the "
                "spec sections it rests on, as `<!-- specs/page.md#anchor -->`: {2!r}".format(
                    LISTING_PATH, number, line))
        return line.strip(), []
    text, inside = match.group(1).strip(), match.group(2)
    parts = [part.strip() for part in inside.split(",")]
    matches = [_CITATION.match(part) for part in parts]
    if "<!--" in text or "-->" in text or not all(matches):
        raise ListingError(
            "{0} line {1}: a citation must be one comment at the end of the line, holding only "
            "`page.md` or `page.md#anchor` paths under docs/, comma-separated: {2!r}".format(
                LISTING_PATH, number, line))
    if not text:
        raise ListingError("{0} line {1}: a citation with no claim before it".format(
            LISTING_PATH, number))
    return text, [(found.group(1), found.group(2)) for found in matches]


def parse_listing(text):
    """The `Listing` in `docs/store/listing.md`'s text. Raises `ListingError` unless it has
    exactly the three sections in order, a one-line title and short description, and a citation
    at the end of every full description line."""
    sections = {}
    order = []
    current = None
    for number, line in enumerate(text.splitlines(), start=1):
        heading = _SECTION.match(line)
        if heading:
            name = heading.group(1)
            if name not in SECTIONS:
                raise ListingError("{0} line {1}: unexpected section {2!r}; the sections are "
                                   "{3}".format(LISTING_PATH, number, line,
                                                ", ".join("## " + s for s in SECTIONS)))
            if name in sections:
                raise ListingError("{0} line {1}: section {2!r} appears twice".format(
                    LISTING_PATH, number, line))
            sections[name] = []
            order.append(name)
            current = name
        elif current is not None:
            sections[current].append((number, line))
    if tuple(order) != SECTIONS:
        raise ListingError("{0}: expected the sections {1} in that order, found {2}".format(
            LISTING_PATH, ", ".join("## " + s for s in SECTIONS),
            ", ".join("## " + s for s in order) or "none"))

    claims = []

    def one_line(name):
        lines = [(number, line) for number, line in sections[name] if line.strip()]
        if len(lines) != 1:
            raise ListingError("{0}: `## {1}` must hold exactly one line, found {2}".format(
                LISTING_PATH, name, len(lines)))
        number, line = lines[0]
        text_part, citations = _split_citations(line, number, required=False)
        if citations:
            claims.append(Claim(number, text_part, citations))
        return text_part

    title = one_line("Title")
    short = one_line("Short description")

    paragraphs = [[]]
    for number, line in sections["Full description"]:
        if not line.strip():
            if paragraphs[-1]:
                paragraphs.append([])
            continue
        text_part, citations = _split_citations(line, number, required=True)
        claims.append(Claim(number, text_part, citations))
        paragraphs[-1].append(text_part)
    paragraphs = [" ".join(sentences) for sentences in paragraphs if sentences]
    if not paragraphs:
        raise ListingError("{0}: `## Full description` is empty".format(LISTING_PATH))
    return Listing(title, short, claims, paragraphs)


def compile_listing(listing):
    """{repository-relative path: content} of the three fastlane files."""
    return {
        TITLE_FILE: listing.title + "\n",
        SHORT_FILE: listing.short_description + "\n",
        FULL_FILE: "\n\n".join(listing.paragraphs) + "\n",
    }


def _heading_text(markdown):
    """The plain text Markdown renders a heading's inline content to."""
    text = re.sub(r"!\[[^\]]*\]\([^)]*\)", "", markdown)          # images
    text = re.sub(r"\[([^\]]*)\]\([^)]*\)", r"\1", text)           # links keep their text
    code = []

    def stash(match):
        code.append(match.group(2))
        return "\x00{0}\x00".format(len(code) - 1)

    text = re.sub(r"(`+)(.+?)\1", stash, text)                     # code spans keep their text
    text = re.sub(r"<[^>]+>", "", text)                             # inline HTML tags
    text = re.sub(r"(\*{1,3})(.+?)\1", r"\2", text)                 # *, **, *** emphasis
    text = re.sub(r"(?<!\w)(_{1,3})(.+?)\1(?!\w)", r"\2", text)    # _, __, ___ emphasis
    text = re.sub(r"\x00(\d+)\x00", lambda match: code[int(match.group(1))], text)
    return html.unescape(text)


def slugify(heading):
    """The anchor MkDocs' `toc` extension (Python-Markdown's default slugify) gives a heading
    whose Markdown text is `heading`."""
    value = unicodedata.normalize("NFKD", _heading_text(heading))
    value = value.encode("ascii", "ignore").decode("ascii")
    value = re.sub(r"[^\w\s-]", "", value).strip().lower()
    return re.sub(r"[-\s]+", "-", value)


def page_anchors(text):
    """Every heading anchor on a Markdown page, outside fenced code, with `toc`'s `_1`, `_2`
    suffixes on repeats."""
    anchors = set()

    def add(heading):
        anchor = slugify(heading.strip())
        unique, count = anchor, 0
        while unique in anchors:
            count += 1
            unique = "{0}_{1}".format(anchor, count)
        anchors.add(unique)

    fenced = None
    before = ""     # the line before the previous one, outside fences
    previous = ""   # the previous line, outside fences; "" after a heading or a fence
    for line in text.splitlines():
        fence = _FENCE.match(line)
        if fence:
            if fenced is None:
                fenced = fence.group(1)
            elif fence.group(1) == fenced:
                fenced = None
            before, previous = "", ""
            continue
        if fenced is not None:
            continue
        heading = _HEADING.match(line)
        if heading and heading.group(2).strip():
            add(heading.group(2))
            before, previous = "", ""
            continue
        if _UNDERLINE.match(line) and previous.strip() and not before.strip():
            add(previous)
            before, previous = "", ""
            continue
        before, previous = previous, line
    return anchors


def parse_marker(text):
    """A spec page's store marker, or None without a valid one on the first line followed by a
    blank line."""
    lines = text.splitlines()
    if len(lines) >= 2 and not lines[1].strip():
        match = _MARKER_LINE.match(lines[0])
        if match:
            return match.group(1)
    return None


def read_product_name(project_settings):
    """Unity's `productName` from ProjectSettings.asset's text, or None."""
    match = _PRODUCT_NAME.search(project_settings)
    return match.group(1) if match else None


def limit_problems(files):
    """One problem per compiled file over Google Play's character limit."""
    problems = []
    for path, limit in sorted(LIMITS.items()):
        length = len(files[path].rstrip("\n"))
        if length > limit:
            problems.append("{0} would be {1} characters; Google Play allows at most {2}".format(
                path, length, limit))
    return problems


def title_problems(title, product_name):
    """A problem when the listing title is not Unity's product name."""
    if product_name is None:
        return ["{0} has no `productName`; the listing title must equal it".format(
            PROJECT_SETTINGS)]
    if title != product_name:
        return ["the listing title {0!r} differs from Unity's productName {1!r} in {2}; the "
                "store name and the name under the icon must be the same".format(
                    title, product_name, PROJECT_SETTINGS)]
    return []


def citation_problems(pages, claims):
    """Problems with the claims' citations, given {docs-relative path: page text}."""
    problems = []
    anchors = {}
    for claim in claims:
        for page, anchor in claim.citations:
            cited = page + ("#" + anchor if anchor else "")
            if page not in pages:
                problems.append("{0} line {1} cites {2}, but docs/{3} does not exist".format(
                    LISTING_PATH, claim.line, cited, page))
                continue
            if anchor is None:
                continue
            if page not in anchors:
                anchors[page] = page_anchors(pages[page])
            if anchor not in anchors[page]:
                problems.append("{0} line {1} cites {2}, but no heading on docs/{3} has the "
                                "anchor #{4}".format(LISTING_PATH, claim.line, cited, page,
                                                     anchor))
    return problems


def spec_problems(pages, claims):
    """Problems between the spec pages' markers ({docs-relative path: text}, `specs/` only) and
    the listing's claims."""
    problems = []
    cited = {page for claim in claims for page, _ in claim.citations}
    for page, text in sorted(pages.items()):
        marker = parse_marker(text)
        if marker is None:
            problems.append(
                "docs/{0} has no store marker: its first line must be "
                "`<!-- store: headline -->` or `<!-- store: omit -->`, followed by a blank "
                "line".format(page))
        elif marker == "headline" and page not in cited:
            problems.append(
                "docs/{0} is a headline page, but no claim in {1} cites it".format(
                    page, LISTING_PATH))
    return problems


# --- Wiring -----------------------------------------------------------------


def _read(path):
    with open(path, encoding="utf-8") as handle:
        return handle.read()


def _docs_pages(root):
    """{docs-relative path: text} of every Markdown page under docs/."""
    base = os.path.join(root, DOCS_DIR)
    pages = {}
    for path in sorted(glob.glob(os.path.join(base, "**", "*.md"), recursive=True)):
        pages[os.path.relpath(path, base).replace(os.sep, "/")] = _read(path)
    return pages


def _compile(root):
    """(files, problems): the compiled files (None when the listing cannot be read) and every
    problem other than a difference from the committed files."""
    path = os.path.join(root, LISTING_PATH)
    if not os.path.isfile(path):
        return None, ["{0} is missing".format(LISTING_PATH)]
    try:
        listing = parse_listing(_read(path))
    except ListingError as exc:
        return None, [str(exc)]
    files = compile_listing(listing)
    pages = _docs_pages(root)
    specs = {page: text for page, text in pages.items() if page.startswith("specs/")}
    settings = os.path.join(root, PROJECT_SETTINGS)
    product_name = read_product_name(_read(settings)) if os.path.isfile(settings) else None
    return files, (citation_problems(pages, listing.claims)
                   + spec_problems(specs, listing.claims)
                   + limit_problems(files)
                   + title_problems(listing.title, product_name))


def check(root):
    """Every problem with the repository at `root`, as messages; empty when it is in step."""
    files, problems = _compile(root)
    if files is None:
        return problems
    for path, content in sorted(files.items()):
        full = os.path.join(root, path)
        if not os.path.isfile(full):
            problems.append("{0} is missing; {1}".format(path, _REGENERATE))
        elif _read(full) != content:
            problems.append("{0} differs from what {1} compiles to; {2}".format(
                path, LISTING_PATH, _REGENERATE))
    return problems


def write(root):
    """Compiles and writes the three files; returns the problems that stopped it, if any."""
    files, problems = _compile(root)
    if problems:
        return problems
    for path, content in sorted(files.items()):
        full = os.path.join(root, path)
        os.makedirs(os.path.dirname(full), exist_ok=True)
        with open(full, "w", encoding="utf-8", newline="\n") as handle:
            handle.write(content)
    return []


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--check", action="store_true",
                        help="write nothing; fail when the listing, the specs, Unity's product "
                             "name and the committed files are not in step (what CI runs)")
    parser.add_argument("--root", default=os.getcwd(),
                        help="the repository root (default: the current directory)")
    args = parser.parse_args(argv)

    problems = check(args.root) if args.check else write(args.root)
    for problem in problems:
        print("::error title={0}::{1}".format(_TITLE, problem))
    if problems:
        return 1
    if args.check:
        print("OK: {0}, {1}/ and {2} are in step.".format(LISTING_PATH, SPEC_DIR, OUTPUT_DIR))
    else:
        print("Wrote {0}.".format(", ".join(sorted(LIMITS))))
    return 0


if __name__ == "__main__":
    sys.exit(main())
