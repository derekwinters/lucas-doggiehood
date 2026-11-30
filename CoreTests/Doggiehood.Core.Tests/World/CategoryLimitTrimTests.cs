using System.Linq;
using Doggiehood.Core.Economy;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#949: an older save holding more than a category's limit is
    /// trimmed on load, earliest kept, each removed item's cost refunded
    /// silently.</summary>
    public class CategoryLimitTrimTests
    {
        private static int Count(GameState state, int houseId, string name)
        {
            return state.PlacedItems.Count(p => p.HouseId == houseId && p.ItemName == name);
        }

        [Test]
        public void LoadingFiveToys_KeepsTheFirstThree_AndRefundsTheOtherTwo()
        {
            var state = GameState.CreateNew();
            var house = state.Houses.First();
            var baseline = state.Wallet.Coins;
            state.AddPlacedItem(house.Id, "toy");
            state.AddPlacedItem(house.Id, "ball");
            state.AddPlacedItem(house.Id, "chew bone");
            state.AddPlacedItem(house.Id, "toy");
            state.AddPlacedItem(house.Id, "ball");

            var loaded = SaveCodec.Load(SaveCodec.Save(state));

            var toys = loaded.PlacedItems.Where(p => p.HouseId == house.Id).Select(p => p.ItemName).ToList();
            Assert.That(toys, Is.EqualTo(new[] { "toy", "ball", "chew bone" }));
            Assert.That(loaded.Wallet.Coins - baseline,
                Is.EqualTo(ItemCatalog.Get("toy").Cost.Value + ItemCatalog.Get("ball").Cost.Value));
        }

        [Test]
        public void LoadingTwoPoolsAndTwoFences_KeepsOneOfEach_AndRefundsTheRest()
        {
            var state = GameState.CreateNew();
            var house = state.Houses.First();
            var baseline = state.Wallet.Coins;
            state.AddPlacedItem(house.Id, "pool");
            state.AddPlacedItem(house.Id, "pool");
            state.AddPlacedItem(house.Id, "fence");
            state.AddPlacedItem(house.Id, "fence");

            var loaded = SaveCodec.Load(SaveCodec.Save(state));

            Assert.That(Count(loaded, house.Id, "pool"), Is.EqualTo(1));
            Assert.That(Count(loaded, house.Id, "fence"), Is.EqualTo(1));
            Assert.That(loaded.Wallet.Coins - baseline,
                Is.EqualTo(ItemCatalog.Get("pool").Cost.Value + ItemCatalog.Get("fence").Cost.Value));
        }

        [Test]
        public void TrimIsPerHouse_AnotherHousesItemsDoNotCountAgainstThisOne()
        {
            var state = GameState.CreateNew();
            var houses = state.Houses.Take(2).ToList();
            var baseline = state.Wallet.Coins;
            state.AddPlacedItem(houses[0].Id, "pool");
            state.AddPlacedItem(houses[1].Id, "pool");

            var loaded = SaveCodec.Load(SaveCodec.Save(state));

            Assert.That(Count(loaded, houses[0].Id, "pool"), Is.EqualTo(1));
            Assert.That(Count(loaded, houses[1].Id, "pool"), Is.EqualTo(1));
            Assert.That(loaded.Wallet.Coins, Is.EqualTo(baseline));
        }

        [Test]
        public void ASaveWithinTheLimits_LoadsUntouched_AndTrimmingAgainRefundsNothing()
        {
            var state = GameState.CreateNew();
            var house = state.Houses.First();
            state.AddPlacedItem(house.Id, "toy");
            state.AddPlacedItem(house.Id, "ball");
            state.AddPlacedItem(house.Id, "pool");
            var baseline = state.Wallet.Coins;

            var loaded = SaveCodec.Load(SaveCodec.Save(state));
            loaded.TrimItemsOverCategoryLimits();

            Assert.That(loaded.PlacedItems.Count(p => p.HouseId == house.Id), Is.EqualTo(3));
            Assert.That(loaded.Wallet.Coins, Is.EqualTo(baseline));
        }
    }
}
