using System;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Decorations
{
    /// <summary>
    /// #112: a walk-over route over the #106/#128 walk network to a decoration,
    /// advanced over time. #967: resting itself is now a <see cref="RestVisit"/>
    /// through the house into the back yard (see RestVisitTests); these cover
    /// the route type on its own.
    /// </summary>
    public class RestApproachTests
    {
        private static WalkNetwork Network()
        {
            return WalkNetwork.BuildFrom(NeighborhoodLayout.Roads, NeighborhoodLayout.HouseLots);
        }

        [Test]
        public void Advance_MovesPositionAlongRouteOverTime_ArrivingOnlyAtTheEndpoint()
        {
            // The position advances along the route across ticks (not instant)
            // and only reaches HasArrived at the endpoint.
            var state = GameState.CreateNew();
            var dog = state.Dogs[0];
            var yard = YardPlacement.PositionFor(dog.HouseId, 0);
            var decoration = new Decoration("bed", dog.HouseId, yard);
            state.AddDecoration(decoration);

            var dogPosition = NeighborhoodLayout.Intersection;
            var approach = RestApproach.Begin(dogPosition, decoration, Network());
            var endpoint = approach.Waypoints[approach.Waypoints.Count - 1];

            Assert.That(approach.Position, Is.EqualTo(dogPosition), "starts at the dog's position");

            var startDistance = Distance(approach.Position, endpoint);

            approach.Advance(RestApproach.ApproachSpeed); // one second of walking
            Assert.That(approach.HasArrived, Is.False, "still walking after one step");
            Assert.That(Distance(approach.Position, endpoint), Is.LessThan(startDistance),
                "position moved closer to the decoration");
            Assert.That(approach.Position, Is.Not.EqualTo(dogPosition), "position changed — not a teleport");

            // Walk to completion.
            for (var i = 0; i < 1000 && !approach.HasArrived; i++)
            {
                approach.Advance(RestApproach.ApproachSpeed);
            }

            Assert.That(approach.HasArrived, Is.True, "eventually arrives");
            Assert.That(Distance(approach.Position, endpoint), Is.LessThan(RestApproach.ArriveDistance),
                "final position is on the decoration's yard spot");
        }

        [Test]
        public void Begin_DogAlreadyAtDecoration_RestsImmediately_EmptyRoute()
        {
            var state = GameState.CreateNew();
            var dog = state.Dogs[0];
            var yard = YardPlacement.PositionFor(dog.HouseId, 0);
            var decoration = new Decoration("bed", dog.HouseId, yard);

            var approach = RestApproach.Begin(yard, decoration, Network());

            Assert.That(approach.Waypoints, Is.Empty, "no walking needed when already there");
            Assert.That(approach.HasArrived, Is.True, "immediately arrived");
        }

        private static float Distance(GridPoint a, GridPoint b)
        {
            var dx = a.X - b.X;
            var dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
