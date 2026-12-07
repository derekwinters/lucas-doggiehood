using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Doggiehood.Core.Showcase;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Showcase
{
    /// <summary>
    /// #868: the capture tolerance is a requirement written in
    /// docs/specs/store-listing.md (STORE-SHOT-017), not a number chosen in
    /// code. The code mirrors the spec, and this fails the moment they differ.
    /// </summary>
    public class CaptureToleranceSpecTests
    {
        private static readonly Regex Requirement = new Regex(
            @"\*\*STORE-SHOT-017\*\*.*?within \*\*(\d+)\*\*.*?at most \*\*([\d.]+)%\*\*",
            RegexOptions.Singleline);

        private const double PercentPerFraction = 100d;

        [Test]
        public void TheCodesTolerance_IsTheSpecsTolerance()
        {
            var spec = File.ReadAllText(Path.Combine(ShowcaseSaveTests.RepoRoot(), "docs", "specs", "store-listing.md"));
            var match = Requirement.Match(spec);
            Assert.That(match.Success, Is.True, "STORE-SHOT-017 states the channel and pixel tolerance");

            Assert.That(CaptureTolerance.MaxChannelDelta,
                Is.EqualTo(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)));
            Assert.That(CaptureTolerance.MaxDifferingPixelFraction * PercentPerFraction,
                Is.EqualTo(double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)).Within(1e-9));
        }
    }
}
