using System;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Dogs
{
    /// <summary>
    /// #921: a dog going to swim in its own pool, all the way there and back.
    /// It takes a <see cref="BackYardTrip"/> (#937) to a rim spot beside its
    /// pool — over the walk network to its own front door, through its house
    /// and along the yard path, never teleporting — then a
    /// <see cref="PoolSwim"/> (hop in, swim, hop out, shake), then the trip
    /// home the same way. The trip waits at the rim until the shake has
    /// finished, so a dog that leaves its pool always shakes before it does
    /// anything else.
    ///
    /// Engine-free and not saved: the Unity layer mirrors the visit each
    /// frame, and a dog loaded mid-visit starts back on the sidewalks, dry.
    /// </summary>
    public sealed class PoolVisit
    {
        /// <summary>How many spots round the pool are tried for the rim spot.
        /// The first is the one facing the back door; the rest alternate
        /// either side of it, so the dog gets in as near the house as it can.</summary>
        private const int EntryAngleCandidates = 16;

        private const float FullTurn = (float)(2.0 * Math.PI);

        private readonly Breed breed;
        private readonly float entryAngle;
        private PoolSwim swim;
        private bool hasSwum;

        /// <summary>The dog's own pool.</summary>
        public PoolWater Water { get; }

        /// <summary>The trip into the back yard, to the rim spot and back.</summary>
        public BackYardTrip Trip { get; }

        /// <summary>The swim's phase while the dog is at its pool; null on the trip.</summary>
        public PoolSwimPhase? SwimPhase => swim != null ? swim.Phase : (PoolSwimPhase?)null;

        /// <summary>Where the dog's pivot is, on the ground plane.</summary>
        public GridPoint Position => swim != null ? swim.Position : Trip.Position;

        /// <summary>The pivot's height above the ground at the pool; null on
        /// the trip, where the dog stands on whatever it is walking on.</summary>
        public float? Height => swim != null ? swim.Height : (float?)null;

        /// <summary>The way the dog faces at the pool; null on the trip, where
        /// it faces the way it walks.</summary>
        public GridPoint? Heading => swim != null ? swim.Heading : (GridPoint?)null;

        public float Visibility => Trip.Visibility;

        /// <summary>True only from the hop out of the pool until the shake ends.</summary>
        public bool IsWet => swim != null && swim.IsWet;

        public bool IsInBackYard => Trip.IsInBackYard;

        public bool IsFinished => Trip.IsFinished;

        private PoolVisit(PoolWater water, BackYardTrip trip, Breed breed, float entryAngle)
        {
            Water = water;
            Trip = trip;
            this.breed = breed;
            this.entryAngle = entryAngle;
        }

        /// <summary>
        /// Plans <paramref name="dog"/>'s visit to its own pool from
        /// <paramref name="dogPosition"/>. False — no visit — when the dog may
        /// not swim (<see cref="SwimBehavior.CanSwim"/>), has no walk route to
        /// its own front door, or no rim spot round its pool can be reached by
        /// its yard path.
        /// </summary>
        public static bool TryPlan(GameState state, Dog dog, GridPoint dogPosition, out PoolVisit visit)
        {
            visit = null;
            if (!SwimBehavior.CanSwim(dog, state))
            {
                return false;
            }

            var lot = state.GetHouseLot(dog.HouseId);
            if (!PoolWater.TryFor(lot, state, out var water))
            {
                return false;
            }

            var region = YardPath.RegionFor(lot, state);
            var towardHouse = (float)Math.Atan2(region.BackDoor.Z - water.Centre.Z, region.BackDoor.X - water.Centre.X);
            for (var i = 0; i < EntryAngleCandidates; i++)
            {
                var angle = towardHouse + CandidateOffset(i);
                var rim = PoolSwim.RimSpot(water, dog.Breed, angle);
                if (!YardPath.TryPlan(region, region.BackDoor, rim, out _))
                {
                    continue;
                }

                if (!BackYardTrip.TryPlan(state, dog, dogPosition, rim, out var trip) || !trip.HasYardPath)
                {
                    return false;
                }

                visit = new PoolVisit(water, trip, dog.Breed, angle);
                return true;
            }

            return false;
        }

        /// <summary>0, then +1, −1, +2, −2 … steps round the pool.</summary>
        private static float CandidateOffset(int index)
        {
            var steps = (index + 1) / 2;
            var side = index % 2 == 1 ? 1f : -1f;
            return side * steps * FullTurn / EntryAngleCandidates;
        }

        /// <summary>Moves the visit on by <paramref name="deltaTime"/> seconds,
        /// walking at <paramref name="speed"/> metres per second.</summary>
        public void Advance(float deltaTime, float speed)
        {
            if (swim != null)
            {
                swim.Advance(deltaTime);
                if (swim.IsDone)
                {
                    swim = null;
                    hasSwum = true;
                    Trip.BeginReturn();
                }

                return;
            }

            Trip.Advance(deltaTime, speed);
            if (!hasSwum && Trip.Phase == BackYardTripPhase.AtYardTarget)
            {
                swim = PoolSwim.Begin(Water, breed, entryAngle);
            }
        }
    }
}
