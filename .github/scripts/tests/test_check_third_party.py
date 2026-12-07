"""Unit tests for the third-party licence check (issue #991).

**Invariant — nothing ships in the game unless the manifest says where it came
from and under which licence.** DejaVu Sans and androidx.core shipped without
the notices their licences ask for (#990) because nothing checked. The check
reads `third-party.toml` at the repository root and fails when:

* a shipped binary under `Assets/` (font, model, texture, image, audio, native
  plug-in) matches no `[[component]]` path and no `[[own_work]]` glob;
* a `Packages/manifest.json` dependency or a `build.gradle` `implementation` /
  `api` coordinate matches no `[[component]]` package and no `[[platform]]`
  entry;
* a component's licence is not on `licences.allowed`;
* a component that must ship a licence or NOTICE text names no bundled text,
  or names one that is not committed;
* an `[[own_work]]` entry names no `licence_file`, or names one that is not
  committed (#992: our own work is declared under its own licence);
* `THIRD_PARTY_NOTICES.md` differs from what the manifest generates.

Each test builds a small fixture tree in a temporary directory and points the
script at it with `--root`, the way the other scripts' tests use fixtures.
"""

import io
import os
import re
import sys
import tempfile
import textwrap
import unittest
from contextlib import redirect_stdout

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import check_third_party  # noqa: E402

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(
    os.path.dirname(os.path.abspath(__file__)))))
WORKFLOW = os.path.join(REPO_ROOT, ".github", "workflows", "third-party-lint.yml")

NOTICES = "THIRD_PARTY_NOTICES.md"

ALLOWED = textwrap.dedent("""\
    [licences]
    allowed = ["MIT", "OFL-1.1", "Apache-2.0"]
    """)

PLATFORM = textwrap.dedent("""\
    [[platform]]
    name = "Unity"
    terms = "Unity Terms of Service"
    source = "https://unity.com/legal/terms-of-service"
    packages = ["com.unity.*"]
    """)

OWN_ART = textwrap.dedent("""\
    [[own_work]]
    name = "Art and content"
    description = "Our art"
    licence = "All rights reserved"
    licence_file = "LICENSE-ART"
    paths = ["Assets/Art/**"]
    """)

OWN_CODE = textwrap.dedent("""\
    [[own_work]]
    name = "Code"
    description = "Our code"
    licence = "Apache-2.0"
    licence_file = "LICENSE"
    paths = ["Assets/**/*.cs"]
    """)

FONT_COMPONENT = textwrap.dedent("""\
    [[component]]
    name = "Example Sans"
    author = "Example Foundry"
    copyright = ["Copyright 2020 Example Foundry"]
    source = "https://example.org/fonts"
    version = "1.0"
    licence = "OFL-1.1"
    obligations = ["credit"]
    paths = ["Assets/UI/Fonts/ExampleSans.ttf"]
    """)


def _write(root, relative, text=""):
    path = os.path.join(root, *relative.split("/"))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as handle:
        handle.write(text)
    return path


def _run(root, *args):
    """Run `main` against `root`; return (exit code, printed output)."""
    out = io.StringIO()
    with redirect_stdout(out):
        code = check_third_party.main(["--root", root] + list(args))
    return code, out.getvalue()


class FixtureTree(unittest.TestCase):
    """A temporary repository tree with a manifest and a matching notices file."""

    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.root = self._tmp.name
        self.addCleanup(self._tmp.cleanup)
        _write(self.root, "LICENSE", "Apache License")
        _write(self.root, "LICENSE-ART", "All rights reserved.")

    def manifest(self, *sections):
        _write(self.root, check_third_party.MANIFEST, "\n".join(sections))

    def regenerate(self):
        """Bring THIRD_PARTY_NOTICES.md in step, so a test sees only its own problem."""
        code, out = _run(self.root)
        self.assertEqual(code, 0, out)

    def problems(self):
        return check_third_party.find_problems(
            self.root, check_third_party.load_manifest(self.root))


class ShippedFileTests(FixtureTree):

    def test_an_unlisted_font_under_assets_fails(self):
        self.manifest(ALLOWED, PLATFORM)
        _write(self.root, "Assets/UI/Fonts/ExampleSans.ttf", "font")
        self.regenerate_ignoring_problems()

        code, out = _run(self.root, "--check")

        self.assertEqual(code, 1)
        self.assertIn("Assets/UI/Fonts/ExampleSans.ttf", out)

    def test_a_component_path_accounts_for_the_font(self):
        self.manifest(ALLOWED, PLATFORM, FONT_COMPONENT)
        _write(self.root, "Assets/UI/Fonts/ExampleSans.ttf", "font")
        self.regenerate()

        self.assertEqual(_run(self.root, "--check")[0], 0)

    def test_an_own_work_glob_accounts_for_the_file(self):
        self.manifest(ALLOWED, PLATFORM, OWN_ART)
        _write(self.root, "Assets/Art/Dogs/beagle/exports/beagle.glb", "model")
        _write(self.root, "Assets/Art/Icon/app-icon.png", "image")
        self.regenerate()

        self.assertEqual(_run(self.root, "--check")[0], 0)

    def test_a_single_star_does_not_cross_folders(self):
        self.manifest(ALLOWED, PLATFORM, textwrap.dedent("""\
            [[own_work]]
            description = "Icon only"
            licence_file = "LICENSE-ART"
            paths = ["Assets/Art/*.png"]
            """))
        _write(self.root, "Assets/Art/Icon/app-icon.png", "image")

        self.assertEqual(len(self.problems()), 1)

    def test_meta_and_code_files_are_never_flagged(self):
        self.manifest(ALLOWED, PLATFORM)
        _write(self.root, "Assets/UI/Fonts/ExampleSans.ttf.meta", "guid: x")
        _write(self.root, "Assets/Scripts/Core/Thing.cs", "class Thing {}")
        _write(self.root, "Assets/Scripts/Core/Doggiehood.Core.asmdef", "{}")

        self.assertEqual(self.problems(), [])

    def test_every_shipped_kind_is_checked(self):
        self.manifest(ALLOWED, PLATFORM)
        for extension in check_third_party.SHIPPED_EXTENSIONS:
            _write(self.root, "Assets/Things/thing" + extension, "x")

        flagged = " ".join(self.problems())
        for extension in check_third_party.SHIPPED_EXTENSIONS:
            self.assertIn("Assets/Things/thing" + extension, flagged)

    def regenerate_ignoring_problems(self):
        _write(self.root, NOTICES, check_third_party.render_notices(
            check_third_party.load_manifest(self.root)))


class DependencyTests(FixtureTree):

    def test_an_unlisted_upm_package_fails(self):
        self.manifest(ALLOWED, PLATFORM)
        _write(self.root, "Packages/manifest.json",
               '{"dependencies": {"org.example.tool": "1.0.0"}}')

        problems = self.problems()

        self.assertEqual(len(problems), 1)
        self.assertIn("org.example.tool", problems[0])

    def test_an_unlisted_gradle_implementation_fails(self):
        self.manifest(ALLOWED, PLATFORM)
        _write(self.root, "Assets/Plugins/Android/share.androidlib/build.gradle",
               "dependencies {\n    implementation 'org.example:widgets:2.0'\n}\n")

        problems = self.problems()

        self.assertEqual(len(problems), 1)
        self.assertIn("org.example:widgets", problems[0])

    def test_a_gradle_api_dependency_in_double_quotes_is_checked_too(self):
        self.manifest(ALLOWED, PLATFORM)
        _write(self.root, "Assets/Plugins/Android/x/build.gradle",
               'dependencies {\n    api("org.example:gadgets:3.1")\n}\n')

        self.assertIn("org.example:gadgets", " ".join(self.problems()))

    def test_a_component_package_accounts_for_the_dependency(self):
        self.manifest(ALLOWED, PLATFORM, textwrap.dedent("""\
            [[component]]
            name = "Widgets"
            author = "Example"
            copyright = []
            source = "https://example.org"
            version = "2.0"
            licence = "MIT"
            obligations = ["none"]
            packages = ["org.example:widgets"]
            """))
        _write(self.root, "Assets/Plugins/Android/share.androidlib/build.gradle",
               "dependencies {\n    implementation 'org.example:widgets:2.0'\n}\n")

        self.assertEqual(self.problems(), [])

    def test_unity_packages_pass_through_the_platform_entry(self):
        # The Unity entry is under Unity's own terms, so it never meets the
        # open-licence allow-list.
        self.manifest(ALLOWED, PLATFORM)
        _write(self.root, "Packages/manifest.json", textwrap.dedent("""\
            {"dependencies": {
              "com.unity.ugui": "2.0.0",
              "com.unity.modules.audio": "1.0.0"
            }}"""))

        self.assertEqual(self.problems(), [])


class LicenceTests(FixtureTree):

    def test_a_licence_off_the_allow_list_fails_naming_component_and_licence(self):
        self.manifest(ALLOWED, PLATFORM, FONT_COMPONENT.replace('"OFL-1.1"', '"CC-BY-NC-4.0"'))
        _write(self.root, "Assets/UI/Fonts/ExampleSans.ttf", "font")

        problems = self.problems()

        self.assertEqual(len(problems), 1)
        self.assertIn("Example Sans", problems[0])
        self.assertIn("CC-BY-NC-4.0", problems[0])

    def test_a_licence_text_obligation_needs_its_bundled_text(self):
        self.manifest(ALLOWED, PLATFORM, FONT_COMPONENT.replace(
            'obligations = ["credit"]', 'obligations = ["credit", "licence-text"]'))
        _write(self.root, "Assets/UI/Fonts/ExampleSans.ttf", "font")

        problems = self.problems()

        self.assertEqual(len(problems), 1)
        self.assertIn("Example Sans", problems[0])
        self.assertIn("bundled_notice", problems[0])

    def test_a_bundled_text_that_is_not_committed_fails(self):
        self.manifest(ALLOWED, PLATFORM, FONT_COMPONENT.replace(
            'obligations = ["credit"]',
            'obligations = ["licence-text"]\n'
            'bundled_notice = "Assets/StreamingAssets/ThirdPartyNotices/Example-LICENSE.txt"'))
        _write(self.root, "Assets/UI/Fonts/ExampleSans.ttf", "font")
        self.assertEqual(len(self.problems()), 1)

        _write(self.root, "Assets/StreamingAssets/ThirdPartyNotices/Example-LICENSE.txt", "text")
        self.assertEqual(self.problems(), [])

    def test_an_unknown_obligation_fails(self):
        self.manifest(ALLOWED, PLATFORM, FONT_COMPONENT.replace(
            'obligations = ["credit"]', 'obligations = ["send-a-postcard"]'))
        _write(self.root, "Assets/UI/Fonts/ExampleSans.ttf", "font")

        self.assertIn("send-a-postcard", " ".join(self.problems()))


class OwnWorkLicenceTests(FixtureTree):
    """#992: our own work is declared under its own licence, never left implicit."""

    def test_own_work_without_a_licence_file_fails(self):
        self.manifest(ALLOWED, PLATFORM, OWN_ART.replace('licence_file = "LICENSE-ART"\n', ""))

        problems = self.problems()

        self.assertEqual(len(problems), 1, problems)
        self.assertIn("Art and content", problems[0])
        self.assertIn("licence_file", problems[0])

    def test_own_work_naming_an_uncommitted_licence_file_fails(self):
        os.remove(os.path.join(self.root, "LICENSE-ART"))
        self.manifest(ALLOWED, PLATFORM, OWN_ART)

        problems = self.problems()

        self.assertEqual(len(problems), 1, problems)
        self.assertIn("LICENSE-ART", problems[0])

    def test_own_work_with_a_committed_licence_file_passes(self):
        self.manifest(ALLOWED, PLATFORM, OWN_CODE, OWN_ART)
        self.assertEqual(self.problems(), [])

    def test_the_notices_point_at_each_own_work_licence_file(self):
        self.manifest(ALLOWED, PLATFORM, OWN_CODE, OWN_ART, FONT_COMPONENT)
        text = check_third_party.render_notices(check_third_party.load_manifest(self.root))

        self.assertNotIn("original work", text)
        self.assertIn("- **Code:** `Apache-2.0` — see [`LICENSE`](LICENSE)", text)
        self.assertIn("- **Art and content:** All rights reserved — see [`LICENSE-ART`](LICENSE-ART)", text)
        self.assertLess(text.index("LICENSE-ART"), text.index("## Example Sans"))


class NoticesFileTests(FixtureTree):

    def setUp(self):
        super().setUp()
        self.manifest(ALLOWED, PLATFORM, FONT_COMPONENT)
        _write(self.root, "Assets/UI/Fonts/ExampleSans.ttf", "font")

    def notices(self):
        with open(os.path.join(self.root, NOTICES), encoding="utf-8") as handle:
            return handle.read()

    def test_check_fails_on_a_stale_notices_file_and_writes_nothing(self):
        _write(self.root, NOTICES, "# Hand-edited\n")

        code, out = _run(self.root, "--check")

        self.assertEqual(code, 1)
        self.assertIn(NOTICES, out)
        self.assertEqual(self.notices(), "# Hand-edited\n")

    def test_check_fails_when_the_notices_file_is_missing_and_creates_nothing(self):
        code, _ = _run(self.root, "--check")

        self.assertEqual(code, 1)
        self.assertFalse(os.path.exists(os.path.join(self.root, NOTICES)))

    def test_without_check_the_file_is_regenerated_and_then_passes(self):
        _write(self.root, NOTICES, "# Hand-edited\n")

        self.assertEqual(_run(self.root)[0], 0)
        self.assertEqual(_run(self.root, "--check")[0], 0)
        self.assertIn("## Example Sans", self.notices())
        self.assertIn("Copyright 2020 Example Foundry", self.notices())

    def test_regenerating_still_fails_on_other_problems(self):
        _write(self.root, "Assets/UI/Fonts/Unlisted.otf", "font")

        code, _ = _run(self.root)

        self.assertEqual(code, 1)
        self.assertIn("## Example Sans", self.notices())

    def test_own_work_is_left_out_and_the_platform_is_listed_apart(self):
        self.manifest(ALLOWED, PLATFORM, OWN_ART, FONT_COMPONENT)
        text = check_third_party.render_notices(check_third_party.load_manifest(self.root))

        self.assertNotIn("Our art", text)
        self.assertNotIn("Assets/Art/**", text)
        self.assertIn("Unity Terms of Service", text)
        self.assertLess(text.index("## Example Sans"), text.index("Unity Terms of Service"))


class RepositoryTests(unittest.TestCase):
    """The real tree: seeded manifest, committed notices, and the CI wiring."""

    def test_the_repository_passes_the_check(self):
        code, out = _run(REPO_ROOT, "--check")
        self.assertEqual(code, 0, out)

    def test_the_manifest_records_the_known_third_party_pieces(self):
        manifest = check_third_party.load_manifest(REPO_ROOT)
        components = {c["name"]: c for c in manifest["component"]}
        names = " ".join(components)
        for expected in ("Lilita One", "Nunito", "Baloo 2", "DejaVu Sans",
                         "androidx.core", "glTFast"):
            self.assertIn(expected, names)

        gltfast = next(c for n, c in components.items() if "glTFast" in n)
        self.assertEqual(gltfast["licence"], "Apache-2.0")
        self.assertEqual(gltfast["packages"], ["com.unity.cloud.gltfast"])

    def test_our_own_code_and_art_are_declared_under_their_licences(self):
        manifest = check_third_party.load_manifest(REPO_ROOT)
        declared = {e["licence_file"]: e["licence"] for e in manifest["own_work"]}
        self.assertEqual(declared, {"LICENSE": "Apache-2.0",
                                    "LICENSE-ART": "All rights reserved"})

    def test_the_allow_list_is_the_approved_open_licences(self):
        allowed = check_third_party.load_manifest(REPO_ROOT)["licences"]["allowed"]
        self.assertEqual(sorted(allowed), sorted([
            "CC0-1.0", "MIT", "BSD-2-Clause", "BSD-3-Clause", "Apache-2.0",
            "OFL-1.1", "Bitstream-Vera"]))

    def test_the_workflow_unit_tests_the_script_then_runs_the_check(self):
        with open(WORKFLOW, encoding="utf-8") as handle:
            workflow = handle.read()

        unit = workflow.index('-p "test_check_third_party.py"')
        check = workflow.index("python3 .github/scripts/check_third_party.py --check")
        self.assertLess(unit, check)
        self.assertNotIn("pip install", workflow)
        for path in ("Assets/**", "Packages/manifest.json", "third-party.toml",
                     "THIRD_PARTY_NOTICES.md", ".github/scripts/check_third_party.py",
                     ".github/workflows/third-party-lint.yml"):
            self.assertEqual(len(re.findall(re.escape('"' + path + '"'), workflow)), 2,
                             "{0} must trigger both pull_request and push".format(path))


if __name__ == "__main__":
    unittest.main()
