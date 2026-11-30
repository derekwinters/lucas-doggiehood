using Doggiehood.Core.Debugging;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Debugging
{
    /// <summary>
    /// #910: how each readout stat is rounded and which unit it carries
    /// (docs/specs/ui/debug-performance-readout.md). The wireframe's strings are
    /// illustrative; these tests settle the real ones.
    /// </summary>
    public class PerfReadoutFormatterTests
    {
        private const float AverageFps = 58.4f;
        private const float WorstFrameMs = 24.2f;
        private const long Triangles = 184320;
        private const long DrawCalls = 142;
        private const long BytesPerMegabyte = 1024L * 1024L;
        private const long TextureBytes = 101088666; // 96.4 MB

        [Test]
        public void Fps_ShowsTheRoundedAverageAndTheWorstFrameWithUnits()
        {
            Assert.That(PerfReadoutFormatter.Fps(AverageFps, WorstFrameMs), Is.EqualTo("58 fps · worst 24 ms"));
        }

        [Test]
        public void Triangles_UseThousandsSeparatorsAndAUnit()
        {
            Assert.That(PerfReadoutFormatter.Triangles(Triangles), Is.EqualTo("184,320 tris"));
        }

        [Test]
        public void DrawCalls_AreAWholeNumberWithAUnit()
        {
            Assert.That(PerfReadoutFormatter.DrawCalls(DrawCalls), Is.EqualTo("142 calls"));
        }

        [Test]
        public void TextureMemory_IsMegabytesToOneDecimal()
        {
            Assert.That(PerfReadoutFormatter.TextureMemory(TextureBytes), Is.EqualTo("96.4 MB"));
            Assert.That(PerfReadoutFormatter.TextureMemory(BytesPerMegabyte), Is.EqualTo("1.0 MB"));
        }

        [Test]
        public void FormattingIsCultureInvariant()
        {
            var previous = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
                Assert.That(PerfReadoutFormatter.Triangles(Triangles), Is.EqualTo("184,320 tris"));
                Assert.That(PerfReadoutFormatter.TextureMemory(TextureBytes), Is.EqualTo("96.4 MB"));
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = previous;
            }
        }

        [Test]
        public void AStatTheEngineCannotReport_ReadsNotAvailable_NotZero()
        {
            Assert.That(PerfReadoutFormatter.Triangles(PerfReadoutFormatter.Unavailable), Is.EqualTo("n/a"));
            Assert.That(PerfReadoutFormatter.DrawCalls(PerfReadoutFormatter.Unavailable), Is.EqualTo("n/a"));
            Assert.That(PerfReadoutFormatter.TextureMemory(PerfReadoutFormatter.Unavailable), Is.EqualTo("n/a"));
        }

        [Test]
        public void TheRowsAreInTheApprovedOrderWithTheirLabels()
        {
            Assert.That(PerfReadoutFormatter.RowLabels,
                Is.EqualTo(new[] { "FPS", "Triangles", "Draw calls", "Texture mem" }));
        }

        [Test]
        public void Lines_ComposeTheFourRowsInOrder()
        {
            var lines = PerfReadoutFormatter.Lines(AverageFps, WorstFrameMs, Triangles, DrawCalls, TextureBytes);

            Assert.That(lines, Is.EqualTo(new[]
            {
                "58 fps · worst 24 ms",
                "184,320 tris",
                "142 calls",
                "96.4 MB",
            }));
        }
    }
}
