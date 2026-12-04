using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.Quests;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Decorations
{
    /// <summary>
    /// #967: a delivered comfort item goes on its own house's patio, in the corner
    /// next to the house, at its own size and turned with the house, and it never
    /// lands inside the drawn house (the old side-of-house slot did, on starter
    /// houses 3 and 4).
    /// </summary>
    public class PatioComfortPlacementTests
    {
        private const float Tolerance = 0.001f;

        private static bool Inside(LotRect outer, LotRect inner) =>
            inner.MinX >= outer.MinX - Tolerance && inner.MaxX <= outer.MaxX + Tolerance
            && inner.MinZ >= outer.MinZ - Tolerance && inner.MaxZ <= outer.MaxZ + Tolerance;

        private static bool Overlaps(LotRect a, LotRect b) =>
            a.MinX < b.MaxX - Tolerance && b.MinX < a.MaxX - Tolerance
            && a.MinZ < b.MaxZ - Tolerance && b.MinZ < a.MaxZ - Tolerance;

        /// <summary>Every base on the starting lots and on the first unlocked tile's lots, each
        /// at its real facing, as a starter (never mirrored) and as a zone lot, mirrored and
        /// not (#980).</summary>
        private static IEnumerable<HouseSite> EverySite()
        {
            var state = Doggiehood.Core.Tests.World.FrontierTestWorld.WithFirstTileUnlocked();
            var tileType = state.Map.GetTileAt(Doggiehood.Core.Tests.World.FrontierTestWorld.FirstTile);
            var lots = NeighborhoodLayout.HouseLots
                .Select(lot => (lot, roads: NeighborhoodLayout.Roads, facing: HousePlacement.FrontFacing(lot)))
                .Concat(Doggiehood.Core.Tests.World.FrontierTestWorld.FirstTileLots()
                    .Select(lot => (lot, roads: LotBounds.RoadsFor(lot, tileType),
                        facing: HousePlacement.PredeterminedFrontFacing(lot, state.WalkNetwork))));
            foreach (var (lot, roads, facing) in lots)
            foreach (var (kind, mirrored) in new[] { (LotKind.Starter, false), (LotKind.Zone, false), (LotKind.Zone, true) })
            foreach (var baseId in Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count))
            {
                yield return HouseSite.Resolve(lot, baseId, mirrored, kind, roads, facing);
            }
        }


        /// <summary><b>Invariant — a comfort item is only ever placed on its own house's
        /// patio</b>, and it never overlaps the house or its pieces, in the world, on every
        /// base, facing and mirror state.</summary>
        [Test]
        public void InTheWorld_EveryComfortItem_LiesOnItsPatio_NeverInsideTheHouseOrItsPieces()
        {
            var failures = new List<string>();
            foreach (var site in EverySite())
            foreach (var model in ComfortItemModels.All)
            {
                var footprint = site.ComfortFootprintFor(model.ItemName);
                var at = $"house {site.Lot.HouseId} base {site.BaseId} facing {site.Frame.Facing} mirrored {site.Mirrored} {model.ItemName}";
                if (!Inside(site.Level4Parts[3], footprint)) failures.Add(at + " leaves the patio");
                for (var part = 0; part < 3; part++)
                {
                    if (Overlaps(site.Level4Parts[part], footprint)) failures.Add($"{at} overlaps house part {part}");
                }

                var centre = site.ComfortSpotFor(model.ItemName);
                Assert.AreEqual(footprint.Center.X, centre.X, Tolerance, at);
                Assert.AreEqual(footprint.Center.Z, centre.Z, Tolerance, at);
            }

            Assert.IsEmpty(failures, string.Join("; ", failures.Take(10)));
        }

        /// <summary>The item is turned with its house: its yaw is the house's, and its long
        /// side runs across the lot (the frame's Right), whichever way the lot faces.</summary>
        [Test]
        public void EveryComfortItem_IsTurnedWithItsHouse()
        {
            foreach (var site in EverySite())
            foreach (var model in ComfortItemModels.All)
            {
                Assert.AreEqual(site.YawDegrees, site.ComfortYawDegrees, Tolerance);
                var footprint = site.ComfortFootprintFor(model.ItemName);
                var across = Math.Abs(site.Frame.Right.X) > Math.Abs(site.Frame.Right.Z)
                    ? footprint.Width : footprint.Depth;
                Assert.AreEqual(model.FootprintX, across, Tolerance, $"base {site.BaseId} facing {site.Frame.Facing}");
            }
        }

        [Test]
        public void ADeliveredComfortItem_IsPlacedAtItsHousesPatioSpot_OnEveryStarterHouse()
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            foreach (var itemName in ComfortDecorations.ItemNames)
            {
                var state = GameState.CreateNew();
                state.Wallet.Deposit(1000);
                var dog = state.Dogs.FirstOrDefault(d => d.HouseId == lot.HouseId);
                if (dog == null) continue;
                PatioTestSupport.GivePatio(state, dog.HouseId);
                var quest = state.Quests.GiveQuestTo(dog, QuestType.DecorationRequest, new Random(1));
                Assert.That(state.Quests.AcceptWithChoice(quest, itemName), Is.True);
                state.Quests.NotifyDogArrivedHome(quest);
                state.Quests.DeliverPackage(quest);

                var placed = state.Decorations.Single();
                var site = HouseSite.For(state.GetHouseLot(dog.HouseId), state);
                var spot = site.ComfortSpotFor(itemName);
                var at = $"house {lot.HouseId} {itemName}";
                Assert.AreEqual(spot.X, placed.YardPosition.X, Tolerance, at);
                Assert.AreEqual(spot.Z, placed.YardPosition.Z, Tolerance, at);
                Assert.IsFalse(Overlaps(site.DrawnOutline, site.ComfortFootprintFor(itemName)),
                    at + ": never inside the drawn house");
            }
        }

        [Test]
        public void TheComfortApproaches_InTheWorld_AreTheLayoutsApproachesThroughTheLotFrame()
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var site = HouseSite.For(lot);
                Assert.AreEqual(site.Layout.ComfortApproaches.Count, site.ComfortApproaches.Count);
                for (var i = 0; i < site.ComfortApproaches.Count; i++)
                {
                    var expected = site.Frame.ToWorld(site.Layout.ComfortApproaches[i].X, site.Layout.ComfortApproaches[i].Z);
                    Assert.AreEqual(expected.X, site.ComfortApproaches[i].X, Tolerance);
                    Assert.AreEqual(expected.Z, site.ComfortApproaches[i].Z, Tolerance);
                }
            }
        }
    }
}
