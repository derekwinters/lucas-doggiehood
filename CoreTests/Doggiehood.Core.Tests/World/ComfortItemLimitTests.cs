using System.Linq;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.Economy;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #968: a house holds at most one comfort item, whatever its level, and an
    /// older save that holds more keeps the earliest and silently refunds the
    /// rest. Replaces the #59 "decorations = house level" capacity.
    /// </summary>
    public class ComfortItemLimitTests
    {
        private static Decoration Item(string name, int houseId, int slot)
        {
            return new Decoration(name, houseId, YardPlacement.PositionFor(houseId, slot));
        }

        [Test]
        public void TryAddDecoration_AcceptsTheFirstComfortItem_ThenRejectsAnother()
        {
            var state = GameState.CreateNew();
            var house = state.Houses.First();

            Assert.That(state.TryAddDecoration(Item("bed", house.Id, 0)), Is.True);
            Assert.That(state.TryAddDecoration(Item("cushion", house.Id, 1)), Is.False);
            Assert.That(state.DecorationCountForHouse(house.Id), Is.EqualTo(1));
        }

        [Test]
        public void Upgrading_AddsNoDecorationSlots_AtAnyLevel()
        {
            var state = GameState.CreateNew();
            var house = state.Houses.First();
            state.Wallet.Deposit(HouseUpgradeNumbers.CostToLevel2
                + HouseUpgradeNumbers.CostToLevel3 + HouseUpgradeNumbers.CostToLevel4);
            state.TryAddDecoration(Item("bed", house.Id, 0));

            for (var level = 2; level <= HouseUpgradeNumbers.MaxLevel; level++)
            {
                Assert.That(state.TryUpgradeHouse(house.Id), Is.True);
                Assert.That(state.TryAddDecoration(Item("blanket", house.Id, 1)), Is.False,
                    $"level {level} still holds one comfort item");
            }

            Assert.That(state.DecorationCountForHouse(house.Id), Is.EqualTo(1));
        }

        [Test]
        public void TryAddDecoration_LimitIsPerHouse_NotGlobal()
        {
            var state = GameState.CreateNew();
            var houses = state.Houses.Take(2).ToList();

            Assert.That(state.TryAddDecoration(Item("bed", houses[0].Id, 0)), Is.True);
            Assert.That(state.TryAddDecoration(Item("bed", houses[1].Id, 0)), Is.True);
        }

        [Test]
        public void TryAddDecoration_ForAnUnknownHouse_IsRejected()
        {
            var state = GameState.CreateNew();

            Assert.That(state.TryAddDecoration(new Decoration("bed", 9999, new GridPoint(0f, 0f))), Is.False);
        }

        [Test]
        public void LoadingASaveWithThreeComfortItems_KeepsTheEarliest_AndRefundsTheOthers()
        {
            var state = GameState.CreateNew();
            var house = state.Houses.First();
            var baseline = state.Wallet.Coins;
            state.AddDecoration(Item("blanket", house.Id, 0));
            state.AddDecoration(Item("bed", house.Id, 1));
            state.AddDecoration(Item("cushion", house.Id, 2));

            var loaded = SaveCodec.Load(SaveCodec.Save(state));

            var remaining = loaded.Decorations.Where(d => d.HouseId == house.Id).ToList();
            Assert.That(remaining.Select(d => d.ItemName), Is.EqualTo(new[] { "blanket" }));
            var refund = ItemCatalog.Get("bed").Cost.Value + ItemCatalog.Get("cushion").Cost.Value;
            Assert.That(loaded.Wallet.Coins, Is.EqualTo(baseline + refund));
        }

        [Test]
        public void LoadingASaveWithOneComfortItemPerHouse_ChangesNothing_AndRefundsNothing()
        {
            var state = GameState.CreateNew();
            var houses = state.Houses.Take(2).ToList();
            var baseline = state.Wallet.Coins;
            state.AddDecoration(Item("bed", houses[0].Id, 0));
            state.AddDecoration(Item("cushion", houses[1].Id, 0));

            var loaded = SaveCodec.Load(SaveCodec.Save(state));

            Assert.That(loaded.Decorations.Count, Is.EqualTo(2));
            Assert.That(loaded.Wallet.Coins, Is.EqualTo(baseline));
        }

        [Test]
        public void LoadingTwice_RefundsOnlyOnce()
        {
            var state = GameState.CreateNew();
            var house = state.Houses.First();
            state.AddDecoration(Item("bed", house.Id, 0));
            state.AddDecoration(Item("cushion", house.Id, 1));

            var once = SaveCodec.Load(SaveCodec.Save(state));
            var twice = SaveCodec.Load(SaveCodec.Save(once));

            Assert.That(twice.Wallet.Coins, Is.EqualTo(once.Wallet.Coins));
            Assert.That(twice.Decorations.Count, Is.EqualTo(1));
        }
    }
}
