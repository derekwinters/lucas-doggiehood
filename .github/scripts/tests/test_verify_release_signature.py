"""Unit tests for the release-signature gate (issue #630).

Every Doggiehood build up to now used Android's *default debug signing*,
deferred deliberately in #75. A debug key is not a stable owned key, so a new
APK can fail to install over an old one with a signature mismatch — and on
Android that forces an uninstall, which wipes `doggiehood-save.txt`. The game
is offline and local-save-only, so that save is the only copy.

`verify_release_signature.py` is the gate that makes shipping such an APK
impossible. It is the automatable half of the guarantee: the release
certificate is pinned in `.github/release-cert-sha256.txt`, and any release
artifact signed by a different key — including a silent fall back to the debug
key, which is exactly what a mis-wired keystore input produces — fails the
release job before either asset is uploaded.

These tests pin the pure pieces: `normalize_fingerprint` (keytool's colon form
and apksigner's bare hex are the same 32 bytes written two ways),
`parse_apksigner_certs` (apksigner output -> signers), and `assess` (the
pass/fail call). They also pin the *wiring*, because the gate is worthless if
the keystore never reaches the builder: both release workflows must hand the
keystore to every release build step and run this gate, and — per Derek's call
on #630 — neither PR-triggered workflow may reference the keystore at all.

A note on the apksigner samples below. The single-signer transcripts are
**captured**, not authored: `fixtures/apksigner-verify-print-certs-verbose.txt`
and `fixtures/apksigner-verify-print-certs-nonverbose.txt` are the verbatim
stdout of apksigner 31.0.2 run over a real signed APK, in the two modes this
gate could have used. That provenance is the whole point of #752. The earlier
fixtures were authored from apksigner's *documented* shape, and every one of
them was a verbose transcript while the workflow invoked the tool without
`--verbose` — so twenty-two green tests certified a gate that could not read a
single real APK, and the v0.16.0 release shipped with no assets at all. A gate
that parses another tool's output is only as trustworthy as the realness of
the output it was tested against.

The captured pair is what pins that now: the verbose transcript is the format
the fixed invocation asks for and the parser reads, and the non-verbose one is
the real output that broke the release — kept as a fixture precisely so the
parser is proven to still reject it. The parser's `Number of signers:`
cross-check is deliberately untouched by the fix: the invocation was wrong,
not the reading, and a genuine future format drift must still fail loudly
rather than quietly report "no signers".

`TWO_SIGNER_OUTPUT` remains hand-authored — a two-key APK is not something
this repo can produce on demand — and is used only for the multi-signer
parse/assess cases.
"""

import contextlib
import io
import os
import subprocess
import sys
import unittest
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from verify_release_signature import (  # noqa: E402
    BUNDLE_RAW_OUTPUT_BEGIN,
    BUNDLE_RAW_OUTPUT_END,
    MalformedApksignerOutput,
    MalformedBundleOutput,
    MalformedFingerprint,
    SignerFacts,
    RAW_OUTPUT_BEGIN,
    RAW_OUTPUT_END,
    assess,
    assess_bundle,
    main,
    normalize_fingerprint,
    parse_apksigner_certs,
    parse_jarsigner_verify,
    parse_keytool_jar_certs,
    print_bundle_certs,
    print_certs,
    read_expected_fingerprint,
)

FIXTURES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fixtures")


def _captured(name):
    with open(os.path.join(FIXTURES, name), encoding="utf-8") as handle:
        return handle.read()


# apksigner 31.0.2's verbatim stdout over a real signed APK, in both modes:
#   apksigner verify --print-certs [--verbose] signed.apk
# The verbose one is what the gate now asks for and what the parser reads; the
# non-verbose one is what it used to ask for, and carries no
# "Number of signers:" line at all — the v0.16.0 release failure, captured.
CAPTURED_VERBOSE_OUTPUT = _captured("apksigner-verify-print-certs-verbose.txt")
CAPTURED_NON_VERBOSE_OUTPUT = _captured("apksigner-verify-print-certs-nonverbose.txt")

# The certificate in that captured transcript. It is a throwaway key generated
# solely to produce the capture — deliberately NOT the pinned release
# certificate in `.github/release-cert-sha256.txt`, which no keystore in this
# environment holds. What these fixtures pin is apksigner's output *shape*;
# the pinned fingerprint's own correctness is CommittedFingerprintTests' job.
CAPTURED_SHA256 = "10d315258da7c4c4830814ae6f876e84145f2195cfb077bc0bb04e3df0a61ed8"
CAPTURED_KEYTOOL_FORM = (
    "10:D3:15:25:8D:A7:C4:C4:83:08:14:AE:6F:87:6E:84:"
    "14:5F:21:95:CF:B0:77:BC:0B:B0:4E:3D:F0:A6:1E:D8")
CAPTURED_DN = "CN=Doggiehood Release, O=Derek Winters, L=Somewhere, C=US"

OTHER_SHA256 = "0123456789abcdef" * 4

DEBUG_OUTPUT = """Verifies
Verified using v1 scheme (JAR signing): true
Number of signers: 1
Signer #1 certificate DN: CN=Android Debug, O=Android, C=US
Signer #1 certificate SHA-256 digest: {0}
""".format(OTHER_SHA256)

TWO_SIGNER_OUTPUT = """Verifies
Number of signers: 2
Signer #1 certificate DN: CN=Doggiehood, O=Derek Winters, C=US
Signer #1 certificate SHA-256 digest: {0}
Signer #2 certificate DN: CN=Somebody Else, O=Elsewhere, C=US
Signer #2 certificate SHA-256 digest: {1}
""".format(CAPTURED_SHA256, OTHER_SHA256)


class NormalizeFingerprintTests(unittest.TestCase):
    """keytool and apksigner print the same 32 bytes in different shapes.

    `keytool -list -v` gives `SHA256: 10:D3:...` — colon-separated, uppercase,
    behind a label. apksigner prints bare lowercase hex. Both are SHA-256 over
    the DER-encoded certificate, so they are directly comparable once written
    the same way; this function is what makes pasting either form into
    `.github/release-cert-sha256.txt` safe.
    """

    def test_accepts_the_keytool_colon_form(self):
        self.assertEqual(
            normalize_fingerprint(CAPTURED_KEYTOOL_FORM), CAPTURED_SHA256)

    def test_accepts_apksigners_bare_hex(self):
        self.assertEqual(normalize_fingerprint(CAPTURED_SHA256), CAPTURED_SHA256)

    def test_accepts_a_leading_sha256_label_and_surrounding_whitespace(self):
        labelled = "  SHA256: {0}\n".format(CAPTURED_KEYTOOL_FORM)
        self.assertEqual(normalize_fingerprint(labelled), CAPTURED_SHA256)

    def test_rejects_a_fingerprint_of_the_wrong_length(self):
        with self.assertRaises(MalformedFingerprint):
            normalize_fingerprint("B7:C7:99:EA")

    def test_rejects_a_fingerprint_that_is_not_hex(self):
        with self.assertRaises(MalformedFingerprint):
            normalize_fingerprint("zz" + CAPTURED_SHA256[2:])

    def test_rejects_an_empty_fingerprint(self):
        with self.assertRaises(MalformedFingerprint):
            normalize_fingerprint("   \n")


class ParseApksignerCertsTests(unittest.TestCase):
    def test_reads_the_dn_and_digest_of_a_single_signer_from_a_real_capture(self):
        signers = parse_apksigner_certs(CAPTURED_VERBOSE_OUTPUT)
        self.assertEqual(len(signers), 1)
        self.assertEqual(signers[0].index, 1)
        self.assertEqual(signers[0].dn, CAPTURED_DN)
        self.assertEqual(signers[0].sha256, CAPTURED_SHA256)

    def test_reads_every_signer(self):
        signers = parse_apksigner_certs(TWO_SIGNER_OUTPUT)
        self.assertEqual([signer.index for signer in signers], [1, 2])
        self.assertEqual(
            [signer.sha256 for signer in signers], [CAPTURED_SHA256, OTHER_SHA256])

    def test_uppercase_digests_are_normalized(self):
        signers = parse_apksigner_certs(
            CAPTURED_VERBOSE_OUTPUT.replace(CAPTURED_SHA256, CAPTURED_SHA256.upper()))
        self.assertEqual(signers[0].sha256, CAPTURED_SHA256)

    def test_reports_no_signers_when_apksigner_found_none(self):
        self.assertEqual(parse_apksigner_certs("Number of signers: 0\n"), [])

    def test_a_signer_count_that_disagrees_with_the_blocks_raises(self):
        """Format drift must fail loudly, not silently report fewer signers."""
        truncated = TWO_SIGNER_OUTPUT.replace(
            "Signer #2 certificate DN: CN=Somebody Else, O=Elsewhere, C=US\n", "")
        truncated = truncated.replace(
            "Signer #2 certificate SHA-256 digest: {0}\n".format(OTHER_SHA256), "")
        with self.assertRaises(MalformedApksignerOutput):
            parse_apksigner_certs(truncated)

    def test_output_without_a_signer_count_raises(self):
        with self.assertRaises(MalformedApksignerOutput):
            parse_apksigner_certs("Verifies\n")

    def test_real_non_verbose_output_is_rejected_the_way_it_broke_v0_16_0(self):
        """The parser's format check stays strict — the fix was the flags.

        This is apksigner's genuine `--print-certs` output with no `--verbose`:
        the signer DN and digest blocks are all there, and the
        `Number of signers:` header is simply absent. Feeding it to the parser
        reproduces the exact error that failed the v0.16.0 release job.

        It must keep raising. #752 is fixed by asking apksigner for the format
        the parser reads, *not* by teaching the parser to accept a header-less
        one — a loosened parser would swallow a real future format drift, which
        is the failure this cross-check exists to make loud.
        """
        self.assertNotIn("Number of signers:", CAPTURED_NON_VERBOSE_OUTPUT)
        self.assertIn("certificate SHA-256 digest:", CAPTURED_NON_VERBOSE_OUTPUT)
        with self.assertRaises(MalformedApksignerOutput) as raised:
            parse_apksigner_certs(CAPTURED_NON_VERBOSE_OUTPUT)
        self.assertIn("Number of signers:", str(raised.exception))

    def test_the_captured_verbose_output_carries_the_header_the_parser_needs(self):
        """The two halves of the fix, pinned against each other.

        The fixture is the output of the very command line `print_certs` now
        runs, so this asserts the invocation and the parser agree on one
        format — the pairing nothing checked before #752.
        """
        self.assertIn("Number of signers: 1", CAPTURED_VERBOSE_OUTPUT)
        signers = parse_apksigner_certs(CAPTURED_VERBOSE_OUTPUT)
        self.assertEqual([signer.sha256 for signer in signers], [CAPTURED_SHA256])

    def test_the_verbose_only_extra_lines_do_not_confuse_the_parser(self):
        """`--verbose` adds public-key lines; none may read as a certificate."""
        self.assertIn("Signer #1 public key SHA-256 digest:", CAPTURED_VERBOSE_OUTPUT)
        signers = parse_apksigner_certs(CAPTURED_VERBOSE_OUTPUT)
        self.assertEqual(len(signers), 1)
        self.assertEqual(signers[0].sha256, CAPTURED_SHA256)


# The shape that reached the v0.16.1 release: the `Number of signers:` header
# is present, but no line matches the signer pattern, so the cross-check fails.
# Hand-authored — nobody has seen the runner's real output yet, which is
# exactly what the diagnostics below exist to fix (#764). Only the *failure*
# matters here, not which unparsed shape produces it.
UNPARSEABLE_OUTPUT = """Verifies
Verified using v2 scheme (APK Signature Scheme v2): true
Number of signers: 1
Some future signer label: CN=Android Debug, O=Android, C=US
"""


# apksigner's verbatim stdout for a **Unity-built debug APK**, logged by PR
# #765's `Debug APK` job (the `Prove the release-signature gate parses the
# built APK` step) on ubuntu-latest — the first transcript ever taken from an
# APK this repo's own CI built (#764). The runner's apksigner labels signer
# lines per signature scheme ("V2 Signer: certificate DN: ...") with no "#N"
# index, which the parser of v0.16.1 never matched: that is the release failure.
UNITY_V2_SCHEME_OUTPUT = _captured("apksigner-verify-print-certs-verbose-v2-scheme-unity.txt")
UNITY_DEBUG_SHA256 = "84b2edff77aa9aa603a27936bda357b7eed8758d42f7341f7cc371804ab92ad2"
UNITY_DEBUG_DN = "C=US, O=Android, CN=Android Debug"

V2_AND_V3_SAME_CERT_OUTPUT = """Verifies
Verified using v2 scheme (APK Signature Scheme v2): true
Verified using v3 scheme (APK Signature Scheme v3): true
Number of signers: 1
V2 Signer: certificate DN: {dn}
V2 Signer: certificate SHA-256 digest: {sha}
V3 Signer: certificate DN: {dn}
V3 Signer: certificate SHA-256 digest: {sha}
V3.1 Signer: certificate SHA-256 digest: {sha}
""".format(dn=UNITY_DEBUG_DN, sha=UNITY_DEBUG_SHA256)

V2_AND_V3_CONFLICTING_CERT_OUTPUT = """Verifies
Number of signers: 1
V2 Signer: certificate DN: {dn}
V2 Signer: certificate SHA-256 digest: {sha}
V3 Signer: certificate DN: CN=Somebody Else
V3 Signer: certificate SHA-256 digest: {other}
""".format(dn=UNITY_DEBUG_DN, sha=UNITY_DEBUG_SHA256, other=OTHER_SHA256)


class SchemePrefixedSignerTests(unittest.TestCase):
    """The format apksigner really prints for a Unity-built APK (#764)."""

    def test_the_unity_built_capture_parses_to_its_one_signer(self):
        self.assertEqual(
            parse_apksigner_certs(UNITY_V2_SCHEME_OUTPUT),
            [SignerFacts(index=1, dn=UNITY_DEBUG_DN, sha256=UNITY_DEBUG_SHA256)])

    def test_the_unity_built_capture_no_longer_fails_the_way_v0_16_1_did(self):
        try:
            parse_apksigner_certs(UNITY_V2_SCHEME_OUTPUT)
        except MalformedApksignerOutput as exc:
            self.fail("the v0.16.1 release failure, reproduced: {0}".format(exc))

    def test_assessing_the_unity_debug_apk_names_the_debug_certificate(self):
        verdict = assess(parse_apksigner_certs(UNITY_V2_SCHEME_OUTPUT), CAPTURED_SHA256)
        self.assertFalse(verdict.ok)
        self.assertEqual(len(verdict.reasons), 1)
        self.assertIn("Android debug certificate", verdict.reasons[0])

    def test_several_schemes_describing_one_certificate_are_one_signer(self):
        self.assertEqual(
            parse_apksigner_certs(V2_AND_V3_SAME_CERT_OUTPUT),
            [SignerFacts(index=1, dn=UNITY_DEBUG_DN, sha256=UNITY_DEBUG_SHA256)])

    def test_schemes_that_disagree_on_the_certificate_fail_closed(self):
        with self.assertRaisesRegex(MalformedApksignerOutput, "two different certificates"):
            parse_apksigner_certs(V2_AND_V3_CONFLICTING_CERT_OUTPUT)

    def test_a_scheme_prefixed_signer_may_carry_an_index(self):
        output = (
            "Number of signers: 2\n"
            "V2 Signer #1: certificate DN: CN=One\n"
            "V2 Signer #1: certificate SHA-256 digest: {0}\n"
            "V2 Signer #2: certificate DN: CN=Two\n"
            "V2 Signer #2: certificate SHA-256 digest: {1}\n").format(
                UNITY_DEBUG_SHA256, OTHER_SHA256)
        self.assertEqual(
            [(s.index, s.dn, s.sha256) for s in parse_apksigner_certs(output)],
            [(1, "CN=One", UNITY_DEBUG_SHA256), (2, "CN=Two", OTHER_SHA256)])

    def test_public_key_digests_are_not_mistaken_for_the_certificate(self):
        signers = parse_apksigner_certs(UNITY_V2_SCHEME_OUTPUT)
        self.assertNotEqual(
            signers[0].sha256,
            "494a8c83916dceef7397fd74faee7e99c9f1551d1c122c23c2f7d97b83407b4d")


class GateDiagnosticsTests(unittest.TestCase):
    """When the parser cannot read apksigner, the log must show what it read.

    The v0.16.1 release failed with "apksigner reported 1 signer(s) but 0
    could be parsed" on both APKs, and nobody could say why: the gate never
    printed the output it failed on and the run kept no artifacts (#764).
    apksigner's stdout carries only public certificate data (the same bytes
    ship inside every APK), so printing it costs nothing and turns the next
    format drift into a one-run diagnosis.
    """

    def _run_main(self, argv, output):
        stdout = io.StringIO()
        with mock.patch("verify_release_signature.print_certs", return_value=output), \
                contextlib.redirect_stdout(stdout):
            code = main(argv)
        return code, stdout.getvalue()

    def _raw_block(self, log, apk_name):
        begin = RAW_OUTPUT_BEGIN.format(apk_name)
        end = RAW_OUTPUT_END.format(apk_name)
        self.assertIn(begin, log, "no delimited raw apksigner block in:\n" + log)
        self.assertIn(end, log)
        return log[log.index(begin) + len(begin):log.index(end)]

    def test_a_parse_failure_prints_the_raw_apksigner_output(self):
        code, log = self._run_main(
            ["--expected", CAPTURED_SHA256, "doggiehood-v0.16.1.apk"], UNPARSEABLE_OUTPUT)
        self.assertEqual(code, 1)
        self.assertIn("could be parsed", log)
        self.assertEqual(
            self._raw_block(log, "doggiehood-v0.16.1.apk").strip(),
            UNPARSEABLE_OUTPUT.strip())

    def test_a_successful_release_check_does_not_dump_the_raw_output(self):
        code, log = self._run_main(
            ["--expected", CAPTURED_SHA256, "doggiehood-v9.9.9.apk"], CAPTURED_VERBOSE_OUTPUT)
        self.assertEqual(code, 0, log)
        self.assertNotIn(RAW_OUTPUT_BEGIN.format("doggiehood-v9.9.9.apk"), log)


class ParseOnlyModeTests(unittest.TestCase):
    """`--parse-only` proves the parser on the APKs PR CI actually builds.

    The gate's parser had only ever been tested against transcripts that were
    not taken from the APKs it gates, and that let two release failures
    through (#752, #764). PR builds are debug-signed on purpose, so the
    certificate comparison cannot run there — but the *parse* can, on every
    PR, against a real Unity-built APK. This mode always logs the raw output
    (so the real format is on record), fails if the parse fails, and never
    compares the certificate.
    """

    def _run_main(self, argv, output):
        stdout = io.StringIO()
        with mock.patch("verify_release_signature.print_certs", return_value=output), \
                contextlib.redirect_stdout(stdout):
            code = main(argv)
        return code, stdout.getvalue()

    def test_a_debug_signed_apk_that_parses_passes(self):
        code, log = self._run_main(["--parse-only", "Doggiehood.apk"], DEBUG_OUTPUT)
        self.assertEqual(code, 0, log)
        self.assertNotIn("::error", log)

    def test_the_raw_output_is_always_printed(self):
        code, log = self._run_main(["--parse-only", "Doggiehood.apk"], DEBUG_OUTPUT)
        self.assertEqual(code, 0, log)
        begin = RAW_OUTPUT_BEGIN.format("Doggiehood.apk")
        end = RAW_OUTPUT_END.format("Doggiehood.apk")
        self.assertIn(begin, log)
        self.assertEqual(
            log[log.index(begin) + len(begin):log.index(end)].strip(),
            DEBUG_OUTPUT.strip())

    def test_the_parsed_signers_are_reported(self):
        _, log = self._run_main(["--parse-only", "Doggiehood.apk"], DEBUG_OUTPUT)
        self.assertIn(OTHER_SHA256, log)
        self.assertIn("CN=Android Debug", log)

    def test_an_unparseable_output_fails(self):
        code, log = self._run_main(["--parse-only", "Doggiehood.apk"], UNPARSEABLE_OUTPUT)
        self.assertEqual(code, 1)
        self.assertIn("::error", log)
        self.assertIn("could be parsed", log)

    def test_the_certificate_is_not_compared(self):
        # An expected fingerprint that does not match must not fail the mode,
        # and an unreadable --expected-file must not be opened at all.
        code, log = self._run_main(
            ["--parse-only", "--expected-file", "/nonexistent/pin.txt", "Doggiehood.apk"],
            DEBUG_OUTPUT)
        self.assertEqual(code, 0, log)

    def test_every_apk_is_parsed(self):
        stdout = io.StringIO()
        with mock.patch("verify_release_signature.print_certs",
                        side_effect=[DEBUG_OUTPUT, UNPARSEABLE_OUTPUT]) as certs, \
                contextlib.redirect_stdout(stdout):
            code = main(["--parse-only", "a.apk", "b.apk"])
        self.assertEqual(certs.call_count, 2)
        self.assertEqual(code, 1)
        self.assertIn(RAW_OUTPUT_BEGIN.format("b.apk"), stdout.getvalue())


class ApksignerInvocationTests(unittest.TestCase):
    """The command line the gate runs must produce the format it parses.

    This is the bug of #752, pinned. `parse_apksigner_certs` requires the
    `Number of signers:` header, and apksigner prints that header **only**
    under `--verbose`: `--print-certs` alone emits the signer DN and SHA-256
    blocks and nothing else. So the gate asked for one format and read
    another, and failed every real APK it was ever pointed at — the v0.16.0
    release included, which shipped with no assets at all.

    Twenty-two green tests did not catch it because they all exercised the
    parser against hand-authored *verbose* transcripts while nothing pinned
    the invocation. This test is that pin: it asserts the flags, not the
    parse.
    """

    def _run_print_certs(self):
        completed = subprocess.CompletedProcess(
            args=[], returncode=0, stdout=CAPTURED_VERBOSE_OUTPUT, stderr="")
        with mock.patch("verify_release_signature.subprocess.run",
                        return_value=completed) as run:
            print_certs("doggiehood-v9.9.9.apk", apksigner="/usr/bin/apksigner")
        self.assertEqual(run.call_count, 1)
        return list(run.call_args[0][0])

    def test_the_invocation_asks_for_the_verbose_output_the_parser_reads(self):
        argv = self._run_print_certs()
        self.assertIn(
            "--verbose", argv,
            "apksigner prints 'Number of signers:' only under --verbose, and "
            "parse_apksigner_certs requires that line — without the flag the "
            "gate cannot read any real APK (#752): {0}".format(argv))

    def test_the_invocation_still_verifies_and_prints_certs_for_the_apk(self):
        argv = self._run_print_certs()
        self.assertEqual(argv[0], "/usr/bin/apksigner")
        self.assertIn("verify", argv)
        self.assertIn("--print-certs", argv)
        self.assertEqual(argv[-1], "doggiehood-v9.9.9.apk")


class AssessTests(unittest.TestCase):
    def test_the_expected_certificate_passes(self):
        verdict = assess(parse_apksigner_certs(CAPTURED_VERBOSE_OUTPUT), CAPTURED_SHA256)
        self.assertTrue(verdict.ok, verdict.reasons)
        self.assertEqual(verdict.reasons, [])

    def test_a_different_certificate_fails_and_names_both_fingerprints(self):
        signers = [SignerFacts(index=1, dn="CN=Somebody Else", sha256=OTHER_SHA256)]
        verdict = assess(signers, CAPTURED_SHA256)
        self.assertFalse(verdict.ok)
        joined = " ".join(verdict.reasons)
        self.assertIn(OTHER_SHA256, joined)
        self.assertIn(CAPTURED_SHA256, joined)

    def test_the_android_debug_certificate_fails_as_a_debug_fallback(self):
        verdict = assess(parse_apksigner_certs(DEBUG_OUTPUT), CAPTURED_SHA256)
        self.assertFalse(verdict.ok)
        self.assertTrue(
            any("debug" in reason.lower() for reason in verdict.reasons),
            "a debug-signed release APK must be reported as a debug fallback, "
            "not merely as a fingerprint mismatch: {0}".format(verdict.reasons))

    def test_an_unsigned_apk_fails(self):
        verdict = assess([], CAPTURED_SHA256)
        self.assertFalse(verdict.ok)
        self.assertTrue(any("unsigned" in reason.lower() for reason in verdict.reasons))

    def test_an_extra_signer_fails_even_when_the_release_key_is_present(self):
        verdict = assess(parse_apksigner_certs(TWO_SIGNER_OUTPUT), CAPTURED_SHA256)
        self.assertFalse(verdict.ok)

    def test_the_expected_fingerprint_may_be_given_in_keytool_form(self):
        verdict = assess(
            parse_apksigner_certs(CAPTURED_VERBOSE_OUTPUT), CAPTURED_KEYTOOL_FORM)
        self.assertTrue(verdict.ok, verdict.reasons)


# --- App bundles (#863) ------------------------------------------------------
#
# Google Play accepts only app bundles, so every release also attaches a
# release-signed `doggiehood-vX.Y.Z.aab`. A bundle is JAR-signed, not
# APK-signature-scheme signed, so apksigner cannot read it. The gate reads it
# with two JDK tools instead, because neither alone is enough:
#   - `jarsigner -verify -verbose -certs` checks the signature actually
#     verifies, says "jar is unsigned." for an unsigned bundle, and lists each
#     signer's DN — but prints no certificate fingerprint at all;
#   - `keytool -printcert -jarfile` prints each signer's SHA-256 fingerprint,
#     which is what is compared against the pin.
#
# Every transcript below is **captured**, not authored (the #752 invariant):
# the verbatim stdout of JDK 21.0.13's jarsigner and keytool, run with the
# exact flags `print_bundle_certs` passes, over real JAR-signed bundles made in
# a dev container and signed with throwaway keys — one with an ordinary DN,
# one carrying the Android debug key's DN, both together, and none. None of
# them is the pinned release certificate, which no keystore here holds. They
# are not a bundle this repo's CI built either; `pr-build.yml` closes that gap
# by running the parser over its own bundle on every PR (#764).
BUNDLE_RELEASE_JARSIGNER = _captured("jarsigner-verify-verbose-certs-aab-release.txt")
BUNDLE_RELEASE_KEYTOOL = _captured("keytool-printcert-jarfile-aab-release.txt")
BUNDLE_DEBUG_JARSIGNER = _captured("jarsigner-verify-verbose-certs-aab-debug.txt")
BUNDLE_DEBUG_KEYTOOL = _captured("keytool-printcert-jarfile-aab-debug.txt")
BUNDLE_TWO_JARSIGNER = _captured("jarsigner-verify-verbose-certs-aab-two-signers.txt")
BUNDLE_TWO_KEYTOOL = _captured("keytool-printcert-jarfile-aab-two-signers.txt")
BUNDLE_UNSIGNED_JARSIGNER = _captured("jarsigner-verify-verbose-certs-aab-unsigned.txt")
BUNDLE_UNSIGNED_KEYTOOL = _captured("keytool-printcert-jarfile-aab-unsigned.txt")
# The release-signed bundle with one entry added after signing — jarsigner
# still says "jar verified." but warns that the entry was never checked.
BUNDLE_UNSIGNED_ENTRIES_JARSIGNER = _captured(
    "jarsigner-verify-verbose-certs-aab-unsigned-entries.txt")

BUNDLE_RELEASE_DN = "CN=Doggiehood AAB Fixture, O=Throwaway, C=US"
BUNDLE_RELEASE_SHA256 = "676579cbe2e06baf7c267f1e9d9c4499a964b3927a323f71a60e408518b5c010"
BUNDLE_DEBUG_DN = "C=US, O=Android, CN=Android Debug"
BUNDLE_DEBUG_SHA256 = "41b304e47eb8618740efa58391dcc44dd6b5944c3df608f0b0073ffbbba04e69"

UNPARSEABLE_TOOL_OUTPUT = "Some future report format nobody has seen yet\n"

# The first transcripts of a bundle **this repo's CI built**: the verbatim
# jarsigner and keytool stdout logged by PR #1158's `Debug APK` job (the
# `Prove the release-signature gate parses the built app bundle` step) for a
# Unity-built, debug-signed `Doggiehood.aab`, with the runner's timestamp
# prefixes stripped. Besides the usual warnings, the runner's jarsigner
# reports "internal inconsistencies ... when reading via JarFile and
# JarInputStream": the manifest is not the bundle's first entry, so a
# streaming reader misses it and lists every entry as "signed in JarFile but
# is not signed in JarInputStream". That is how the Android build tools lay
# out every bundle, not an entry added after signing.
CI_BUNDLE_JARSIGNER = _captured("jarsigner-verify-verbose-certs-aab-ci-debug.txt")
CI_BUNDLE_KEYTOOL = _captured("keytool-printcert-jarfile-aab-ci-debug.txt")
CI_BUNDLE_SHA256 = "5341f8d0a0e4cd3b10070e29295de31a294595ded7d96cb12f3d613c357b62a7"
CI_BUNDLE_DN = "C=US, O=Android, CN=Android Debug"
JAR_INPUT_STREAM_NOTE = "is signed in JarFile but is not signed in JarInputStream"


class CiBuiltBundleTests(unittest.TestCase):
    """The gate on the real thing: a bundle Unity built on the CI runner (#863).

    The only thing wrong with this bundle as a release asset is its key — it
    is debug-signed because PR builds are. So with the pin set to its own
    certificate the full gate must accept it: anything else it objects to
    would equally block the first release-signed Unity bundle.
    """

    def _verdict(self, expected):
        return assess_bundle(
            parse_jarsigner_verify(CI_BUNDLE_JARSIGNER),
            parse_keytool_jar_certs(CI_BUNDLE_KEYTOOL),
            expected)

    def test_the_capture_carries_the_jarfile_vs_jarinputstream_report(self):
        self.assertIn(JAR_INPUT_STREAM_NOTE, CI_BUNDLE_JARSIGNER)
        self.assertIn("jar verified.", CI_BUNDLE_JARSIGNER)

    def test_it_parses_to_its_one_signer(self):
        self.assertEqual(
            parse_keytool_jar_certs(CI_BUNDLE_KEYTOOL),
            [SignerFacts(index=1, dn=CI_BUNDLE_DN, sha256=CI_BUNDLE_SHA256)])
        self.assertEqual(parse_jarsigner_verify(CI_BUNDLE_JARSIGNER).signer_dns, [CI_BUNDLE_DN])

    def test_the_jarinputstream_report_is_not_read_as_unsigned_entries(self):
        self.assertFalse(parse_jarsigner_verify(CI_BUNDLE_JARSIGNER).unsigned_entries)

    def test_pinned_to_its_own_certificate_the_full_gate_accepts_it(self):
        verdict = self._verdict(CI_BUNDLE_SHA256)
        self.assertTrue(verdict.ok, verdict.reasons)

    def test_the_full_gate_run_accepts_it_when_pinned_to_its_certificate(self):
        stdout = io.StringIO()
        with mock.patch("verify_release_signature.print_bundle_certs",
                        return_value=(CI_BUNDLE_JARSIGNER, CI_BUNDLE_KEYTOOL)), \
                contextlib.redirect_stdout(stdout):
            code = main(["--expected", CI_BUNDLE_SHA256, "doggiehood-v9.9.9.aab"])
        self.assertEqual(code, 0, stdout.getvalue()[-2000:])

    def test_against_the_real_release_pin_it_is_refused_as_debug_signed(self):
        expected_file = os.path.join(
            os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))),
            "release-cert-sha256.txt")
        verdict = self._verdict(read_expected_fingerprint(expected_file))
        self.assertFalse(verdict.ok)
        self.assertEqual(len(verdict.reasons), 1, verdict.reasons)
        self.assertIn("Android debug certificate", verdict.reasons[0])


class ParseJarsignerVerifyTests(unittest.TestCase):
    def test_a_signed_bundle_verifies_and_names_its_signer(self):
        facts = parse_jarsigner_verify(BUNDLE_RELEASE_JARSIGNER)
        self.assertTrue(facts.verified)
        self.assertEqual(facts.signer_dns, [BUNDLE_RELEASE_DN])
        self.assertFalse(facts.unsigned_entries)

    def test_an_unsigned_bundle_reports_no_signers(self):
        facts = parse_jarsigner_verify(BUNDLE_UNSIGNED_JARSIGNER)
        self.assertFalse(facts.verified)
        self.assertEqual(facts.signer_dns, [])

    def test_every_signer_is_listed(self):
        facts = parse_jarsigner_verify(BUNDLE_TWO_JARSIGNER)
        self.assertEqual(sorted(facts.signer_dns), sorted([BUNDLE_DEBUG_DN, BUNDLE_RELEASE_DN]))

    def test_entries_added_after_signing_are_flagged(self):
        facts = parse_jarsigner_verify(BUNDLE_UNSIGNED_ENTRIES_JARSIGNER)
        self.assertTrue(facts.verified)
        self.assertTrue(facts.unsigned_entries)

    def test_output_with_no_verdict_line_raises(self):
        with self.assertRaises(MalformedBundleOutput):
            parse_jarsigner_verify(UNPARSEABLE_TOOL_OUTPUT)

    def test_a_verified_bundle_with_no_signer_summary_raises(self):
        """jarsigner said it verified, but the parser found nobody who signed."""
        stripped = "\n".join(
            line for line in BUNDLE_RELEASE_JARSIGNER.splitlines()
            if not line.startswith("- Signed by"))
        with self.assertRaises(MalformedBundleOutput):
            parse_jarsigner_verify(stripped)


class ParseKeytoolJarCertsTests(unittest.TestCase):
    def test_reads_the_signer_dn_and_fingerprint(self):
        self.assertEqual(
            parse_keytool_jar_certs(BUNDLE_RELEASE_KEYTOOL),
            [SignerFacts(index=1, dn=BUNDLE_RELEASE_DN, sha256=BUNDLE_RELEASE_SHA256)])

    def test_reads_every_signer(self):
        self.assertEqual(
            parse_keytool_jar_certs(BUNDLE_TWO_KEYTOOL),
            [SignerFacts(index=1, dn=BUNDLE_DEBUG_DN, sha256=BUNDLE_DEBUG_SHA256),
             SignerFacts(index=2, dn=BUNDLE_RELEASE_DN, sha256=BUNDLE_RELEASE_SHA256)])

    def test_the_sha1_fingerprint_is_not_mistaken_for_the_sha256(self):
        self.assertIn("SHA1:", BUNDLE_RELEASE_KEYTOOL)
        self.assertEqual(
            parse_keytool_jar_certs(BUNDLE_RELEASE_KEYTOOL)[0].sha256, BUNDLE_RELEASE_SHA256)

    def test_an_unsigned_bundle_has_no_signers(self):
        self.assertEqual(parse_keytool_jar_certs(BUNDLE_UNSIGNED_KEYTOOL), [])

    def test_unrecognized_output_raises(self):
        with self.assertRaises(MalformedBundleOutput):
            parse_keytool_jar_certs(UNPARSEABLE_TOOL_OUTPUT)

    def test_a_signer_without_a_fingerprint_raises(self):
        truncated = "\n".join(
            line for line in BUNDLE_RELEASE_KEYTOOL.splitlines()
            if "SHA256:" not in line)
        with self.assertRaises(MalformedBundleOutput):
            parse_keytool_jar_certs(truncated)


class AssessBundleTests(unittest.TestCase):
    """Invariant (#863): an unsigned or debug-signed AAB is never attached."""

    def _verdict(self, jarsigner_text, keytool_text, expected=BUNDLE_RELEASE_SHA256):
        return assess_bundle(
            parse_jarsigner_verify(jarsigner_text),
            parse_keytool_jar_certs(keytool_text),
            expected)

    def test_the_release_signed_bundle_passes(self):
        verdict = self._verdict(BUNDLE_RELEASE_JARSIGNER, BUNDLE_RELEASE_KEYTOOL)
        self.assertTrue(verdict.ok, verdict.reasons)

    def test_an_unsigned_bundle_fails(self):
        verdict = self._verdict(BUNDLE_UNSIGNED_JARSIGNER, BUNDLE_UNSIGNED_KEYTOOL)
        self.assertFalse(verdict.ok)
        self.assertTrue(any("unsigned" in reason.lower() for reason in verdict.reasons))

    def test_a_debug_signed_bundle_fails_naming_the_debug_key(self):
        verdict = self._verdict(BUNDLE_DEBUG_JARSIGNER, BUNDLE_DEBUG_KEYTOOL)
        self.assertFalse(verdict.ok)
        self.assertTrue(
            any("Android debug certificate" in reason for reason in verdict.reasons),
            verdict.reasons)

    def test_a_different_certificate_fails_naming_both_fingerprints(self):
        verdict = self._verdict(
            BUNDLE_RELEASE_JARSIGNER, BUNDLE_RELEASE_KEYTOOL, expected=OTHER_SHA256)
        self.assertFalse(verdict.ok)
        joined = " ".join(verdict.reasons)
        self.assertIn(OTHER_SHA256, joined)
        self.assertIn(BUNDLE_RELEASE_SHA256, joined)

    def test_a_second_signer_fails_even_beside_the_release_key(self):
        verdict = self._verdict(BUNDLE_TWO_JARSIGNER, BUNDLE_TWO_KEYTOOL)
        self.assertFalse(verdict.ok)
        self.assertTrue(any("2 signers" in reason for reason in verdict.reasons), verdict.reasons)

    def test_entries_added_after_signing_fail(self):
        verdict = self._verdict(BUNDLE_UNSIGNED_ENTRIES_JARSIGNER, BUNDLE_RELEASE_KEYTOOL)
        self.assertFalse(verdict.ok)
        self.assertTrue(any("unsigned entries" in reason for reason in verdict.reasons))

    def test_tools_that_disagree_on_whether_it_is_signed_raise(self):
        with self.assertRaises(MalformedBundleOutput):
            self._verdict(BUNDLE_UNSIGNED_JARSIGNER, BUNDLE_RELEASE_KEYTOOL)

    def test_tools_that_disagree_on_the_signers_raise(self):
        with self.assertRaises(MalformedBundleOutput):
            self._verdict(BUNDLE_RELEASE_JARSIGNER, BUNDLE_DEBUG_KEYTOOL)


class BundleGateMainTests(unittest.TestCase):
    """`main` routes `.aab` files to the JDK tools and fails closed."""

    def _run_main(self, argv, outputs):
        stdout = io.StringIO()
        with mock.patch("verify_release_signature.print_bundle_certs",
                        return_value=outputs) as bundle_certs, \
                mock.patch("verify_release_signature.print_certs",
                           return_value=CAPTURED_VERBOSE_OUTPUT) as apk_certs, \
                contextlib.redirect_stdout(stdout):
            code = main(argv)
        self.bundle_calls = [call[0][0] for call in bundle_certs.call_args_list]
        self.apk_calls = [call[0][0] for call in apk_certs.call_args_list]
        return code, stdout.getvalue()

    def _raw_block(self, log, tool, name):
        begin = BUNDLE_RAW_OUTPUT_BEGIN.format(tool, name)
        end = BUNDLE_RAW_OUTPUT_END.format(tool, name)
        self.assertIn(begin, log, "no delimited raw {0} block in:\n{1}".format(tool, log))
        self.assertIn(end, log)
        return log[log.index(begin) + len(begin):log.index(end)].strip()

    def test_a_release_signed_bundle_passes(self):
        code, log = self._run_main(
            ["--expected", BUNDLE_RELEASE_SHA256, "doggiehood-v9.9.9.aab"],
            (BUNDLE_RELEASE_JARSIGNER, BUNDLE_RELEASE_KEYTOOL))
        self.assertEqual(code, 0, log)
        self.assertEqual(self.bundle_calls, ["doggiehood-v9.9.9.aab"])
        self.assertEqual(self.apk_calls, [])

    def test_apks_and_the_bundle_each_go_to_their_own_tool(self):
        code, log = self._run_main(
            ["--expected", BUNDLE_RELEASE_SHA256, "doggiehood-v9.9.9.apk",
             "doggiehood-v9.9.9.aab"],
            (BUNDLE_RELEASE_JARSIGNER, BUNDLE_RELEASE_KEYTOOL))
        self.assertEqual(self.apk_calls, ["doggiehood-v9.9.9.apk"])
        self.assertEqual(self.bundle_calls, ["doggiehood-v9.9.9.aab"])
        # The APK fixture carries a different throwaway key, so the run fails
        # on it — proving the APK went through the APK gate, not the bundle's.
        self.assertEqual(code, 1, log)

    def test_an_unsigned_bundle_fails_the_gate(self):
        code, log = self._run_main(
            ["--expected", BUNDLE_RELEASE_SHA256, "doggiehood-v9.9.9.aab"],
            (BUNDLE_UNSIGNED_JARSIGNER, BUNDLE_UNSIGNED_KEYTOOL))
        self.assertEqual(code, 1)
        self.assertIn("::error", log)
        self.assertIn("unsigned", log)

    def test_a_debug_signed_bundle_fails_the_gate(self):
        code, log = self._run_main(
            ["--expected", BUNDLE_RELEASE_SHA256, "doggiehood-v9.9.9.aab"],
            (BUNDLE_DEBUG_JARSIGNER, BUNDLE_DEBUG_KEYTOOL))
        self.assertEqual(code, 1)
        self.assertIn("Android debug certificate", log)

    def test_unparseable_output_fails_and_prints_both_raw_outputs(self):
        code, log = self._run_main(
            ["--expected", BUNDLE_RELEASE_SHA256, "doggiehood-v9.9.9.aab"],
            (UNPARSEABLE_TOOL_OUTPUT, BUNDLE_RELEASE_KEYTOOL))
        self.assertEqual(code, 1)
        self.assertIn("::error", log)
        self.assertEqual(
            self._raw_block(log, "jarsigner", "doggiehood-v9.9.9.aab"),
            UNPARSEABLE_TOOL_OUTPUT.strip())
        self.assertEqual(
            self._raw_block(log, "keytool", "doggiehood-v9.9.9.aab"),
            BUNDLE_RELEASE_KEYTOOL.strip())

    def test_parse_only_reads_a_debug_bundle_and_prints_the_raw_output(self):
        code, log = self._run_main(
            ["--parse-only", "Doggiehood.aab"], (BUNDLE_DEBUG_JARSIGNER, BUNDLE_DEBUG_KEYTOOL))
        self.assertEqual(code, 0, log)
        self.assertNotIn("::error", log)
        self.assertIn(BUNDLE_DEBUG_SHA256, log)
        self.assertEqual(
            self._raw_block(log, "keytool", "Doggiehood.aab"), BUNDLE_DEBUG_KEYTOOL.strip())
        self.assertIn("- Signed by", self._raw_block(log, "jarsigner", "Doggiehood.aab"))

    def test_parse_only_fails_on_unparseable_output(self):
        code, log = self._run_main(
            ["--parse-only", "Doggiehood.aab"], (UNPARSEABLE_TOOL_OUTPUT, BUNDLE_DEBUG_KEYTOOL))
        self.assertEqual(code, 1)
        self.assertIn("::error", log)


class BundleToolInvocationTests(unittest.TestCase):
    """The flags the fixtures were captured with are the flags the gate runs."""

    def _argvs(self):
        completed = [
            subprocess.CompletedProcess(
                args=[], returncode=0, stdout=BUNDLE_RELEASE_JARSIGNER, stderr=""),
            subprocess.CompletedProcess(
                args=[], returncode=0, stdout=BUNDLE_RELEASE_KEYTOOL, stderr=""),
        ]
        with mock.patch("verify_release_signature.subprocess.run",
                        side_effect=completed) as run:
            outputs = print_bundle_certs(
                "doggiehood-v9.9.9.aab", jarsigner="/jdk/bin/jarsigner",
                keytool="/jdk/bin/keytool")
        self.assertEqual(outputs, (BUNDLE_RELEASE_JARSIGNER, BUNDLE_RELEASE_KEYTOOL))
        return [list(call[0][0]) for call in run.call_args_list]

    def test_jarsigner_verifies_verbosely_with_certificates(self):
        self.assertEqual(
            self._argvs()[0],
            ["/jdk/bin/jarsigner", "-verify", "-verbose", "-certs", "doggiehood-v9.9.9.aab"])

    def test_keytool_prints_the_bundles_signer_certificates(self):
        self.assertEqual(
            self._argvs()[1],
            ["/jdk/bin/keytool", "-printcert", "-jarfile", "doggiehood-v9.9.9.aab"])

    def test_a_jarsigner_failure_raises(self):
        failed = subprocess.CompletedProcess(
            args=[], returncode=1, stdout="",
            stderr="jarsigner: java.lang.SecurityException: SHA-256 digest error")
        with mock.patch("verify_release_signature.subprocess.run", return_value=failed):
            with self.assertRaises(MalformedBundleOutput):
                print_bundle_certs(
                    "doggiehood-v9.9.9.aab", jarsigner="/jdk/bin/jarsigner",
                    keytool="/jdk/bin/keytool")


class CommittedFingerprintTests(unittest.TestCase):
    """The pinned certificate is repo content, so a bad paste fails here.

    The fingerprint is public — it is in every published APK — which is why it
    is committed rather than held as a secret. What it must never be is
    *wrong*: a typo would fail every release with a mismatch that looks like a
    compromised key.
    """

    REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(
        os.path.dirname(os.path.abspath(__file__)))))
    EXPECTED_FILE = os.path.join(REPO_ROOT, ".github", "release-cert-sha256.txt")

    def test_the_committed_fingerprint_is_a_wellformed_sha256(self):
        fingerprint = read_expected_fingerprint(self.EXPECTED_FILE)
        self.assertEqual(len(fingerprint), 64)
        self.assertEqual(fingerprint, fingerprint.lower())
        int(fingerprint, 16)


class ReleaseWorkflowSigningTests(unittest.TestCase):
    """The gate only protects a release if the keystore reaches the builder.

    Both paths that produce a release asset — `release-please.yml`'s
    `build-and-attach` job and the `release-build.yml` backfill — must sign
    *both* the device and emulator APKs with the release keystore and verify
    the result before uploading. And per the #630 decision, the release
    keystore must never be referenced by a `pull_request`-triggered workflow:
    PR and RC builds stay debug-signed with the `.debug` applicationId suffix
    (#80), so they install side-by-side and never upgrade into the real app.
    """

    REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(
        os.path.dirname(os.path.abspath(__file__)))))
    RELEASE_WORKFLOWS = ("release-please.yml", "release-build.yml")
    PR_TRIGGERED_WORKFLOWS = ("pr-build.yml", "rc-build.yml")
    BUILD_STEPS = (
        "Build Android release APK", "Build Android emulator APK",
        "Build Android release app bundle")
    BUNDLE_BUILD_STEP = "Build Android release app bundle"
    ATTACH_STEP = "Attach the release assets"
    PR_BUNDLE_BUILD_STEP = "Build Android debug app bundle"
    PR_BUILD_BUNDLE_PARSE_STEP = "Prove the release-signature gate parses the built app bundle"
    KEYSTORE_SECRET = "ANDROID_KEYSTORE_BASE64"
    VERIFY_STEP = "Verify the release signature"
    PR_BUILD_PARSE_STEP = "Prove the release-signature gate parses the built APK"

    def _workflow_text(self, workflow):
        path = os.path.join(self.REPO_ROOT, ".github", "workflows", workflow)
        with open(path, encoding="utf-8") as handle:
            return handle.read()

    def _step_body(self, workflow, step_name):
        """The YAML lines of one named step, up to the next step at its indent."""
        lines = self._workflow_text(workflow).splitlines()
        start = None
        indent = None
        for index, line in enumerate(lines):
            if line.strip() == "- name: {0}".format(step_name):
                start = index
                indent = len(line) - len(line.lstrip())
                break
        self.assertIsNotNone(
            start, "{0} has no '{1}' step".format(workflow, step_name))

        body = [lines[start]]
        for line in lines[start + 1:]:
            if line.strip().startswith("- ") and (len(line) - len(line.lstrip())) == indent:
                break
            body.append(line)
        return "\n".join(body)

    def test_every_release_build_step_receives_the_release_keystore(self):
        for workflow in self.RELEASE_WORKFLOWS:
            for step in self.BUILD_STEPS:
                with self.subTest(workflow=workflow, step=step):
                    body = self._step_body(workflow, step)
                    self.assertIn(
                        "androidKeystoreBase64", body,
                        "{0}'s '{1}' step does not sign with the release keystore, so "
                        "it would fall back to the debug key (#630)".format(workflow, step))
                    self.assertIn("androidKeyaliasName", body)

    def test_every_release_workflow_verifies_the_signature_before_uploading(self):
        for workflow in self.RELEASE_WORKFLOWS:
            with self.subTest(workflow=workflow):
                text = self._workflow_text(workflow)
                self.assertIn(
                    self.VERIFY_STEP, text,
                    "{0} uploads release assets without checking the signing "
                    "certificate (#630)".format(workflow))
                self.assertLess(
                    text.index(self.VERIFY_STEP), text.index("gh release upload"),
                    "{0} verifies the signature after uploading, which is too "
                    "late".format(workflow))

    def test_no_pull_request_triggered_workflow_touches_the_release_keystore(self):
        for workflow in self.PR_TRIGGERED_WORKFLOWS:
            with self.subTest(workflow=workflow):
                self.assertNotIn(
                    self.KEYSTORE_SECRET, self._workflow_text(workflow),
                    "{0} is pull_request-triggered and must never reach the release "
                    "keystore (#630)".format(workflow))

    def test_pr_build_proves_the_gate_parses_the_real_apk(self):
        # The invariant of #764: the parser reads apksigner output for an APK
        # this repo's own CI built, on every PR, before any release depends on it.
        text = self._workflow_text("pr-build.yml")
        body = self._step_body("pr-build.yml", self.PR_BUILD_PARSE_STEP)
        self.assertIn("verify_release_signature.py", body)
        self.assertIn("--parse-only", body)
        self.assertIn("build/Android", body)
        self.assertLess(
            text.index("- name: Build Android debug APK"),
            text.index("- name: " + self.PR_BUILD_PARSE_STEP),
            "the parse-only proof must run after the APK is built")

    # --- App bundle (#863) --------------------------------------------------

    def _previous_step_body(self, workflow, step_name):
        """The body of the step immediately before the named one."""
        lines = self._workflow_text(workflow).splitlines()
        names = [line.strip()[len("- name: "):] for line in lines
                 if line.strip().startswith("- name: ")]
        self.assertIn(step_name, names, "{0} has no '{1}' step".format(workflow, step_name))
        position = names.index(step_name)
        self.assertGreater(position, 0)
        return self._step_body(workflow, names[position - 1])

    def test_every_release_workflow_builds_an_app_bundle(self):
        for workflow in self.RELEASE_WORKFLOWS:
            with self.subTest(workflow=workflow):
                body = self._step_body(workflow, self.BUNDLE_BUILD_STEP)
                self.assertIn("androidExportType: androidAppBundle", body)
                self.assertIn("buildsPath: build-bundle", body)

    def test_the_bundle_build_starts_from_a_reset_player_build(self):
        # Same per-variant rule as the two APKs (#706): no build may be served
        # from another variant's cached player.
        for workflow in self.RELEASE_WORKFLOWS:
            with self.subTest(workflow=workflow):
                self.assertIn(
                    "rm -rf Library/Bee",
                    self._previous_step_body(workflow, self.BUNDLE_BUILD_STEP))

    def test_the_bundle_is_signature_checked_before_anything_is_uploaded(self):
        # The invariant of #863: an unsigned or debug-signed AAB is never
        # attached. The gate must cover the bundle and run before every upload.
        for workflow in self.RELEASE_WORKFLOWS:
            with self.subTest(workflow=workflow):
                text = self._workflow_text(workflow)
                verify = self._step_body(workflow, self.VERIFY_STEP)
                self.assertIn('"doggiehood-${TAG}.aab"', verify)
                uploads = [index for index in range(len(text))
                           if text.startswith("gh release upload", index)]
                self.assertTrue(uploads)
                self.assertLess(text.index("- name: " + self.VERIFY_STEP), min(uploads))

    def test_the_bundle_is_attached_beside_both_apks(self):
        for workflow in self.RELEASE_WORKFLOWS:
            with self.subTest(workflow=workflow):
                body = self._step_body(workflow, self.ATTACH_STEP)
                for asset in ("doggiehood-${TAG}.apk", "doggiehood-${TAG}-emulator.apk",
                              "doggiehood-${TAG}.aab"):
                    self.assertIn('gh release upload "$TAG" "{0}" --clobber'.format(asset), body)

    def test_pr_build_proves_the_gate_parses_a_real_bundle(self):
        # The #764 invariant, extended to the bundle: the parser reads the JDK
        # tools' output for a bundle this repo's CI built, on every PR.
        text = self._workflow_text("pr-build.yml")
        build = self._step_body("pr-build.yml", self.PR_BUNDLE_BUILD_STEP)
        self.assertIn("androidExportType: androidAppBundle", build)
        self.assertIn(
            "rm -rf Library/Bee",
            self._previous_step_body("pr-build.yml", self.PR_BUNDLE_BUILD_STEP))
        parse = self._step_body("pr-build.yml", self.PR_BUILD_BUNDLE_PARSE_STEP)
        self.assertIn("verify_release_signature.py", parse)
        self.assertIn("--parse-only", parse)
        self.assertIn("*.aab", parse)
        self.assertLess(
            text.index("- name: " + self.PR_BUNDLE_BUILD_STEP),
            text.index("- name: " + self.PR_BUILD_BUNDLE_PARSE_STEP))


if __name__ == "__main__":
    unittest.main()
