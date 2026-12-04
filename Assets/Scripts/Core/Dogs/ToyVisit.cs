using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Dogs
{
    /// <summary>
    /// #929: a dog going to play with one of its house's delivered toys, all the
    /// way there and back. It takes a <see cref="BackYardTrip"/> (#937) to a
    /// play spot beside the toy, faces the toy and plays for
    /// <see cref="PlaySeconds"/>, then takes the trip home the same way. The toy
    /// never moves.
    ///
    /// Engine-free and not saved: the Unity layer mirrors the visit each frame,
    /// and a dog loaded mid-play starts back on the sidewalks.
    /// </summary>
    public sealed class ToyVisit
    {
        /// <summary>How long the dog plays at the toy, in seconds.</summary>
        public const float PlaySeconds = 5f;

        /// <summary>How far (m) the dog's nose stays short of the toy's centre.</summary>
        public const float NoseGap = 0.15f;

        /// <summary>How many spots round the toy are tried for the play spot. The
        /// first is on the toy's back-door side; the rest alternate either side
        /// of it round the toy.</summary>
        public const int PlaySpotCandidates = 8;

        private const float FullTurnRadians = (float)(2.0 * Math.PI);
        private const float MinimumLength = 0.0001f;

        private float playElapsed;
        private bool hasPlayed;

        /// <summary>The toy the dog is playing with.</summary>
        public DeliveredToy Toy { get; }

        /// <summary>Where the dog stands to play: beside the toy, facing it.</summary>
        public GridPoint PlaySpot { get; }

        /// <summary>The trip into the back yard, to the play spot and back.</summary>
        public BackYardTrip Trip { get; }

        /// <summary>True while the dog is playing at the toy.</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>Where the dog's pivot is, on the ground plane.</summary>
        public GridPoint Position => Trip.Position;

        /// <summary>The way the dog faces while it plays (toward the toy); null
        /// on the trip, where it faces the way it walks.</summary>
        public GridPoint? Heading => IsPlaying ? Toward(PlaySpot, Toy.Position) : (GridPoint?)null;

        public float Visibility => Trip.Visibility;

        public bool IsInBackYard => Trip.IsInBackYard;

        public bool IsFinished => Trip.IsFinished;

        private ToyVisit(DeliveredToy toy, GridPoint playSpot, BackYardTrip trip)
        {
            Toy = toy;
            PlaySpot = playSpot;
            Trip = trip;
        }

        /// <summary>How far from the toy's centre the dog's pivot stands: its
        /// nose reach at its rendered size, plus <see cref="NoseGap"/>.</summary>
        public static float StandDistance(Breed breed, bool isPuppy) =>
            DogSwimBodies.BuiltNoseReach(breed) * DogSizes.Scale(breed, isPuppy) + NoseGap;

        /// <summary>The spots tried round <paramref name="toy"/>, at
        /// <paramref name="distance"/> from it: first the one toward
        /// <paramref name="approach"/>, then alternating either side.</summary>
        public static IReadOnlyList<GridPoint> PlaySpots(GridPoint toy, GridPoint approach, float distance)
        {
            var dx = approach.X - toy.X;
            var dz = approach.Z - toy.Z;
            var length = (float)Math.Sqrt(dx * dx + dz * dz);
            var start = length > MinimumLength ? (float)Math.Atan2(dz, dx) : 0f;
            var step = FullTurnRadians / PlaySpotCandidates;
            var spots = new List<GridPoint>(PlaySpotCandidates);
            for (var i = 0; i < PlaySpotCandidates; i++)
            {
                // 0, +1, -1, +2, -2, ... steps round from the approach side.
                var k = (i + 1) / 2 * (i % 2 == 1 ? 1 : -1);
                var angle = start + k * step;
                spots.Add(new GridPoint(toy.X + distance * (float)Math.Cos(angle),
                    toy.Z + distance * (float)Math.Sin(angle)));
            }

            return spots;
        }

        /// <summary>
        /// Plans <paramref name="dog"/>'s visit from <paramref name="dogPosition"/>
        /// to one of <paramref name="toys"/>, picked at random with
        /// <paramref name="rng"/> among those of its own house. False — no visit —
        /// when the dog may not play (<see cref="PlayBehavior.CanPlay"/>), none of
        /// the toys is its house's, it has no walk route to its own front door,
        /// or no play spot beside the toy can be reached by its yard path.
        /// </summary>
        public static bool TryPlan(GameState state, Dog dog, GridPoint dogPosition,
            IReadOnlyList<DeliveredToy> toys, Random rng, out ToyVisit visit)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (dog == null) throw new ArgumentNullException(nameof(dog));
            if (toys == null) throw new ArgumentNullException(nameof(toys));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            visit = null;
            var own = toys.Where(t => t.HouseId == dog.HouseId).ToList();
            if (own.Count == 0 || !PlayBehavior.CanPlay(dog, state))
            {
                return false;
            }

            var toy = own[rng.Next(own.Count)];
            var region = YardPath.RegionFor(state.GetHouseLot(dog.HouseId), state);
            foreach (var spot in PlaySpots(toy.Position, region.BackDoor, StandDistance(dog.Breed, dog.IsPuppy)))
            {
                if (!YardPath.TryPlan(region, region.BackDoor, spot, out _))
                {
                    continue;
                }

                if (!BackYardTrip.TryPlan(state, dog, dogPosition, spot, out var trip) || !trip.HasYardPath)
                {
                    return false;
                }

                visit = new ToyVisit(toy, spot, trip);
                return true;
            }

            return false;
        }

        /// <summary>Moves the visit on by <paramref name="deltaTime"/> seconds,
        /// walking at <paramref name="speed"/> metres per second.</summary>
        public void Advance(float deltaTime, float speed)
        {
            if (IsPlaying)
            {
                playElapsed += deltaTime;
                if (playElapsed >= PlaySeconds)
                {
                    IsPlaying = false;
                    hasPlayed = true;
                    Trip.BeginReturn();
                }

                return;
            }

            Trip.Advance(deltaTime, speed);
            if (!hasPlayed && Trip.Phase == BackYardTripPhase.AtYardTarget)
            {
                IsPlaying = true;
                playElapsed = 0f;
            }
        }

        private static GridPoint Toward(GridPoint from, GridPoint to)
        {
            var dx = to.X - from.X;
            var dz = to.Z - from.Z;
            var length = (float)Math.Sqrt(dx * dx + dz * dz);
            return length > MinimumLength ? new GridPoint(dx / length, dz / length) : new GridPoint(0f, 1f);
        }
    }
}
