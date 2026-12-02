using System.Linq;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #937: the scene side of a dog's trip into its own back yard. Core
    /// (<see cref="BackYardTrip"/>) owns every step; the view only mirrors the
    /// trip's position and visibility, so this drives the real view step and
    /// checks the dog fades at its front door and appears at its back door.
    /// </summary>
    public class BackYardTripViewTests
    {
        private const float Step = 0.05f;
        private const int MaxSteps = 20000;
        private const float Near = 0.01f;
        private const float Dwell = 0.5f;
        private const int TargetGrid = 9;

        private GameObject worldRoot;
        private GameState state;

        [SetUp]
        public void BuildWorldWithDogs()
        {
            RoadCrossingGate.Shared.Clear();
            state = GameState.CreateNew();
            worldRoot = WorldBuilder.Build(state);
            DogSpawner.SpawnDogs(state, worldRoot.transform);
        }

        [TearDown]
        public void Cleanup()
        {
            Object.DestroyImmediate(worldRoot);
        }

        [Test]
        public void ADogSentIntoItsBackYard_FadesAtItsFrontDoor_AndAppearsAtItsBackDoorSpot()
        {
            var view = worldRoot.GetComponentsInChildren<DogView>().First(v => v.Dog.HouseId == 1);
            var lot = state.GetHouseLot(1);
            var region = YardPath.RegionFor(lot, state);
            Assert.That(state.WalkNetwork.TryGetFrontWalkway(1, out var walkway), Is.True);

            Assert.That(view.TrySendToBackYard(state, ReachableTarget(region), Dwell), Is.True);
            Assert.That(view.IsOnBackYardTrip, Is.True);
            Assert.That(view.Dog.WantsToWander, Is.False, "the trip, not wander, moves the dog");

            Tick(view, BackYardTripPhase.WalkingToFrontDoor);
            Assert.That(view.BackYardTripPhase, Is.EqualTo(BackYardTripPhase.FadingOutAtFrontDoor));
            AssertAt(view, walkway.A, "it reaches its own front door");

            view.TickBackYardTrip(Step);
            Assert.That(view.transform.localScale.x, Is.LessThan(1f), "it starts to fade at the door");
            AssertAt(view, walkway.A, "and fades where it stands");

            Tick(view, BackYardTripPhase.FadingOutAtFrontDoor);
            Tick(view, BackYardTripPhase.InsideHouse);
            Assert.That(view.BackYardTripPhase, Is.EqualTo(BackYardTripPhase.FadingInAtBackDoor));
            AssertAt(view, region.BackDoor, "it appears at its back-door spot");

            for (var i = 0; i < MaxSteps && view.IsOnBackYardTrip; i++)
            {
                view.TickBackYardTrip(Step);
            }

            Assert.That(view.IsOnBackYardTrip, Is.False, "the trip ends");
            Assert.That(view.Dog.IsOnBackYardTrip, Is.False, "and hands the dog back to the street");
            AssertAt(view, walkway.A, "back out of its own front door");
            Assert.That(view.transform.localScale, Is.EqualTo(Vector3.one), "fully visible again");
            Assert.That(view.GetComponentsInChildren<Renderer>(true).All(r => r.enabled), Is.True);
        }

        private static void Tick(DogView view, BackYardTripPhase whileIn)
        {
            for (var i = 0; i < MaxSteps && view.BackYardTripPhase == whileIn; i++)
            {
                view.TickBackYardTrip(Step);
            }
        }

        private static void AssertAt(DogView view, GridPoint expected, string message)
        {
            Assert.That(view.transform.position.x, Is.EqualTo(expected.X).Within(Near), message);
            Assert.That(view.transform.position.z, Is.EqualTo(expected.Z).Within(Near), message);
        }

        private static GridPoint ReachableTarget(BackYardRegion region)
        {
            for (var i = 0; i < TargetGrid; i++)
            {
                for (var j = 0; j < TargetGrid; j++)
                {
                    var target = new GridPoint(
                        region.Yard.MinX + (i + 0.5f) / TargetGrid * region.Yard.Width,
                        region.Yard.MinZ + (j + 0.5f) / TargetGrid * region.Yard.Depth);
                    if (YardPath.TryPlan(region, region.BackDoor, target, out _))
                    {
                        return target;
                    }
                }
            }

            Assert.Fail("no reachable spot in the back yard");
            return default;
        }
    }
}
