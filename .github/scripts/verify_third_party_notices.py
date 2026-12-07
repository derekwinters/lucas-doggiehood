#!/usr/bin/env python3
"""Release gate: every shipped APK and app bundle carries the third-party licence texts (#990).

**Why this exists.** The game ships two third-party pieces whose licences
require a notice to travel with every copy: the DejaVu Sans UI font (Bitstream
Vera licence, plus the Arev glyph licence) and the androidx.core library that
the bug-report share row uses (Apache 2.0, which also covers the AndroidX and
kotlinx libraries it brings in). Android's Gradle plugin strips dependency
`META-INF/LICENSE*` and `NOTICE*` files from the APK, and a release built
before #990 carried none, so the build never supplies these on its own.

**The invariant this enforces.** *A release never ships a third-party file
without the notice its licence requires.* The texts are committed in
`Assets/StreamingAssets/ThirdPartyNotices/`; Unity copies StreamingAssets
untouched into an APK's `assets/` and a bundle's `base/assets/`, so a plain zip
read proves they shipped. An entry that is absent or empty fails the asset.

Run on every asset *before* anything is uploaded or kept. `missing_notices` is
a pure function of the asset's contents; `main` wires it to the command line.
"""

import argparse
import os
import sys
import zipfile

# The committed licence texts, as paths inside Unity's StreamingAssets folder.
# A unit test keeps this list equal to the files in
# Assets/StreamingAssets/ThirdPartyNotices/.
REQUIRED_NOTICES = (
    "ThirdPartyNotices/DejaVuSans-LICENSE.txt",
    "ThirdPartyNotices/androidx.core-LICENSE.txt",
)

# Where StreamingAssets land in each kind of built asset.
ASSET_ROOTS = {
    ".apk": "assets/",
    ".aab": "base/assets/",
}

ERROR_TITLE = "::error title=Third-party notices check::"

__all__ = ["AssetError", "REQUIRED_NOTICES", "main", "missing_notices"]


class AssetError(Exception):
    """An asset that cannot be checked: an unknown type or an unreadable zip."""


def missing_notices(path):
    """The required notice entries absent (or empty) in an `.apk` or `.aab`.

    Returns them as in-archive paths, in `REQUIRED_NOTICES` order; an empty
    list means the asset passes. Raises `AssetError` when it cannot be checked.
    """
    asset_name = os.path.basename(path)
    extension = os.path.splitext(path)[1].lower()
    if extension not in ASSET_ROOTS:
        raise AssetError("{0} is neither an .apk nor an .aab".format(asset_name))
    root = ASSET_ROOTS[extension]

    try:
        with zipfile.ZipFile(path) as archive:
            sizes = {info.filename: info.file_size for info in archive.infolist()}
    except (zipfile.BadZipFile, OSError) as exc:
        raise AssetError("{0} is not a readable zip: {1}".format(asset_name, exc))

    return [root + notice for notice in REQUIRED_NOTICES if not sizes.get(root + notice)]


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("assets", nargs="+", help="the just-built .apk / .aab files")
    args = parser.parse_args(argv)

    failures = []
    for path in args.assets:
        name = os.path.basename(path)
        try:
            missing = missing_notices(path)
        except AssetError as exc:
            failures.append(str(exc))
            continue
        if missing:
            failures.extend("{0} is missing {1}".format(name, entry) for entry in missing)
        else:
            print("{0}: all {1} licence notices present OK".format(name, len(REQUIRED_NOTICES)))

    if not failures:
        print("\nOK: {0} asset(s) carry every required third-party notice.".format(
            len(args.assets)))
        return 0

    for message in failures:
        print("{0}{1}".format(ERROR_TITLE, message))
    print(
        "\nRefusing to ship assets without the licence texts their third-party "
        "files require. Restore them in Assets/StreamingAssets/ThirdPartyNotices/. "
        "See issue #990 and docs/engineering/tech-stack.md.")
    return 1


if __name__ == "__main__":
    sys.exit(main())
