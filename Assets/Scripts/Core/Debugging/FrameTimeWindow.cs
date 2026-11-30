using System;
using System.Collections.Generic;

namespace Doggiehood.Core.Debugging
{
    /// <summary>
    /// #910: a rolling window of recent frame times, the engine-free half of the
    /// debug performance readout (docs/specs/ui/debug-performance-readout.md).
    /// The Unity layer feeds it one frame time per rendered frame; it reports
    /// the average frames per second and the worst single frame over the last
    /// <see cref="DefaultSpanSeconds"/>, so a one-frame hitch shows up instead of
    /// being averaged away.
    ///
    /// <para>Average FPS is frames divided by elapsed time, not the mean of
    /// per-frame rates (which over-weights fast frames). Reads nothing, saves
    /// nothing.</para>
    /// </summary>
    public sealed class FrameTimeWindow
    {
        /// <summary>The "last few seconds" the readout covers.</summary>
        public const float DefaultSpanSeconds = 3f;

        private const float MillisecondsPerSecond = 1000f;

        private readonly Queue<float> frames = new Queue<float>();
        private readonly float spanSeconds;
        private float heldSeconds;

        public FrameTimeWindow(float spanSeconds = DefaultSpanSeconds)
        {
            if (spanSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(spanSeconds));
            }

            this.spanSeconds = spanSeconds;
        }

        /// <summary>How many frames the window currently holds.</summary>
        public int SampleCount => frames.Count;

        /// <summary>How much frame time the window currently holds, in seconds.</summary>
        public float SpanHeldSeconds => heldSeconds;

        /// <summary>Frames per second over the window: frames held divided by the
        /// time they took. Zero when empty.</summary>
        public float AverageFps => heldSeconds > 0f ? frames.Count / heldSeconds : 0f;

        /// <summary>The longest single frame in the window, in milliseconds. Zero
        /// when empty.</summary>
        public float WorstFrameMs
        {
            get
            {
                var worst = 0f;
                foreach (var frame in frames)
                {
                    if (frame > worst)
                    {
                        worst = frame;
                    }
                }

                return worst * MillisecondsPerSecond;
            }
        }

        /// <summary>Records one frame's duration in seconds, then drops the
        /// oldest frames until what remains fits the span. A frame time that is
        /// not positive is ignored (a paused or first frame).</summary>
        public void Add(float frameSeconds)
        {
            if (frameSeconds <= 0f)
            {
                return;
            }

            frames.Enqueue(frameSeconds);
            heldSeconds += frameSeconds;

            while (frames.Count > 1 && heldSeconds - frames.Peek() >= spanSeconds)
            {
                heldSeconds -= frames.Dequeue();
            }
        }

        /// <summary>Forgets every frame, e.g. when the readout is switched off.</summary>
        public void Clear()
        {
            frames.Clear();
            heldSeconds = 0f;
        }
    }
}
