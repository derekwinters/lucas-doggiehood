#!/usr/bin/env python3
"""Release gate: the GitHub Release carries exactly its expected assets (#989).

**Why this exists.** Each upload step can succeed on its own while the release still ends up
incomplete, for example when a step is skipped or a file is renamed. So after the uploads, both
release workflows list the release's assets (`gh release view "$TAG" --json assets`) and fail
unless the names are exactly `doggiehood-<tag>.apk`, `doggiehood-<tag>-emulator.apk`,
`doggiehood-<tag>.aab` and, unless the listing was skipped for a tag that predates it,
`store-listing-<tag>.zip` (docs/specs/store-listing.md, "Release packaging", STORE-LIST-003 and
STORE-LIST-004).

`expected_assets`, `assess` and `parse_assets` are pure functions; `main` wires them to the
JSON file. Standard library only.

Usage: verify_release_assets.py --tag "$TAG" --listing true|false --assets-json assets.json
"""

import argparse
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from package_store_listing import zip_name  # noqa: E402


def expected_assets(tag, listing):
    """The asset names a release for `tag` must carry."""
    names = {
        "doggiehood-{0}.apk".format(tag),
        "doggiehood-{0}-emulator.apk".format(tag),
        "doggiehood-{0}.aab".format(tag),
    }
    if listing:
        names.add(zip_name(tag))
    return names


def assess(actual, tag, listing):
    """One problem per missing or unexpected asset name; empty when the release is complete."""
    expected = expected_assets(tag, listing)
    problems = ["missing release asset: {0}".format(name) for name in sorted(expected - set(actual))]
    problems += ["unexpected release asset: {0}".format(name)
                 for name in sorted(set(actual) - expected)]
    return problems


def parse_assets(text):
    """The asset names in `gh release view --json assets` output."""
    data = json.loads(text)
    assets = data.get("assets") if isinstance(data, dict) else None
    if not isinstance(assets, list):
        raise ValueError("no 'assets' list in the release JSON")
    return {asset["name"] for asset in assets}


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--tag", required=True)
    parser.add_argument("--listing", required=True, choices=("true", "false"),
                        help="whether the store listing zip was packaged for this release")
    parser.add_argument("--assets-json", required=True,
                        help="output of gh release view TAG --json assets")
    args = parser.parse_args(argv)

    try:
        with open(args.assets_json, encoding="utf-8") as handle:
            actual = parse_assets(handle.read())
    except (OSError, ValueError, KeyError, TypeError) as error:
        print("::error title=Release assets::cannot read the release's assets: {0}".format(error),
              file=sys.stderr)
        return 1

    for name in sorted(actual):
        print("asset: {0}".format(name))
    problems = assess(actual, args.tag, args.listing == "true")
    for problem in problems:
        print("::error title=Release assets::{0}".format(problem), file=sys.stderr)
    if problems:
        return 1
    print("{0} carries exactly its {1} expected assets".format(args.tag, len(actual)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
