using System;

namespace Doggiehood.Core.Showcase
{
    /// <summary>The outcome of comparing a fresh store capture with the
    /// committed one (#868, STORE-SHOT-017).</summary>
    public sealed class CaptureComparisonResult
    {
        public CaptureComparisonResult(bool sizeMismatch, int pixelCount, int pixelsOverTolerance,
            int maxChannelDelta, bool[] overToleranceMask)
        {
            SizeMismatch = sizeMismatch;
            PixelCount = pixelCount;
            PixelsOverTolerance = pixelsOverTolerance;
            MaxChannelDelta = maxChannelDelta;
            OverToleranceMask = overToleranceMask;
        }

        /// <summary>The two frames are not the same size; they never match.</summary>
        public bool SizeMismatch { get; }

        public int PixelCount { get; }

        /// <summary>Pixels with any channel further apart than
        /// <see cref="CaptureTolerance.MaxChannelDelta"/>.</summary>
        public int PixelsOverTolerance { get; }

        /// <summary>The largest single-channel difference seen anywhere.</summary>
        public int MaxChannelDelta { get; }

        /// <summary>One entry per pixel, row-major in the frames' own order:
        /// true where that pixel is over the channel tolerance. Empty on a size
        /// mismatch.</summary>
        public bool[] OverToleranceMask { get; }

        public double DifferingFraction => PixelCount == 0 ? 0d : (double)PixelsOverTolerance / PixelCount;

        public bool Matches =>
            !SizeMismatch && DifferingFraction <= CaptureTolerance.MaxDifferingPixelFraction;
    }

    /// <summary>
    /// #868, STORE-SHOT-017: compares two 8-bit RGB frames (three bytes per
    /// pixel, no alpha — STORE-SHOT-015) within the spec's tolerance. Pure data,
    /// so the verify job's pass/fail rule is unit-tested here rather than
    /// inside the Unity capture.
    /// </summary>
    public static class CaptureComparison
    {
        /// <summary>Red, green, blue: the raw captures carry no alpha.</summary>
        public const int ChannelsPerPixel = 3;

        public static CaptureComparisonResult Compare(
            byte[] expectedRgb, int expectedWidth, int expectedHeight,
            byte[] actualRgb, int actualWidth, int actualHeight)
        {
            if (expectedRgb == null) throw new ArgumentNullException(nameof(expectedRgb));
            if (actualRgb == null) throw new ArgumentNullException(nameof(actualRgb));

            var pixelCount = expectedWidth * expectedHeight;
            if (expectedWidth != actualWidth || expectedHeight != actualHeight
                || expectedRgb.Length != pixelCount * ChannelsPerPixel
                || actualRgb.Length != pixelCount * ChannelsPerPixel)
            {
                return new CaptureComparisonResult(true, pixelCount, pixelCount, 0, new bool[0]);
            }

            var mask = new bool[pixelCount];
            var over = 0;
            var maxDelta = 0;
            for (var pixel = 0; pixel < pixelCount; pixel++)
            {
                var pixelDelta = 0;
                for (var channel = 0; channel < ChannelsPerPixel; channel++)
                {
                    var index = pixel * ChannelsPerPixel + channel;
                    var delta = Math.Abs(expectedRgb[index] - actualRgb[index]);
                    if (delta > pixelDelta)
                    {
                        pixelDelta = delta;
                    }
                }

                if (pixelDelta > maxDelta)
                {
                    maxDelta = pixelDelta;
                }

                if (pixelDelta > CaptureTolerance.MaxChannelDelta)
                {
                    mask[pixel] = true;
                    over++;
                }
            }

            return new CaptureComparisonResult(false, pixelCount, over, maxDelta, mask);
        }
    }
}
