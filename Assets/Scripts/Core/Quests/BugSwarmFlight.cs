using System;

namespace Doggiehood.Core.Quests
{
    /// <summary>A point relative to the centre of a bug swarm, in Unity's
    /// axes (Y up), metres. Plain data so Core stays engine-free.</summary>
    public readonly struct BugFlightPoint
    {
        public BugFlightPoint(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float X { get; }
        public float Y { get; }
        public float Z { get; }
    }

    /// <summary>
    /// #927: how the bug-problem swarm flies over its house, and how it
    /// scatters when the house is sprayed. Each bug flies a loose, looping
    /// orbit about the swarm's centre (above the house's roofline): a steady
    /// circle whose radius wobbles a little, with a gentle bob. The Unity
    /// <c>BugSwarmView</c> only places the bug models where this says.
    ///
    /// Invariant — a bug never drifts off its house: every bug's flight path
    /// stays within <see cref="SwarmRadius"/> of the swarm's centre and within
    /// <see cref="HoverBob"/> of its height, for all time. Only the spray
    /// scatter carries a bug away, and the marker is removed when it ends.
    /// </summary>
    public static class BugSwarmFlight
    {
        /// <summary>How many bugs fly over a house with a bug problem — today's
        /// five, each about the old graybox cube's size (#927 triage).</summary>
        public const int BugCount = 5;

        /// <summary>The loose orbit's mean radius (metres): the old cube
        /// ring's spread.</summary>
        public const float OrbitRadius = 1.1f;

        /// <summary>How far each bug's orbit radius swings in and out
        /// (metres), so the loop reads as loose rather than a carousel.</summary>
        public const float OrbitWobble = 0.25f;

        /// <summary>The furthest any bug ever flies from the swarm's centre
        /// (metres), horizontally.</summary>
        public const float SwarmRadius = OrbitRadius + OrbitWobble;

        /// <summary>How fast the swarm circles its house.</summary>
        public const float OrbitDegreesPerSecond = 45f;

        /// <summary>How fast a bug's orbit radius swings in and out (radians
        /// per second).</summary>
        public const float WobbleSpeed = 1.3f;

        /// <summary>How many wobble cycles are spread around the ring, so
        /// neighbouring bugs swing in and out at different times.</summary>
        public const float WobblePhasePerBug = 2f;

        /// <summary>Each bug's vertical bob about the swarm's height (metres).</summary>
        public const float HoverBob = 0.18f;

        /// <summary>How fast a bug bobs (radians per second).</summary>
        public const float BobSpeed = 2.2f;

        /// <summary>The closest two bugs' centres may be at rest (metres): the
        /// bug model's length, so no two bugs overlap.</summary>
        public const float MinimumBugGap = 0.7f;

        /// <summary>The bug model's scale in the game. The approved export is
        /// already sized like the old 0.6 m cube (#334), so it is drawn as-is.</summary>
        public const float BugModelScale = 1f;

        /// <summary>How long the spray mist and the scatter last (seconds);
        /// the marker is removed when they end.</summary>
        public const float SprayDurationSeconds = 1.2f;

        /// <summary>How far a scattering bug flies out, away from the house
        /// (metres), over the whole spray.</summary>
        public const float ScatterDistance = 3f;

        /// <summary>How far a scattering bug climbs (metres) over the whole spray.</summary>
        public const float ScatterRise = 3f;

        private const float FullTurnRadians = (float)(2.0 * Math.PI);
        private const float DegreesToRadians = (float)(Math.PI / 180.0);
        private const float RadiansToDegrees = (float)(180.0 / Math.PI);

        /// <summary>Where bug <paramref name="bug"/> is, relative to the
        /// swarm's centre, <paramref name="seconds"/> into its flight.</summary>
        public static BugFlightPoint Position(int bug, float seconds)
        {
            var slot = SlotRadians(bug);
            var angle = OrbitAngle(bug, seconds);
            var radius = OrbitRadius + OrbitWobble * (float)Math.Sin(WobbleSpeed * seconds + slot * WobblePhasePerBug);
            var height = HoverBob * (float)Math.Sin(BobSpeed * seconds + slot);
            return new BugFlightPoint(
                radius * (float)Math.Cos(angle),
                height,
                radius * (float)Math.Sin(angle));
        }

        /// <summary>The yaw (degrees, Unity convention: forward is
        /// (sin yaw, 0, cos yaw)) that points the bug's front (+Z) along its
        /// orbit.</summary>
        public static float HeadingYawDegrees(int bug, float seconds) =>
            -OrbitAngle(bug, seconds) * RadiansToDegrees;

        /// <summary>Where in its wing-flap clip (0..1) bug <paramref name="bug"/>
        /// starts, so the swarm's wings do not beat in step.</summary>
        public static float WingFlapStartFraction(int bug) => (float)bug / BugCount;

        /// <summary>How far through the scatter (0..1) the spray is after
        /// <paramref name="elapsedSeconds"/>.</summary>
        public static float ScatterProgress(float elapsedSeconds) =>
            Math.Max(0f, Math.Min(1f, elapsedSeconds / SprayDurationSeconds));

        /// <summary>True once the spray has played out and the marker can go.</summary>
        public static bool IsSprayFinished(float elapsedSeconds) => elapsedSeconds >= SprayDurationSeconds;

        /// <summary>Where a bug that was at <paramref name="from"/> when the
        /// house was sprayed is at <paramref name="progress"/> (0..1) through
        /// the scatter: straight out from the house and up.</summary>
        public static BugFlightPoint ScatterPosition(BugFlightPoint from, float progress)
        {
            var horizontal = (float)Math.Sqrt(from.X * from.X + from.Z * from.Z);
            var outX = horizontal > 0f ? from.X / horizontal : 1f;
            var outZ = horizontal > 0f ? from.Z / horizontal : 0f;
            var distance = ScatterDistance * progress;
            return new BugFlightPoint(
                from.X + outX * distance,
                from.Y + ScatterRise * progress,
                from.Z + outZ * distance);
        }

        private static float SlotRadians(int bug) => FullTurnRadians * bug / BugCount;

        private static float OrbitAngle(int bug, float seconds) =>
            SlotRadians(bug) + OrbitDegreesPerSecond * DegreesToRadians * seconds;
    }
}
