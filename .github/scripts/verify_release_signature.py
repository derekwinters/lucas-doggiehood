#!/usr/bin/env python3
"""Release gate: every release APK is signed by the one stable release key (#630).

**Why this exists.** Every build before #630 used Android's *default debug
signing*, deferred deliberately in #75. A debug key is not a stable owned key,
so a new APK can fail to install over an installed one with a signature
mismatch — and Android's only remedy is uninstall-then-reinstall, which wipes
`doggiehood-save.txt`. The game is offline and local-save-only
(`docs/specs/product-scope.md`), so that save is the only copy in existence.
This is the delivery half of save stability (#628): a frozen save schema is
moot if the upgrade path deletes the save.

**The invariant this enforces.** *A published release asset is signed by the
release certificate pinned in `.github/release-cert-sha256.txt`, and by no
other key.* The failure it is really built for is the quiet one: if a keystore
input is mis-wired, or a secret is renamed, or the workflow is copied without
it, Unity does not fail — it falls back to the debug key and produces a
perfectly good APK that can never be upgraded in place. That APK looks correct
in every other respect, so nothing but the certificate distinguishes it.

Run against each just-built APK *before* anything is uploaded, so a build that
lost the release key fails the release job instead of reaching the release page
— where, once someone installs it, the damage cannot be undone by re-uploading
a correct asset.

The certificate fingerprint is *public* — it ships inside every APK — which is
why it is committed rather than held as a secret. The keystore and its
passwords are the secrets (#629).

The decisions are pure functions so they unit-test without an Android SDK or a
real build: `normalize_fingerprint`, `parse_apksigner_certs`, and `assess`.
`main` wires them to apksigner and the filesystem.

**App bundles (#863).** Google Play accepts only app bundles, so every release
also attaches a release-signed `.aab`, and the same invariant holds for it: an
unsigned or debug-signed bundle is never attached. A bundle is JAR-signed, so
apksigner cannot read it; any argument ending in `.aab` is read with two JDK
tools instead. `jarsigner -verify -verbose -certs` proves the signature
verifies and names each signer, but prints no fingerprint; `keytool -printcert
-jarfile` prints each signer's SHA-256. `parse_jarsigner_verify`,
`parse_keytool_jar_certs` and `assess_bundle` are the pure halves, and
`assess_bundle` fails closed when the two tools disagree about who signed.
"""

import argparse
import glob
import os
import re
import shutil
import subprocess
import sys
from collections import namedtuple

SignerFacts = namedtuple("SignerFacts", "index dn sha256")
Verdict = namedtuple("Verdict", "ok reasons")

# The default Android debug certificate's subject. Unity signs with this key
# whenever no keystore is configured, so it is the signature of the exact
# mis-wiring this gate exists to catch — worth naming in the error rather than
# reporting as an anonymous fingerprint mismatch.
ANDROID_DEBUG_DN_MARKER = "cn=android debug"

EXPECTED_FINGERPRINT_FILE = os.path.join(
    os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "release-cert-sha256.txt")

_SHA256_HEX_DIGITS = 64

# apksigner labels signer lines in two families:
#   - legacy: "Signer #1 certificate DN: ...", and, when signers differ per SDK
#     range, "Signer (minSdkVersion=24, maxSdkVersion=32) #1 certificate DN:";
#   - per scheme: "V2 Signer: certificate DN: ..." (likewise V3, V3.1, ...),
#     which is what the CI runner's apksigner actually prints for a Unity-built
#     APK and which carries no "#N" index at all (#764).
# A missing index means signer 1. Several schemes describing the same signer
# merge onto one entry; a disagreement between them is a conflict, not a
# second signer.
_DEFAULT_SIGNER_INDEX = 1
_SIGNER_LINE = re.compile(
    r"^(?:V\d+(?:\.\d+)?\s+)?Signer\s*(?:\([^)]*\)\s*)?(?:#(\d+))?\s*:?\s*"
    r"certificate\s+(DN|SHA-256 digest):\s*(.*)$")
_SIGNER_COUNT_LINE = re.compile(r"^Number of signers:\s*(\d+)\s*$")

# Delimits apksigner's raw stdout in the job log, so the exact bytes the parser
# read can be lifted out verbatim as a fixture (#764). The output carries only
# public certificate data — the same bytes ship inside every APK.
RAW_OUTPUT_BEGIN = "----- BEGIN apksigner output for {0} -----"
RAW_OUTPUT_END = "----- END apksigner output for {0} -----"

_FINGERPRINT_LABEL = re.compile(r"^\s*SHA-?256\s*:", re.IGNORECASE)

# --- App bundle tool output (#863) ------------------------------------------
# What `jarsigner -verify -verbose -certs` says about a bundle as a whole.
JarsignerFacts = namedtuple("JarsignerFacts", "verified signer_dns unsigned_entries")

BUNDLE_SUFFIX = ".aab"
_JARSIGNER_VERIFIED = "jar verified."
_JARSIGNER_UNSIGNED = "jar is unsigned."
_JARSIGNER_SIGNED_BY = re.compile(r'^- Signed by "(.*)"$')
_JARSIGNER_UNSIGNED_ENTRIES = "This jar contains unsigned entries"

_KEYTOOL_UNSIGNED = "Not a signed jar file"
_KEYTOOL_SIGNER = re.compile(r"^Signer #(\d+):$")
_KEYTOOL_CERTIFICATE = re.compile(r"^Certificate #(\d+):$")
_KEYTOOL_OWNER = re.compile(r"^Owner:\s*(.*)$")
_KEYTOOL_SHA256 = re.compile(r"^SHA256:\s*(.*)$")
# keytool lists a signer's whole chain; certificate #1 is the signer's own.
_SIGNER_OWN_CERTIFICATE = 1

# Each tool's raw stdout, delimited like apksigner's (#764): tool, file name.
BUNDLE_RAW_OUTPUT_BEGIN = "----- BEGIN {0} output for {1} -----"
BUNDLE_RAW_OUTPUT_END = "----- END {0} output for {1} -----"


class MalformedFingerprint(ValueError):
    """A certificate fingerprint that is not 32 hex-encoded bytes."""


class MalformedApksignerOutput(ValueError):
    """apksigner output this parser cannot read with confidence."""


class MalformedBundleOutput(ValueError):
    """jarsigner or keytool output for a bundle this gate cannot trust."""


# --- Pure decisions ---------------------------------------------------------


def normalize_fingerprint(text):
    """A SHA-256 certificate fingerprint as 64 lowercase hex digits.

    keytool prints `SHA256: B7:C7:...` and apksigner prints bare lowercase hex,
    but both are SHA-256 over the DER-encoded certificate — the same 32 bytes
    written two ways. Normalizing here is what makes either form safe to paste
    into `.github/release-cert-sha256.txt`.
    """
    if text is None:
        raise MalformedFingerprint("no fingerprint given")

    bare = _FINGERPRINT_LABEL.sub("", text)
    bare = re.sub(r"[\s:]", "", bare).lower()

    if not bare:
        raise MalformedFingerprint("no fingerprint given")
    if len(bare) != _SHA256_HEX_DIGITS:
        raise MalformedFingerprint(
            "expected {0} hex digits for a SHA-256 fingerprint, got {1}: {2!r}".format(
                _SHA256_HEX_DIGITS, len(bare), text.strip()))
    if not re.fullmatch(r"[0-9a-f]+", bare):
        raise MalformedFingerprint(
            "fingerprint is not hexadecimal: {0!r}".format(text.strip()))
    return bare


def parse_apksigner_certs(text):
    """The signers described by `apksigner verify --print-certs --verbose`.

    The `--verbose` half of that command line is load-bearing here: it is what
    makes apksigner emit the `Number of signers:` header this parser requires
    (#752). Read `print_certs` before changing either.

    Raises `MalformedApksignerOutput` when the declared signer count disagrees
    with the blocks actually parsed. That check is the point: this parser reads
    a human-readable format that could change under us, and a silent "no
    signers found" would read as an unsigned APK — a confusing failure — while
    a silently *short* list could let an unexamined signer through.
    """
    declared = None
    by_index = {}

    for line in text.splitlines():
        count_match = _SIGNER_COUNT_LINE.match(line.strip())
        if count_match and declared is None:
            declared = int(count_match.group(1))
            continue

        signer_match = _SIGNER_LINE.match(line.strip())
        if not signer_match:
            continue

        index = int(signer_match.group(1) or _DEFAULT_SIGNER_INDEX)
        field = signer_match.group(2)
        value = signer_match.group(3).strip()
        signer = by_index.setdefault(index, {"dn": "", "sha256": ""})

        if field == "DN":
            if signer["dn"] and signer["dn"] != value:
                raise MalformedApksignerOutput(
                    "signer #{0} is reported with two different certificates, "
                    "DN {1!r} and {2!r}".format(index, signer["dn"], value))
            signer["dn"] = value
        else:
            digest = normalize_fingerprint(value)
            if signer["sha256"] and signer["sha256"] != digest:
                raise MalformedApksignerOutput(
                    "signer #{0} is reported with two different certificates, "
                    "{1} and {2}".format(index, signer["sha256"], digest))
            signer["sha256"] = digest

    if declared is None:
        raise MalformedApksignerOutput(
            "apksigner output has no 'Number of signers:' line — the format this "
            "gate reads has changed, so its verdict cannot be trusted")

    if declared != len(by_index):
        raise MalformedApksignerOutput(
            "apksigner reported {0} signer(s) but {1} could be parsed — the format "
            "this gate reads has changed".format(declared, len(by_index)))

    return [
        SignerFacts(index=index, dn=by_index[index]["dn"], sha256=by_index[index]["sha256"])
        for index in sorted(by_index)
    ]


def assess(signers, expected_sha256, asset="APK"):
    """Whether these signers are exactly the pinned release certificate."""
    expected = normalize_fingerprint(expected_sha256)
    reasons = []

    if not signers:
        reasons.append(
            "the {0} is unsigned — a release asset must carry the release "
            "certificate {1}".format(asset, expected))
        return Verdict(ok=False, reasons=reasons)

    if len(signers) != 1:
        reasons.append(
            "the {0} has {1} signers; a release asset is signed by the release key "
            "alone".format(asset, len(signers)))

    for signer in signers:
        if signer.sha256 == expected:
            continue
        if ANDROID_DEBUG_DN_MARKER in signer.dn.lower():
            reasons.append(
                "signer #{0} is the Android debug certificate ({1}) — the build fell "
                "back to debug signing, so this {2} is not signed by the release key "
                "and nothing built from it can be installed over a release build. "
                "The keystore inputs did not reach Unity.".format(
                    signer.index, signer.dn, asset))
        else:
            reasons.append(
                "signer #{0} certificate is {1}, expected the release certificate "
                "{2} (DN: {3})".format(signer.index, signer.sha256, expected, signer.dn))

    return Verdict(ok=not reasons, reasons=reasons)


def parse_jarsigner_verify(text):
    """What `jarsigner -verify -verbose -certs` concluded about a bundle.

    Requires exactly one verdict line — "jar verified." or "jar is unsigned." —
    and, for a verified bundle, at least one `- Signed by "<DN>"` summary line
    (printed only under `-verbose`). Anything else raises rather than
    guessing: a silent "no signers" would read as an unsigned bundle.
    """
    lines = [line.strip() for line in text.splitlines()]
    verified = _JARSIGNER_VERIFIED in lines
    unsigned = _JARSIGNER_UNSIGNED in lines
    if verified == unsigned:
        raise MalformedBundleOutput(
            "jarsigner output has {0} verdict line — expected exactly one of {1!r} "
            "or {2!r}".format("no" if not verified else "more than one",
                              _JARSIGNER_VERIFIED, _JARSIGNER_UNSIGNED))

    signer_dns = []
    for line in lines:
        match = _JARSIGNER_SIGNED_BY.match(line)
        if match:
            signer_dns.append(match.group(1))

    if verified and not signer_dns:
        raise MalformedBundleOutput(
            "jarsigner verified the bundle but no '- Signed by' line could be parsed — "
            "the format this gate reads has changed")
    if unsigned and signer_dns:
        raise MalformedBundleOutput(
            "jarsigner calls the bundle unsigned yet lists signers {0}".format(signer_dns))

    return JarsignerFacts(
        verified=verified,
        signer_dns=signer_dns,
        unsigned_entries=any(line.startswith(_JARSIGNER_UNSIGNED_ENTRIES) for line in lines))


def parse_keytool_jar_certs(text):
    """The signers `keytool -printcert -jarfile` lists, with SHA-256 digests.

    Each `Signer #N:` block lists that signer's certificate chain; certificate
    #1 is the signer's own, so its `Owner:` and `SHA256:` are the ones taken.
    """
    lines = [line.strip() for line in text.splitlines()]
    if _KEYTOOL_UNSIGNED in lines:
        return []

    by_index = {}
    signer = None
    certificate = None
    for line in lines:
        signer_match = _KEYTOOL_SIGNER.match(line)
        if signer_match:
            signer = by_index.setdefault(int(signer_match.group(1)), {"dn": "", "sha256": ""})
            certificate = None
            continue
        certificate_match = _KEYTOOL_CERTIFICATE.match(line)
        if certificate_match:
            certificate = int(certificate_match.group(1))
            continue
        if signer is None or certificate != _SIGNER_OWN_CERTIFICATE:
            continue
        owner_match = _KEYTOOL_OWNER.match(line)
        if owner_match and not signer["dn"]:
            signer["dn"] = owner_match.group(1).strip()
        sha_match = _KEYTOOL_SHA256.match(line)
        if sha_match and not signer["sha256"]:
            signer["sha256"] = normalize_fingerprint(sha_match.group(1))

    if not by_index:
        raise MalformedBundleOutput(
            "keytool output lists no 'Signer #N:' block and does not say the bundle is "
            "unsigned — the format this gate reads has changed")
    for index, facts in sorted(by_index.items()):
        if not facts["dn"] or not facts["sha256"]:
            raise MalformedBundleOutput(
                "keytool signer #{0} has no {1} for its own certificate".format(
                    index, "Owner" if not facts["dn"] else "SHA256 fingerprint"))

    return [
        SignerFacts(index=index, dn=by_index[index]["dn"], sha256=by_index[index]["sha256"])
        for index in sorted(by_index)
    ]


def assess_bundle(jarsigner_facts, signers, expected_sha256):
    """Whether a bundle verifies and is signed by the pinned release key alone.

    `signers` comes from keytool. The two tools must agree on who signed —
    jarsigner is what proves the signature verifies, keytool is what supplies
    the fingerprint — so a disagreement raises rather than trusting either.
    """
    cross_check_bundle_signers(jarsigner_facts, signers)

    verdict = assess(signers, expected_sha256, asset="bundle")
    reasons = list(verdict.reasons)
    if jarsigner_facts.unsigned_entries:
        reasons.append(
            "the bundle has unsigned entries that no signature covers — part of it was "
            "added or changed after signing")
    return Verdict(ok=not reasons, reasons=reasons)


def cross_check_bundle_signers(jarsigner_facts, signers):
    """Raise unless jarsigner and keytool describe the same signers."""
    if not jarsigner_facts.verified and signers:
        raise MalformedBundleOutput(
            "jarsigner calls the bundle unsigned but keytool lists {0} signer(s)".format(
                len(signers)))
    if sorted(jarsigner_facts.signer_dns) != sorted(signer.dn for signer in signers):
        raise MalformedBundleOutput(
            "jarsigner and keytool disagree on the bundle's signers: {0} vs {1}".format(
                sorted(jarsigner_facts.signer_dns), sorted(signer.dn for signer in signers)))


def read_expected_fingerprint(path):
    """The pinned release fingerprint, ignoring blank and `#` comment lines."""
    with open(path, encoding="utf-8") as handle:
        lines = [
            line.strip() for line in handle
            if line.strip() and not line.strip().startswith("#")
        ]
    if len(lines) != 1:
        raise MalformedFingerprint(
            "{0} must contain exactly one fingerprint, found {1}".format(path, len(lines)))
    return normalize_fingerprint(lines[0])


# --- Wiring -----------------------------------------------------------------


def find_apksigner():
    """apksigner from PATH, else the newest build-tools copy in the SDK."""
    on_path = shutil.which("apksigner")
    if on_path:
        return on_path

    for root in (os.environ.get("ANDROID_HOME"), os.environ.get("ANDROID_SDK_ROOT")):
        if not root:
            continue
        candidates = sorted(glob.glob(os.path.join(root, "build-tools", "*", "apksigner")))
        if candidates:
            return candidates[-1]

    raise OSError(
        "apksigner not found on PATH or in ANDROID_HOME/ANDROID_SDK_ROOT build-tools")


def print_certs(apk, apksigner=None):
    """`apksigner verify --print-certs --verbose` output for one APK.

    `--verbose` is not decoration: apksigner prints the `Number of signers: N`
    header (along with `Verifies` and the `Verified using vN scheme` lines)
    only in verbose mode, while `--print-certs` alone emits the signer DN and
    SHA-256 blocks and nothing else. `parse_apksigner_certs` cross-checks that
    header against the blocks it parsed, so without the flag every real APK is
    rejected as malformed output — which is exactly what happened to the
    v0.16.0 release, shipped with no assets at all (#752).
    """
    tool = apksigner or find_apksigner()
    result = subprocess.run(
        [tool, "verify", "--print-certs", "--verbose", apk],
        capture_output=True, text=True, check=False)
    if result.returncode != 0:
        raise MalformedApksignerOutput(
            "apksigner could not verify {0} (exit {1}): {2}".format(
                os.path.basename(apk), result.returncode,
                (result.stderr or result.stdout).strip()))
    return result.stdout


def print_raw_output(name, output):
    """apksigner's stdout for one APK, delimited so it can be lifted verbatim."""
    print(RAW_OUTPUT_BEGIN.format(name))
    print(output.rstrip("\n"))
    print(RAW_OUTPUT_END.format(name))


def find_jdk_tool(name):
    """A JDK tool (jarsigner, keytool) from PATH, else from JAVA_HOME."""
    on_path = shutil.which(name)
    if on_path:
        return on_path
    java_home = os.environ.get("JAVA_HOME")
    if java_home:
        candidate = os.path.join(java_home, "bin", name)
        if os.access(candidate, os.X_OK):
            return candidate
    raise OSError("{0} not found on PATH or in JAVA_HOME/bin".format(name))


def _run_bundle_tool(argv, aab):
    result = subprocess.run(argv, capture_output=True, text=True, check=False)
    if result.returncode != 0:
        raise MalformedBundleOutput(
            "{0} could not read {1} (exit {2}): {3}".format(
                os.path.basename(argv[0]), os.path.basename(aab), result.returncode,
                (result.stderr or result.stdout).strip()))
    return result.stdout


def print_bundle_certs(aab, jarsigner=None, keytool=None):
    """(jarsigner, keytool) stdout for one bundle, with the fixtures' exact flags.

    `-verbose` is what makes jarsigner print the `- Signed by "<DN>"` summary
    `parse_jarsigner_verify` cross-checks against keytool's signers.
    """
    jarsigner_out = _run_bundle_tool(
        [jarsigner or find_jdk_tool("jarsigner"), "-verify", "-verbose", "-certs", aab], aab)
    keytool_out = _run_bundle_tool(
        [keytool or find_jdk_tool("keytool"), "-printcert", "-jarfile", aab], aab)
    return jarsigner_out, keytool_out


def print_bundle_raw_output(name, jarsigner_out, keytool_out):
    """Both tools' stdout for one bundle, delimited so it can be lifted verbatim."""
    for tool, output in (("jarsigner", jarsigner_out), ("keytool", keytool_out)):
        print(BUNDLE_RAW_OUTPUT_BEGIN.format(tool, name))
        print(output.rstrip("\n"))
        print(BUNDLE_RAW_OUTPUT_END.format(tool, name))


_TOOL_ERRORS = (MalformedApksignerOutput, MalformedBundleOutput, OSError)
_PARSE_ERRORS = (MalformedApksignerOutput, MalformedBundleOutput, MalformedFingerprint)


def _fetch_asset(path):
    """Run the signing tool(s) over one asset: (print_raw, parse).

    `.aab` files go to jarsigner and keytool, anything else to apksigner.
    `parse()` returns (signers, jarsigner facts or None for an APK); keeping
    it separate from the tool run lets callers print the raw output whenever
    the parse fails.
    """
    name = os.path.basename(path)
    if path.lower().endswith(BUNDLE_SUFFIX):
        jarsigner_out, keytool_out = print_bundle_certs(path)
        return (
            lambda: print_bundle_raw_output(name, jarsigner_out, keytool_out),
            lambda: (parse_keytool_jar_certs(keytool_out), parse_jarsigner_verify(jarsigner_out)),
        )

    output = print_certs(path)
    return (
        lambda: print_raw_output(name, output),
        lambda: (parse_apksigner_certs(output), None),
    )


def parse_only(apks):
    """Prove the parser reads each asset's real tool output (#764, #863).

    Always logs the raw output and never compares the certificate: PR builds
    are debug-signed on purpose, so only the *parse* can be proven there.
    """
    failed = False
    for apk in apks:
        name = os.path.basename(apk)
        try:
            print_raw, parse = _fetch_asset(apk)
        except _TOOL_ERRORS as exc:
            print("::error title=Release signature parse::{0}: {1}".format(name, exc))
            failed = True
            continue

        print_raw()
        try:
            signers, facts = parse()
            if facts is not None:
                # The two tools agreeing on the signers is part of the parse.
                cross_check_bundle_signers(facts, signers)
        except _PARSE_ERRORS as exc:
            print("::error title=Release signature parse::{0}: {1}".format(name, exc))
            failed = True
            continue

        for signer in signers:
            print("{0}: signer #{1} {2}\n  DN: {3}".format(
                name, signer.index, signer.sha256, signer.dn))
        print("OK: the release-signature gate can read {0}.".format(name))

    if failed:
        print(
            "\nThe release-signature gate cannot read the signing tools' output for an "
            "asset this repo built, so it would reject the next release. See issues "
            "#764 and #863 and docs/engineering/ci-cd.md.")
        return 1

    print("\nOK: the release-signature gate parses every asset given.")
    return 0


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("apk", nargs="+", help="release APK(s) and app bundle(s) (.aab) to check")
    parser.add_argument(
        "--expected-file", default=EXPECTED_FINGERPRINT_FILE,
        help="file holding the pinned release certificate fingerprint")
    parser.add_argument(
        "--expected", default=None,
        help="the pinned fingerprint itself, overriding --expected-file")
    parser.add_argument(
        "--parse-only", action="store_true",
        help="print and parse apksigner's output without comparing the certificate "
             "(for debug-signed PR builds, #764)")
    args = parser.parse_args(argv)

    if args.parse_only:
        return parse_only(args.apk)

    try:
        expected = (
            normalize_fingerprint(args.expected) if args.expected
            else read_expected_fingerprint(args.expected_file))
    except (MalformedFingerprint, OSError) as exc:
        print("::error title=Release signature::{0}".format(exc))
        return 1

    failed = False
    for apk in args.apk:
        name = os.path.basename(apk)
        try:
            print_raw, parse = _fetch_asset(apk)
        except _TOOL_ERRORS as exc:
            print("::error title=Release signature::{0}: {1}".format(name, exc))
            failed = True
            continue

        try:
            signers, facts = parse()
            verdict = (
                assess(signers, expected) if facts is None
                else assess_bundle(facts, signers, expected))
        except _PARSE_ERRORS as exc:
            print("::error title=Release signature::{0}: {1}".format(name, exc))
            # The output the parser could not read is the only evidence of why,
            # and it is public certificate data — print it (#764).
            print_raw()
            failed = True
            continue

        for signer in signers:
            print("{0}: signer #{1} {2}\n  DN: {3}".format(
                name, signer.index, signer.sha256, signer.dn))
        if verdict.ok:
            print("OK: {0} is signed by the release certificate.".format(name))
            continue

        failed = True
        for reason in verdict.reasons:
            print("::error title=Release signature::{0}: {1}".format(name, reason))

    if failed:
        print(
            "\nA release asset is not signed by the pinned release certificate — "
            "refusing to upload it. Installing it would force an uninstall on every "
            "player's next upgrade, wiping their save. See issue #630 and "
            "docs/engineering/ci-cd.md.")
        return 1

    print("\nOK: every release asset carries the pinned release certificate.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
