#!/usr/bin/env python3
"""Release gate: the release manifest requests only allow-listed permissions (#867).

**Why this exists.** Google Play lists every permission an app requests on its
store page, and the data safety answers (#875) have to agree with them. The
product scope promises the game never makes a network call
(docs/specs/product-scope.md, Connectivity), yet Unity can add
`android.permission.INTERNET` to the manifest on its own — its "Internet
Access" player setting adds it whenever networking code is linked in — and a
library such as `androidx.core` can merge permissions of its own. A family game
that says it is offline but asks for internet access looks wrong and invites
review questions.

**The invariant this enforces.** *The release manifest requests only
permissions on the committed allow-list, and never `INTERNET`.* The allow-list
is `.github/release-permissions-allowlist.txt`, one permission per line with a
`#` reason. `HARD_DENIED` below is checked first, so adding a network
permission to the allow-list cannot make it pass.

Run against the device and emulator APKs *before* anything is uploaded. The app
bundle is built from the same project and the same merged library manifests;
its manifest is aapt2 protobuf rather than binary XML, so the APKs stand for
it. `--parse-only` (used by `pr-build.yml` on the debug APK) logs the
permissions and skips the judgment, proving the parser against a real CI build
on every PR (#764).

The permissions are read with the repo's one binary-AndroidManifest parser,
imported from the emulator gate rather than copied. `parse_allowlist` and
`assess` are pure functions; `main` wires them to the filesystem.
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
    read_manifest_package,
    read_manifest_permissions,
)

# Network permissions the game never requests, whatever the allow-list says.
HARD_DENIED = frozenset({
    "android.permission.INTERNET",
    "android.permission.ACCESS_NETWORK_STATE",
})

DEFAULT_ALLOWLIST = os.path.join(
    os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
    "release-permissions-allowlist.txt",
)

# Gradle's manifest placeholder. A library such as androidx.core names its
# permission after the consuming app, so the device, emulator and debug builds
# each request a different string; an allow-list entry written with this
# placeholder is expanded per APK to that APK's own applicationId.
APPLICATION_ID_PLACEHOLDER = "${applicationId}"

COMMENT = "#"
ERROR_TITLE = "::error title=Release permission check::"

Verdict = namedtuple("Verdict", ("ok", "reasons"))
# What one APK requests: its applicationId, and its permissions in order.
Requested = namedtuple("Requested", ("package", "permissions"))

__all__ = [
    "HARD_DENIED",
    "InvalidAllowlist",
    "MalformedManifest",
    "Requested",
    "Verdict",
    "assess",
    "main",
    "parse_allowlist",
    "read_apk_permissions",
    "read_manifest_permissions",
]


class InvalidAllowlist(Exception):
    """Raised when the committed allow-list has an entry without a reason."""


def parse_allowlist(text):
    """Parse the allow-list into {permission: reason}.

    One permission per line, followed by `# reason`. Blank lines and lines that
    are only a comment are ignored. An entry without a reason is rejected: the
    reasons are what the data safety answers (#875) point to.
    """
    entries = {}
    for number, raw in enumerate(text.splitlines(), start=1):
        line = raw.strip()
        if not line or line.startswith(COMMENT):
            continue
        name, _, reason = line.partition(COMMENT)
        name, reason = name.strip(), reason.strip()
        if not reason:
            raise InvalidAllowlist(
                "allow-list line {0}: '{1}' has no '# reason'".format(number, name))
        entries[name] = reason
    return entries


def read_apk_permissions(path):
    """Read one APK's applicationId and every permission it requests."""
    try:
        with zipfile.ZipFile(path) as apk:
            if MANIFEST_ENTRY not in apk.namelist():
                raise MalformedManifest("{0} contains no {1}".format(path, MANIFEST_ENTRY))
            data = apk.read(MANIFEST_ENTRY)
    except (zipfile.BadZipFile, OSError) as exc:
        raise MalformedManifest("{0} is not a readable APK: {1}".format(path, exc))

    try:
        return Requested(
            package=read_manifest_package(data),
            permissions=read_manifest_permissions(data))
    except MalformedManifest as exc:
        raise MalformedManifest("{0}: {1}".format(path, exc))


def _expand(allowlist, package):
    return {entry.replace(APPLICATION_ID_PLACEHOLDER, package) for entry in allowlist}


def assess(apks, allowlist):
    """Every requested permission must be allow-listed and none hard-denied.

    `apks` maps artifact name -> `Requested`; `allowlist` maps permission ->
    reason, where `${applicationId}` stands for each APK's own applicationId.
    Hard-denied permissions fail before the allow-list is consulted. Every
    offending permission in every
    artifact is reported, so one release run surfaces all of them. An empty map
    is a failure: a gate that checked nothing passed nothing.
    """
    if not apks:
        return Verdict(ok=False, reasons=["no release artifacts were checked"])

    reasons = []
    for name, requested in sorted(apks.items()):
        allowed = _expand(allowlist, requested.package)
        for permission in requested.permissions:
            if permission in HARD_DENIED:
                reasons.append(
                    "{0} requests {1}, which the game never needs: it makes no "
                    "network calls".format(name, permission))
            elif permission not in allowed:
                reasons.append(
                    "{0} requests {1}, which is not on the committed allow-list".format(
                        name, permission))
    return Verdict(ok=not reasons, reasons=reasons)


def _describe(name, requested):
    header = "{0} ({1})".format(name, requested.package)
    if not requested.permissions:
        return "{0}: requests no permissions".format(header)
    return "{0}: requests\n{1}".format(
        header, "\n".join("  {0}".format(permission) for permission in requested.permissions))


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("apks", nargs="+", help="the just-built APKs")
    parser.add_argument(
        "--allowlist", default=DEFAULT_ALLOWLIST,
        help="the committed permission allow-list (default: %(default)s)")
    parser.add_argument(
        "--parse-only", action="store_true",
        help="log each APK's permissions and skip the allow-list check")
    args = parser.parse_args(argv)

    permissions = {}
    try:
        for path in args.apks:
            permissions[os.path.basename(path)] = read_apk_permissions(path)
    except MalformedManifest as exc:
        print("{0}{1}".format(ERROR_TITLE, exc))
        return 1

    for name, requested in sorted(permissions.items()):
        print(_describe(name, requested))

    if args.parse_only:
        print("\nParse-only: permissions logged, allow-list not checked.")
        return 0

    try:
        with open(args.allowlist, encoding="utf-8") as handle:
            allowlist = parse_allowlist(handle.read())
    except (InvalidAllowlist, OSError) as exc:
        print("{0}{1}".format(ERROR_TITLE, exc))
        return 1

    verdict = assess(permissions, allowlist)
    if verdict.ok:
        print("\nOK: every requested permission is on the committed allow-list.")
        return 0

    for reason in verdict.reasons:
        print("{0}{1}".format(ERROR_TITLE, reason))
    print(
        "\nRefusing to publish release assets that request permissions outside the "
        "allow-list. See issue #867 and docs/specs/product-scope.md (Connectivity).")
    return 1


if __name__ == "__main__":
    sys.exit(main())
