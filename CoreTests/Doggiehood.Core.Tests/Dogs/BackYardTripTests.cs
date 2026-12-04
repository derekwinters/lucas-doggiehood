using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Dogs
{
    /// <summary>
    /// #937: a dog's trip into its own back yard and back — up its walkway,
    /// in at the front door, out at the back-door spot, along a yard path, and
    /// the same way in reverse — as a Core state the Unity layer only mirrors.
    /// </summary>
    public class BackYardTripTests
    {
        private const float Tolerance = 0.001f;
        private const float Step = 0.02f;
        private const float Speed = 2f;
        private const int MaxSteps = 100000;
        private const float Dwell = 1f;

        private static readonly GridPoint Start = new GridPoint(0f, 10f);
        private static readonly GridPoint FrontDoor = new GridPoint(0f, 5f);
        private static readonly GridPoint BackDoor = new GridPoint(0f, -5f);
        private static readonly GridPoint YardTarget = new GridPoint(3f, -8f);

        private static BackYardTrip SimpleTrip(bool yardPathPlanned, float? dwell)
        {
            var frontRoute = new[] { new GridPoint(0f, 7f), FrontDoor };
            var yardPath = yardPathPlanned ? new[] { BackDoor, new GridPoint(0f, -8f), YardTarget } : null;
            return BackYardTrip.Begin(Start, frontRoute, FrontDoor, BackDoor, yardPath, dwell);
        }

        /// <summary>Runs the trip to the end, returning each phase in the order
        /// it was entered and how long it lasted.</summary>
        private static List<(BackYardTripPhase Phase, float Seconds)> Run(BackYardTrip trip)
        {
            var phases = new List<(BackYardTripPhase, float)> { (trip.Phase, 0f) };
            for (var i = 0; i < MaxSteps && trip.Phase != BackYardTripPhase.Finished; i++)
            {
                trip.Advance(Step, Speed);
                var last = phases[phases.Count - 1];
                if (trip.Phase == last.Item1)
                {
                    phases[phases.Count - 1] = (last.Item1, last.Item2 + Step);
                }
                else
                {
                    phases.Add((trip.Phase, 0f));
                }
            }

            return phases;
        }

        [Test]
        public void Trip_RunsInOrder_InAtTheFrontDoor_OutIntoTheYard_AndBackTheSameWay()
        {
            var phases = Run(SimpleTrip(yardPathPlanned: true, dwell: Dwell)).Select(p => p.Phase).ToArray();

            Assert.That(phases, Is.EqualTo(new[]
            {
                BackYardTripPhase.WalkingToFrontDoor,
                BackYardTripPhase.FadingOutAtFrontDoor,
                BackYardTripPhase.InsideHouse,
                BackYardTripPhase.FadingInAtBackDoor,
                BackYardTripPhase.WalkingToYardTarget,
                BackYardTripPhase.AtYardTarget,
                BackYardTripPhase.WalkingToBackDoor,
                BackYardTripPhase.FadingOutAtBackDoor,
                BackYardTripPhase.InsideHouseReturning,
                BackYardTripPhase.FadingInAtFrontDoor,
                BackYardTripPhase.Finished,
            }));
        }

        [Test]
        public void Trip_FadesAndWaitsForItsNamedDurations()
        {
            Assert.That(BackYardTrip.FadeSeconds, Is.GreaterThan(0f));
            Assert.That(BackYardTrip.InHouseSeconds, Is.GreaterThan(0f));

            // Run() counts whole steps, so a phase that starts part-way through
            // a step reads up to one step short (plus float drift).
            const float Slack = Step * 2f;
            var lasted = Run(SimpleTrip(yardPathPlanned: true, dwell: Dwell))
                .ToDictionary(p => p.Phase, p => p.Seconds);

            Assert.That(lasted[BackYardTripPhase.FadingOutAtFrontDoor], Is.EqualTo(BackYardTrip.FadeSeconds).Within(Slack));
            Assert.That(lasted[BackYardTripPhase.InsideHouse], Is.EqualTo(BackYardTrip.InHouseSeconds).Within(Slack));
            Assert.That(lasted[BackYardTripPhase.FadingInAtBackDoor], Is.EqualTo(BackYardTrip.FadeSeconds).Within(Slack));
            Assert.That(lasted[BackYardTripPhase.AtYardTarget], Is.EqualTo(Dwell).Within(Slack));
            Assert.That(lasted[BackYardTripPhase.FadingOutAtBackDoor], Is.EqualTo(BackYardTrip.FadeSeconds).Within(Slack));
            Assert.That(lasted[BackYardTripPhase.InsideHouseReturning], Is.EqualTo(BackYardTrip.InHouseSeconds).Within(Slack));
            Assert.That(lasted[BackYardTripPhase.FadingInAtFrontDoor], Is.EqualTo(BackYardTrip.FadeSeconds).Within(Slack));
        }

        [Test]
        public void Trip_FadesOutAtTheFrontDoor_AndAppearsAtTheBackDoorSpot()
        {
            var trip = SimpleTrip(yardPathPlanned: true, dwell: Dwell);
            Assert.That(trip.Visibility, Is.EqualTo(1f), "fully visible while walking up to the house");

            while (trip.Phase == BackYardTripPhase.WalkingToFrontDoor)
            {
                trip.Advance(Step, Speed);
            }

            Assert.That(trip.Phase, Is.EqualTo(BackYardTripPhase.FadingOutAtFrontDoor));
            Assert.That(trip.Position, Is.EqualTo(FrontDoor), "it goes in at its own front door");

            var previous = trip.Visibility;
            while (trip.Phase == BackYardTripPhase.FadingOutAtFrontDoor)
            {
                trip.Advance(Step, Speed);
                Assert.That(trip.Visibility, Is.LessThanOrEqualTo(previous), "fading out never brightens");
                previous = trip.Visibility;
                if (trip.Phase == BackYardTripPhase.FadingOutAtFrontDoor)
                {
                    Assert.That(trip.Position, Is.EqualTo(FrontDoor), "it fades where it stands, at the door");
                }
            }

            Assert.That(trip.Phase, Is.EqualTo(BackYardTripPhase.InsideHouse));
            Assert.That(trip.Visibility, Is.EqualTo(0f), "unseen while inside");

            while (trip.Phase == BackYardTripPhase.InsideHouse)
            {
                trip.Advance(Step, Speed);
            }

            Assert.That(trip.Phase, Is.EqualTo(BackYardTripPhase.FadingInAtBackDoor));
            Assert.That(trip.Position, Is.EqualTo(BackDoor), "it comes out at the back-door spot");
            Assert.That(trip.Visibility, Is.LessThan(1f), "and fades in there");
            Assert.That(trip.IsInBackYard, Is.True);
        }

        [Test]
        public void Trip_WithoutADwell_WaitsAtTheTarget_UntilToldToReturn()
        {
            var trip = SimpleTrip(yardPathPlanned: true, dwell: null);
            for (var i = 0; i < MaxSteps && trip.Phase != BackYardTripPhase.AtYardTarget; i++)
            {
                trip.Advance(Step, Speed);
            }

            Assert.That(trip.Phase, Is.EqualTo(BackYardTripPhase.AtYardTarget));
            Assert.That(trip.Position, Is.EqualTo(YardTarget));

            trip.Advance(1000f, Speed);
            Assert.That(trip.Phase, Is.EqualTo(BackYardTripPhase.AtYardTarget), "it stays until told");

            Assert.That(trip.BeginReturn(), Is.True);
            Assert.That(trip.Phase, Is.EqualTo(BackYardTripPhase.WalkingToBackDoor));
            Assert.That(trip.BeginReturn(), Is.False, "only a dog at its target can be told to come back");

            var phases = Run(trip);
            Assert.That(phases[phases.Count - 1].Phase, Is.EqualTo(BackYardTripPhase.Finished));
            Assert.That(trip.Position, Is.EqualTo(FrontDoor), "it ends back on its front door");
            Assert.That(trip.Visibility, Is.EqualTo(1f));
        }

        [Test]
        public void UnplannableYardPath_SendsTheDogBackOutItsFrontDoor()
        {
            // Invariant (#937, #677): a dog in the house can always get back to
            // the neighbourhood. With no yard path it comes back out the front
            // door instead of getting stuck.
            var trip = SimpleTrip(yardPathPlanned: false, dwell: Dwell);
            var visited = new List<GridPoint>();
            var phases = new List<BackYardTripPhase> { trip.Phase };

            for (var i = 0; i < MaxSteps && trip.Phase != BackYardTripPhase.Finished; i++)
            {
                trip.Advance(Step, Speed);
                visited.Add(trip.Position);
                if (phases[phases.Count - 1] != trip.Phase)
                {
                    phases.Add(trip.Phase);
                }
            }

            Assert.That(phases, Is.EqualTo(new[]
            {
                BackYardTripPhase.WalkingToFrontDoor,
                BackYardTripPhase.FadingOutAtFrontDoor,
                BackYardTripPhase.InsideHouse,
                BackYardTripPhase.FadingInAtFrontDoor,
                BackYardTripPhase.Finished,
            }));
            Assert.That(trip.HasYardPath, Is.False);
            Assert.That(visited, Has.None.EqualTo(BackDoor), "it never comes out at the back");
            Assert.That(trip.Position, Is.EqualTo(FrontDoor));
            Assert.That(trip.Visibility, Is.EqualTo(1f));
        }

        // -------------------------------------------------------------
        // Planned over a real game.
        // -------------------------------------------------------------

        private static GridPoint SidewalkAttach(GameState state, int houseId)
        {
            Assert.That(state.WalkNetwork.TryGetFrontWalkway(houseId, out var walkway), Is.True);
            return walkway.B;
        }

        [Test]
        public void TryPlan_ForEveryDog_GoesInAtItsOwnFrontDoor_AndStaysInItsOwnBackYard()
        {
            // Invariant (#937): a dog only ever enters its own house and its
            // own back yard.
            var state = GameState.CreateNew();

            foreach (var dog in state.Dogs)
            {
                var lot = state.GetHouseLot(dog.HouseId);
                var region = YardPath.RegionFor(lot, state);
                Assert.That(BackYardTrip.TryPlan(state, dog, SidewalkAttach(state, dog.HouseId),
                    ReachableTarget(region), out var trip, Dwell), Is.True, dog.Name);
                Assert.That(trip.HasYardPath, Is.True, $"{dog.Name}: its own yard is reachable");

                Assert.That(state.WalkNetwork.TryGetFrontWalkway(dog.HouseId, out var walkway), Is.True);
                Assert.That(trip.FrontDoor, Is.EqualTo(walkway.A), $"{dog.Name}: in at its own front door");
                Assert.That(trip.BackDoor, Is.EqualTo(region.BackDoor), $"{dog.Name}: out at its own back door");

                // #1111: its own back yard is its house site's (the layout's back
                // yard inside its fence line), no longer the Kenney half-lot split.
                var ownYard = HouseSite.For(lot, state).BackYard;
                for (var i = 0; i < MaxSteps && trip.Phase != BackYardTripPhase.Finished; i++)
                {
                    trip.Advance(Step, Speed);
                    if (trip.IsInBackYard)
                    {
                        Assert.That(ownYard.Contains(trip.Position), Is.True,
                            $"{dog.Name}: in the yard, only ever its own back yard");
                    }
                }

                Assert.That(trip.Phase, Is.EqualTo(BackYardTripPhase.Finished));
                Assert.That(trip.Position, Is.EqualTo(walkway.A), $"{dog.Name}: back out its own front door");
            }
        }

        [Test]
        public void TryPlan_AimedAtANeighboursYard_StillOnlyEverComesBackOutTheFrontDoor()
        {
            var state = GameState.CreateNew();
            var dog = state.Dogs.First(d => d.HouseId == 1);
            var neighbour = state.GetHouseLot(2);

            Assert.That(BackYardTrip.TryPlan(state, dog, SidewalkAttach(state, dog.HouseId),
                HouseSite.For(neighbour, state).BackYard.Center, out var trip, Dwell), Is.True);
            Assert.That(trip.HasYardPath, Is.False, "a neighbour's yard is never a yard target");

            var phases = Run(trip).Select(p => p.Phase).ToList();
            Assert.That(phases, Has.No.Member(BackYardTripPhase.FadingInAtBackDoor));
            Assert.That(phases[phases.Count - 1], Is.EqualTo(BackYardTripPhase.Finished));
        }

        // -------------------------------------------------------------
        // The dog while it is away.
        // -------------------------------------------------------------

        [Test]
        public void ADogOnATrip_NeitherWandersNorWalksOffToRest_UntilItIsBackOnTheStreet()
        {
            var state = GameState.CreateNew();
            var dog = state.Dogs.First();
            state.AddDecoration(new Decoration("bed", dog.HouseId, new GridPoint(0f, 0f)));

            dog.BeginBackYardTrip();
            Assert.That(dog.IsOnBackYardTrip, Is.True);
            Assert.That(dog.WantsToWander, Is.False, "the trip, not wander, moves the dog");

            var alwaysRoll = new Random(0);
            for (var i = 0; i < 200; i++)
            {
                Assert.That(RestBehavior.TryBeginApproach(dog, state, new GridPoint(0f, 0f),
                    state.WalkNetwork, alwaysRoll), Is.Null, "a dog in its yard never sets off to rest");
            }

            dog.PlaceOnStreet();
            Assert.That(dog.IsOnBackYardTrip, Is.False);
            Assert.That(dog.WantsToWander, Is.True, "back on the street, it wanders again");
        }

        private static GridPoint ReachableTarget(BackYardRegion region)
        {
            // The first spot, scanning the yard, that a path reaches.
            const int Grid = 9;
            for (var i = 0; i < Grid; i++)
            {
                for (var j = 0; j < Grid; j++)
                {
                    var target = new GridPoint(
                        region.Yard.MinX + (i + 0.5f) / Grid * region.Yard.Width,
                        region.Yard.MinZ + (j + 0.5f) / Grid * region.Yard.Depth);
                    if (YardPath.TryPlan(region, region.BackDoor, target, out _))
                    {
                        return target;
                    }
                }
            }

            throw new InvalidOperationException("no reachable yard point");
        }
    }
}
