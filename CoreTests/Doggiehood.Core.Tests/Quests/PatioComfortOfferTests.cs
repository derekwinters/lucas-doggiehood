using System;
using System.Linq;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.Quests;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Quests
{
    /// <summary>
    /// #967: a decoration request is only offered to a dog whose house has its
    /// patio (level 4). A house below level 4 is declined the way #968 declines a
    /// house that already has its comfort item: nothing is substituted.
    /// </summary>
    public class PatioComfortOfferTests
    {
        private const int RichPopulation = 40;

        private static void RaiseTo(GameState state, int houseId, int level)
        {
            var house = state.Houses.First(h => h.Id == houseId);
            while (house.Level < level)
            {
                house.RaiseLevel();
            }
        }

        [Test]
        public void AHouseBelowLevel4_IsNeverOfferedADecorationRequest_AtAnyLowerLevel()
        {
            for (var level = House.InitialLevel; level < HouseUpgradeNumbers.MaxLevel; level++)
            {
                var state = GameState.CreateNew();
                var dog = state.Dogs[0];
                RaiseTo(state, dog.HouseId, level);

                var quest = state.Quests.GiveQuestTo(dog, QuestType.DecorationRequest, new Random(1));

                Assert.That(quest, Is.Null, $"level {level}");
                Assert.That(dog.HasActiveQuest, Is.False, "nothing is substituted; the dog stays free");
                Assert.That(state.Quests.ActiveQuests, Is.Empty);
            }
        }

        [Test]
        public void AHouseBelowLevel4_IsDeclined_EvenPastThePopulationGate()
        {
            var state = GameState.CreateNew();
            var dog = state.Dogs[0];
            // Far past the population gate: every comfort item is in the eligible pool.
            for (var i = state.Dogs.Count; i < RichPopulation; i++)
            {
                state.AddDog(new Doggiehood.Core.Dogs.Dog("Extra" + i, Doggiehood.Core.Dogs.Breed.Beagle,
                    Doggiehood.Core.Dogs.Personality.Brave, dog.HouseId, false));
            }

            Assert.That(state.Quests.GiveQuestTo(dog, QuestType.DecorationRequest, new Random(1)), Is.Null);
        }

        [Test]
        public void AHouseAtLevel4_IsOfferedOne()
        {
            var state = GameState.CreateNew();
            var dog = state.Dogs[0];
            RaiseTo(state, dog.HouseId, HouseUpgradeNumbers.MaxLevel);

            var quest = state.Quests.GiveQuestTo(dog, QuestType.DecorationRequest, new Random(1));

            Assert.That(quest, Is.Not.Null);
            Assert.That(quest.Options, Is.Not.Empty);
        }

        [Test]
        public void UpgradingAHouseToLevel4_MakesItEligibleOnTheNextOffer()
        {
            var state = GameState.CreateNew();
            var dog = state.Dogs[0];
            RaiseTo(state, dog.HouseId, HouseUpgradeNumbers.MaxLevel - 1);
            Assert.That(state.Quests.GiveQuestTo(dog, QuestType.DecorationRequest, new Random(1)), Is.Null,
                "sanity: level 3 is declined");

            state.Wallet.Deposit(HouseUpgradeNumbers.CostToLevel4);
            Assert.That(state.TryUpgradeHouse(dog.HouseId), Is.True);

            Assert.That(state.Quests.GiveQuestTo(dog, QuestType.DecorationRequest, new Random(1)), Is.Not.Null);
        }

        [Test]
        public void ALevel4HouseWithItsComfortItem_IsStillDeclined()
        {
            var state = GameState.CreateNew();
            var dog = state.Dogs[0];
            RaiseTo(state, dog.HouseId, HouseUpgradeNumbers.MaxLevel);
            state.AddDecoration(new Doggiehood.Core.Decorations.Decoration("bed", dog.HouseId, new GridPoint(0f, 0f)));

            Assert.That(state.Quests.GiveQuestTo(dog, QuestType.DecorationRequest, new Random(1)), Is.Null);
        }
    }
}
