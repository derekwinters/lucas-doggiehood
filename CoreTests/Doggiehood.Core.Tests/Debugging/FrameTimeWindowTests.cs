using Doggiehood.Core.Debugging;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Debugging
{
    /// <summary>
    /// #910: the rolling frame-time window behind the debug performance
    /// readout (docs/specs/ui/debug-performance-readout.md). It reports the
    /// average frames per second and the worst single frame time over the last
    /// few seconds, so a one-frame hitch shows up instead of being averaged away.
    /// </summary>
    public class FrameTimeWindowTests
    {
        private const float SixtyFpsFrame = 1f / 60f;
        private const float ThirtyFpsFrame = 1f / 30f;
        private const float HitchFrame = 0.1f;
        private const float SpanSeconds = 3f;
        private const float Tolerance = 0.01f;
        private const float MillisecondsPerSecond = 1000f;
        private const int FramePastSpanMargin = 2; // float rounding: 3 s / (1/60 s) lands just under 180

        [Test]
        public void AnEmptyWindow_ReportsZeroFpsAndZeroWorstFrame()
        {
            var window = new FrameTimeWindow(SpanSeconds);

            Assert.That(window.AverageFps, Is.EqualTo(0f));
            Assert.That(window.WorstFrameMs, Is.EqualTo(0f));
            Assert.That(window.SampleCount, Is.EqualTo(0));
        }

        [Test]
        public void SteadyFrames_ReportTheirRateAsTheAverageFps()
        {
            var window = new FrameTimeWindow(SpanSeconds);
            for (var i = 0; i < 60; i++)
            {
                window.Add(SixtyFpsFrame);
            }

            Assert.That(window.AverageFps, Is.EqualTo(60f).Within(Tolerance));
        }

        [Test]
        public void AverageFps_IsFramesOverElapsedTime_NotTheMeanOfPerFrameRates()
        {
            // 30 frames at 60 fps (0.5 s) + 15 frames at 30 fps (0.5 s) = 45 frames in 1 s.
            var window = new FrameTimeWindow(SpanSeconds);
            for (var i = 0; i < 30; i++)
            {
                window.Add(SixtyFpsFrame);
            }

            for (var i = 0; i < 15; i++)
            {
                window.Add(ThirtyFpsFrame);
            }

            Assert.That(window.AverageFps, Is.EqualTo(45f).Within(Tolerance));
        }

        [Test]
        public void WorstFrameMs_IsTheLongestFrameInTheWindow()
        {
            var window = new FrameTimeWindow(SpanSeconds);
            window.Add(SixtyFpsFrame);
            window.Add(HitchFrame);
            window.Add(SixtyFpsFrame);

            Assert.That(window.WorstFrameMs, Is.EqualTo(HitchFrame * MillisecondsPerSecond).Within(Tolerance));
        }

        [Test]
        public void FramesOlderThanTheSpan_AreDropped_SoAHitchAgesOut()
        {
            var window = new FrameTimeWindow(SpanSeconds);
            window.Add(HitchFrame);
            // Enough steady frames to push the hitch past the span.
            var framesPastSpan = (int)(SpanSeconds / SixtyFpsFrame) + FramePastSpanMargin;
            for (var i = 0; i < framesPastSpan; i++)
            {
                window.Add(SixtyFpsFrame);
            }

            Assert.That(window.WorstFrameMs, Is.EqualTo(SixtyFpsFrame * MillisecondsPerSecond).Within(Tolerance));
            Assert.That(window.AverageFps, Is.EqualTo(60f).Within(Tolerance));
        }

        [Test]
        public void TheWindow_NeverHoldsMoreThanItsSpanOfFrames()
        {
            var window = new FrameTimeWindow(SpanSeconds);
            for (var i = 0; i < 1000; i++)
            {
                window.Add(SixtyFpsFrame);
            }

            Assert.That(window.SpanHeldSeconds, Is.LessThanOrEqualTo(SpanSeconds + SixtyFpsFrame));
        }

        [Test]
        public void ANonPositiveFrameTime_IsIgnored()
        {
            var window = new FrameTimeWindow(SpanSeconds);
            window.Add(0f);
            window.Add(-1f);

            Assert.That(window.SampleCount, Is.EqualTo(0));
        }

        [Test]
        public void Clear_EmptiesTheWindow()
        {
            var window = new FrameTimeWindow(SpanSeconds);
            window.Add(SixtyFpsFrame);
            window.Clear();

            Assert.That(window.SampleCount, Is.EqualTo(0));
            Assert.That(window.AverageFps, Is.EqualTo(0f));
        }

        [Test]
        public void ANonPositiveSpan_IsRejected()
        {
            Assert.That(() => new FrameTimeWindow(0f), Throws.TypeOf<System.ArgumentOutOfRangeException>());
        }

        [Test]
        public void TheDefaultSpan_IsAFewSeconds()
        {
            Assert.That(FrameTimeWindow.DefaultSpanSeconds, Is.GreaterThanOrEqualTo(2f).And.LessThanOrEqualTo(5f));
        }
    }
}
