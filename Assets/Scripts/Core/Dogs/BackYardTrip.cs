using System;
using System.Collections.Generic;
using Doggiehood.Core.Quests;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Dogs
{
    /// <summary>#937: where a dog is on its trip into its own back yard.</summary>
    public enum BackYardTripPhase
    {
        WalkingToFrontDoor,
        FadingOutAtFrontDoor,
        InsideHouse,
        FadingInAtBackDoor,
        WalkingToYardTarget,
        AtYardTarget,
        WalkingToBackDoor,
        FadingOutAtBackDoor,
        InsideHouseReturning,
        FadingInAtFrontDoor,
        Finished,
    }

    /// <summary>
    /// #937: a dog going into its own back yard through its own house, and
    /// back. Derek's description on #180: the dog goes back to its house, goes
    /// through the house, then enters the back yard. In order: it walks the
    /// walk network to its own front door (<see cref="WalkHomeRoute"/>), fades
    /// out there, spends <see cref="InHouseSeconds"/> inside, fades in at its
    /// house's back-door spot (<see cref="YardPath.BackDoorSpotFor"/>) and
    /// walks a <see cref="YardPath"/> to its target. Leaving is the same in
    /// reverse. If no yard path could be planned the dog comes straight back
    /// out of its front door (#677: a dog is never left stuck).
    ///
    /// Engine-free and not saved: the Unity layer mirrors <see cref="Position"/>
    /// and <see cref="Visibility"/> each frame, and a dog loaded mid-trip
    /// simply starts back on the sidewalks.
    /// </summary>
    public sealed class BackYardTrip
    {
        /// <summary>How long the dog takes to fade out or in at a door.</summary>
        public const float FadeSeconds = 0.5f;

        /// <summary>The short beat the dog spends "in the house" between doors.</summary>
        public const float InHouseSeconds = 1.5f;

        private const float FullyVisible = 1f;
        private const float Hidden = 0f;

        private readonly IReadOnlyList<GridPoint> frontRoute;
        private readonly IReadOnlyList<GridPoint> yardPath;
        private readonly float? dwellSeconds;

        private IReadOnlyList<GridPoint> legPoints;
        private int legIndex;
        private float phaseElapsed;

        public BackYardTripPhase Phase { get; private set; }

        /// <summary>Where the dog is now, on the ground plane.</summary>
        public GridPoint Position { get; private set; }

        /// <summary>0 (unseen, inside the house) to 1 (fully visible).</summary>
        public float Visibility { get; private set; }

        /// <summary>The dog's own front door: the lot-side end of its walkway.</summary>
        public GridPoint FrontDoor { get; }

        /// <summary>The dog's own house's back-door spot.</summary>
        public GridPoint BackDoor { get; }

        /// <summary>False when no yard path could be planned: the dog then
        /// comes back out of its front door instead of into the yard.</summary>
        public bool HasYardPath => yardPath != null;

        /// <summary>True from the moment the dog appears at the back door
        /// until it has faded back into the house.</summary>
        public bool IsInBackYard =>
            Phase >= BackYardTripPhase.FadingInAtBackDoor && Phase <= BackYardTripPhase.FadingOutAtBackDoor;

        public bool IsFinished => Phase == BackYardTripPhase.Finished;

        private BackYardTrip(
            GridPoint start,
            IReadOnlyList<GridPoint> frontRoute,
            GridPoint frontDoor,
            GridPoint backDoor,
            IReadOnlyList<GridPoint> yardPath,
            float? dwellSeconds)
        {
            this.frontRoute = frontRoute;
            this.yardPath = yardPath;
            this.dwellSeconds = dwellSeconds;
            FrontDoor = frontDoor;
            BackDoor = backDoor;
            Position = start;
            Visibility = FullyVisible;
            Phase = BackYardTripPhase.WalkingToFrontDoor;
            StartLeg(frontRoute);
        }

        /// <summary>
        /// A trip from <paramref name="start"/> along <paramref name="frontRoute"/>
        /// (ending on <paramref name="frontDoor"/>), through the house to
        /// <paramref name="backDoor"/>, then along <paramref name="yardPath"/>
        /// (starting on the back door; null when none could be planned). With a
        /// <paramref name="dwellSeconds"/> the dog heads back by itself after
        /// that long at its target; without one it waits for
        /// <see cref="BeginReturn"/>.
        /// </summary>
        public static BackYardTrip Begin(
            GridPoint start,
            IReadOnlyList<GridPoint> frontRoute,
            GridPoint frontDoor,
            GridPoint backDoor,
            IReadOnlyList<GridPoint> yardPath,
            float? dwellSeconds = null)
        {
            if (frontRoute == null)
            {
                throw new ArgumentNullException(nameof(frontRoute));
            }

            return new BackYardTrip(start, frontRoute, frontDoor, backDoor, yardPath, dwellSeconds);
        }

        /// <summary>
        /// Plans <paramref name="dog"/>'s trip from <paramref name="dogPosition"/>
        /// to <paramref name="target"/> in its own back yard, over the live walk
        /// network and its own lot's back-yard region. False — no trip — only
        /// when the dog has no walk route to its own front door. A target the
        /// yard path cannot reach still gives a trip, one that comes back out
        /// of the front door.
        /// </summary>
        public static bool TryPlan(
            GameState state,
            Dog dog,
            GridPoint dogPosition,
            GridPoint target,
            out BackYardTrip trip,
            float? dwellSeconds = null)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (dog == null)
            {
                throw new ArgumentNullException(nameof(dog));
            }

            WalkHomeRoute route;
            try
            {
                route = WalkHomeRoute.Plan(state, dog.HouseId, dogPosition);
            }
            catch (InvalidOperationException)
            {
                trip = null;
                return false;
            }

            var region = YardPath.RegionFor(state.GetHouseLot(dog.HouseId), state);
            YardPath.TryPlan(region, region.BackDoor, target, out var yardPath);

            trip = new BackYardTrip(dogPosition, route.Waypoints, route.FrontDoor, region.BackDoor, yardPath,
                dwellSeconds);
            return true;
        }

        /// <summary>Heads the dog back from its target toward the back door.
        /// Only a dog waiting at its target can be told to come back.</summary>
        public bool BeginReturn()
        {
            if (Phase != BackYardTripPhase.AtYardTarget)
            {
                return false;
            }

            var back = new List<GridPoint>(yardPath);
            back.Reverse();
            Phase = BackYardTripPhase.WalkingToBackDoor;
            StartLeg(back);
            return true;
        }

        /// <summary>Moves the trip on by <paramref name="deltaTime"/> seconds,
        /// walking at <paramref name="speed"/> metres per second. Time left
        /// over when a phase ends carries into the next one.</summary>
        public void Advance(float deltaTime, float speed)
        {
            var remaining = deltaTime;
            while (remaining > 0f && Phase != BackYardTripPhase.Finished)
            {
                switch (Phase)
                {
                    case BackYardTripPhase.WalkingToFrontDoor:
                        remaining = Walk(remaining, speed);
                        if (LegDone)
                        {
                            Position = FrontDoor;
                            Enter(BackYardTripPhase.FadingOutAtFrontDoor);
                        }

                        break;

                    case BackYardTripPhase.FadingOutAtFrontDoor:
                    case BackYardTripPhase.FadingOutAtBackDoor:
                        remaining = Wait(remaining, FadeSeconds);
                        Visibility = FullyVisible - Progress(FadeSeconds);
                        if (phaseElapsed >= FadeSeconds)
                        {
                            Visibility = Hidden;
                            Enter(Phase == BackYardTripPhase.FadingOutAtFrontDoor
                                ? BackYardTripPhase.InsideHouse
                                : BackYardTripPhase.InsideHouseReturning);
                        }

                        break;

                    case BackYardTripPhase.InsideHouse:
                        remaining = Wait(remaining, InHouseSeconds);
                        if (phaseElapsed >= InHouseSeconds)
                        {
                            if (HasYardPath)
                            {
                                Position = BackDoor;
                                Enter(BackYardTripPhase.FadingInAtBackDoor);
                            }
                            else
                            {
                                Position = FrontDoor;
                                Enter(BackYardTripPhase.FadingInAtFrontDoor);
                            }
                        }

                        break;

                    case BackYardTripPhase.InsideHouseReturning:
                        remaining = Wait(remaining, InHouseSeconds);
                        if (phaseElapsed >= InHouseSeconds)
                        {
                            Position = FrontDoor;
                            Enter(BackYardTripPhase.FadingInAtFrontDoor);
                        }

                        break;

                    case BackYardTripPhase.FadingInAtBackDoor:
                    case BackYardTripPhase.FadingInAtFrontDoor:
                        remaining = Wait(remaining, FadeSeconds);
                        Visibility = Progress(FadeSeconds);
                        if (phaseElapsed >= FadeSeconds)
                        {
                            Visibility = FullyVisible;
                            if (Phase == BackYardTripPhase.FadingInAtBackDoor)
                            {
                                Enter(BackYardTripPhase.WalkingToYardTarget);
                                StartLeg(yardPath);
                            }
                            else
                            {
                                Enter(BackYardTripPhase.Finished);
                            }
                        }

                        break;

                    case BackYardTripPhase.WalkingToYardTarget:
                        remaining = Walk(remaining, speed);
                        if (LegDone)
                        {
                            Enter(BackYardTripPhase.AtYardTarget);
                        }

                        break;

                    case BackYardTripPhase.AtYardTarget:
                        if (!dwellSeconds.HasValue)
                        {
                            remaining = 0f;
                            break;
                        }

                        remaining = Wait(remaining, dwellSeconds.Value);
                        if (phaseElapsed >= dwellSeconds.Value)
                        {
                            BeginReturn();
                        }

                        break;

                    case BackYardTripPhase.WalkingToBackDoor:
                        remaining = Walk(remaining, speed);
                        if (LegDone)
                        {
                            Position = BackDoor;
                            Enter(BackYardTripPhase.FadingOutAtBackDoor);
                        }

                        break;
                }
            }
        }

        private bool LegDone => legIndex >= legPoints.Count;

        private void Enter(BackYardTripPhase phase)
        {
            Phase = phase;
            phaseElapsed = 0f;
        }

        private void StartLeg(IReadOnlyList<GridPoint> points)
        {
            legPoints = points;
            legIndex = 0;
        }

        private float Progress(float duration)
        {
            return Math.Min(FullyVisible, phaseElapsed / duration);
        }

        /// <summary>Spends up to the rest of <paramref name="duration"/> of
        /// <paramref name="available"/> seconds; returns what is left over.</summary>
        private float Wait(float available, float duration)
        {
            var spend = Math.Min(available, Math.Max(0f, duration - phaseElapsed));
            phaseElapsed += spend;
            return available - spend;
        }

        /// <summary>Walks the current leg for up to <paramref name="available"/>
        /// seconds; returns the seconds left over once the leg is done.</summary>
        private float Walk(float available, float speed)
        {
            if (speed <= 0f)
            {
                return 0f;
            }

            var distance = available * speed;
            while (legIndex < legPoints.Count)
            {
                var next = legPoints[legIndex];
                var gap = Distance(Position, next);
                if (gap > distance)
                {
                    var t = distance / gap;
                    Position = new GridPoint(Position.X + (next.X - Position.X) * t, Position.Z + (next.Z - Position.Z) * t);
                    return 0f;
                }

                distance -= gap;
                Position = next;
                legIndex++;
            }

            return distance / speed;
        }

        private static float Distance(GridPoint a, GridPoint b)
        {
            var dx = a.X - b.X;
            var dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
