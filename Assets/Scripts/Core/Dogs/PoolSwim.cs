using System;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Dogs
{
    /// <summary>#921: where a dog is in its time at its pool.</summary>
    public enum PoolSwimPhase
    {
        HoppingIn,
        Swimming,
        HoppingOut,
        Shaking,
        Done,
    }

    /// <summary>
    /// #921: a dog's time in its own pool, from the rim spot on the lawn and
    /// back. It hops in over the rim (a short tween, no clip of its own),
    /// paddles <see cref="SwimLaps"/> slow loop (<see cref="SwimLoop"/>) for
    /// <see cref="SwimSeconds"/> with the kit's Swim water line on the water
    /// surface, hops back out onto the lawn where it got in, and shakes dry for
    /// <see cref="ShakeSeconds"/>. #926: in the drawn model's own water
    /// (<see cref="PoolWater"/>), round or oval.
    ///
    /// <b>Invariant — a dog is never wet unless it just left its pool, and a
    /// dog that leaves its pool always shakes before it does anything else.</b>
    /// <see cref="IsWet"/> is true exactly from the hop out until the shake
    /// ends, and the shake always follows the hop out.
    ///
    /// The whole dog — its spine from nose to tail tip — stays inside the
    /// water while it swims, and passes over the shell wall only above the
    /// rim. Engine-free and not saved; the Unity layer mirrors
    /// <see cref="Position"/>, <see cref="Height"/> and <see cref="Heading"/>.
    /// </summary>
    public sealed class PoolSwim
    {
        /// <summary>How long a hop in or out takes.</summary>
        public const float HopSeconds = 0.6f;

        /// <summary>How long the dog swims (Derek's plan on #921: about 10 s).</summary>
        public const float SwimSeconds = 10f;

        /// <summary>How long the shake takes: the kit's Shake clip, 1 s.</summary>
        public const float ShakeSeconds = 1f;

        /// <summary>How many slow loops the dog paddles. Whole laps, so it
        /// gets out where it got in.</summary>
        public const int SwimLaps = 1;

        /// <summary>Room (metres) the dog keeps from the inside of the shell
        /// wall while it swims, and from the outside while it stands at the rim.</summary>
        public const float WallMargin = 0.05f;

        /// <summary>How far (metres) above the rim a hopping dog's paws pass.</summary>
        public const float RimClearance = 0.1f;

        /// <summary>How far out from the pool's outside a spot must be for the
        /// yard path to reach it: the yard grid's cell containing it has to be
        /// clear (<see cref="YardPath.CellClearance"/> at its centre), and that
        /// centre can be up to half a cell diagonal nearer the pool.</summary>
        public const float YardPathReachableGap = YardPath.CellClearance + YardPath.CellHalfDiagonal;

        /// <summary>The share of a hop, at its lawn end, spent springing up off
        /// the lawn (or landing on it) without travelling.</summary>
        public const float HopLawnHoldFraction = 0.15f;

        /// <summary>The share of a hop, at its water end, spent dropping into
        /// the water (or rising out of it) without travelling. A dog that only
        /// just fits the pool is clear of the wall only once it is over its
        /// spot and facing along its loop, so it gets there before it drops.</summary>
        public const float HopWaterHoldFraction = 0.3f;

        /// <summary>How many steps a hop is checked in when its lift is sized.</summary>
        private const int HopSamples = 256;

        /// <summary>How many points along the spine each hop step checks.</summary>
        private const int SpineSamples = 48;

        /// <summary>The smoothstep polynomial 3x² − 2x³'s two coefficients.</summary>
        private const float SmoothStepCubic = 3f;
        private const float SmoothStepSquare = 2f;

        private const float FullTurn = (float)(2.0 * Math.PI);

        /// <summary>How many rim spots round the pool are tried, nearest the approach first.</summary>
        public const int RimSpotCandidates = 16;

        private readonly PoolWater water;
        private readonly float noseReach;
        private readonly float tailReach;
        private readonly RoundedRect loop;
        private readonly float loopStart;
        private readonly float swimHeight;
        private readonly GridPoint rimSpot;
        private readonly Hop hopIn;
        private readonly Hop hopOut;
        private float phaseElapsed;

        public PoolSwimPhase Phase { get; private set; }

        /// <summary>The dog's pivot on the ground plane.</summary>
        public GridPoint Position { get; private set; }

        /// <summary>The dog's pivot height above the ground.</summary>
        public float Height { get; private set; }

        /// <summary>The unit direction the dog faces, on the ground plane.</summary>
        public GridPoint Heading { get; private set; }

        /// <summary>True from the hop out until the shake ends.</summary>
        public bool IsWet => Phase == PoolSwimPhase.HoppingOut || Phase == PoolSwimPhase.Shaking;

        public bool IsDone => Phase == PoolSwimPhase.Done;

        private PoolSwim(PoolWater water, Breed breed, GridPoint rimSpot)
        {
            this.water = water;
            this.rimSpot = rimSpot;
            noseReach = DogSwimBodies.NoseReach(breed);
            tailReach = DogSwimBodies.TailReach(breed);
            loop = SwimLoop(water, breed);
            swimHeight = water.SurfaceHeight - DogSwimBodies.WaterLine(breed);

            // Straight out from the pool at the rim spot, and the loop point nearest it.
            var rimCurve = RimSpotCurve(water, breed);
            var outward = rimCurve.PointAt(rimCurve.ParamOf(rimSpot)).Normal;
            var inward = Scale(outward, -1f);
            loopStart = loop.ParamOf(rimSpot);
            var swimStart = SwimPosition(loopStart);
            var swimHeading = loop.PointAt(loopStart).Tangent;

            // Over the rim and round to face along the loop first, then down
            // into the water; out of it the other way round.
            hopIn = PlanHop(rimSpot, 0f, inward, swimStart, swimHeight, swimHeading,
                HopLawnHoldFraction, 1f - HopWaterHoldFraction);
            hopOut = PlanHop(swimStart, swimHeight, swimHeading, rimSpot, 0f, outward,
                HopWaterHoldFraction, 1f - HopLawnHoldFraction);

            Phase = PoolSwimPhase.HoppingIn;
            Position = rimSpot;
            Height = 0f;
            Heading = inward;
        }

        /// <summary>A swim for a dog of <paramref name="breed"/> standing at
        /// <paramref name="rimSpot"/>, one of <see cref="RimSpots"/>.</summary>
        public static PoolSwim Begin(PoolWater water, Breed breed, GridPoint rimSpot)
        {
            if (!Fits(water, breed))
            {
                throw new ArgumentException($"A {breed} does not fit this pool.", nameof(breed));
            }

            return new PoolSwim(water, breed, rimSpot);
        }

        /// <summary>Whether an adult of <paramref name="breed"/> can swim in
        /// <paramref name="water"/>: its whole length fits across the water's
        /// short side with <see cref="WallMargin"/> to spare, and it floats
        /// clear of the pool floor.</summary>
        public static bool Fits(PoolWater water, Breed breed)
        {
            var room = ShortHalf(water) - WallMargin;
            return room >= HalfLength(breed) && water.SurfaceHeight - DogSwimBodies.WaterLine(breed) >= 0f;
        }

        /// <summary>
        /// The loop the middle of the dog's body paddles round (#926): it follows the
        /// water's outline, its ends circles as wide as the water's short side allows and
        /// its sides straight runs along the long sides. Each end circle obeys the round
        /// pool's rule: facing along it, the dog's nose and tail tip are <c>√(r² + (L/2)²)</c>
        /// from its centre, as far out as the short half-width less <see cref="WallMargin"/>.
        /// In the round pool the loop is that circle; anywhere along it the whole dog is
        /// then at least <see cref="WallMargin"/> inside the water.
        /// </summary>
        public static RoundedRect SwimLoop(PoolWater water, Breed breed)
        {
            var shortHalf = ShortHalf(water);
            var room = shortHalf - WallMargin;
            var halfLength = HalfLength(breed);
            var radius = (float)Math.Sqrt(Math.Max(0f, room * room - halfLength * halfLength));
            return new RoundedRect(water.Centre, water.Axis,
                water.HalfLength - shortHalf, water.HalfWidth - shortHalf, radius);
        }

        /// <summary>The radius of the swim loop's ends (in the round pool, of its circle).
        /// Zero when the dog only just fits.</summary>
        public static float SwimRadius(PoolWater water, Breed breed) => SwimLoop(water, breed).Radius;

        /// <summary>
        /// The lawn spots beside the pool where a dog of <paramref name="breed"/> may get in
        /// and out, in the order they are tried: first the point just outside the rim nearest
        /// <paramref name="approach"/>, measured to the outline, then the next ones round the
        /// outline, alternating either side of it. Each is far enough out that the dog standing
        /// there, facing either way, keeps <see cref="WallMargin"/> from the wall, and a yard
        /// path can reach it (<see cref="YardPathReachableGap"/>).
        /// </summary>
        public static GridPoint[] RimSpots(PoolWater water, Breed breed, GridPoint approach)
        {
            var curve = RimSpotCurve(water, breed);
            var first = curve.ParamOf(approach);
            var spots = new GridPoint[RimSpotCandidates];
            for (var i = 0; i < RimSpotCandidates; i++)
            {
                spots[i] = curve.PointAt(first + CandidateOffset(i)).Point;
            }

            return spots;
        }

        /// <summary>The first of <see cref="RimSpots"/>: the one nearest <paramref name="approach"/>.</summary>
        public static GridPoint RimSpot(PoolWater water, Breed breed, GridPoint approach) =>
            RimSpots(water, breed, approach)[0];

        /// <summary>Every point the dog's rim spot may be: the rim pushed out by the gap.</summary>
        private static RoundedRect RimSpotCurve(PoolWater water, Breed breed)
        {
            var reach = Math.Max(DogSwimBodies.NoseReach(breed), DogSwimBodies.TailReach(breed)) + WallMargin;
            return water.Rim.Grown(Math.Max(reach, YardPathReachableGap));
        }

        /// <summary>0, then +1, −1, +2, −2 … steps round the outline, as a fraction of it.</summary>
        private static float CandidateOffset(int index)
        {
            var steps = (index + 1) / 2;
            var side = index % 2 == 1 ? 1f : -1f;
            return side * steps / RimSpotCandidates;
        }

        private static float ShortHalf(PoolWater water) => Math.Min(water.HalfLength, water.HalfWidth);

        /// <summary>Moves the swim on by <paramref name="deltaTime"/> seconds.
        /// Time left over when a phase ends carries into the next one.</summary>
        public void Advance(float deltaTime)
        {
            var remaining = deltaTime;
            while (remaining > 0f && Phase != PoolSwimPhase.Done)
            {
                switch (Phase)
                {
                    case PoolSwimPhase.HoppingIn:
                        remaining = Spend(remaining, HopSeconds);
                        Place(hopIn, phaseElapsed / HopSeconds);
                        if (phaseElapsed >= HopSeconds)
                        {
                            Enter(PoolSwimPhase.Swimming);
                        }

                        break;

                    case PoolSwimPhase.Swimming:
                        remaining = Spend(remaining, SwimSeconds);
                        var along = loopStart + SwimLaps * Math.Min(1f, phaseElapsed / SwimSeconds);
                        Position = SwimPosition(along);
                        Heading = loop.PointAt(along).Tangent;
                        Height = swimHeight;
                        if (phaseElapsed >= SwimSeconds)
                        {
                            Enter(PoolSwimPhase.HoppingOut);
                        }

                        break;

                    case PoolSwimPhase.HoppingOut:
                        remaining = Spend(remaining, HopSeconds);
                        Place(hopOut, phaseElapsed / HopSeconds);
                        if (phaseElapsed >= HopSeconds)
                        {
                            Enter(PoolSwimPhase.Shaking);
                        }

                        break;

                    case PoolSwimPhase.Shaking:
                        remaining = Spend(remaining, ShakeSeconds);
                        if (phaseElapsed >= ShakeSeconds)
                        {
                            Enter(PoolSwimPhase.Done);
                        }

                        break;
                }
            }
        }

        private void Enter(PoolSwimPhase phase)
        {
            Phase = phase;
            phaseElapsed = 0f;
        }

        private float Spend(float available, float duration)
        {
            var spend = Math.Min(available, Math.Max(0f, duration - phaseElapsed));
            phaseElapsed += spend;
            return available - spend;
        }

        private void Place(Hop hop, float t)
        {
            t = Math.Min(1f, Math.Max(0f, t));
            Position = hop.PositionAt(t);
            Height = hop.HeightAt(t);
            Heading = hop.HeadingAt(t);
        }

        /// <summary>The dog's pivot when the middle of its body is <paramref name="along"/>
        /// of the way round the swim loop, facing along it.</summary>
        private GridPoint SwimPosition(float along)
        {
            var point = loop.PointAt(along);
            var tangent = point.Tangent;
            var middleToPivot = -(noseReach - tailReach) / 2f;
            return new GridPoint(
                point.Point.X + tangent.X * middleToPivot,
                point.Point.Z + tangent.Z * middleToPivot);
        }

        /// <summary>
        /// A hop from one pose to another: the pivot moves in a straight line
        /// while the dog turns from one heading to the other, and on top of a
        /// straight rise or fall between its two heights it is lifted
        /// smoothly, held up across the stretch where any part of its spine is
        /// over the shell wall, and set down. The lift keeps its paws at least
        /// <see cref="RimClearance"/> above the rim all across that stretch,
        /// which is found by sampling the hop and widened by one sample each
        /// side.
        /// </summary>
        private Hop PlanHop(GridPoint from, float fromHeight, GridPoint fromHeading,
            GridPoint to, float toHeight, GridPoint toHeading, float travelStart, float travelEnd)
        {
            var hop = new Hop(from, fromHeight, fromHeading, to, toHeight, toHeading, travelStart, travelEnd,
                0f, 0f, 0f);

            var first = -1;
            var last = -1;
            for (var i = 0; i <= HopSamples; i++)
            {
                if (SpineOverWall(hop, (float)i / HopSamples))
                {
                    if (first < 0)
                    {
                        first = i;
                    }

                    last = i;
                }
            }

            if (first < 0)
            {
                return hop;
            }

            var sampleStep = 1f / HopSamples;
            var start = Math.Max(sampleStep, (first - 1) * sampleStep);
            var end = Math.Min(1f - sampleStep, (last + 1) * sampleStep);
            // The straight rise or fall is monotonic, so its lower end across the
            // stretch is the one that needs the most lift.
            var target = water.RimHeight + RimClearance;
            var lift = target - Math.Min(hop.HeightAt(start), hop.HeightAt(end));
            return new Hop(from, fromHeight, fromHeading, to, toHeight, toHeading, travelStart, travelEnd,
                start, end, Math.Max(0f, lift));
        }

        private bool SpineOverWall(Hop hop, float t)
        {
            var pivot = hop.PositionAt(t);
            var heading = hop.HeadingAt(t);
            for (var s = 0; s <= SpineSamples; s++)
            {
                var along = -tailReach + (noseReach + tailReach) * s / SpineSamples;
                var point = new GridPoint(pivot.X + heading.X * along, pivot.Z + heading.Z * along);
                if (water.Water.SignedDistance(point) >= 0f && water.Rim.SignedDistance(point) <= 0f)
                {
                    return true;
                }
            }

            return false;
        }

        private static float HalfLength(Breed breed) =>
            (DogSwimBodies.NoseReach(breed) + DogSwimBodies.TailReach(breed)) / 2f;

        private static GridPoint Scale(GridPoint p, float k) => new GridPoint(p.X * k, p.Z * k);

        private readonly struct Hop
        {
            private readonly GridPoint from;
            private readonly GridPoint to;
            private readonly float fromHeight;
            private readonly float toHeight;
            private readonly float fromYaw;
            private readonly float turn;
            private readonly float travelStart;
            private readonly float travelEnd;
            private readonly float liftStart;
            private readonly float liftEnd;
            private readonly float lift;

            /// <summary>The pivot travels, and the dog turns, between
            /// <paramref name="travelStart"/> and <paramref name="travelEnd"/>
            /// of the hop; outside that it only rises or drops. It is held
            /// <paramref name="lift"/> up from <paramref name="liftStart"/> to
            /// <paramref name="liftEnd"/>, easing up before and down after.</summary>
            public Hop(GridPoint from, float fromHeight, GridPoint fromHeading,
                GridPoint to, float toHeight, GridPoint toHeading, float travelStart, float travelEnd,
                float liftStart, float liftEnd, float lift)
            {
                this.from = from;
                this.to = to;
                this.fromHeight = fromHeight;
                this.toHeight = toHeight;
                this.travelStart = travelStart;
                this.travelEnd = travelEnd;
                this.liftStart = liftStart;
                this.liftEnd = liftEnd;
                this.lift = lift;
                fromYaw = (float)Math.Atan2(fromHeading.Z, fromHeading.X);
                var toYaw = (float)Math.Atan2(toHeading.Z, toHeading.X);
                var delta = toYaw - fromYaw;
                while (delta > Math.PI)
                {
                    delta -= FullTurn;
                }

                while (delta < -Math.PI)
                {
                    delta += FullTurn;
                }

                turn = delta;
            }

            public GridPoint PositionAt(float t)
            {
                var k = Travel(t);
                return new GridPoint(from.X + (to.X - from.X) * k, from.Z + (to.Z - from.Z) * k);
            }

            public float HeightAt(float t) =>
                fromHeight + (toHeight - fromHeight) * t + lift * Raised(t);

            /// <summary>0 on the ground, easing to 1 by the lift's start, 1
            /// across it, and easing back to 0 by the hop's end.</summary>
            private float Raised(float t)
            {
                if (t < liftStart)
                {
                    return SmoothStep(t / liftStart);
                }

                if (t > liftEnd)
                {
                    return SmoothStep((1f - t) / (1f - liftEnd));
                }

                return 1f;
            }

            private static float SmoothStep(float x)
            {
                x = Math.Min(1f, Math.Max(0f, x));
                return x * x * (SmoothStepCubic - SmoothStepSquare * x);
            }

            public GridPoint HeadingAt(float t)
            {
                var yaw = fromYaw + turn * Travel(t);
                return new GridPoint((float)Math.Cos(yaw), (float)Math.Sin(yaw));
            }

            private float Travel(float t) =>
                Math.Min(1f, Math.Max(0f, (t - travelStart) / (travelEnd - travelStart)));
        }
    }
}
