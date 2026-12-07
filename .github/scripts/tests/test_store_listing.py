"""Unit tests for the store listing compiler and check (docs/specs/store-listing.md, #872).

The Google Play listing text is hand-written in `docs/store/listing.md`: one sentence per line in
the full description, each ending with an HTML comment citing the spec page sections it rests on
(`<!-- specs/quests/economy.md#core-loop -->`). `store_listing.py` compiles it into fastlane's
`title.txt`, `short_description.txt` and `full_description.txt`, joining each run of lines into one
paragraph, and its `--check` mode fails when the text, the specs, Unity's product name and the
committed files are out of step. These tests build small repositories in a temporary directory;
the last one runs the check on this repository itself.
"""

import os
import shutil
import sys
import tempfile
import unittest
from contextlib import redirect_stdout
from io import StringIO

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import store_listing  # noqa: E402

HEADLINE = "<!-- store: headline -->\n\n"
OMIT = "<!-- store: omit -->\n\n"

QUESTS_PAGE = HEADLINE + """# Quest Content

## v1.0 quest types

### 1. Lost something

A dog loses a toy.

```
## Not a heading, it is in a code block
```

## Breeds & personality

## v1.0 category: comfort items
"""

SCOPE_PAGE = HEADLINE + """# Product Scope

## Monetization

No ads.
"""

AUDIO_PAGE = OMIT + """# Audio

## Music
"""

PROJECT_SETTINGS = """%YAML 1.1
PlayerSettings:
  companyName: Somebody
  productName: Doggiehood
  defaultCursor: {fileID: 0}
"""

LISTING = """# Store listing text

Explanation for the reader, ignored by the compiler. <!-- not a claim -->

## Title

Doggiehood

## Short description

Help a neighborhood of dogs with little favors.

## Full description

Dogs lose things. <!-- specs/quests.md#1-lost-something -->
You find them.   <!--specs/quests.md#v10-quest-types, specs/quests.md-->

It is free. <!-- specs/scope.md#monetization -->
"""

COMPILED_FULL = "Dogs lose things. You find them.\n\nIt is free.\n"

TITLE_FILE = "fastlane/metadata/android/en-US/title.txt"
SHORT_FILE = "fastlane/metadata/android/en-US/short_description.txt"
FULL_FILE = "fastlane/metadata/android/en-US/full_description.txt"


class _Repo(unittest.TestCase):
    """A throwaway repository root with specs, a listing, Unity's settings and (optionally)
    compiled files."""

    def setUp(self):
        self.root = tempfile.mkdtemp()
        self.addCleanup(shutil.rmtree, self.root)
        self.write("docs/specs/quests.md", QUESTS_PAGE)
        self.write("docs/specs/scope.md", SCOPE_PAGE)
        self.write("docs/specs/sub/audio.md", AUDIO_PAGE)
        self.write("docs/specs/sub/mockups/page.html", "<html>not a spec page</html>")
        self.write("docs/store/listing.md", LISTING)
        self.write("ProjectSettings/ProjectSettings.asset", PROJECT_SETTINGS)

    def write(self, relative, text):
        path = os.path.join(self.root, relative)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as handle:
            handle.write(text)

    def read(self, relative):
        with open(os.path.join(self.root, relative), encoding="utf-8") as handle:
            return handle.read()

    def problems(self):
        return store_listing.check(self.root)

    def assertProblem(self, *fragments):
        problems = self.problems()
        self.assertTrue(
            any(all(fragment in problem for fragment in fragments) for problem in problems),
            "no problem mentioning all of {0!r} in {1!r}".format(fragments, problems))

    def run_main(self, *args):
        out = StringIO()
        with redirect_stdout(out):
            code = store_listing.main(["--root", self.root] + list(args))
        return code, out.getvalue()


class ParseListingTest(unittest.TestCase):

    def test_reads_the_three_sections(self):
        listing = store_listing.parse_listing(LISTING)
        self.assertEqual("Doggiehood", listing.title)
        self.assertEqual("Help a neighborhood of dogs with little favors.",
                         listing.short_description)

    def test_reads_each_sentence_with_its_citations(self):
        listing = store_listing.parse_listing(LISTING)
        self.assertEqual(
            [("Dogs lose things.", [("specs/quests.md", "1-lost-something")]),
             ("You find them.", [("specs/quests.md", "v10-quest-types"),
                                 ("specs/quests.md", None)]),
             ("It is free.", [("specs/scope.md", "monetization")])],
            [(claim.text, claim.citations) for claim in listing.claims])

    def test_missing_or_out_of_order_or_extra_sections_are_refused(self):
        for broken in (
                LISTING.replace("## Title\n\nDoggiehood\n\n", ""),
                LISTING.replace("## Short description", "## Short blurb"),
                LISTING.replace("## Title", "## Swap").replace("## Short description", "## Title")
                .replace("## Swap", "## Short description"),
                LISTING + "\n## Full description\n\nAgain. <!-- specs/scope.md -->\n"):
            with self.subTest(broken=broken):
                with self.assertRaises(store_listing.ListingError):
                    store_listing.parse_listing(broken)

    def test_the_title_and_short_description_are_one_line_each(self):
        for broken in (LISTING.replace("Doggiehood\n", "Doggie\nhood\n", 1),
                       LISTING.replace("Doggiehood\n", "", 1)):
            with self.subTest(broken=broken):
                with self.assertRaises(store_listing.ListingError):
                    store_listing.parse_listing(broken)

    def test_a_full_description_line_without_a_citation_is_refused(self):
        with self.assertRaises(store_listing.ListingError) as caught:
            store_listing.parse_listing(LISTING + "A claim nobody can trace.\n")
        self.assertIn("A claim nobody can trace.", str(caught.exception))

    def test_a_citation_that_is_not_a_docs_page_is_refused(self):
        for tag in ("<!-- see the quest page -->", "<!-- specs/quests -->", "<!-- -->",
                    "<!-- specs/quests.md#Bad Anchor -->"):
            with self.subTest(tag=tag):
                with self.assertRaises(store_listing.ListingError):
                    store_listing.parse_listing(LISTING + "Something. " + tag + "\n")

    def test_a_comment_in_the_middle_of_a_line_is_refused(self):
        with self.assertRaises(store_listing.ListingError):
            store_listing.parse_listing(
                LISTING + "Some <!-- specs/scope.md --> thing.\n")

    def test_an_empty_full_description_is_refused(self):
        with self.assertRaises(store_listing.ListingError):
            store_listing.parse_listing(LISTING.split("## Full description")[0]
                                        + "## Full description\n\n")


class CompileListingTest(unittest.TestCase):

    def test_compiles_the_three_files_with_comments_stripped(self):
        files = store_listing.compile_listing(store_listing.parse_listing(LISTING))
        self.assertEqual({TITLE_FILE: "Doggiehood\n",
                          SHORT_FILE: "Help a neighborhood of dogs with little favors.\n",
                          FULL_FILE: COMPILED_FULL}, files)

    def test_consecutive_lines_join_into_one_paragraph_and_blank_lines_separate_them(self):
        files = store_listing.compile_listing(store_listing.parse_listing(LISTING))
        self.assertEqual(["Dogs lose things. You find them.", "It is free."],
                         files[FULL_FILE].rstrip("\n").split("\n\n"))

    def test_repeated_and_edge_blank_lines_collapse(self):
        text = LISTING.replace("## Full description\n\n", "## Full description\n\n\n\n") \
            .replace("specs/quests.md-->\n\n", "specs/quests.md-->\n\n\n\n") + "\n\n"
        files = store_listing.compile_listing(store_listing.parse_listing(text))
        self.assertEqual(COMPILED_FULL, files[FULL_FILE])


class AnchorTest(unittest.TestCase):
    # The anchors MkDocs' `toc` extension gives headings, on real Doggiehood heading shapes.

    def test_slug_rule_on_real_headings(self):
        for heading, anchor in (
                ("1. Lost something", "1-lost-something"),
                ("Breeds & personality", "breeds-personality"),
                ("v1.0 quest types", "v10-quest-types"),
                ("v1.0 category: comfort items", "v10-category-comfort-items"),
                ("Crossing a whole intersection ([#673](https://example.com/673))",
                 "crossing-a-whole-intersection-673"),
                ("Line variety: pooled openers/closers, uniform random (\"Model 2\")",
                 "line-variety-pooled-openersclosers-uniform-random-model-2"),
                ("Cost tiers — population-gated (#317)", "cost-tiers-population-gated-317"),
                ("The `StoreShot` table", "the-storeshot-table"),
                ("Caption style — Style B, caption above a tablet",
                 "caption-style-style-b-caption-above-a-tablet")):
            with self.subTest(heading=heading):
                self.assertEqual(anchor, store_listing.slugify(heading))

    def test_page_anchors_include_underlined_headings(self):
        # A line underlined with `===` or `---` is a heading too (Markdown's "setext" form).
        anchors = store_listing.page_anchors(
            "Big title\n=========\n\nSome text.\n\nA section\n---\n\n- item\n\n---\n")
        self.assertEqual({"big-title", "a-section"}, anchors)

    def test_a_hash_with_no_space_after_it_still_starts_a_heading(self):
        # Python-Markdown, unlike CommonMark, needs no space: `#583 removed it` is a heading.
        self.assertEqual({"583-removed-it"}, store_listing.page_anchors("#583 removed it\n"))

    def test_page_anchors_skip_code_blocks_and_number_duplicates(self):
        anchors = store_listing.page_anchors(
            "# Page\n\n## Notes\n\n```\n## Fenced\n```\n\n## Notes\n\n### Notes\n")
        self.assertEqual({"page", "notes", "notes_1", "notes_2"}, anchors)


class MarkerTest(unittest.TestCase):

    def test_reads_the_marker(self):
        self.assertEqual("headline", store_listing.parse_marker(QUESTS_PAGE))
        self.assertEqual("omit", store_listing.parse_marker(AUDIO_PAGE))

    def test_a_page_without_a_marker_line_and_a_blank_line_has_none(self):
        for text in ("# Quests\n\n## Lost\n",
                     "# Quests\n<!-- store: headline -->\n",
                     "<!-- store: maybe -->\n\n# Quests\n",
                     "<!--store:headline-->\n\n# Quests\n",
                     "<!-- store: headline -->\n# Quests\n",
                     "<!-- store: headline -->"):
            with self.subTest(text=text):
                self.assertIsNone(store_listing.parse_marker(text))


class ProductNameTest(unittest.TestCase):

    def test_reads_unitys_product_name(self):
        self.assertEqual("Doggiehood", store_listing.read_product_name(PROJECT_SETTINGS))

    def test_no_product_name_reads_as_none(self):
        self.assertIsNone(store_listing.read_product_name("PlayerSettings:\n  companyName: X\n"))


class CheckTest(_Repo):

    def test_a_consistent_repository_has_no_problems_once_compiled(self):
        self.assertEqual(0, self.run_main()[0])
        self.assertEqual([], self.problems())
        self.assertEqual(COMPILED_FULL, self.read(FULL_FILE))

    def test_a_citation_of_a_missing_page_fails(self):
        self.write("docs/store/listing.md", LISTING + "Trends. <!-- specs/trends.md -->\n")
        self.assertProblem("specs/trends.md")

    def test_a_citation_of_a_missing_heading_anchor_fails(self):
        self.write("docs/store/listing.md",
                   LISTING + "Lost. <!-- specs/quests.md#2-buy-something -->\n")
        self.assertProblem("specs/quests.md#2-buy-something")

    def test_an_anchor_inside_a_code_block_does_not_count(self):
        self.write("docs/store/listing.md",
                   LISTING + "Fenced. <!-- specs/quests.md#not-a-heading-it-is-in-a-code-block -->\n")
        self.assertProblem("not-a-heading-it-is-in-a-code-block")

    def test_a_citation_in_the_short_description_is_checked_too(self):
        self.write("docs/store/listing.md", LISTING.replace(
            "little favors.", "little favors. <!-- specs/nowhere.md -->"))
        self.assertProblem("specs/nowhere.md")

    def test_a_headline_page_with_no_claim_citing_it_fails(self):
        self.write("docs/specs/expansion.md", HEADLINE + "# Expansion\n\n## The loop\n")
        self.assertProblem("docs/specs/expansion.md", "headline")

    def test_an_omitted_page_needs_no_claim(self):
        self.write("docs/specs/future.md", OMIT + "# Future ideas\n")
        self.run_main()
        self.assertEqual([], self.problems())

    def test_a_spec_page_without_a_marker_fails_in_any_folder(self):
        self.write("docs/specs/sub/deeper/settings.md", "# Settings\n")
        self.assertProblem("docs/specs/sub/deeper/settings.md", "marker")

    def test_a_marker_not_followed_by_a_blank_line_fails(self):
        self.write("docs/specs/sub/audio.md", AUDIO_PAGE.replace(OMIT, "<!-- store: omit -->\n"))
        self.assertProblem("docs/specs/sub/audio.md", "blank line")

    def test_a_title_over_30_characters_fails(self):
        long_title = "D" * 31
        self.write("docs/store/listing.md", LISTING.replace("Doggiehood\n", long_title + "\n", 1))
        self.write("ProjectSettings/ProjectSettings.asset",
                   PROJECT_SETTINGS.replace("Doggiehood", long_title))
        self.assertProblem("title.txt", "30")

    def test_a_title_of_exactly_30_characters_passes(self):
        title = "D" * 30
        self.write("docs/store/listing.md", LISTING.replace("Doggiehood\n", title + "\n", 1))
        self.write("ProjectSettings/ProjectSettings.asset",
                   PROJECT_SETTINGS.replace("Doggiehood", title))
        self.run_main()
        self.assertEqual([], self.problems())

    def test_a_short_description_over_80_characters_fails(self):
        self.write("docs/store/listing.md", LISTING.replace(
            "Help a neighborhood of dogs with little favors.", "x" * 81))
        self.assertProblem("short_description.txt", "80")

    def test_a_full_description_over_4000_characters_fails(self):
        self.write("docs/store/listing.md",
                   LISTING + "{0} <!-- specs/scope.md -->\n".format("x" * 4000))
        self.assertProblem("full_description.txt", "4000")

    def test_limits_count_characters_not_bytes(self):
        title = "—" * 30
        self.write("docs/store/listing.md", LISTING.replace("Doggiehood\n", title + "\n", 1))
        self.write("ProjectSettings/ProjectSettings.asset",
                   PROJECT_SETTINGS.replace("Doggiehood", title))
        self.run_main()
        self.assertEqual([], self.problems())

    def test_a_title_that_differs_from_unitys_product_name_fails(self):
        self.write("ProjectSettings/ProjectSettings.asset",
                   PROJECT_SETTINGS.replace("Doggiehood", "Doggie Hood"))
        self.assertProblem("productName", "Doggie Hood")

    def test_a_missing_product_name_fails(self):
        self.write("ProjectSettings/ProjectSettings.asset", "PlayerSettings:\n")
        self.assertProblem("productName")

    def test_a_hand_edited_compiled_file_fails(self):
        self.run_main()
        self.write(SHORT_FILE, "Edited by hand.\n")
        self.assertProblem("short_description.txt")

    def test_a_missing_compiled_file_fails(self):
        self.run_main()
        os.remove(os.path.join(self.root, TITLE_FILE))
        self.assertProblem("title.txt")

    def test_a_listing_edited_without_recompiling_fails(self):
        self.run_main()
        self.write("docs/store/listing.md", LISTING.replace("You find them.", "You help."))
        self.assertProblem("full_description.txt")

    def test_a_missing_listing_fails(self):
        os.remove(os.path.join(self.root, "docs/store/listing.md"))
        self.assertProblem("listing.md")


class MainTest(_Repo):

    def test_check_mode_passes_on_a_compiled_repository(self):
        self.run_main()
        code, out = self.run_main("--check")
        self.assertEqual(0, code)
        self.assertIn("OK", out)

    def test_check_mode_fails_with_workflow_errors_and_writes_nothing(self):
        code, out = self.run_main("--check")
        self.assertEqual(1, code)
        self.assertIn("::error title=Store listing::", out)
        self.assertFalse(os.path.exists(os.path.join(self.root, "fastlane")))

    def test_compiling_refuses_to_write_when_the_listing_is_inconsistent(self):
        self.write("docs/store/listing.md", LISTING + "Trends. <!-- specs/trends.md -->\n")
        code, out = self.run_main()
        self.assertEqual(1, code)
        self.assertIn("specs/trends.md", out)
        self.assertFalse(os.path.exists(os.path.join(self.root, "fastlane")))

    def test_compiling_leaves_other_fastlane_files_alone(self):
        self.write("fastlane/metadata/android/en-US/images/icon.png", "png")
        self.run_main()
        self.assertEqual("png", self.read("fastlane/metadata/android/en-US/images/icon.png"))


class RealRepositoryTest(unittest.TestCase):
    # The check on this repository's own docs, Unity settings and compiled files.

    def test_this_repository_is_in_step(self):
        root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(
            os.path.abspath(__file__)))))
        self.assertEqual([], store_listing.check(root))


if __name__ == "__main__":
    unittest.main()
