#!/usr/bin/env python3
"""Release: package the committed store listing as store-listing-<tag>.zip (#989).

**Why this exists.** Whoever uploads a release to Google Play by hand needs the listing text and
images that match that build, in the same place as the app bundle (docs/engineering/ci-cd.md,
"Publishing to Google Play"). So every GitHub Release carries a zip of the
`fastlane/metadata/android/` folder exactly as it is committed at the release tag
(docs/specs/store-listing.md, "Release packaging", STORE-LIST-001..004). Adapted from Simple
Stretch's STORE-LIST-007 packaging step.

**The invariant this enforces.** *The release never generates or edits listing content.* It
packages exactly what is committed at the tag, or fails. So this script only reads: it refuses to
package when git reports any change or untracked file under the folder (a build step must not
have touched it), it never writes into the folder, and the zip holds the folder's files and
nothing else, with paths relative to the folder (`en-US/title.txt`, `en-US/images/...`), in
sorted order, with one fixed timestamp, so the same tag always gives the same bytes.

`listing_files` and `build_zip` are the decisions and are unit-tested without git; `main` adds
the git cleanliness check. Standard library only.

Usage: package_store_listing.py --output "$RUNNER_TEMP/store-listing-$TAG.zip" [--root .]
"""

import argparse
import os
import subprocess
import sys
import zipfile

LISTING_DIR = "fastlane/metadata/android"
# The earliest time a zip entry can carry; a fixed value keeps the zip's bytes repeatable.
FIXED_TIMESTAMP = (1980, 1, 1, 0, 0, 0)
# Plain read-only-for-others regular file, the same for every entry.
FILE_MODE = 0o100644
# Bits 16..31 of a zip entry's external attributes hold the Unix mode.
UNIX_MODE_SHIFT = 16


class ListingError(Exception):
    """The listing folder cannot be packaged as committed."""


def zip_name(tag):
    """The release asset's name for a tag, for example store-listing-v0.19.0.zip."""
    return "store-listing-{0}.zip".format(tag)


def listing_files(source):
    """Every file under `source`, as sorted '/'-separated paths relative to it."""
    if not os.path.isdir(source):
        raise ListingError("{0} does not exist".format(source))
    files = []
    for directory, _subdirs, names in os.walk(source):
        for name in names:
            path = os.path.join(directory, name)
            files.append(os.path.relpath(path, source).replace(os.sep, "/"))
    if not files:
        raise ListingError("{0} holds no files".format(source))
    return sorted(files)


def build_zip(source, output):
    """Zip every file under `source` into `output`, deterministically. Writes only `output`."""
    source_real = os.path.realpath(source)
    output_real = os.path.realpath(output)
    if os.path.commonpath([source_real, output_real]) == source_real:
        raise ListingError("refusing to write {0} inside {1}".format(output, source))
    files = listing_files(source)
    with zipfile.ZipFile(output, "w", compression=zipfile.ZIP_DEFLATED) as archive:
        for relative in files:
            with open(os.path.join(source, relative), "rb") as handle:
                data = handle.read()
            info = zipfile.ZipInfo(relative, date_time=FIXED_TIMESTAMP)
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = FILE_MODE << UNIX_MODE_SHIFT
            archive.writestr(info, data)
    return files


def uncommitted_changes(root):
    """git's porcelain lines for anything changed or untracked under the listing folder."""
    result = subprocess.run(
        ["git", "-C", root, "status", "--porcelain", "--untracked-files=all", "--", LISTING_DIR],
        check=True, stdout=subprocess.PIPE, universal_newlines=True)
    return [line for line in result.stdout.splitlines() if line.strip()]


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--root", default=".", help="the checkout of the release tag")
    parser.add_argument("--output", required=True, help="where to write the zip")
    args = parser.parse_args(argv)

    try:
        changes = uncommitted_changes(args.root)
        if changes:
            raise ListingError(
                "{0} differs from the release tag; only committed, reviewed files are "
                "packaged (STORE-LIST-002):\n{1}".format(LISTING_DIR, "\n".join(changes)))
        files = build_zip(os.path.join(args.root, LISTING_DIR), args.output)
    except (ListingError, subprocess.CalledProcessError, OSError) as error:
        print("::error title=Store listing::{0}".format(error), file=sys.stderr)
        return 1
    for relative in files:
        print(relative)
    print("Packaged {0} files into {1}".format(len(files), args.output))
    return 0


if __name__ == "__main__":
    sys.exit(main())
