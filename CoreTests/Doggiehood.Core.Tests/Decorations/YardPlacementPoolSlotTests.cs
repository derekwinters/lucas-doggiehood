using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Decorations
{
    /// <summary>#1115: <b>Invariant — a lot's reserved pool slot is never used by anything
    /// else, whether or not a pool has been delivered yet</b>
    /// (docs/specs/world/world.md#lot-layout). Yard decorations are placed clear of it,
    /// and an older save with one already inside it loads with that decoration moved to
    /// the nearest spot clear of it.</summary>
    public class YardPlacementPoolSlotTests
    {
        private const float Tolerance = 0.001f;
        private const int SeedsPerLot = 12;

        /// <summary>A house holds at most 4 decorations (capacity #59, older yards
        /// grandfathered); the grid indexes slots from 0.</summary>
        private const int SlotsPerHouse = 4;

        private static readonly int[] AllBases = Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count).ToArray();
        private static readonly LotSideStreet[] AllSides =
            { LotSideStreet.None, LotSideStreet.NegativeX, LotSideStreet.PositiveX };

        /// <summary>Every comfort item, plus a decoration with no model (the largest reserve).</summary>
        private static IEnumerable<string> ItemNames =>
            ComfortDecorations.ItemNames.Concat(new[] { "no-model-item" });

        private static LotRect PoolSlotIn(HouseSite site) => site.Frame.ToWorld(site.Layout.PoolSlot.Footprint);

        private static float Distance(GridPoint a, GridPoint b)
        {
            var dx = a.X - b.X;
            var dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        [Test]
        public void OnEveryBaseAndLotSeed_DecorationPlacement_NeverOverlapsTheReservedPoolSlot()
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var frame = LotFrame.For(lot, NeighborhoodLayout.Roads, HousePlacement.FrontFacing(lot));
                foreach (var kind in new[] { LotKind.Starter, LotKind.Zone, LotKind.CulDeSac })
                foreach (var baseId in AllBases)
                foreach (var side in AllSides)
                foreach (var seed in Enumerable.Range(0, SeedsPerLot))
                {
                    var site = HouseSite.Resolve(lot, frame, LotLayout.Compute(kind, frame.Envelope, baseId, side, seed));
                    var pool = PoolSlotIn(site);
                    foreach (var item in ItemNames)
                    foreach (var slot in Enumerable.Range(0, SlotsPerHouse))
                    {
                        var spot = YardPlacement.PositionFor(site, slot, item);
                        Assert.That(pool.DistanceTo(spot),
                            Is.GreaterThanOrEqualTo(PoolPlacement.DecorationFootprintRadiusFor(item) - Tolerance),
                            $"lot {lot.HouseId} {kind} base {baseId} {side} seed {seed} {item} slot {slot}");
                    }
                }
            }
        }

        [Test]
        public void ADeliveredDecoration_InTheGame_LandsClearOfItsLotsPoolSlot()
        {
            // The state-aware path delivery uses: the house's stored base on its real lot.
            var state = GameState.CreateNew();
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var pool = PoolSlotIn(HouseSite.For(lot, state));
                foreach (var item in ItemNames)
                foreach (var slot in Enumerable.Range(0, SlotsPerHouse))
                {
                    var spot = YardPlacement.PositionFor(state, lot.HouseId, slot, item);
                    Assert.That(pool.DistanceTo(spot),
                        Is.GreaterThanOrEqualTo(PoolPlacement.DecorationFootprintRadiusFor(item) - Tolerance),
                        $"lot {lot.HouseId} {item} slot {slot}");
                }
            }
        }

        [Test]
        public void ADecorationRequest_DeliveredToAZoneHouse_LandsClearOfThatLotsPoolSlot()
        {
            // Delivery reads the house's real lot from the game, not the starting layout.
            var state = Doggiehood.Core.Tests.World.FrontierTestWorld.WithFirstTileUnlocked(100_000);
            var lotId = Doggiehood.Core.Tests.World.FrontierTestWorld.FirstLotId;
            Assert.That(state.TryBuildHouse(lotId), Is.True, "precondition: the zone house builds");
            var dog = new Doggiehood.Core.Dogs.Dog("Pebble", Doggiehood.Core.Dogs.Breed.Beagle,
                Doggiehood.Core.Dogs.Personality.Brave, lotId, isPuppy: false);
            state.AddDog(dog);
            PatioTestSupport.GivePatio(state, lotId);
            var quest = state.Quests.GiveQuestTo(dog, Doggiehood.Core.Quests.QuestType.DecorationRequest, new Random(1));
            Assert.That(state.Quests.AcceptWithChoice(quest, quest.Options[0]), Is.True, "precondition: accepted");

            state.Quests.NotifyDogArrivedHome(quest);
            state.Quests.DeliverPackage(quest);

            var placed = state.Decorations.Single(d => d.HouseId == lotId);
            var pool = PoolSlotIn(HouseSite.For(state.GetHouseLot(lotId), state));
            Assert.That(pool.DistanceTo(placed.YardPosition),
                Is.GreaterThanOrEqualTo(PoolPlacement.DecorationFootprintRadiusFor(placed.ItemName) - Tolerance));
        }

        [Test]
        public void AnOldSave_WithADecorationInsideThePoolSlot_LoadsItAtTheNearestSpotClearOfTheSlot()
        {
            var state = GameState.CreateNew();
            var lot = NeighborhoodLayout.HouseLots.First();
            var pool = PoolSlotIn(HouseSite.For(lot, state));
            var inside = new GridPoint(pool.MinX + (pool.MaxX - pool.MinX) / 4f, pool.MinZ + (pool.MaxZ - pool.MinZ) / 3f);
            state.AddDecoration(new Decoration("bed", lot.HouseId, inside));

            // #967: on a real load a comfort item first moves onto its patio, so the #1115
            // step is exercised on its own here.
            state.MoveDecorationsOutOfPoolSlots();
            var loaded = state;

            var moved = loaded.Decorations.Single(d => d.HouseId == lot.HouseId).YardPosition;
            var radius = PoolPlacement.DecorationFootprintRadiusFor("bed");
            Assert.That(pool.DistanceTo(moved), Is.EqualTo(radius).Within(Tolerance), "just clear of the slot");

            // Nearest: out through the slot's nearest edge, by that edge's depth plus the radius.
            var nearestEdge = new[]
            {
                inside.X - pool.MinX, pool.MaxX - inside.X, inside.Z - pool.MinZ, pool.MaxZ - inside.Z,
            }.Min();
            Assert.That(Distance(inside, moved), Is.EqualTo(nearestEdge + radius).Within(Tolerance));
        }

        [Test]
        public void AnOldSave_WithADecorationJustOverlappingThePoolSlotsEdge_LoadsItPushedStraightOut()
        {
            var state = GameState.CreateNew();
            var lot = NeighborhoodLayout.HouseLots.First();
            var pool = PoolSlotIn(HouseSite.For(lot, state));
            var radius = PoolPlacement.DecorationFootprintRadiusFor("bed");
            var midZ = (pool.MinZ + pool.MaxZ) / 2f;
            var overlapping = new GridPoint(pool.MaxX + radius / 2f, midZ);
            state.AddDecoration(new Decoration("bed", lot.HouseId, overlapping));

            // #967: the #1115 step on its own (a real load first moves comfort items to the patio).
            state.MoveDecorationsOutOfPoolSlots();
            var loaded = state;

            var moved = loaded.Decorations.Single(d => d.HouseId == lot.HouseId).YardPosition;
            Assert.That(moved.X, Is.EqualTo(pool.MaxX + radius).Within(Tolerance));
            Assert.That(moved.Z, Is.EqualTo(midZ).Within(Tolerance));
        }

        [Test]
        public void AnOldSave_WithADecorationWhereTheDrawnPoolNowStands_LoadsItClearOfThePoolsWholeFootprint()
        {
            // #926: pool slots may move once with the real footprint; a saved decoration that
            // ends up under the drawn pool (at its pivot, or just inside its steps' end) is
            // still moved out by the #1115 migration, clear of the model's whole footprint.
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var state = GameState.CreateNew();
                var pose = HouseSite.For(lot, state).PoolPose;
                var stepsEnd = new GridPoint(
                    pose.Position.X + pose.StepsDirection.X * (PoolModels.For(pose.Shape).StepsReach - Tolerance * 10f),
                    pose.Position.Z + pose.StepsDirection.Z * (PoolModels.For(pose.Shape).StepsReach - Tolerance * 10f));
                state.AddDecoration(new Decoration("bed", lot.HouseId, pose.Position));
                state.AddDecoration(new Decoration("cushion", lot.HouseId, stepsEnd));

                var loaded = SaveCodec.Load(SaveCodec.Save(state));

                foreach (var decoration in loaded.Decorations.Where(d => d.HouseId == lot.HouseId))
                {
                    Assert.That(pose.Footprint.DistanceTo(decoration.YardPosition),
                        Is.GreaterThanOrEqualTo(PoolPlacement.DecorationFootprintRadiusFor(decoration.ItemName) - Tolerance),
                        $"lot {lot.HouseId}: the {decoration.ItemName} is clear of the drawn pool");
                }
            }
        }

        [Test]
        public void AnOldSave_WithADecorationClearOfThePoolSlot_LoadsItWhereItWas()
        {
            var state = GameState.CreateNew();
            var lot = NeighborhoodLayout.HouseLots.First();
            var spot = YardPlacement.PositionFor(state, lot.HouseId, 0, "bed");
            state.AddDecoration(new Decoration("bed", lot.HouseId, spot));

            // #967: the #1115 step on its own (a real load first moves comfort items to the patio).
            state.MoveDecorationsOutOfPoolSlots();
            var loaded = state;

            var kept = loaded.Decorations.Single(d => d.HouseId == lot.HouseId).YardPosition;
            Assert.That(kept.X, Is.EqualTo(spot.X).Within(Tolerance));
            Assert.That(kept.Z, Is.EqualTo(spot.Z).Within(Tolerance));
        }
    }
}
