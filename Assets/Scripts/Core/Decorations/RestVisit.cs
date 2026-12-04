using System;
using Doggiehood.Core.Art;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Decorations
{
    /// <summary>
    /// #967: a dog going to rest on its house's comfort item, all the way there and
    /// back. The item is on the patio, so the dog takes a <see cref="BackYardTrip"/>
    /// (#937) through its own house to a comfort approach just off the patio
    /// (<see cref="HouseSite.ComfortApproaches"/>), walks the last step onto the
    /// pavers to the item, lies on the item's rest spot (the Rest pose, on arrival,
    /// never by teleport) for <see cref="RestSeconds"/>, then steps back off and goes
    /// home through its house the same way, as a swim or play visit does.
    ///
    /// Engine-free and not saved: the Unity layer mirrors the visit each frame, and
    /// a dog loaded mid-rest starts back on the sidewalks.
    /// </summary>
    public sealed class RestVisit
    {
        /// <summary>How long a dog lies on its comfort item, in seconds (#967,
        /// first-pass value).</summary>
        public const float RestSeconds = 20f;

        private enum Stage
        {
            Trip,
            SteppingOn,
            Resting,
            SteppingOff,
            Home,
        }

        private readonly Dog dog;
        private readonly LotRect patio;
        private Stage stage;
        private float restElapsed;
        private GridPoint position;

        /// <summary>The comfort item the dog rests on.</summary>
        public Decoration Target { get; }

        /// <summary>Where the dog stands just off the patio, where its yard path ends.</summary>
        public GridPoint Approach { get; }

        /// <summary>Where the dog lies: the item's position, its model's pivot.</summary>
        public GridPoint RestSpot => Target.YardPosition;

        /// <summary>The trip into the back yard, to the approach and back.</summary>
        public BackYardTrip Trip { get; }

        /// <summary>True while the dog lies on the item.</summary>
        public bool IsResting => stage == Stage.Resting;

        /// <summary>Where the dog's pivot is, on the ground plane.</summary>
        public GridPoint Position => stage == Stage.Trip || stage == Stage.Home ? Trip.Position : position;

        /// <summary>The pivot's height while the dog is on the patio: the paver top
        /// (<see cref="HousePieces.PatioHeight"/>), plus the item's rest height
        /// (<see cref="ComfortItemModels.RestHeightFor"/>) while it lies on it. Null
        /// off the patio, where the dog stands on whatever it is walking on.</summary>
        public float? Height
        {
            get
            {
                if (stage == Stage.Resting)
                {
                    return HousePieces.PatioHeight + ComfortItemModels.RestHeightFor(Target.ItemName);
                }

                var onPatio = (stage == Stage.SteppingOn || stage == Stage.SteppingOff) && patio.Contains(position);
                return onPatio ? HousePieces.PatioHeight : (float?)null;
            }
        }

        public float Visibility => Trip.Visibility;

        public bool IsInBackYard => Trip.IsInBackYard;

        public bool IsFinished => Trip.IsFinished;

        private RestVisit(Dog dog, Decoration target, GridPoint approach, BackYardTrip trip, LotRect patio)
        {
            this.dog = dog;
            this.patio = patio;
            Target = target;
            Approach = approach;
            Trip = trip;
            stage = Stage.Trip;
        }

        /// <summary>
        /// Plans <paramref name="dog"/>'s rest visit from <paramref name="dogPosition"/>.
        /// False — no visit — when the dog may not rest (<see cref="RestBehavior.CanRest"/>),
        /// has no walk route to its own front door, or no comfort approach can be reached
        /// by its yard path.
        /// </summary>
        public static bool TryPlan(GameState state, Dog dog, GridPoint dogPosition, out RestVisit visit)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (dog == null) throw new ArgumentNullException(nameof(dog));

            visit = null;
            if (!RestBehavior.CanRest(dog, state))
            {
                return false;
            }

            var target = RestBehavior.ComfortFor(dog, state);
            var lot = state.GetHouseLot(dog.HouseId);
            var site = HouseSite.For(lot, state);
            var region = YardPath.RegionFor(lot, state);
            foreach (var approach in site.ComfortApproaches)
            {
                if (!YardPath.TryPlan(region, region.BackDoor, approach, out _))
                {
                    continue;
                }

                if (!BackYardTrip.TryPlan(state, dog, dogPosition, approach, out var trip) || !trip.HasYardPath)
                {
                    return false;
                }

                visit = new RestVisit(dog, target, approach, trip, site.Level4Parts[PatioPartIndex]);
                return true;
            }

            return false;
        }

        /// <summary>The patio's place in <see cref="HouseSite.Level4Parts"/> (base, garage, deck, patio).</summary>
        private const int PatioPartIndex = 3;

        /// <summary>Moves the visit on by <paramref name="deltaTime"/> seconds,
        /// walking at <paramref name="speed"/> metres per second.</summary>
        public void Advance(float deltaTime, float speed)
        {
            var remaining = deltaTime;
            while (remaining > 0f && !IsFinished)
            {
                switch (stage)
                {
                    case Stage.Trip:
                        Trip.Advance(remaining, speed);
                        remaining = 0f;
                        if (Trip.Phase == BackYardTripPhase.AtYardTarget)
                        {
                            position = Trip.Position;
                            stage = Stage.SteppingOn;
                        }

                        break;

                    case Stage.SteppingOn:
                        remaining = WalkToward(RestSpot, remaining, speed);
                        if (position.Equals(RestSpot))
                        {
                            dog.TryRest(comfortDecorationSelected: true);
                            restElapsed = 0f;
                            stage = Stage.Resting;
                        }

                        break;

                    case Stage.Resting:
                        var spend = Math.Min(remaining, RestSeconds - restElapsed);
                        restElapsed += spend;
                        remaining -= spend;
                        if (restElapsed >= RestSeconds)
                        {
                            dog.StopResting();
                            stage = Stage.SteppingOff;
                        }

                        break;

                    case Stage.SteppingOff:
                        remaining = WalkToward(Approach, remaining, speed);
                        if (position.Equals(Approach))
                        {
                            Trip.BeginReturn();
                            stage = Stage.Home;
                        }

                        break;

                    default:
                        Trip.Advance(remaining, speed);
                        remaining = 0f;
                        break;
                }
            }
        }

        /// <summary>Walks toward <paramref name="target"/> for up to
        /// <paramref name="available"/> seconds; returns the seconds left over.</summary>
        private float WalkToward(GridPoint target, float available, float speed)
        {
            if (speed <= 0f)
            {
                return 0f;
            }

            var dx = target.X - position.X;
            var dz = target.Z - position.Z;
            var gap = (float)Math.Sqrt(dx * dx + dz * dz);
            var reach = available * speed;
            if (gap <= reach)
            {
                position = target;
                return (reach - gap) / speed;
            }

            var t = reach / gap;
            position = new GridPoint(position.X + dx * t, position.Z + dz * t);
            return 0f;
        }
    }
}
