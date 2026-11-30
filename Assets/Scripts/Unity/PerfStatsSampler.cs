using Doggiehood.Core.Debugging;
using Unity.Profiling;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #910: reads the engine's own render counters for the debug performance
    /// readout (docs/specs/ui/debug-performance-readout.md). This is the only
    /// place that touches an engine stat; everything that decides what to show or
    /// how to word it is Core (<see cref="PerfReadoutFormatter"/>).
    ///
    /// <para>Triangles and draw calls come from Unity's render profiler counters,
    /// which a player only reports in a <b>development</b> build (and the Editor);
    /// a release player reports them as unavailable, which the readout shows as
    /// "n/a" rather than a misleading zero. Texture memory is always available.
    /// Reads only: no network, nothing saved.</para>
    /// </summary>
    public sealed class PerfStatsSampler
    {
        private const string TrianglesCounterName = "Triangles Count";
        private const string DrawCallsCounterName = "Draw Calls Count";

        private ProfilerRecorder triangles;
        private ProfilerRecorder drawCalls;
        private bool started;

        /// <summary>Starts the render counters. Safe to call again.</summary>
        public void Start()
        {
            if (started)
            {
                return;
            }

            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, TrianglesCounterName);
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, DrawCallsCounterName);
            started = true;
        }

        /// <summary>Stops the counters, releasing the profiler's recorders.</summary>
        public void Stop()
        {
            if (!started)
            {
                return;
            }

            triangles.Dispose();
            drawCalls.Dispose();
            started = false;
        }

        /// <summary>Triangles rendered last frame, or
        /// <see cref="PerfReadoutFormatter.Unavailable"/>.</summary>
        public long Triangles => started && triangles.Valid
            ? triangles.LastValue
            : PerfReadoutFormatter.Unavailable;

        /// <summary>Draw calls issued last frame, or
        /// <see cref="PerfReadoutFormatter.Unavailable"/>.</summary>
        public long DrawCalls => started && drawCalls.Valid
            ? drawCalls.LastValue
            : PerfReadoutFormatter.Unavailable;

        /// <summary>Texture memory in use, in bytes.</summary>
        public long TextureBytes => (long)Texture.currentTextureMemory;
    }
}
