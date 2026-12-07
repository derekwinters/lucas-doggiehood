"""Guard test for crash and ANR reporting (#876).

Doggiehood never makes a network call (docs/specs/product-scope.md -> Connectivity), so crash
and ANR visibility for store builds comes only from Play Console Android vitals, which the
operating system collects. These checks fail if:

- docs/engineering/bug-reports.md loses its "Crashes and ANRs from store builds" section, the
  invariant that no crash-reporting SDK is ever added, or the native debug symbols guidance;
- the product scope's Connectivity section stops pointing at that answer;
- a known crash-reporting SDK shows up in the Unity package manifest or in an Android plug-in's
  Gradle build (the invariant itself).

Standard library only; it runs in the docs-test `gate-tests` job's full discover.
"""

import os
import re
import unittest

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
BUG_REPORTS = os.path.join(REPO, "docs", "engineering", "bug-reports.md")
PRODUCT_SCOPE = os.path.join(REPO, "docs", "specs", "product-scope.md")
PACKAGES_MANIFEST = os.path.join(REPO, "Packages", "manifest.json")
ANDROID_PLUGINS = os.path.join(REPO, "Assets", "Plugins", "Android")

SECTION = "Crashes and ANRs from store builds (#876)"
SECTION_ANCHOR = "bug-reports.md#crashes-and-anrs-from-store-builds-876"
INVARIANT = "**Invariant — no crash-reporting SDK is ever added.**"

# Package and artifact names of crash-reporting SDKs. Each one uploads from inside the app.
CRASH_SDK_MARKERS = [
    "crashlytics",
    "sentry",
    "bugsnag",
    "backtrace",
    "embrace",
    "instabug",
    "appcenter",
    "acra",
    "com.unity.services.cloud-diagnostics",
    "com.unity.services.diagnostics",
]


def _read(path):
    with open(path, encoding="utf-8") as handle:
        return handle.read()


def _section(text, heading):
    match = re.search(r"^## " + re.escape(heading) + r"\s*$(.*?)(?=^## |\Z)", text, re.MULTILINE | re.DOTALL)
    return match.group(1) if match else None


class CrashReportingDocsTests(unittest.TestCase):

    def setUp(self):
        self.text = _read(BUG_REPORTS)
        self.section = _section(self.text, SECTION)

    def test_section_exists(self):
        self.assertIsNotNone(self.section, "bug-reports.md lost its '## {0}' section".format(SECTION))

    def test_section_names_vitals_and_share_bug_report(self):
        self.assertIsNotNone(self.section)
        self.assertIn("Android vitals", self.section)
        self.assertIn("Share bug report", self.section)

    def test_section_carries_the_invariant(self):
        self.assertIsNotNone(self.section)
        self.assertIn(INVARIANT, self.section)

    def test_section_documents_native_debug_symbols(self):
        self.assertIsNotNone(self.section)
        self.assertIn("IL2CPP", self.section)
        self.assertIn("symbols", self.section)
        self.assertIn("#884", self.section)
        self.assertIn("#877", self.section)

    def test_covers_line_mentions_876(self):
        covers = next((line for line in self.text.splitlines() if line.startswith("*Covers:")), "")
        self.assertIn("#876", covers)


class ProductScopeLinkTests(unittest.TestCase):

    def test_connectivity_links_to_vitals_answer_with_change_note(self):
        connectivity = _section(_read(PRODUCT_SCOPE), "Connectivity")
        self.assertIsNotNone(connectivity)
        self.assertIn(SECTION_ANCHOR, connectivity)
        self.assertIn("> **How the spec is changing (#876).**", connectivity)


class NoCrashReportingSdkTests(unittest.TestCase):

    def _assert_clean(self, path, text):
        lowered = text.lower()
        for marker in CRASH_SDK_MARKERS:
            self.assertNotRegex(
                lowered, r"\b" + re.escape(marker) + r"\b",
                "{0} references crash-reporting SDK '{1}' (#876)".format(os.path.relpath(path, REPO), marker))

    def test_package_manifest_has_no_crash_sdk(self):
        self._assert_clean(PACKAGES_MANIFEST, _read(PACKAGES_MANIFEST))

    def test_android_plugins_have_no_crash_sdk(self):
        for root, _dirs, files in os.walk(ANDROID_PLUGINS):
            for name in files:
                path = os.path.join(root, name)
                self._assert_clean(path, name)
                if name.endswith((".gradle", ".kts", ".xml")):
                    self._assert_clean(path, _read(path))


if __name__ == "__main__":
    unittest.main()
