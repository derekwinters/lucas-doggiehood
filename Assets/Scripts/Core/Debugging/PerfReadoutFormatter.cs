using System.Globalization;

namespace Doggiehood.Core.Debugging
{
    /// <summary>
    /// #910: the text of each debug performance readout row — how every stat is
    /// rounded and which unit it carries (docs/specs/ui/debug-performance-readout.md).
    /// Engine-free, culture-invariant (a device set to a comma-decimal locale must
    /// not change "96.4 MB"), and tested in plain NUnit; the Unity layer only
    /// samples the engine and hands the numbers here.
    /// </summary>
    public static class PerfReadoutFormatter
    {
        /// <summary>A stat the engine cannot report on this build (the render
        /// counters need a development player). Reads "n/a", never a misleading 0.</summary>
        public const long Unavailable = -1;

        /// <summary>What an unavailable stat reads.</summary>
        public const string UnavailableText = "n/a";

        public const string FpsLabel = "FPS";
        public const string TrianglesLabel = "Triangles";
        public const string DrawCallsLabel = "Draw calls";
        public const string TextureMemoryLabel = "Texture mem";

        private const long BytesPerMegabyte = 1024L * 1024L;
        private const string FpsFormat = "{0} fps · worst {1} ms";
        private const string WholeNumberFormat = "N0";
        private const string TrianglesFormat = "{0} tris";
        private const string DrawCallsFormat = "{0} calls";
        private const string MegabytesFormat = "{0} MB";
        private const string OneDecimalFormat = "F1";

        private static readonly string[] Labels =
        {
            FpsLabel,
            TrianglesLabel,
            DrawCallsLabel,
            TextureMemoryLabel,
        };

        /// <summary>The four row labels, top to bottom.</summary>
        public static string[] RowLabels => (string[])Labels.Clone();

        public static string Fps(float averageFps, float worstFrameMs)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                FpsFormat,
                Whole(averageFps),
                Whole(worstFrameMs));
        }

        public static string Triangles(long triangles)
        {
            return triangles < 0
                ? UnavailableText
                : string.Format(CultureInfo.InvariantCulture, TrianglesFormat, Grouped(triangles));
        }

        public static string DrawCalls(long drawCalls)
        {
            return drawCalls < 0
                ? UnavailableText
                : string.Format(CultureInfo.InvariantCulture, DrawCallsFormat, Grouped(drawCalls));
        }

        public static string TextureMemory(long bytes)
        {
            if (bytes < 0)
            {
                return UnavailableText;
            }

            var megabytes = (double)bytes / BytesPerMegabyte;
            return string.Format(
                CultureInfo.InvariantCulture,
                MegabytesFormat,
                megabytes.ToString(OneDecimalFormat, CultureInfo.InvariantCulture));
        }

        /// <summary>All four rows' value text, in the order of <see cref="RowLabels"/>.</summary>
        public static string[] Lines(
            float averageFps, float worstFrameMs, long triangles, long drawCalls, long textureBytes)
        {
            return new[]
            {
                Fps(averageFps, worstFrameMs),
                Triangles(triangles),
                DrawCalls(drawCalls),
                TextureMemory(textureBytes),
            };
        }

        private static string Whole(float value)
        {
            return ((long)System.Math.Round(value, System.MidpointRounding.AwayFromZero))
                .ToString(CultureInfo.InvariantCulture);
        }

        private static string Grouped(long value)
        {
            return value.ToString(WholeNumberFormat, CultureInfo.InvariantCulture);
        }
    }
}
