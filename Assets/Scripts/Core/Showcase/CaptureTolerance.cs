namespace Doggiehood.Core.Showcase
{
    /// <summary>
    /// #868, STORE-SHOT-017 in docs/specs/store-listing.md: how far a fresh
    /// store capture may differ from the committed one and still match. The
    /// spec page is the source of truth; these mirror it, and
    /// CaptureToleranceSpecTests fails if the two ever disagree.
    /// </summary>
    public static class CaptureTolerance
    {
        /// <summary>The most any one colour channel (0–255) may differ on a pixel
        /// before that pixel counts as differing.</summary>
        public const int MaxChannelDelta = 2;

        /// <summary>The largest fraction of a frame's pixels that may differ by
        /// more than <see cref="MaxChannelDelta"/> (0.1%).</summary>
        public const double MaxDifferingPixelFraction = 0.001;
    }
}
