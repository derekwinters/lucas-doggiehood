using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Economy;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #929: a delivered toy, ball or chew bone stands in its kind's own toy
    /// slot in the back yard (docs/specs/world/world.md#delivered-toys), one per
    /// owned item, derived from the saved placed items on every build, and only
    /// once its parcel's beat at the front door has ended.
    /// </summary>
    public class ToyPlacementTests
    {
        private const float Tolerance = 0.001f;
        private const string ChewBone = ItemCatalog.ChewBoneItemName;
        private static readonly string[] AllToys = { ItemCatalog.ToyItemName, ItemCatalog.BallItemName, ChewBone };

        private static GameState WithAllToysAndAPool(int houseId)
        {
            var state = GameState.CreateNew();
            var owner = state.Dogs.First(d => d.HouseId == houseId).Name;
            foreach (var toy in AllToys)
            {
                state.AddPlacedItem(houseId, toy, owner);
            }

            state.AddPlacedItem(houseId, ItemCatalog.PoolItemName, owner);
            return state;
        }

        private static float Distance(GridPoint a, GridPoint b) =>
            (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

        private static bool CircleOverlapsRect(GridPoint centre, float radius, LotRect rect)
        {
            var dx = Math.Max(rect.MinX - centre.X, Math.Max(0f, centre.X - rect.MaxX));
            var dz = Math.Max(rect.MinZ - centre.Z, Math.Max(0f, centre.Z - rect.MaxZ));
            return dx * dx + dz * dz < radius * radius - Tolerance;
        }

        [Test]
        public void EachToyKind_HasItsOwnFixedSlot_InCatalogOrder()
        {
            Assert.That(ToyPlacement.SlotIndexFor(ItemCatalog.ToyItemName), Is.EqualTo(0));
            Assert.That(ToyPlacement.SlotIndexFor(ItemCatalog.BallItemName), Is.EqualTo(1));
            Assert.That(ToyPlacement.SlotIndexFor(ChewBone), Is.EqualTo(2));
            Assert.That(ToyPlacement.SlotIndexFor(ItemCatalog.PoolItemName), Is.Null);
            Assert.That(ToyPlacement.SlotIndexFor(ItemCatalog.FenceItemName), Is.Null);
        }

        [Test]
        public void EveryToyKind_FitsInsideTheLotsReservedToySlots()
        {
            var toyKinds = ItemCatalog.Items.Where(i => i.Category == ItemCategory.Toy).ToList();
            Assert.That(toyKinds.Count, Is.LessThanOrEqualTo(LotLayout.ToySlotCount));
        }

        [Test]
        public void AHouseWithNoToys_ShowsNone()
        {
            var state = GameState.CreateNew();
            state.AddPlacedItem(1, ItemCatalog.PoolItemName, "Zeus");
            Assert.That(ToyPlacement.ToysFor(state.GetHouseLot(1), state), Is.Empty);
        }

        [Test]
        public void OneToyPerOwnedItem_EachAtItsKindsSlot_WithItsOwner()
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var state = WithAllToysAndAPool(lot.HouseId);
                var site = HouseSite.For(lot, state);
                var toys = ToyPlacement.ToysFor(lot, state);

                Assert.That(toys.Select(t => t.ItemName), Is.EquivalentTo(AllToys), "house " + lot.HouseId);
                foreach (var toy in toys)
                {
                    var slot = site.ToySlots[ToyPlacement.SlotIndexFor(toy.ItemName).Value];
                    Assert.That(Distance(toy.Position, slot), Is.LessThan(Tolerance), toy.ItemName);
                    Assert.That(toy.OwnerDogName, Is.EqualTo(state.Dogs.First(d => d.HouseId == lot.HouseId).Name));
                    Assert.That(toy.YawDegrees, Is.EqualTo(site.YawDegrees).Within(Tolerance));
                }
            }
        }

        [Test]
        public void AToy_IsInItsOwnBackYard_ClearOfTheHouseThePoolAndEveryOtherToy()
        {
            var radius = LotLayout.ToySlotDiameter / 2f;
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var state = WithAllToysAndAPool(lot.HouseId);
                var site = HouseSite.For(lot, state);
                var toys = ToyPlacement.ToysFor(lot, state);
                foreach (var toy in toys)
                {
                    var p = toy.Position;
                    Assert.That(p.X - radius, Is.GreaterThanOrEqualTo(site.BackYard.MinX - Tolerance), toy.ItemName);
                    Assert.That(p.X + radius, Is.LessThanOrEqualTo(site.BackYard.MaxX + Tolerance), toy.ItemName);
                    Assert.That(p.Z - radius, Is.GreaterThanOrEqualTo(site.BackYard.MinZ - Tolerance), toy.ItemName);
                    Assert.That(p.Z + radius, Is.LessThanOrEqualTo(site.BackYard.MaxZ + Tolerance), toy.ItemName);
                    foreach (var part in site.Level4Parts)
                    {
                        Assert.That(CircleOverlapsRect(p, radius, part), Is.False, toy.ItemName + " on the house");
                    }

                    Assert.That(CircleOverlapsRect(p, radius, site.PoolPose.Footprint), Is.False,
                        toy.ItemName + " in the pool");
                    foreach (var tree in site.BackTrees)
                    {
                        Assert.That(Distance(p, tree.Position), Is.GreaterThan(radius), toy.ItemName + " under a tree");
                    }

                    foreach (var other in toys.Where(o => o.ItemName != toy.ItemName))
                    {
                        Assert.That(Distance(p, other.Position), Is.GreaterThanOrEqualTo(2f * radius - Tolerance));
                    }
                }
            }
        }

        [Test]
        public void ToysAreDerivedFromTheSavedItemsOnEveryBuild_AndLandInTheSameSpots()
        {
            var lot = NeighborhoodLayout.HouseLots.First();
            var state = WithAllToysAndAPool(lot.HouseId);
            var before = ToyPlacement.ToysFor(lot, state);

            var loaded = SaveCodec.Load(SaveCodec.Save(state));
            var after = ToyPlacement.ToysFor(loaded.GetHouseLot(lot.HouseId), loaded);

            Assert.That(after.Count, Is.EqualTo(before.Count));
            for (var i = 0; i < before.Count; i++)
            {
                Assert.That(after[i].ItemName, Is.EqualTo(before[i].ItemName));
                Assert.That(after[i].OwnerDogName, Is.EqualTo(before[i].OwnerDogName));
                Assert.That(Distance(after[i].Position, before[i].Position), Is.LessThan(Tolerance));
            }
        }

        [Test]
        public void SavingToys_AddsNoSaveLineBeyondThePlacedItems()
        {
            var lot = NeighborhoodLayout.HouseLots.First();
            var bare = GameState.CreateNew();
            var withToys = WithAllToysAndAPool(lot.HouseId);
            var extra = SaveCodec.Save(withToys).Split('\n').Except(SaveCodec.Save(bare).Split('\n')).ToList();
            Assert.That(extra.All(line => line.StartsWith("placed=", StringComparison.Ordinal)), Is.True,
                string.Join(" / ", extra));
        }

        [Test]
        public void RemovingOneToy_NeverMovesAnother()
        {
            var lot = NeighborhoodLayout.HouseLots.First();
            var all = WithAllToysAndAPool(lot.HouseId);
            var withoutToy = GameState.CreateNew();
            withoutToy.AddPlacedItem(lot.HouseId, ItemCatalog.BallItemName, "Zeus");
            withoutToy.AddPlacedItem(lot.HouseId, ChewBone, "Zeus");

            var full = ToyPlacement.ToysFor(lot, all);
            foreach (var toy in ToyPlacement.ToysFor(lot, withoutToy))
            {
                var same = full.Single(t => t.ItemName == toy.ItemName);
                Assert.That(Distance(toy.Position, same.Position), Is.LessThan(Tolerance), toy.ItemName);
            }
        }

        [Test]
        public void ADeliveredToy_AppearsOnlyAfterItsParcelsBeatEnds()
        {
            var lot = NeighborhoodLayout.HouseLots.First();
            var state = GameState.CreateNew();
            var arrivals = new ToyArrivals();
            state.AddPlacedItem(lot.HouseId, ItemCatalog.BallItemName, "Zeus");
            arrivals.Begin(lot.HouseId, ItemCatalog.BallItemName);

            Assert.That(ToyPlacement.ToysFor(lot, state, arrivals), Is.Empty, "the parcel is still at the door");

            var almost = DeliveredPackageLifetime.VisibleSeconds - 0.1f;
            Assert.That(arrivals.Advance(almost), Is.False);
            Assert.That(ToyPlacement.ToysFor(lot, state, arrivals), Is.Empty);

            Assert.That(arrivals.Advance(0.2f), Is.True, "the beat ended this step");
            Assert.That(ToyPlacement.ToysFor(lot, state, arrivals).Select(t => t.ItemName),
                Is.EqualTo(new[] { ItemCatalog.BallItemName }));
            Assert.That(arrivals.Advance(1f), Is.False, "nothing left waiting");
        }

        [Test]
        public void ABeatOnOneHouse_DoesNotHideAnotherHousesToy()
        {
            var state = GameState.CreateNew();
            var arrivals = new ToyArrivals();
            state.AddPlacedItem(1, ItemCatalog.BallItemName, "Zeus");
            state.AddPlacedItem(2, ItemCatalog.BallItemName, "Bailey");
            arrivals.Begin(2, ItemCatalog.BallItemName);

            Assert.That(ToyPlacement.ToysFor(state.GetHouseLot(1), state, arrivals).Count, Is.EqualTo(1));
            Assert.That(ToyPlacement.ToysFor(state.GetHouseLot(2), state, arrivals), Is.Empty);
        }
    }
}
