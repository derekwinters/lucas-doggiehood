#!/usr/bin/env python3
"""Release gate: every release APK targets at least Play's required API level (#865).

**Why this exists.** Google Play refuses new apps and updates whose target API
level is below its current floor — API 36 (Android 16) for submissions from
31 August 2026. The project used to leave `AndroidTargetSdkVersion` at `0`,
Unity's "Automatic (highest installed)", so the level a release targeted was
whatever platform the CI image happened to carry: an image change could quietly
lower it and nothing would notice until Play rejected the upload.

**The invariant this enforces.** *The release build's target API level is
pinned in the repository and never falls below Play's current requirement; it
is never left to whatever SDK the build machine has installed.*
`REQUIRED_TARGET_SDK` below is the repository's statement of Play's floor;
`ProjectSettings.asset` commits the level the build uses, and a test pins it at
or above this value. This gate checks the *built* artifact: run against the
device and emulator APKs *before* anything is uploaded.

The app bundle is built from the same ProjectSettings; its manifest is aapt2
protobuf rather than binary XML, so checking the APKs covers it.

The target is read with the repo's one binary-AndroidManifest parser, imported
from the emulator gate rather than copied. `assess` (the pass/fail call) is a
pure function; `main` wires it to the filesystem.
"""

import argparse
import os
import sys
import zipfile
from collections import namedtuple

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from verify_emulator_build_variant import (  # noqa: E402
    MANIFEST_ENTRY,
    MalformedManifest,
    read_manifest_target_sdk,
)

# Google Play's target API requirement for new apps and app updates from
# 31 August 2026: Android 16. Raise it when Play raises its floor.
REQUIRED_TARGET_SDK = 36

ERROR_TITLE = "::error title=Release target API level check::"

Verdict = namedtuple("Verdict", ("ok", "reasons"))

__all__ = [
    "MalformedManifest",
    "REQUIRED_TARGET_SDK",
    "Verdict",
    "assess",
    "main",
    "read_apk_target_sdk",
    "read_manifest_target_sdk",
]


def read_apk_target_sdk(path):
    """Read `<uses-sdk android:targetSdkVersion>` from one APK."""
    try:
        with zipfile.ZipFile(path) as apk:
            if MANIFEST_ENTRY not in apk.namelist():
                raise MalformedManifest("{0} contains no {1}".format(path, MANIFEST_ENTRY))
            data = apk.read(MANIFEST_ENTRY)
    except (zipfile.BadZipFile, OSError) as exc:
        raise MalformedManifest("{0} is not a readable APK: {1}".format(path, exc))

    try:
        return read_manifest_target_sdk(data)
    except MalformedManifest as exc:
        raise MalformedManifest("{0}: {1}".format(path, exc))


def assess(target_sdks, required):
    """Every artifact must target at least `required`.

    `target_sdks` maps artifact name -> target API level (None when it carried
    none). Every failing artifact is reported, so one release run surfaces all
    of them. An empty map is a failure: a gate that checked nothing passed
    nothing.
    """
    if not target_sdks:
        return Verdict(ok=False, reasons=["no release artifacts were checked"])

    reasons = []
    for name, target in sorted(target_sdks.items()):
        if target is None:
            reasons.append("{0} declares no targetSdkVersion".format(name))
        elif target < required:
            reasons.append(
                "{0} targets API {1}, below the pinned requirement of API {2}".format(
                    name, target, required))
    return Verdict(ok=not reasons, reasons=reasons)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("apks", nargs="+", help="the just-built release APKs")
    args = parser.parse_args(argv)

    targets = {}
    try:
        for path in args.apks:
            targets[os.path.basename(path)] = read_apk_target_sdk(path)
    except MalformedManifest as exc:
        print("{0}{1}".format(ERROR_TITLE, exc))
        return 1

    for name, target in sorted(targets.items()):
        print("{0}: targetSdkVersion {1}".format(name, target))

    verdict = assess(targets, REQUIRED_TARGET_SDK)
    if verdict.ok:
        print("\nOK: every release APK targets API {0} or higher.".format(REQUIRED_TARGET_SDK))
        return 0

    for reason in verdict.reasons:
        print("{0}{1}".format(ERROR_TITLE, reason))
    print(
        "\nRefusing to publish release assets below Play's target API requirement. "
        "See issue #865 and docs/engineering/tech-stack.md."
    )
    return 1


if __name__ == "__main__":
    sys.exit(main())
