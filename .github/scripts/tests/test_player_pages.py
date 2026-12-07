"""Guard test for the player-facing pages of the docs site (docs/index.md, docs/support.md, #874).

The store's "website" link lands on the docs site's home page, so that page is written for
players, with a support page beside it; the contributor introduction it used to hold lives at
docs/intro/about-these-docs.md. These checks fail if a page loses a required section, drops out of
the navigation or out of its place ahead of the contributor tabs, references an image that is not
in the repository, publishes an email address before one is supplied (#881), links the Play
listing before it is live, or links a version-numbered docs path instead of mike's `latest`
alias. Standard library only; it runs in the docs-test `gate-tests` job's full discover.
"""

import os
import re
import unittest

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
DOCS = os.path.join(REPO, "docs")
HOME = os.path.join(DOCS, "index.md")
SUPPORT = os.path.join(DOCS, "support.md")
ABOUT = os.path.join(DOCS, "intro", "about-these-docs.md")
MKDOCS = os.path.join(REPO, "mkdocs.yml")
CI_CD = os.path.join(DOCS, "engineering", "ci-cd.md")

STABLE_HOME_URL = "https://derekwinters.github.io/lucas-doggiehood/latest/"
RAW_MAIN_PREFIX = "https://raw.githubusercontent.com/derekwinters/lucas-doggiehood/main/"

HOME_SECTIONS = ["What Doggiehood is", "Screenshots", "Links"]
HOME_LINKS = ["support.md", "privacy.md", "intro/about-these-docs.md"]
SUPPORT_SECTIONS = ["Contact", "Sending a bug report", "FAQ"]
FAQ_QUESTIONS = [
    "Does it need the internet?",
    "Where is my save?",
    "What happens if I uninstall or reinstall?",
    "Does it cost anything?",
]
# The FAQ and bug report answers must point at the spec they restate.
SUPPORT_SPEC_LINKS = [
    "specs/product-scope.md#connectivity",
    "specs/product-scope.md#saved-state",
    "specs/product-scope.md#monetization",
    "specs/ui/settings.md",
    "engineering/bug-reports.md",
    "privacy.md",
]

EMAIL = re.compile(r"[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+\.[A-Za-z0-9.-]+")
VERSIONED_PATH = re.compile(r"lucas-doggiehood/v?\d+\.\d+(\.\d+)?/")
IMAGE = re.compile(r"!\[[^\]]*\]\(([^)\s]+)")


def _read(path):
    with open(path, encoding="utf-8") as handle:
        return handle.read()


def _headings(text):
    return [match.group(1).strip() for match in re.finditer(r"^##\s+(.+?)\s*$", text, re.MULTILINE)]


def _assert_sections_in_order(case, text, sections, page):
    headings = _headings(text)
    positions = []
    for section in sections:
        case.assertIn(section, headings, "{0} lost its '## {1}' section".format(page, section))
        positions.append(headings.index(section))
    case.assertEqual(positions, sorted(positions), "{0}'s sections are out of the planned order".format(page))


def _nav_lines(mkdocs_text):
    return mkdocs_text.split("\nnav:\n", 1)[1].splitlines()


class PlayerHomePageTests(unittest.TestCase):

    def setUp(self):
        self.text = _read(HOME)

    def test_has_the_player_sections_in_order(self):
        _assert_sections_in_order(self, self.text, HOME_SECTIONS, "docs/index.md")

    def test_links_support_privacy_and_the_contributor_docs(self):
        links = self.text.split("## Links", 1)[1]
        for target in HOME_LINKS:
            self.assertIn("(" + target + ")", links, "the home page's Links section does not link " + target)

    def test_every_image_exists_in_the_repository(self):
        images = IMAGE.findall(self.text)
        self.assertTrue(images, "the home page shows no screenshots")
        for src in images:
            if src.startswith(RAW_MAIN_PREFIX):
                path = os.path.join(REPO, src[len(RAW_MAIN_PREFIX):])
            else:
                self.assertNotRegex(src, r"^[a-z]+://", "image {0} is not from this repository".format(src))
                path = os.path.join(DOCS, src)
            self.assertTrue(os.path.isfile(path), "the home page shows {0}, which is not in the repository".format(src))

    def test_no_play_listing_link_until_the_listing_is_live(self):
        self.assertNotIn("play.google.com", self.text)


class SupportPageTests(unittest.TestCase):

    def setUp(self):
        self.assertTrue(os.path.isfile(SUPPORT), "docs/support.md is missing (#874)")
        self.text = _read(SUPPORT)

    def test_has_the_support_sections_in_order(self):
        _assert_sections_in_order(self, self.text, SUPPORT_SECTIONS, "docs/support.md")

    def test_faq_answers_the_planned_questions(self):
        faq = self.text.split("## FAQ", 1)[1]
        for question in FAQ_QUESTIONS:
            self.assertIn(question, faq)

    def test_links_the_specs_its_answers_restate(self):
        for target in SUPPORT_SPEC_LINKS:
            self.assertIn("(" + target, self.text, "docs/support.md does not link " + target)

    def test_bug_report_steps_follow_the_settings_spec(self):
        section = self.text.split("## Sending a bug report", 1)[1].split("\n## ", 1)[0]
        for step in ("Settings", "About", "version", "10 times", "Debug", "Reports", "Share"):
            self.assertIn(step, section, "the bug report steps no longer mention '{0}'".format(step))

    def test_reinstall_answer_promises_no_restore(self):
        faq = self.text.split("What happens if I uninstall or reinstall?", 1)[1].split("\n### ", 1)[0]
        self.assertIn("removes", faq)
        self.assertNotRegex(faq, r"(?i)\bwill (be )?(restore|bring)", "the reinstall answer promises a restore")


class PlayerPagesSharedRulesTests(unittest.TestCase):

    def test_no_email_address_is_published(self):
        for path in (HOME, SUPPORT):
            self.assertIsNone(EMAIL.search(_read(path)), "{0} publishes an email address before #881".format(path))

    def test_never_links_a_version_numbered_docs_path(self):
        for path in (HOME, SUPPORT):
            self.assertNotRegex(_read(path), VERSIONED_PATH)


class ContributorIntroductionTests(unittest.TestCase):

    def test_old_home_text_moved_to_about_these_docs(self):
        self.assertTrue(os.path.isfile(ABOUT), "docs/intro/about-these-docs.md is missing (#874)")
        text = _read(ABOUT)
        self.assertIn("**contract**", text)
        self.assertIn("## Where decisions live", text)


class NavigationTests(unittest.TestCase):

    def setUp(self):
        self.nav = _nav_lines(_read(MKDOCS))

    def _index(self, pattern):
        for number, line in enumerate(self.nav):
            if re.match(pattern, line):
                return number
        self.fail("mkdocs.yml nav has no line matching " + pattern)

    def test_player_tabs_come_first_in_order(self):
        home = self._index(r"^  - Home: index\.md\s*$")
        support = self._index(r"^  - Support: support\.md\s*$")
        privacy = self._index(r"^  - Privacy policy: privacy\.md\s*$")
        introduction = self._index(r"^  - Introduction:\s*$")
        self.assertEqual([home, support, privacy, introduction], sorted([home, support, privacy, introduction]))
        self.assertEqual(home, 0)

    def test_about_these_docs_is_first_under_introduction(self):
        introduction = self._index(r"^  - Introduction:\s*$")
        self.assertRegex(self.nav[introduction + 1], r"^      - About these docs: intro/about-these-docs\.md\s*$")

    def test_ci_cd_records_the_stable_home_url(self):
        self.assertTrue("<" + STABLE_HOME_URL + ">" in _read(CI_CD),
                        "docs/engineering/ci-cd.md does not record {0}".format(STABLE_HOME_URL))


if __name__ == "__main__":
    unittest.main()
