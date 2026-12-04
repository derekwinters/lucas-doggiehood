using System;
using System.Linq;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.Quests;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #967: <b>Invariant — a house with a comfort item is always at least level 4.</b>
    /// An older save with a comfort item at a house below level 4 loads that house at
    /// level 4 for free, and every comfort item moves to its house's patio spot.
    /// </summary>
    public class ComfortItemPatioMigrationTests
    {
        private const float Tolerance = 0.001f;
        private static readonly GridPoint BesideTheHouse = new GridPoint(18.5f, -4f);

        private static GridPoint PatioSpot(GameState state, int houseId, string itemName) =>
            HouseSite.For(state.GetHouseLot(houseId), state).ComfortSpotFor(itemName);

        [Test]
        public void ASaveWithAComfortItemAtALevel1To3House_LoadsThatHouseAtLevel4ForFree_WithTheItemOnThePatio()
        {
            for (var level = House.InitialLevel; level < HouseUpgradeNumbers.MaxLevel; level++)
            {
                var state = GameState.CreateNew();
                var house = state.Houses.First();
                while (house.Level < level) house.RaiseLevel();
                state.AddDecoration(new Decoration("blanket", house.Id, BesideTheHouse, "navy-blue"));
                var coins = state.Wallet.Coins;

                var loaded = SaveCodec.Load(SaveCodec.Save(state));

                Assert.That(loaded.GetHouseLevel(house.Id), Is.EqualTo(HouseUpgradeNumbers.MaxLevel), $"from level {level}");
                Assert.That(loaded.Wallet.Coins, Is.EqualTo(coins), "for free");
                var item = loaded.Decorations.Single();
                var spot = PatioSpot(loaded, house.Id, "blanket");
                Assert.AreEqual(spot.X, item.YardPosition.X, Tolerance);
                Assert.AreEqual(spot.Z, item.YardPosition.Z, Tolerance);
                Assert.That(item.ColourId, Is.EqualTo("navy-blue"), "the item keeps its colour");
            }
        }

        [Test]
        public void ALevel4HousesExistingComfortItem_MovesToThePatioSpotToo()
        {
            var state = GameState.CreateNew();
            var house = state.Houses.First();
            while (house.Level < HouseUpgradeNumbers.MaxLevel) house.RaiseLevel();
            state.AddDecoration(new Decoration("bed", house.Id, BesideTheHouse));

            var loaded = SaveCodec.Load(SaveCodec.Save(state));

            var spot = PatioSpot(loaded, house.Id, "bed");
            Assert.AreEqual(spot.X, loaded.Decorations.Single().YardPosition.X, Tolerance);
            Assert.AreEqual(spot.Z, loaded.Decorations.Single().YardPosition.Z, Tolerance);
        }

        [Test]
        public void AHouseWithNoComfortItem_IsNotRaised_AndLoadingAgainChangesNothing()
        {
            var state = GameState.CreateNew();
            var bare = state.Houses.Skip(1).First();
            state.AddDecoration(new Decoration("cushion", state.Houses.First().Id, BesideTheHouse));

            var once = SaveCodec.Load(SaveCodec.Save(state));
            var twice = SaveCodec.Load(SaveCodec.Save(once));

            Assert.That(once.GetHouseLevel(bare.Id), Is.EqualTo(House.InitialLevel));
            Assert.That(SaveCodec.Save(twice), Is.EqualTo(SaveCodec.Save(once)), "the migration is idempotent");
        }

        [Test]
        public void ARequestAcceptedBeforeTheRule_DeliveringToAHouseBelowLevel4_RaisesItForFree_AndPlacesOnThePatio()
        {
            var state = GameState.CreateNew();
            state.Wallet.Deposit(1000);
            var dog = state.Dogs[0];
            Doggiehood.Core.Tests.Decorations.PatioTestSupport.GivePatio(state, dog.HouseId);
            var quest = state.Quests.GiveQuestTo(dog, QuestType.DecorationRequest, new Random(1));
            Assert.That(state.Quests.AcceptWithChoice(quest, "cushion"), Is.True);

            // The accepted request survives a relaunch, but a starter house's level does
            // not, so this reload stands in for an older save: a request on its way to a
            // house below level 4.
            var low = SaveCodec.Load(SaveCodec.Save(state));
            Assume.That(low.GetHouseLevel(dog.HouseId), Is.LessThan(HouseUpgradeNumbers.MaxLevel));
            var restored = low.Quests.ActiveQuests.Single();
            var coins = low.Wallet.Coins;

            low.Quests.NotifyDogArrivedHome(restored);
            low.Quests.DeliverPackage(restored);

            Assert.That(low.GetHouseLevel(dog.HouseId), Is.EqualTo(HouseUpgradeNumbers.MaxLevel));
            var item = low.Decorations.Single();
            var spot = PatioSpot(low, dog.HouseId, "cushion");
            Assert.AreEqual(spot.X, item.YardPosition.X, Tolerance);
            Assert.AreEqual(spot.Z, item.YardPosition.Z, Tolerance);
            Assert.That(low.Wallet.Coins, Is.GreaterThan(coins), "the raise is free: only the payout moves coins");
        }
    }
}
