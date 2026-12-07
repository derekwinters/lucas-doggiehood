"""Guard test for the Play Console "App content" answers (#875).

Play Console's App content page (privacy policy, ads, app access, target audience, data safety,
content rating and the other declarations) is filled in by hand (#885). The answers are written
down in the "Play Console: App content" section of docs/specs/store-listing.md so they are
reviewed like any other content. These checks fail if a row goes missing, if an answer stops
citing the spec or decision that backs it (the page's invariant), if the Permissions row starts
restating the permission allow-list by hand instead of pointing at it, or if the Data safety
reasoning loses its checked date or its link to Google's guidance. Standard library only; it runs
in the docs-test `gate-tests` job's full discover.
"""

import os
import re
import unittest

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
STORE_LISTING = os.path.join(REPO, "docs", "specs", "store-listing.md")
PRODUCT_SCOPE = os.path.join(REPO, "docs", "specs", "product-scope.md")
DATA_SAFETY_CSV = os.path.join(REPO, "docs", "store", "data-safety.csv")

SECTION = "## Play Console: App content"
INVARIANT = "**Invariant — every App content answer cites the spec or decision that backs it.**"
PRIVACY_URL = "https://derekwinters.github.io/lucas-doggiehood/latest/privacy/"
DATA_SAFETY_HELP = "https://support.google.com/googleplay/android-developer/answer/10787469"
ALLOWLIST = ".github/release-permissions-allowlist.txt"

# Every item on Play Console's App content page, as the first cell of its row.
REQUIRED_ROWS = [
    "Privacy policy",
    "Ads",
    "App access",
    "Target audience and content",
    "Data safety",
    "Content rating",
    "Permissions",
    "Advertising ID",
    "News app",
    "Government app",
    "Financial features",
    "Health features",
    "COVID-19 contact tracing and status",
]

AGE_GROUPS = ["5 and under", "6-8", "9-12", "13-15", "16-17", "18 and over"]


def _read(path):
    with open(path, encoding="utf-8") as handle:
        return handle.read()


def _section(text):
    if SECTION not in text:
        return None
    body = text.split(SECTION, 1)[1]
    return re.split(r"^## ", body, maxsplit=1, flags=re.MULTILINE)[0]


def _rows(section):
    """Table rows as {first cell (bold stripped): whole row}."""
    rows = {}
    for line in section.splitlines():
        if not line.startswith("|") or re.match(r"^\|[-| :]+\|$", line):
            continue
        cells = [cell.strip() for cell in line.strip("|").split("|")]
        rows[cells[0].strip("*").strip()] = line
    return rows


class PlayAppContentTests(unittest.TestCase):

    def setUp(self):
        self.section = _section(_read(STORE_LISTING))
        self.assertIsNotNone(self.section, "docs/specs/store-listing.md has no '{0}' section (#875)".format(SECTION))
        self.rows = _rows(self.section)

    def test_every_app_content_item_has_a_row(self):
        for item in REQUIRED_ROWS:
            self.assertIn(item, self.rows, "the App content table has no '{0}' row".format(item))

    def test_states_the_invariant(self):
        self.assertIn(INVARIANT, self.section)

    def test_every_answer_cites_its_backing_spec_or_decision(self):
        for item, row in self.rows.items():
            if item in ("Item", "Question"):
                continue
            self.assertRegex(row, r"\]\([^)]+\)", "the '{0}' answer cites no spec or issue".format(item))

    def test_privacy_policy_row_gives_the_stable_latest_url(self):
        self.assertIn(PRIVACY_URL, self.rows["Privacy policy"])

    def test_permissions_row_points_at_the_allow_list_and_does_not_restate_it(self):
        row = self.rows["Permissions"]
        self.assertIn(ALLOWLIST, row)
        self.assertIn("product-scope.md#connectivity", row)
        self.assertNotIn("android.permission.", row)
        self.assertNotIn("DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION", row)

    def test_target_audience_row_matches_the_audience_decision(self):
        row = self.rows["Target audience and content"]
        for group in AGE_GROUPS:
            self.assertIn(group, row, "target audience row is missing the '{0}' age group".format(group))
        self.assertIn("product-scope.md#audience", row)
        self.assertIn("Families", row)
        scope = _read(PRODUCT_SCOPE)
        for group in AGE_GROUPS:
            self.assertIn(group, scope, "product-scope Audience no longer lists '{0}'".format(group))

    def test_content_rating_row_expects_everyone_and_pegi_3(self):
        row = self.rows["Content rating"]
        self.assertIn("Everyone", row)
        self.assertIn("PEGI 3", row)
        self.assertIn("Everyone / PEGI 3", _read(PRODUCT_SCOPE))

    def test_data_safety_reasoning_is_dated_and_links_google_guidance(self):
        self.assertIn(DATA_SAFETY_HELP, self.section)
        self.assertRegex(self.section, r"[Cc]hecked(?: on)? \d{4}-\d{2}-\d{2}")
        self.assertIn("user-initiated", self.section)
        self.assertIn("privacy.md#play-data-safety-form", self.rows["Data safety"])

    def test_data_safety_csv_is_committed_or_its_deferral_is_stated(self):
        if os.path.isfile(DATA_SAFETY_CSV):
            return
        self.assertRegex(self.section, r"CSV[^\n]*deferred", "the data safety CSV is neither committed nor deferred")


if __name__ == "__main__":
    unittest.main()
