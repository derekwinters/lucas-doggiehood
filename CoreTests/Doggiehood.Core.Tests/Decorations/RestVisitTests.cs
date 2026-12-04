using System;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Quests;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Decorations
{
    /// <summary>
    /// #967: a dog resting on its comfort item goes through its house into its back
    /// yard (#937), steps onto the patio and lies on the item's rest spot, rests for
    /// <see cref="RestVisit.RestSeconds"/>, then goes home through its house. A dog on
    /// a rest visit is not handed a quest until it is back out front.
    /// </summary>
    public class RestVisitTests
    {
        private const float Step = 1f / 30f;
        private const float Speed = 2f;
        private const int MaxSteps = 200000;
        private const float Tolerance = 0.01f;

        private static GridPoint SidewalkAttach(GameState state, int houseId)
        {
            Assert.That(state.WalkNetwork.TryGetFrontWalkway(houseId, out var walkway), Is.True);
            return walkway.B;
        }

        private static Dog AdultAt(GameState state, int houseId) =>
            state.Dogs.First(d => d.HouseId == houseId && !d.IsPuppy && d.State == DogState.IdleWander);

        private static Decoration GiveComfortItem(GameState state, int houseId, string itemName)
        {
            Assert.That(state.TryPlaceComfortItem(itemName, houseId, null), Is.True);
            return state.Decorations.Single(d => d.HouseId == houseId);
        }

        private static float Distance(GridPoint a, GridPoint b) =>
            (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

        [Test]
        public void ADogOnlySetsOffToRest_WhenFreeToWanderWithNoQuest_AndItsHouseHasAComfortItem()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            Assert.That(RestBehavior.CanRest(dog, state), Is.False, "no comfort item");

            GiveComfortItem(state, 1, ComfortItemModels.BedItemName);
            Assert.That(RestBehavior.CanRest(dog, state), Is.True);

            dog.GiveQuest();
            Assert.That(RestBehavior.CanRest(dog, state), Is.False, "a dog with a quest does not set off to rest");
            dog.ClearQuest();

            dog.BeginDelivery();
            Assert.That(RestBehavior.CanRest(dog, state), Is.False, "walking home for a delivery");
        }

        [Test]
        public void TheVisit_GoesThroughTheHouseIntoTheBackYard_AndLiesOnTheItemsRestSpot_OnEveryStarterHouse()
        {
            foreach (var itemName in ComfortDecorations.ItemNames)
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var state = GameState.CreateNew();
                var dog = state.Dogs.FirstOrDefault(d => d.HouseId == lot.HouseId && !d.IsPuppy);
                if (dog == null) continue;
                var item = GiveComfortItem(state, lot.HouseId, itemName);
                var at = $"house {lot.HouseId} {itemName}";

                Assert.That(RestVisit.TryPlan(state, dog, SidewalkAttach(state, lot.HouseId), out var visit), Is.True, at);
                Assert.That(visit.Trip.HasYardPath, Is.True, at + ": it goes into the back yard, not back out front");
                Assert.That(visit.Trip.BackDoor, Is.EqualTo(YardPath.RegionFor(lot, state).BackDoor), at);

                var sawInside = false;
                for (var i = 0; i < MaxSteps && !visit.IsResting; i++)
                {
                    visit.Advance(Step, Speed);
                    sawInside |= visit.Trip.Phase == BackYardTripPhase.InsideHouse;
                }

                Assert.That(sawInside, Is.True, at + ": through its own house");
                Assert.That(visit.IsResting, Is.True, at);
                Assert.That(dog.State, Is.EqualTo(DogState.Rest), at + ": the Rest pose on arrival");
                Assert.That(Distance(visit.Position, item.YardPosition), Is.LessThan(Tolerance), at + ": on the item");
                Assert.That(visit.Height, Is.EqualTo(HousePieces.PatioHeight + ComfortItemModels.RestHeightFor(itemName))
                    .Within(Tolerance), at + ": on the rest spot, on top of the pavers");
            }
        }

        [Test]
        public void TheDog_NeverTeleportsOntoTheItem_ItWalksTheLastStepFromJustOffThePatio()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            var item = GiveComfortItem(state, 1, ComfortItemModels.BlanketItemName);
            Assert.That(RestVisit.TryPlan(state, dog, SidewalkAttach(state, 1), out var visit), Is.True);

            var previous = visit.Position;
            var longestStep = 0f;
            for (var i = 0; i < MaxSteps && !visit.IsResting; i++)
            {
                visit.Advance(Step, Speed);
                if (visit.Visibility > 0f && visit.Trip.Phase >= BackYardTripPhase.WalkingToYardTarget)
                {
                    longestStep = Math.Max(longestStep, Distance(previous, visit.Position));
                }

                previous = visit.Position;
            }

            Assert.That(longestStep, Is.LessThanOrEqualTo(Speed * Step + Tolerance), "it walks, never jumps");
            var site = HouseSite.For(state.GetHouseLot(1), state);
            Assert.That(site.ComfortApproaches, Has.Some.Matches<GridPoint>(p => Distance(p, visit.Approach) < Tolerance),
                "the yard path ends at a comfort approach");
        }

        [Test]
        public void AfterRestSeconds_TheDogGetsUp_AndGoesHomeThroughItsHouse()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 2);
            GiveComfortItem(state, 2, ComfortItemModels.CushionItemName);
            Assert.That(RestVisit.TryPlan(state, dog, SidewalkAttach(state, 2), out var visit), Is.True);

            var i = 0;
            for (; i < MaxSteps && !visit.IsResting; i++) visit.Advance(Step, Speed);
            var restedSteps = 0;
            for (; i < MaxSteps && visit.IsResting; i++)
            {
                visit.Advance(Step, Speed);
                restedSteps++;
            }

            Assert.That(restedSteps * Step, Is.EqualTo(RestVisit.RestSeconds).Within(Step * 2f), "rests for RestSeconds");
            Assert.That(dog.State, Is.EqualTo(DogState.IdleWander), "up again for the walk home");

            for (; i < MaxSteps && !visit.IsFinished; i++) visit.Advance(Step, Speed);
            Assert.That(visit.IsFinished, Is.True);
            Assert.That(visit.Position, Is.EqualTo(visit.Trip.FrontDoor), "back out of its own front door");
        }

        [Test]
        public void ADogWithNoComfortItem_OrWithAQuest_GetsNoVisit()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 3);
            Assert.That(RestVisit.TryPlan(state, dog, SidewalkAttach(state, 3), out _), Is.False);

            GiveComfortItem(state, 3, ComfortItemModels.BedItemName);
            dog.GiveQuest();
            Assert.That(RestVisit.TryPlan(state, dog, SidewalkAttach(state, 3), out _), Is.False);
        }

        [Test]
        public void ADogOnARestVisit_IsNotHandedAQuest_UntilItIsBackOutFront()
        {
            var state = GameState.CreateNew();
            foreach (var dog in state.Dogs.Skip(1))
            {
                dog.GiveQuest();
            }

            var resting = state.Dogs[0];
            resting.BeginRestVisit();
            Assert.That(resting.IsOnRestVisit, Is.True);
            Assert.That(resting.IsOnBackYardTrip, Is.True, "a rest visit is a back-yard trip");

            state.Quests.ForceRefresh(DateTime.UtcNow, new Random(3));
            Assert.That(resting.HasActiveQuest, Is.False, "not handed a quest while away resting");

            resting.PlaceOnStreet();
            Assert.That(resting.IsOnRestVisit, Is.False);
            state.Quests.ForceRefresh(DateTime.UtcNow, new Random(3));
            Assert.That(resting.HasActiveQuest, Is.True, "back out front, it can be handed one again");
        }
    }
}
