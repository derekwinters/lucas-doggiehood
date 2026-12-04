using System;
using System.Linq;
using Doggiehood.Core.Economy;
using Doggiehood.Core.Quests;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Quests
{
    /// <summary>#949: a house is never offered an item in a category it already
    /// holds the limit of, and a full house gets no substitute quest.</summary>
    public class CategoryLimitOfferTests
    {
        private static GameState NewState() => GameState.CreateNew();

        [Test]
        public void AHouseHoldingItsToyLimit_IsNeverOfferedAnotherToy()
        {
            // Three toys owned is the limit, whichever three they are.
            for (var seed = 0; seed < 100; seed++)
            {
                var state = NewState();
                var dog = state.Dogs[1];
                state.AddPlacedItem(dog.HouseId, "toy");
                state.AddPlacedItem(dog.HouseId, "toy");
                state.AddPlacedItem(dog.HouseId, "ball");

                var quest = state.Quests.GiveQuestTo(dog, QuestType.BuyGift, new Random(seed));

                Assert.That(quest, Is.Not.Null, $"seed {seed}: the pool is still on offer");
                Assert.That(ItemCatalog.Get(quest.ItemName).Category, Is.Not.EqualTo(ItemCategory.Toy),
                    $"seed {seed}");
            }
        }

        [Test]
        public void AHouseBelowItsToyLimit_CanStillBeOfferedAToy()
        {
            var offered = false;
            for (var seed = 0; seed < 100 && !offered; seed++)
            {
                var state = NewState();
                var dog = state.Dogs[1];
                state.AddPlacedItem(dog.HouseId, "toy");
                state.AddPlacedItem(dog.HouseId, "ball");

                var quest = state.Quests.GiveQuestTo(dog, QuestType.BuyGift, new Random(seed));
                offered = quest.ItemName == "chew bone";
            }

            Assert.That(offered, Is.True, "two toys owned still leaves room for a third");
        }

        [Test]
        public void TwoToysPlusOneInFlight_OffersNoToy()
        {
            for (var seed = 0; seed < 60; seed++)
            {
                var state = NewState();
                var dog = state.Dogs[1];
                var housemate = state.Dogs[0];
                state.AddPlacedItem(dog.HouseId, "toy");
                state.AddPlacedItem(dog.HouseId, "ball");

                var inFlight = state.Quests.GiveQuestTo(dog, QuestType.BuyGift, new Random(seed));
                // Only a chew bone is left in the category, so that is what is on offer.
                Assert.That(inFlight.ItemName == "chew bone" || ItemCatalog.Get(inFlight.ItemName).Category != ItemCategory.Toy);
                if (inFlight.ItemName != "chew bone")
                {
                    continue;
                }

                var next = state.Quests.GiveQuestTo(housemate, QuestType.BuyGift, new Random(seed));
                Assert.That(next == null || ItemCatalog.Get(next.ItemName).Category != ItemCategory.Toy,
                    $"seed {seed}: a third toy is already coming");
            }
        }

        [Test]
        public void AHouseHoldingAPoolOrFence_IsNotOfferedAnotherInThatCategory()
        {
            for (var seed = 0; seed < 100; seed++)
            {
                var state = NewState();
                for (var i = state.Dogs.Count; i < QuestCostTiers.PremiumPopulationGate; i++)
                {
                    state.AddDog(new Doggiehood.Core.Dogs.Dog($"extra-{i}", Doggiehood.Core.Dogs.Breed.GermanShepherd,
                        Doggiehood.Core.Dogs.Personality.Brave, 1, false));
                }

                var dog = state.Dogs[0];
                state.AddPlacedItem(dog.HouseId, "pool");
                state.AddPlacedItem(dog.HouseId, "fence");

                var quest = state.Quests.GiveQuestTo(dog, QuestType.BuyGift, new Random(seed));
                Assert.That(quest, Is.Not.Null);
                var category = ItemCatalog.Get(quest.ItemName).Category;
                Assert.That(category, Is.Not.EqualTo(ItemCategory.Pool));
                Assert.That(category, Is.Not.EqualTo(ItemCategory.Fence));
            }
        }

        private static void FillEveryHouseToItsLimits(GameState state)
        {
            foreach (var house in state.Houses)
            {
                // #967: with its patio, so the comfort-item limit is what refuses.
                Doggiehood.Core.Tests.Decorations.PatioTestSupport.GivePatio(state, house.Id);
                state.AddPlacedItem(house.Id, "pool");
                state.AddPlacedItem(house.Id, "fence");
                state.AddPlacedItem(house.Id, "toy");
                state.AddPlacedItem(house.Id, "ball");
                state.AddPlacedItem(house.Id, "chew bone");
                state.AddDecoration(new Doggiehood.Core.Decorations.Decoration(
                    "bed", house.Id, Doggiehood.Core.Decorations.YardPlacement.PositionFor(house.Id, 0)));
            }
        }

        [Test]
        public void AHouseAtEveryLimit_IsRolledNoItemRequest_AndNoSubstituteIsGiven()
        {
            var state = NewState();
            FillEveryHouseToItsLimits(state);
            var dog = state.Dogs[1];

            Assert.That(state.Quests.GiveQuestTo(dog, QuestType.BuyGift, new Random(1)), Is.Null);
            Assert.That(state.Quests.GiveQuestTo(dog, QuestType.DecorationRequest, new Random(1)), Is.Null);
            Assert.That(dog.HasActiveQuest, Is.False);
        }

        [Test]
        public void Rotation_OverFullHouses_NeverRollsAnItemRequest_AndDoesNotBoostOtherTypes()
        {
            for (var seed = 0; seed < 20; seed++)
            {
                Func<bool, QuestType[]> typesFor = full =>
                {
                    var state = NewState();
                    if (full)
                    {
                        FillEveryHouseToItsLimits(state);
                    }

                    var manager = new QuestManager(state, new Random(seed));
                    manager.ReleaseInitialRotation();
                    return manager.ActiveQuests.Select(q => q.Type).ToArray();
                };

                var open = typesFor(false);
                var full2 = typesFor(true);

                Assert.That(full2, Does.Not.Contain(QuestType.BuyGift), $"seed {seed}");
                Assert.That(full2, Does.Not.Contain(QuestType.DecorationRequest), $"seed {seed}");
                Assert.That(full2.Count(t => t == QuestType.PestControl),
                    Is.LessThanOrEqualTo(open.Count(t => t == QuestType.PestControl)),
                    $"seed {seed}: no boost to bug removal");
                Assert.That(full2.Count(t => t == QuestType.LostItem),
                    Is.LessThanOrEqualTo(open.Count(t => t == QuestType.LostItem)),
                    $"seed {seed}: no boost to lost items");
            }
        }
    }
}
