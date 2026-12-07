#!/usr/bin/env python3
"""Third-party licence check: everything the game ships is accounted for (#991).

**Why this exists.** DejaVu Sans and androidx.core shipped without the notices
their licences ask for (#990), and nothing noticed, because nothing checked.

**The invariant this enforces.** *Nothing ships in the game unless the manifest
says where it came from and under which licence.* The manifest is
`third-party.toml` at the repository root. This script fails when:

* a shipped binary under `Assets/` (font, model, texture, image, audio file,
  native plug-in) matches no `[[component]]` path and no `[[own_work]]` glob;
* a dependency in `Packages/manifest.json`, or an `implementation`/`api`
  coordinate in any `Assets/Plugins/**/build.gradle`, matches no
  `[[component]]` package and no `[[platform]]` entry;
* a component's SPDX `licence` is not in `licences.allowed` (the `[[platform]]`
  entry for Unity is under Unity's own terms and never meets the allow-list);
* a component whose obligations include shipping a licence or NOTICE text
  names no `bundled_notice`, or names one that is not committed;
* `THIRD_PARTY_NOTICES.md` differs from what the manifest generates.

`--check` writes nothing. Without it the script regenerates
`THIRD_PARTY_NOTICES.md` (the file to commit) and still reports every other
problem. Standard library only (`tomllib`, Python 3.11+).
"""

import argparse
import glob
import json
import os
import re
import sys
import tomllib

MANIFEST = "third-party.toml"
NOTICES = "THIRD_PARTY_NOTICES.md"
PACKAGES_MANIFEST = "Packages/manifest.json"
GRADLE_GLOB = "Assets/Plugins/**/build.gradle"

# What counts as a shipped binary under Assets/. `.meta` files, code and Unity
# text assets are never checked: they are ours by construction.
SHIPPED_EXTENSIONS = (
    ".ttf", ".otf",
    ".glb", ".gltf", ".bin", ".fbx", ".obj",
    ".png", ".jpg", ".jpeg", ".tga", ".psd", ".exr",
    ".wav", ".ogg", ".mp3",
    ".aar", ".jar", ".so",
)

# The obligations an entry may name, and how the notices file states each.
OBLIGATIONS = {
    "credit": "credit the authors (this file)",
    "licence-text": "ship the licence text with every copy",
    "notice-file": "ship the NOTICE file with every copy",
    "none": "none",
}
# Obligations met by a text bundled inside the game.
BUNDLED_OBLIGATIONS = ("licence-text", "notice-file")

# A Gradle dependency line: implementation/api, quoted group:artifact[:version].
GRADLE_DEPENDENCY = re.compile(
    r"""^\s*(?:implementation|api)\s*\(?\s*['"](?P<group>[^'":\s]+):(?P<artifact>[^'":\s]+)""",
    re.MULTILINE)

ERROR_TITLE = "::error title=Third-party licence check::"

HEADER = """\
# Third-Party Notices

<!-- Generated from third-party.toml by .github/scripts/check_third_party.py
     (issue #991). Do not edit by hand: change the manifest, then run
     `python3 .github/scripts/check_third_party.py` to regenerate this file. -->

This file credits third-party assets bundled into the project. Doggiehood's
own work is not listed here; it is licensed as follows:

{own_work}

Where a licence requires its text to travel with every copy, that text is also
bundled inside the game itself, in `Assets/StreamingAssets/ThirdPartyNotices/`
(shipped in the APK's `assets/` and the app bundle's `base/assets/`). Release
builds refuse to ship without them (issue #990), and CI refuses any
third-party file or dependency that `third-party.toml` does not account for
(issue #991); see `docs/engineering/tech-stack.md`.
"""

__all__ = ["MANIFEST", "SHIPPED_EXTENSIONS", "find_problems", "load_manifest",
           "main", "render_notices"]


def load_manifest(root):
    """The parsed `third-party.toml` under `root`."""
    with open(os.path.join(root, MANIFEST), "rb") as handle:
        return tomllib.load(handle)


def _glob_regex(pattern):
    """A regex for a path glob: `**` crosses folders, `*` and `?` do not."""
    out = []
    i = 0
    while i < len(pattern):
        if pattern.startswith("**/", i):
            out.append("(?:.*/)?")
            i += 3
        elif pattern.startswith("**", i):
            out.append(".*")
            i += 2
        elif pattern[i] == "*":
            out.append("[^/]*")
            i += 1
        elif pattern[i] == "?":
            out.append("[^/]")
            i += 1
        else:
            out.append(re.escape(pattern[i]))
            i += 1
    return re.compile("".join(out) + r"\Z")


def _matches(value, patterns):
    return any(_glob_regex(pattern).match(value) for pattern in patterns)


def _shipped_files(root):
    """Repo-relative paths of every shipped binary under Assets/."""
    found = []
    for directory, _, files in os.walk(os.path.join(root, "Assets")):
        for name in files:
            if os.path.splitext(name)[1].lower() in SHIPPED_EXTENSIONS:
                relative = os.path.relpath(os.path.join(directory, name), root)
                found.append(relative.replace(os.sep, "/"))
    return sorted(found)


def _dependencies(root):
    """(coordinate, where it is declared) for every UPM package and Gradle dependency."""
    found = []
    packages = os.path.join(root, PACKAGES_MANIFEST)
    if os.path.exists(packages):
        with open(packages, encoding="utf-8") as handle:
            for name in sorted(json.load(handle).get("dependencies", {})):
                found.append((name, PACKAGES_MANIFEST))
    for path in sorted(glob.glob(os.path.join(root, GRADLE_GLOB), recursive=True)):
        with open(path, encoding="utf-8") as handle:
            text = handle.read()
        where = os.path.relpath(path, root).replace(os.sep, "/")
        for match in GRADLE_DEPENDENCY.finditer(text):
            found.append(("{0}:{1}".format(match["group"], match["artifact"]), where))
    return found


def find_problems(root, manifest):
    """Every way the tree under `root` breaks the manifest, as messages (empty = pass)."""
    components = manifest.get("component", [])
    own_work = [p for entry in manifest.get("own_work", []) for p in entry.get("paths", [])]
    component_paths = [p for c in components for p in c.get("paths", [])]
    known_packages = ([p for c in components for p in c.get("packages", [])]
                      + [p for e in manifest.get("platform", []) for p in e.get("packages", [])])
    allowed = manifest.get("licences", {}).get("allowed", [])

    problems = []
    for entry in manifest.get("own_work", []):
        name = entry.get("name", "<unnamed own work>")
        licence_file = entry.get("licence_file")
        if not licence_file:
            problems.append("[[own_work]] {0} names no licence_file (#992: our own "
                            "work is declared under its own licence)".format(name))
        elif not os.path.isfile(os.path.join(root, licence_file)):
            problems.append("[[own_work]] {0} names licence_file {1}, which is not "
                            "committed".format(name, licence_file))

    for path in _shipped_files(root):
        if not _matches(path, component_paths + own_work):
            problems.append(
                "{0} is shipped but no [[component]] or [[own_work]] entry in {1} "
                "covers it".format(path, MANIFEST))

    for coordinate, where in _dependencies(root):
        if not _matches(coordinate, known_packages):
            problems.append(
                "{0} (declared in {1}) has no [[component]] or [[platform]] entry "
                "in {2}".format(coordinate, where, MANIFEST))

    for component in components:
        name = component.get("name", "<unnamed component>")
        licence = component.get("licence", "")
        if licence not in allowed:
            problems.append(
                "{0} uses licence {1!r}, which is not on licences.allowed in {2} "
                "(only Derek extends that list)".format(name, licence, MANIFEST))
        obligations = component.get("obligations", [])
        for obligation in obligations:
            if obligation not in OBLIGATIONS:
                problems.append("{0} names unknown obligation {1!r} (expected one of "
                                "{2})".format(name, obligation, ", ".join(OBLIGATIONS)))
        if any(o in BUNDLED_OBLIGATIONS for o in obligations):
            notice = component.get("bundled_notice")
            if not notice:
                problems.append("{0} must ship a licence or NOTICE text but names no "
                                "bundled_notice".format(name))
            elif not os.path.isfile(os.path.join(root, notice)):
                problems.append("{0} names bundled_notice {1}, which is not "
                                "committed".format(name, notice))
    return problems


def _code_list(values):
    return ", ".join("`{0}`".format(value) for value in values)


def _render_component(component):
    lines = ["## {0}".format(component["name"]), ""]
    if component.get("paths"):
        lines.append("- **Files:** {0}".format(_code_list(component["paths"])))
    if component.get("packages"):
        lines.append("- **Packages:** {0}".format(_code_list(component["packages"])))
    for label, key in (("Version", "version"), ("Author", "author"),
                       ("Used by", "used_by"), ("Source", "source")):
        if component.get(key):
            lines.append("- **{0}:** {1}".format(label, component[key]))
    licence = "`{0}`".format(component["licence"])
    if component.get("licence_url"):
        licence += " — {0}".format(component["licence_url"])
    lines.append("- **License:** {0}".format(licence))
    obligations = [OBLIGATIONS.get(o, o) for o in component.get("obligations", [])]
    lines.append("- **Obligations:** {0}".format("; ".join(obligations)))
    if component.get("bundled_notice"):
        lines.append("- **Bundled notice:** `{0}`".format(component["bundled_notice"]))
    if component.get("copyright"):
        lines.append("")
        lines.extend("> {0}".format(line) for line in component["copyright"])
    if component.get("notes"):
        lines.extend(["", component["notes"].strip()])
    return "\n".join(lines)


def _render_platform(platform):
    lines = ["## Game engine: {0} ({1})".format(platform["name"], platform["terms"]), ""]
    lines.append("- **Packages:** {0}".format(_code_list(platform.get("packages", []))))
    if platform.get("source"):
        lines.append("- **Terms:** {0}".format(platform["source"]))
    if platform.get("notes"):
        lines.extend(["", platform["notes"].strip()])
    return "\n".join(lines)


def _render_own_work(manifest):
    """One line per `[[own_work]]` entry, pointing at its licence file (#992)."""
    lines = []
    for entry in manifest.get("own_work", []):
        licence = entry.get("licence", "")
        if licence in manifest.get("licences", {}).get("allowed", []):
            licence = "`{0}`".format(licence)
        lines.append("- **{0}:** {1} — see [`{2}`]({2})".format(
            entry.get("name", ""), licence, entry.get("licence_file", "")))
    return "\n".join(lines)


def render_notices(manifest):
    """The `THIRD_PARTY_NOTICES.md` text the manifest generates.

    Components come first, in manifest order; the platform (Unity) entries
    follow, apart from them. Own work is not listed.
    """
    sections = [HEADER.format(own_work=_render_own_work(manifest)).rstrip("\n")]
    sections.extend(_render_component(c) for c in manifest.get("component", []))
    sections.extend(_render_platform(p) for p in manifest.get("platform", []))
    return "\n\n".join(sections) + "\n"


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--root", default=".", help="repository root (default: .)")
    parser.add_argument("--check", action="store_true",
                        help="write nothing; fail if THIRD_PARTY_NOTICES.md is stale")
    args = parser.parse_args(argv)

    manifest = load_manifest(args.root)
    problems = find_problems(args.root, manifest)

    expected = render_notices(manifest)
    notices_path = os.path.join(args.root, NOTICES)
    current = None
    if os.path.exists(notices_path):
        with open(notices_path, encoding="utf-8") as handle:
            current = handle.read()
    if current != expected:
        if args.check:
            problems.append(
                "{0} differs from what {1} generates; run "
                "`python3 .github/scripts/check_third_party.py` and commit the "
                "result".format(NOTICES, MANIFEST))
        else:
            with open(notices_path, "w", encoding="utf-8") as handle:
                handle.write(expected)
            print("Regenerated {0} from {1}.".format(NOTICES, MANIFEST))

    if not problems:
        print("OK: every shipped third-party file and dependency is in {0}, under an "
              "allowed licence, and {1} is current.".format(MANIFEST, NOTICES))
        return 0

    for message in problems:
        print("{0}{1}".format(ERROR_TITLE, message))
    print("\nNothing ships in the game unless {0} says where it came from and under "
          "which licence. See issue #991 and docs/engineering/tech-stack.md "
          "(\"Adding a third-party asset or dependency\").".format(MANIFEST))
    return 1


if __name__ == "__main__":
    sys.exit(main())
