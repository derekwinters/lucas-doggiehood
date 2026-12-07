using Doggiehood.Core.Showcase;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Showcase
{
    /// <summary>#868, STORE-SHOT-017: a fresh capture matches the committed one
    /// when every colour channel is within the spec's channel tolerance, except
    /// on at most the spec's fraction of pixels. A size mismatch never matches.</summary>
    public class CaptureComparisonTests
    {
        private const int Width = 100;
        private const int Height = 100;
        private const int PixelCount = Width * Height;

        private static byte[] Frame(byte value)
        {
            var rgb = new byte[PixelCount * CaptureComparison.ChannelsPerPixel];
            for (var i = 0; i < rgb.Length; i++)
            {
                rgb[i] = value;
            }

            return rgb;
        }

        private static CaptureComparisonResult Compare(byte[] expected, byte[] actual) =>
            CaptureComparison.Compare(expected, Width, Height, actual, Width, Height);

        [Test]
        public void IdenticalFrames_Match()
        {
            var result = Compare(Frame(100), Frame(100));
            Assert.That(result.Matches, Is.True);
            Assert.That(result.PixelsOverTolerance, Is.EqualTo(0));
            Assert.That(result.MaxChannelDelta, Is.EqualTo(0));
        }

        [Test]
        public void EveryPixelOffByTheChannelTolerance_StillMatches()
        {
            var tolerance = CaptureTolerance.MaxChannelDelta;
            var result = Compare(Frame(100), Frame((byte)(100 + tolerance)));
            Assert.That(result.Matches, Is.True);
            Assert.That(result.MaxChannelDelta, Is.EqualTo(tolerance));
        }

        [Test]
        public void PixelsBeyondTheChannelTolerance_UpToTheAllowedFraction_Match_OneMoreDoesNot()
        {
            var allowed = (int)(PixelCount * CaptureTolerance.MaxDifferingPixelFraction);
            Assert.That(allowed, Is.GreaterThan(0), "sanity: the test frame allows some differing pixels");

            var atLimit = Frame(100);
            for (var p = 0; p < allowed; p++)
            {
                atLimit[p * CaptureComparison.ChannelsPerPixel + 1] = 200;
            }

            Assert.That(Compare(Frame(100), atLimit).Matches, Is.True);

            atLimit[allowed * CaptureComparison.ChannelsPerPixel + 2] = 0;
            var overLimit = Compare(Frame(100), atLimit);
            Assert.That(overLimit.Matches, Is.False);
            Assert.That(overLimit.PixelsOverTolerance, Is.EqualTo(allowed + 1));
        }

        [Test]
        public void ADifferentSize_NeverMatches()
        {
            var smaller = CaptureComparison.Compare(Frame(100), Width, Height,
                new byte[(Width - 1) * Height * CaptureComparison.ChannelsPerPixel], Width - 1, Height);
            Assert.That(smaller.Matches, Is.False);
            Assert.That(smaller.SizeMismatch, Is.True);
        }

        [Test]
        public void TheDiffMask_MarksOnlyPixelsBeyondTheChannelTolerance()
        {
            var actual = Frame(100);
            actual[5 * CaptureComparison.ChannelsPerPixel] = 110;
            actual[6 * CaptureComparison.ChannelsPerPixel] = 101;
            var result = Compare(Frame(100), actual);
            Assert.That(result.OverToleranceMask[5], Is.True);
            Assert.That(result.OverToleranceMask[6], Is.False);
            Assert.That(result.OverToleranceMask[7], Is.False);
        }
    }
}
