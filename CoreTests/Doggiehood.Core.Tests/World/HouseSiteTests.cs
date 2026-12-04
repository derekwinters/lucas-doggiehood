using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#1111: every house stands at its Blender placement on its real lot,
    /// and everything around it comes from its <see cref="LotLayout"/>, clear of its
    /// level-4 outline (docs/specs/world/house-design.md#placement-on-the-lot).</summary>
    public class HouseSiteTests
    {
        private const float Tolerance = 0.001f;
        private static readonly TileCoordinate Origin = new TileCoordinate(0, 0);
        private static readonly int[] AllBases = Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count).ToArray();

        private static IEnumerable<TileType> LottedTypes => TileLotCatalog.Types;

        private static IEnumerable<HouseSite> StartingSites() => NeighborhoodLayout.HouseLots.Select(HouseSite.For);

        private static TileCoordinate PlacementFor(TileType type) =>
            Origin.Neighbor(TileCatalog.Get(type).RoadEdges.First().Opposite());

        private static GameState WithTileUnlocked(TileCoordinate coordinate, TileType type)
        {
            var state = GameState.CreateNew();
            state.RestoreUnlockedTile(coordinate, type);
            return state;
        }

        /// <summary>Where a Blender model-local ground point lands when Unity draws the base at
        /// <see cref="HouseSite.Position"/>, turned by <see cref="HouseSite.YawDegrees"/>
        /// (clockwise from above) and flipped on X when mirrored.</summary>
        private static GridPoint DrawnAt(HouseSite site, float blenderX, float blenderY)
        {
            var local = BlenderModelAxes.BlenderToModelLocal(new HouseAttachPoint(blenderX, blenderY));
            var lx = site.Mirrored ? -local.X : local.X;
            var radians = site.YawDegrees * Math.PI / 180.0;
            var cos = (float)Math.Cos(radians);
            var sin = (float)Math.Sin(radians);
            return new GridPoint(
                site.Position.X + lx * cos + local.Z * sin,
                site.Position.Z - lx * sin + local.Z * cos);
        }

        private static bool CircleOverlaps(LotRect rect, GridPoint centre, float radius) => rect.DistanceTo(centre) < radius;

        [Test]
        public void TheBaseDrawnAtThePositionAndYaw_LandsOnItsLotSpacePlacement_MirroredOrNot()
        {
            // The yaw and the Blender axis convention, pinned together: the base's
            // front-left and back-right footprint corners land where lot space says.
            foreach (var lot in NeighborhoodLayout.HouseLots)
            foreach (var baseId in AllBases)
            foreach (var side in new[] { false, true })
            {
                var frame = LotFrame.For(lot, NeighborhoodLayout.Roads, HousePlacement.FrontFacing(lot));
                var site = HouseSite.Resolve(lot, frame, LotLayout.Compute(LotKind.Zone, frame.Envelope, baseId, side, 0));
                var rect = HousePieces.BaseFootprint(baseId);
                var sign = site.Mirrored ? -1f : 1f;
                foreach (var (x, y) in new[] { (rect.MinX, rect.MinY), (rect.MaxX, rect.MaxY) })
                {
                    var drawn = DrawnAt(site, x, y);
                    var expected = frame.ToWorld(
                        site.Layout.Placement.PivotAcross + sign * x, site.Layout.Placement.PivotDepth + y);
                    Assert.That(drawn.X, Is.EqualTo(expected.X).Within(Tolerance), $"lot {lot.HouseId} base {baseId} {side}");
                    Assert.That(drawn.Z, Is.EqualTo(expected.Z).Within(Tolerance), $"lot {lot.HouseId} base {baseId} {side}");
                }
            }
        }

        [Test]
        public void AHouse_FacesItsStreet_WithTheBlenderYaw_NoKenneyOffset()
        {
            foreach (var site in StartingSites())
            {
                Assert.That(site.YawDegrees,
                    Is.EqualTo(HousePlacement.ModelYawDegrees(site.Frame.Facing, BlenderModelAxes.YawOffsetDegrees)).Within(Tolerance));
            }
        }

        [Test]
        public void AStartingHouse_IsDrawnFromItsStoredStarterBase()
        {
            foreach (var site in StartingSites())
            {
                Assert.That(site.BaseId, Is.EqualTo(HouseDesignAssignment.For(site.Lot.HouseId).BaseId));
                Assert.That(site.Mirrored, Is.False, "a starter house is never mirrored (#1034)");
            }
        }

        [Test]
        public void TheSite_ReadsTheHousesStoredBase_NotTheRoll()
        {
            // A migrated zone house keeps base = its old ladder (#779), which the roll can't reproduce.
            var state = FrontierTestWorld.WithFirstTileUnlocked(HouseBuildNumbers.Cost(0));
            var lot = state.LotsForUnlockedTile(FrontierTestWorld.FirstTile)[0];
            Assert.That(state.TryBuildHouse(lot.HouseId), Is.True);
            var rolled = HouseDesignAssignment.For(lot.HouseId).BaseId;
            var stored = rolled == HouseBases.Count ? HouseBases.FirstBaseId : rolled + 1;
            state.RestoreHouseDesign(lot.HouseId, stored, HouseBases.FirstSchemeId);

            Assert.That(HouseSite.For(lot, state).BaseId, Is.EqualTo(stored));
        }

        [Test]
        public void ForHouse_DrawsTheGivenHousesBase_OnItsLotInTheState()
        {
            // The debug fill hands the world a detached house that is not in the state:
            // its site is that house's base on the lot as the state frames it.
            var state = FrontierTestWorld.WithFirstTileUnlocked(HouseBuildNumbers.Cost(0));
            var lot = state.LotsForUnlockedTile(FrontierTestWorld.FirstTile)[0];
            var rolled = HouseDesignAssignment.For(lot.HouseId).BaseId;
            var other = rolled == HouseBases.Count ? HouseBases.FirstBaseId : rolled + 1;
            var detached = new House(lot.HouseId, lot.Quadrant, isVacant: false, baseId: other);

            var site = HouseSite.ForHouse(detached, lot, state);
            var expected = HouseSite.Resolve(lot, other, detached.Mirrored, state.LotKindForHouse(lot.HouseId),
                LotBounds.RoadsFor(lot, state.Map.GetTileAt(FrontierTestWorld.FirstTile)),
                HousePlacement.PredeterminedFrontFacing(lot, state.WalkNetwork));

            Assert.That(site.BaseId, Is.EqualTo(other));
            Assert.That(site.Position, Is.EqualTo(expected.Position));
            Assert.That(site.YawDegrees, Is.EqualTo(expected.YawDegrees));
        }

        [Test]
        public void ForHouse_OnTheStartingLayout_IsThatLotsSite_WithTheHousesOwnBase()
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var rolled = HouseDesignAssignment.For(lot.HouseId).BaseId;
                var other = rolled == HouseBases.Count ? HouseBases.FirstBaseId : rolled + 1;
                var house = new House(lot.HouseId, lot.Quadrant, baseId: other);

                var site = HouseSite.ForHouse(house, lot);
                var expected = HouseSite.Resolve(lot, other, false, LotKind.Starter, NeighborhoodLayout.Roads,
                    HousePlacement.FrontFacing(lot));
                Assert.That(site.BaseId, Is.EqualTo(other), $"lot {lot.HouseId}");
                Assert.That(site.Position, Is.EqualTo(expected.Position), $"lot {lot.HouseId}");
                Assert.That(HouseSite.ForHouse(new House(lot.HouseId, lot.Quadrant, baseId: rolled), lot).Position,
                    Is.EqualTo(HouseSite.For(lot).Position), $"lot {lot.HouseId}: its own base is its site");
            }
        }

        [Test]
        public void TheDoorsModelLocalPoint_DrawnAtTheSitesTransform_IsTheSitesFrontDoor()
        {
            // What the editor door gizmo reads off the drawn model: the base's door in
            // its imported model-local frame, carried by the model's yaw and mirror.
            var state = FrontierTestWorld.WithFirstTileUnlocked(HouseBuildNumbers.Cost(0));
            var sites = StartingSites().Concat(state.LotsForUnlockedTile(FrontierTestWorld.FirstTile)
                .Select(l => HouseSite.For(l, state)));
            foreach (var site in sites)
            {
                var local = HouseSite.FrontDoorModelLocal(site.BaseId);
                var x = site.Mirrored ? -local.X : local.X;
                var yaw = site.YawDegrees * Math.PI / 180.0;
                var worldX = site.Position.X + (float)(x * Math.Cos(yaw) + local.Z * Math.Sin(yaw));
                var worldZ = site.Position.Z + (float)(-x * Math.Sin(yaw) + local.Z * Math.Cos(yaw));
                Assert.That(worldX, Is.EqualTo(site.FrontDoor.X).Within(Tolerance), $"lot {site.Lot.HouseId}");
                Assert.That(worldZ, Is.EqualTo(site.FrontDoor.Z).Within(Tolerance), $"lot {site.Lot.HouseId}");
            }
        }

        [Test]
        public void AHouse_SitsOneMetreFromItsGarageSideFence_InTheWorld()
        {
            foreach (var site in StartingSites())
            {
                var half = site.Frame.Envelope.Width / 2f;
                var garageSide = site.Mirrored ? -half : half;
                var fence = site.Frame.ToWorld(garageSide, site.Frame.Envelope.FrontDepth);
                var level4 = site.Level4Bounds;
                var gap = site.Frame.Right.X != 0f
                    ? Math.Min(Math.Abs(level4.MinX - fence.X), Math.Abs(level4.MaxX - fence.X))
                    : Math.Min(Math.Abs(level4.MinZ - fence.Z), Math.Abs(level4.MaxZ - fence.Z));
                Assert.That(gap, Is.EqualTo(HouseLotPlacement.GarageSideFenceClearance).Within(Tolerance), $"lot {site.Lot.HouseId}");
            }
        }

        [Test]
        public void TheFrontDoor_IsOnTheDoorsLine_AtTheFrontMostStep()
        {
            foreach (var site in StartingSites())
            {
                var p = site.Layout.Placement;
                var expected = site.Frame.ToWorld(
                    p.PivotAcross + HousePieces.FrontDoorX(site.BaseId, site.Mirrored),
                    p.PivotDepth + HousePieces.BaseFootprint(site.BaseId).MinY);
                Assert.That(site.FrontDoor.X, Is.EqualTo(expected.X).Within(Tolerance));
                Assert.That(site.FrontDoor.Z, Is.EqualTo(expected.Z).Within(Tolerance));
            }
        }

        [Test]
        public void TheDrawnOutline_IsTheBasesFinishedBounds()
        {
            foreach (var site in StartingSites())
            {
                var expected = site.Frame.ToWorld(site.Layout.Placement.ToLot(HousePieces.BaseFootprint(site.BaseId, site.Mirrored)));
                Assert.That(site.DrawnOutline, Is.EqualTo(expected));
                Assert.That(site.Level4Parts.Count, Is.EqualTo(4), "base, garage, deck and patio");
                Assert.That(site.Level4Parts[0], Is.EqualTo(expected));
            }
        }

        [Test]
        public void TreesPoolAndBackDoor_ComeFromTheLayout_AndStayClearOfTheLevel4Outline()
        {
            foreach (var site in StartingSites())
            {
                Assert.That(site.Trees.Count, Is.EqualTo(site.Layout.Trees.Count));
                for (var i = 0; i < site.Trees.Count; i++)
                {
                    var t = site.Layout.Trees[i];
                    var expected = site.Frame.ToWorld(t.X, t.Y);
                    Assert.That(site.Trees[i].Position.X, Is.EqualTo(expected.X).Within(Tolerance));
                    Assert.That(site.Trees[i].Position.Z, Is.EqualTo(expected.Z).Within(Tolerance));
                    Assert.That(site.Trees[i].Kind, Is.EqualTo(t.Kind));
                    Assert.That(site.Trees[i].Scale, Is.EqualTo(t.Scale));
                    foreach (var part in site.Level4Parts)
                    {
                        Assert.That(CircleOverlaps(part, site.Trees[i].Position, YardLandscaping.TreeFootprintRadius), Is.False,
                            $"lot {site.Lot.HouseId}: tree {i} clear of the house");
                    }
                }

                // #926: the pool model stands at its pivot, off the slot's centre by the steps' overhang.
                var pool = site.Frame.ToWorld(site.Layout.PoolSlot.Pivot.X, site.Layout.PoolSlot.Pivot.Z);
                Assert.That(site.PoolPosition.X, Is.EqualTo(pool.X).Within(Tolerance));
                Assert.That(site.PoolPosition.Z, Is.EqualTo(pool.Z).Within(Tolerance));

                foreach (var part in site.Level4Parts)
                {
                    Assert.That(part.DistanceTo(site.BackDoorSpot), Is.GreaterThanOrEqualTo(YardPath.CellClearance),
                        $"lot {site.Lot.HouseId}: the back-door spot is clear of the level-4 house");
                }
            }
        }

        [Test]
        public void ThePoolModel_StandsInItsSlotInTheWorld_TurnedSoItsStepsFaceTheWayTheSlotSays()
        {
            // Invariant (#926): the drawn pool stays inside its reserved slot. The model's
            // footprint, from its pivot and its yaw, is the slot's footprint in the world.
            foreach (var site in StartingSites())
            {
                var pose = site.PoolPose;
                var slot = site.Layout.PoolSlot;
                var model = PoolModels.For(slot.Shape);
                Assert.That(pose.Shape, Is.EqualTo(slot.Shape));
                Assert.That(pose.Position, Is.EqualTo(site.PoolPosition));
                Assert.That(pose.Footprint, Is.EqualTo(site.Frame.ToWorld(slot.Footprint)));

                // The model's front (its steps, model-local +Z) points the way the yaw turns +Z.
                var yaw = pose.YawDegrees * Math.PI / 180.0;
                var front = new GridPoint((float)Math.Sin(yaw), (float)Math.Cos(yaw));
                Assert.That(front.X, Is.EqualTo(pose.StepsDirection.X).Within(Tolerance), $"lot {site.Lot.HouseId}");
                Assert.That(front.Z, Is.EqualTo(pose.StepsDirection.Z).Within(Tolerance), $"lot {site.Lot.HouseId}");

                var across = new GridPoint(-front.Z, front.X);
                var xs = new List<float>();
                var zs = new List<float>();
                foreach (var along in new[] { model.StepsReach, -model.BackReach })
                foreach (var side in new[] { model.FootprintWidth / 2f, -model.FootprintWidth / 2f })
                {
                    xs.Add(pose.Position.X + front.X * along + across.X * side);
                    zs.Add(pose.Position.Z + front.Z * along + across.Z * side);
                }

                Assert.That(xs.Min(), Is.EqualTo(pose.Footprint.MinX).Within(Tolerance), $"lot {site.Lot.HouseId}");
                Assert.That(xs.Max(), Is.EqualTo(pose.Footprint.MaxX).Within(Tolerance), $"lot {site.Lot.HouseId}");
                Assert.That(zs.Min(), Is.EqualTo(pose.Footprint.MinZ).Within(Tolerance), $"lot {site.Lot.HouseId}");
                Assert.That(zs.Max(), Is.EqualTo(pose.Footprint.MaxZ).Within(Tolerance), $"lot {site.Lot.HouseId}");

                if (Math.Abs(slot.YawDegrees) < 1f)
                {
                    Assert.That(pose.YawDegrees, Is.EqualTo(site.YawDegrees).Within(Tolerance),
                        $"lot {site.Lot.HouseId}: at slot yaw 0 the pool is turned with its lot, like the house");
                }
            }
        }

        [Test]
        public void TheBackDoorSpot_IsOnTheBackDoorsLine_BehindTheDeck_ClearOfTheHouseAndThePoolSlot()
        {
            foreach (var kind in new[] { LotKind.Starter, LotKind.Zone, LotKind.CulDeSac })
            foreach (var baseId in AllBases)
            foreach (var side in new[] { false, true })
            foreach (var seed in Enumerable.Range(0, 6))
            {
                var layout = LotLayout.Compute(kind, baseId, side, seed);
                var back = HousePieces.AttachPoint(baseId, HouseAttachKind.Back, layout.Mirrored);
                var deck = layout.Placement.ToLot(HousePieces.Get(baseId, HousePieceType.Deck, layout.Mirrored).Footprint);
                Assert.That(layout.BackDoorSpot.X, Is.EqualTo(layout.Placement.PivotAcross + back.X).Within(Tolerance));
                Assert.That(layout.BackDoorSpot.Z, Is.EqualTo(deck.MaxY + YardPath.BackDoorSetback).Within(Tolerance));

                // Clear of the level-4 house, the pool slot, the comfort spot, the toy slots and the
                // front paths. #1116: the spot is itself reserved, so it skips its own entry.
                var spot = LotShape.Circle(layout.BackDoorSpot.X, layout.BackDoorSpot.Z, YardPath.DogClearance);
                var mustClear = layout.Reservations.Where(r =>
                    r.Kind != LotReservationKind.FenceLine && r.Kind != LotReservationKind.BackDoorSpot);
                foreach (var r in mustClear)
                {
                    Assert.That(r.Shape.Overlaps(spot), Is.False, $"{kind} base {baseId} {side} seed {seed}: {r.Kind}");
                }
            }
        }

        [TestCaseSource(nameof(LottedTypes))]
        public void EveryBaseOnEveryLotOfEveryLottedTile_FitsItsRealLot(TileType type)
        {
            var coordinate = PlacementFor(type);
            var state = WithTileUnlocked(coordinate, type);
            var roads = LotBounds.RoadsFor(coordinate, type);
            foreach (var lot in state.LotsForUnlockedTile(coordinate))
            {
                var frame = LotFrame.For(lot, roads, HousePlacement.PredeterminedFrontFacing(lot, state.WalkNetwork));
                foreach (var baseId in AllBases)
                foreach (var mirrored in new[] { false, true })
                {
                    // #980: a zone house's mirror is its 50/50 roll, so both sides must fit.
                    var layout = LotLayout.Compute(state.LotKindForHouse(lot.HouseId), frame.Envelope, baseId, mirrored,
                        LotLayout.SeedFor(lot.HouseId));
                    Assert.That(layout.Placement.Fits, $"{type} lot {lot.HouseId} base {baseId} mirrored {mirrored}");
                }
            }
        }
    }
}
