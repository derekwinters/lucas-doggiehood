"""Guard test for the player-facing privacy policy (docs/privacy.md, #873).

Google Play links to the policy, and Doggiehood is a family app under Play's Families policy
(#858), so the page has to stay complete. These checks fail if a later edit drops one of the
required sections (in particular the bug report section or the Play data safety answers), loses
the effective date, takes the page out of the docs navigation, or points the public URL at a
version-numbered docs path instead of mike's `latest` alias. Standard library only; it runs in
the docs-test `gate-tests` job's full discover.
"""

import os
import re
import unittest

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
POLICY = os.path.join(REPO, "docs", "privacy.md")
MKDOCS = os.path.join(REPO, "mkdocs.yml")
PRODUCT_SCOPE = os.path.join(REPO, "docs", "specs", "product-scope.md")
CI_CD = os.path.join(REPO, "docs", "engineering", "ci-cd.md")

STABLE_URL = "https://derekwinters.github.io/lucas-doggiehood/latest/privacy/"

# The approved plan's sections, in order (#873).
REQUIRED_SECTIONS = [
    "What the game stores, and where",
    "What the game does not do",
    "Bug reports",
    "Permissions",
    "Device backup",
    "Deleting your data",
    "Children",
    "Changes to this policy",
    "Contact",
    "Play data safety form",
]


def _read(path):
    with open(path, encoding="utf-8") as handle:
        return handle.read()


def _headings(text):
    return [match.group(1).strip() for match in re.finditer(r"^##\s+(.+?)\s*$", text, re.MULTILINE)]


class PrivacyPolicyPageTests(unittest.TestCase):

    def setUp(self):
        self.assertTrue(os.path.isfile(POLICY), "docs/privacy.md is missing (#873)")
        self.text = _read(POLICY)

    def test_every_required_section_is_present_in_order(self):
        headings = _headings(self.text)
        positions = []
        for section in REQUIRED_SECTIONS:
            self.assertIn(section, headings, "docs/privacy.md lost its '## {0}' section".format(section))
            positions.append(headings.index(section))
        self.assertEqual(positions, sorted(positions), "the policy's sections are out of the planned order")

    def test_has_an_effective_date(self):
        self.assertRegex(self.text, r"\*\*Effective date:\*\*\s+\d{4}-\d{2}-\d{2}")

    def test_states_the_stable_latest_url(self):
        self.assertIn(STABLE_URL, self.text)

    def test_never_links_a_version_numbered_docs_path(self):
        self.assertNotRegex(self.text, r"lucas-doggiehood/v?\d+\.\d+(\.\d+)?/")

    def test_data_safety_section_has_a_table_and_its_assumption(self):
        section = self.text.split("## Play data safety form", 1)[1]
        self.assertRegex(section, r"\n\|.+\|\n\|[-| :]+\|\n", "the data safety answers table is missing")
        self.assertIn("**Assumption to confirm", section)

    def test_bug_report_section_says_what_a_report_holds(self):
        section = self.text.split("## Bug reports", 1)[1].split("\n## ", 1)[0]
        for item in ("save", "device model", "Android version", "screen size", "app version", "log"):
            self.assertIn(item, section, "the bug report section no longer mentions '{0}'".format(item))


class PrivacyPolicyWiringTests(unittest.TestCase):

    def test_page_is_in_the_mkdocs_nav(self):
        self.assertRegex(_read(MKDOCS), r"(?m)^\s+- Privacy policy: privacy\.md\s*$")

    def test_product_scope_links_the_policy_and_carries_the_invariant(self):
        scope = _read(PRODUCT_SCOPE)
        self.assertIn("../privacy.md", scope)
        self.assertIn("**Invariant — the policy states only what the game does.**", scope)

    def test_ci_cd_records_the_stable_url(self):
        self.assertTrue(STABLE_URL in _read(CI_CD), "docs/engineering/ci-cd.md does not record {0}".format(STABLE_URL))


if __name__ == "__main__":
    unittest.main()
