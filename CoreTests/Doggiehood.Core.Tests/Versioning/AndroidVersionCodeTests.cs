using System;
using Doggiehood.Core.Versioning;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Versioning
{
    /// <summary>
    /// The release versionCode formula (#864): <c>major * 10000 + minor * 100 + patch</c>,
    /// reused from Simple Stretch. Pins the two invariants in
    /// docs/engineering/versioning.md — every release's versionCode is strictly
    /// greater than the one before it, and a version the formula can't encode
    /// without colliding is rejected rather than encoded.
    /// </summary>
    public class AndroidVersionCodeTests
    {
        [TestCase("0.18.0", 1800)]
        [TestCase("1.2.3", 10203)]
        [TestCase("0.0.1", 1)]
        [TestCase("0.19.0", 1900)]
        public void FromVersion_IsMajorTimesTenThousandPlusMinorTimesHundredPlusPatch(string version, int expected)
        {
            Assert.That(AndroidVersionCode.FromVersion(version), Is.EqualTo(expected));
        }

        [Test]
        public void FromVersion_TrimsSurroundingWhitespace()
        {
            // VERSION file contents typically arrive with a trailing newline.
            Assert.That(AndroidVersionCode.FromVersion(" 0.18.0\n"), Is.EqualTo(1800));
        }

        [Test]
        public void FromVersion_RisesStrictlyAcrossOrderedReleases()
        {
            // Invariant — every release's versionCode is strictly greater than
            // the one before it: across patch, minor and major bumps, including
            // the largest encodable patch and minor right before a rollover.
            var ordered = new[]
            {
                "0.0.1", "0.0.99", "0.1.0", "0.18.0", "0.18.1", "0.18.99",
                "0.19.0", "0.99.99", "1.0.0", "1.0.1", "1.99.99", "2.0.0", "10.0.0",
            };

            for (var i = 1; i < ordered.Length; i++)
            {
                Assert.That(
                    AndroidVersionCode.FromVersion(ordered[i]),
                    Is.GreaterThan(AndroidVersionCode.FromVersion(ordered[i - 1])),
                    $"{ordered[i]} must encode above {ordered[i - 1]}");
            }
        }

        [Test]
        public void FromVersion_ReachesPlaysCeilingExactly_AtTheLargestEncodableVersion()
        {
            // Play's ceiling is inclusive: 210000.0.0 encodes to exactly
            // 2,100,000,000, the last value Play accepts.
            Assert.That(AndroidVersionCode.FromVersion("209999.99.99"), Is.EqualTo(2_099_999_999));
            Assert.That(AndroidVersionCode.FromVersion("210000.0.0"), Is.EqualTo(AndroidVersionCode.PlayMaximum));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("0.18")]
        [TestCase("0.18.0.1")]
        [TestCase("v0.18.0")]
        [TestCase("a.b.c")]
        [TestCase("0.-1.0")]
        [TestCase("0.18.0 # x-release-please-version")]
        public void FromVersion_RejectsMalformedInput(string version)
        {
            Assert.That(() => AndroidVersionCode.FromVersion(version), Throws.TypeOf<ArgumentException>());
        }

        [TestCase("0.19.0-rc1")]
        [TestCase("1.0.0-beta.2")]
        [TestCase("1.0.0+build.5")]
        public void FromVersion_RejectsAPrereleaseOrBuildSuffix(string version)
        {
            Assert.That(() => AndroidVersionCode.FromVersion(version), Throws.TypeOf<ArgumentException>());
        }

        [TestCase("0.100.0")]
        [TestCase("1.250.3")]
        public void FromVersion_RejectsAMinorOfOneHundredOrMore(string version)
        {
            // 0.100.0 would encode to 10000 — the same as 1.0.0.
            Assert.That(() => AndroidVersionCode.FromVersion(version), Throws.TypeOf<ArgumentException>());
        }

        [TestCase("0.1.100")]
        [TestCase("2.3.999")]
        public void FromVersion_RejectsAPatchOfOneHundredOrMore(string version)
        {
            // 0.1.100 would encode to 200 — the same as 0.2.0.
            Assert.That(() => AndroidVersionCode.FromVersion(version), Throws.TypeOf<ArgumentException>());
        }

        [TestCase("210000.0.1")]
        [TestCase("210001.0.0")]
        [TestCase("999999999.0.0")]
        [TestCase("99999999999999999999.0.0")]
        public void FromVersion_RejectsAResultAbovePlaysCeiling(string version)
        {
            Assert.That(() => AndroidVersionCode.FromVersion(version), Throws.TypeOf<ArgumentException>());
        }

        [TestCase("0.18.0 # x-release-please-version\n", 1800)]
        [TestCase("1.2.3\n", 10203)]
        [TestCase("0.19.0# x-release-please-version", 1900)]
        public void FromVersionFile_StripsTheReleasePleaseMarker(string fileText, int expected)
        {
            Assert.That(AndroidVersionCode.FromVersionFile(fileText), Is.EqualTo(expected));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("# x-release-please-version")]
        public void FromVersionFile_RejectsAFileWithNoVersion(string fileText)
        {
            Assert.That(() => AndroidVersionCode.FromVersionFile(fileText), Throws.TypeOf<ArgumentException>());
        }
    }
}
