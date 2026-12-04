using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #783: a fence connector ends exactly at the house's current outline, never
    /// inside it and never short of it (docs/specs/world/house-design.md). A fenced
    /// house always has a garage (#907), so its piece-side connector ends at the
    /// garage's outer wall; the other ends at the side wall. Both stay on the depth
    /// line they used before #783 (the middle of the base's finished outline),
    /// except that #979 moves a connector back to the side wall just behind a side
    /// porch, so it never ends partway along one (the farmhouse's wrap porch).
    /// Expected numbers come from art-source/blender/bases_stats.json so Core and
    /// Blender cannot drift.
    /// </summary>
    public class FenceConnectorOutlineTests
    {
        private const float JsonTolerance = 0.011f; // the JSON rounds to 0.01 m
        private const float Epsilon = 0.001f;
        private const int GarageLevel = 2;
        private const int FarmhouseBaseId = 7;
        private static readonly int[] AllBases = Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count).ToArray();

        /// <summary>What the stats say the connectors meet on one base, house-local and unmirrored.</summary>
        private readonly struct Expected
        {
            public readonly float GarageOuterWallX;
            public readonly float PieceSideWallX;
            public readonly float OtherEndX;
            public readonly float DepthLineY;
            public readonly float OtherEndY;

            public Expected(float garageOuterWallX, float pieceSideWallX, float otherEndX, float depthLineY, float otherEndY)
            {
                GarageOuterWallX = garageOuterWallX;
                PieceSideWallX = pieceSideWallX;
                OtherEndX = otherEndX;
                DepthLineY = depthLineY;
                OtherEndY = otherEndY;
            }
        }

        /// <summary>The side leg of a base's wrap porch, house-local and unmirrored, from
        /// the Blender source (porch_depth, wrap_back_gap); null when the base has none.</summary>
        private static HouseRect? SidePorchFromStats(JsonElement stats, int baseId)
        {
            var dims = stats.GetProperty(baseId.ToString()).GetProperty("dims");
            if (!dims.TryGetProperty("wrap_back_gap", out var wrapBackGap))
            {
                return null;
            }

            var halfWidth = dims.GetProperty("width").GetSingle() / 2f;
            var halfDepth = dims.GetProperty("depth").GetSingle() / 2f;
            var porchDepth = dims.GetProperty("porch_depth").GetSingle();
            return new HouseRect(-halfWidth - porchDepth, -halfWidth, -halfDepth, halfDepth - wrapBackGap.GetSingle());
        }

        private static Expected ExpectedFor(JsonElement stats, int baseId)
        {
            var b = stats.GetProperty(baseId.ToString());
            var dims = b.GetProperty("dims");
            var halfWidth = dims.GetProperty("width").GetSingle() / 2f;
            var halfDepth = dims.GetProperty("depth").GetSingle() / 2f;
            var finished = b.GetProperty("bounds_finished");
            var depthLine = (finished[2].GetSingle() + finished[3].GetSingle()) / 2f;
            var side = b.GetProperty("attach").GetProperty("ATTACH_ADDITION");
            var garage = b.GetProperty("pieces").GetProperty("garage");
            var garageHalfDepth = garage.GetProperty("depth").GetSingle() / 2f;

            // Never short: the depth line must actually meet the garage's end wall.
            Assert.That(depthLine, Is.InRange(side[1].GetSingle() - garageHalfDepth, side[1].GetSingle() + garageHalfDepth),
                $"base {baseId}: the depth line meets the garage's outer wall");
            Assert.That(depthLine, Is.InRange(-halfDepth, halfDepth), $"base {baseId}: the depth line meets the side wall");

            var otherEndY = depthLine;
            var porch = SidePorchFromStats(stats, baseId);
            if (porch.HasValue)
            {
                // #979: the side porch covers the depth line on that side, so the
                // connector moves back to the side wall just behind the porch.
                Assert.That(depthLine, Is.InRange(porch.Value.MinY, porch.Value.MaxY),
                    $"base {baseId}: the depth line would cross the side porch");
                otherEndY = porch.Value.MaxY;
            }

            return new Expected(side[0].GetSingle() + garage.GetProperty("width").GetSingle(), halfWidth, -halfWidth,
                depthLine, otherEndY);
        }

        [Test]
        public void TheBaseCatalog_DeclaresTheSidePorch_OfEveryBaseThatHasOne_AsTheBlenderSourceBuildsIt()
        {
            var stats = HousePieceFootprintTests.LoadStats();
            foreach (var baseId in AllBases)
            {
                var expected = SidePorchFromStats(stats, baseId);
                foreach (var mirrored in new[] { false, true })
                {
                    var what = $"base {baseId} mirrored {mirrored}";
                    var porch = HousePieces.SidePorch(baseId, mirrored);
                    Assert.That(porch.HasValue, Is.EqualTo(expected.HasValue), what + ": declares a side porch iff Blender builds one");
                    if (!expected.HasValue)
                    {
                        continue;
                    }

                    var e = mirrored ? expected.Value.MirroredX() : expected.Value;
                    Assert.That(porch.Value.MinX, Is.EqualTo(e.MinX).Within(JsonTolerance), what + ": porch outer/inner X");
                    Assert.That(porch.Value.MaxX, Is.EqualTo(e.MaxX).Within(JsonTolerance), what + ": porch outer/inner X");
                    Assert.That(porch.Value.MinY, Is.EqualTo(e.MinY).Within(JsonTolerance), what + ": porch front end");
                    Assert.That(porch.Value.MaxY, Is.EqualTo(e.MaxY).Within(JsonTolerance), what + ": porch rear end");
                }
            }

            Assert.That(AllBases.Where(id => HousePieces.SidePorch(id).HasValue), Is.EqualTo(new[] { FarmhouseBaseId }),
                "only the farmhouse has a side porch today");
        }

        [Test]
        public void TheConnectorEnds_AtEveryLevel_MatchTheStats_OnEveryBase_MirroredOrNot()
        {
            var stats = HousePieceFootprintTests.LoadStats();
            foreach (var baseId in AllBases)
            {
                var expected = ExpectedFor(stats, baseId);
                for (var level = House.InitialLevel; level <= HousePieces.LastPieceLevel; level++)
                {
                    var pieceSide = level >= GarageLevel ? expected.GarageOuterWallX : expected.PieceSideWallX;
                    foreach (var mirrored in new[] { false, true })
                    {
                        var (low, high) = HousePieces.FenceConnectorEnds(baseId, level, mirrored);
                        var what = $"base {baseId} level {level} mirrored {mirrored}";
                        var (pieceEnd, otherEnd) = mirrored ? (low, high) : (high, low);
                        var sign = mirrored ? -1f : 1f;
                        Assert.That(pieceEnd.X, Is.EqualTo(sign * pieceSide).Within(JsonTolerance), what + ": piece-side end X");
                        Assert.That(pieceEnd.Y, Is.EqualTo(expected.DepthLineY).Within(JsonTolerance),
                            what + ": the piece side keeps the depth line it had before #783");
                        Assert.That(otherEnd.X, Is.EqualTo(sign * expected.OtherEndX).Within(JsonTolerance),
                            what + ": the other end is at the side wall");
                        Assert.That(otherEnd.Y, Is.EqualTo(expected.OtherEndY).Within(JsonTolerance),
                            what + ": the other end's depth");
                    }
                }
            }
        }

        [Test]
        public void EveryBaseWithoutASidePorch_KeepsBothConnectorsOnTheMiddleOfItsFinishedOutline()
        {
            foreach (var baseId in AllBases.Where(id => !HousePieces.SidePorch(id).HasValue))
            {
                var finished = HousePieces.BaseFootprint(baseId);
                var middle = (finished.MinY + finished.MaxY) / 2f;
                for (var level = House.InitialLevel; level <= HousePieces.LastPieceLevel; level++)
                foreach (var mirrored in new[] { false, true })
                {
                    var (low, high) = HousePieces.FenceConnectorEnds(baseId, level, mirrored);
                    Assert.That(new[] { low.Y, high.Y }, Has.All.EqualTo(middle).Within(Epsilon),
                        $"base {baseId} level {level} mirrored {mirrored}: unchanged by #979");
                }
            }
        }

        [Test]
        public void NoConnector_EndsPartwayAlongAPorch_OnEveryBase_MirroredOrNot()
        {
            // #979 invariant: a fence connector never ends partway along a porch. Ending
            // at a porch's corner (where it meets the wall) is fine; anywhere else on or
            // inside the porch is not.
            var stats = HousePieceFootprintTests.LoadStats();
            foreach (var baseId in AllBases)
            {
                var porch = SidePorchFromStats(stats, baseId);
                if (!porch.HasValue)
                {
                    continue;
                }

                for (var level = House.InitialLevel; level <= HousePieces.LastPieceLevel; level++)
                foreach (var mirrored in new[] { false, true })
                {
                    var p = mirrored ? porch.Value.MirroredX() : porch.Value;
                    var (low, high) = HousePieces.FenceConnectorEnds(baseId, level, mirrored);
                    foreach (var end in new[] { low, high })
                    {
                        Assert.That(EndsPartwayAlong(end, p), Is.False,
                            $"base {baseId} level {level} mirrored {mirrored}: the connector ending at ({end.X}, {end.Y}) ends partway along the porch");
                    }
                }
            }
        }

        [Test]
        public void OnTheFarmhouse_ThePorchSideConnector_EndsAtTheSideWallBehindThePorch_AndThePorchIsOutsideTheBackyard()
        {
            var porchLocal = HousePieces.SidePorch(FarmhouseBaseId);
            Assert.That(porchLocal.HasValue, Is.True, "the farmhouse declares its side porch");
            foreach (var lot in NeighborhoodLayout.HouseLots)
            foreach (var (kind, mirrored) in new[] { (LotKind.Starter, false), (LotKind.Zone, false), (LotKind.Zone, true) })
            {
                var site = HouseSite.Resolve(lot, FarmhouseBaseId, mirrored, kind, NeighborhoodLayout.Roads,
                    HousePlacement.FrontFacing(lot));
                var what = $"farmhouse on lot {lot.HouseId} ({kind}, mirrored {site.Mirrored})";
                var placement = site.Layout.Placement;
                var porch = site.Frame.ToWorld(placement.ToLot(HousePieces.SidePorch(FarmhouseBaseId, site.Mirrored).Value));
                var sideWallX = site.Mirrored ? HouseBases.Get(FarmhouseBaseId).FootprintWidth / 2f
                    : -HouseBases.Get(FarmhouseBaseId).FootprintWidth / 2f;
                var expectedEnd = site.Frame.ToWorld(placement.PivotAcross + sideWallX,
                    placement.PivotDepth + porchLocal.Value.MaxY);

                var (low, high) = site.FenceConnectorEnds(GarageLevel);
                var runs = LotFence.BackyardRuns(LotBounds.QuadrantBounds(lot), low, high, site.Frame.Facing,
                    NeighborhoodLayout.Roads);
                var porchEnd = new[] { runs[0].A, runs[4].B }.Where(e => Near(e, expectedEnd)).ToList();
                Assert.That(porchEnd.Count, Is.EqualTo(1),
                    $"{what}: one connector ends exactly at the side wall, at the side porch's rear end");

                // The backyard lies behind the connector (away from the street): every
                // porch corner is on the street side of it, so the whole porch is outside.
                var facing = site.Frame.Facing;
                var connectorAlong = Dot(porchEnd[0], facing);
                foreach (var corner in new[]
                         {
                             new GridPoint(porch.MinX, porch.MinZ), new GridPoint(porch.MinX, porch.MaxZ),
                             new GridPoint(porch.MaxX, porch.MinZ), new GridPoint(porch.MaxX, porch.MaxZ),
                         })
                {
                    Assert.That(Dot(corner, facing), Is.GreaterThanOrEqualTo(connectorAlong - Epsilon),
                        $"{what}: porch corner {corner} is outside the backyard");
                }
            }
        }

        [Test]
        public void AFencedHousesConnectors_EndAtTheGaragesOuterWall_AndTheSideWall_OnEveryBase()
        {
            var stats = HousePieceFootprintTests.LoadStats();
            foreach (var baseId in AllBases)
            {
                var expected = ExpectedFor(stats, baseId);
                foreach (var lot in NeighborhoodLayout.HouseLots)
                foreach (var (kind, mirrored) in new[] { (LotKind.Starter, false), (LotKind.Zone, false), (LotKind.Zone, true) })
                {
                    // #980: a zone house takes its rolled mirror, so both mirror states are covered.
                    var site = HouseSite.Resolve(lot, baseId, mirrored, kind, NeighborhoodLayout.Roads,
                        HousePlacement.FrontFacing(lot));
                    var (low, high) = site.FenceConnectorEnds(GarageLevel);
                    var runs = LotFence.BackyardRuns(LotBounds.QuadrantBounds(lot), low, high,
                        site.Frame.Facing, NeighborhoodLayout.Roads);
                    var what = $"base {baseId} on lot {lot.HouseId} ({kind}, mirrored {site.Mirrored})";

                    var sign = site.Mirrored ? -1f : 1f;
                    var placement = site.Layout.Placement;
                    var garageEnd = site.Frame.ToWorld(placement.PivotAcross + sign * expected.GarageOuterWallX,
                        placement.PivotDepth + expected.DepthLineY);
                    var otherEnd = site.Frame.ToWorld(placement.PivotAcross + sign * expected.OtherEndX,
                        placement.PivotDepth + expected.OtherEndY);

                    var ends = new[] { runs[0].A, runs[4].B };
                    Assert.That(ends.Count(e => Near(e, garageEnd)), Is.EqualTo(1),
                        $"{what}: one connector ends exactly at the garage's outer wall");
                    Assert.That(ends.Count(e => Near(e, otherEnd)), Is.EqualTo(1),
                        $"{what}: the other ends exactly at the side wall");
                }
            }
        }

        [Test]
        public void TheLiveFence_OfAFencedStarterHouse_EndsAtItsGarage_AndMovesOutWhenTheGarageIsInstalled()
        {
            var state = GameState.CreateNew();
            var lot = NeighborhoodLayout.HouseLots[0];
            var site = HouseSite.For(lot, state);
            var levelOne = OpenEnds(LotFence.GeometryFor(lot, state));
            AssertEndsOn(levelOne, site.FenceConnectorEnds(House.InitialLevel), "level 1: the base's side walls");

            state.Wallet.Deposit(Doggiehood.Core.Expansion.HouseUpgradeNumbers.CostToReach(GarageLevel));
            Assert.That(state.TryUpgradeHouse(lot.HouseId), Is.True, "the garage is installed");
            var withGarage = OpenEnds(LotFence.GeometryFor(lot, state));
            AssertEndsOn(withGarage, site.FenceConnectorEnds(GarageLevel), "level 2: the garage's outer wall");

            Assert.That(withGarage.Count(e => levelOne.Any(b => Near(e, b))), Is.EqualTo(1),
                "only the piece-side connector moves when the garage goes in");
        }

        [Test]
        public void TheLotLayout_ReservesTheConnectorsTheFencedHouseDraws()
        {
            // world.md: the layout's connector strips are "the same runs the world's
            // fence draws"; a fenced house always has a garage, so the layout reserves
            // them out to the garage's outer wall and the far side wall (#979: behind a
            // side porch).
            foreach (var baseId in AllBases)
            foreach (var mirrored in new[] { false, true })
            {
                var layout = LotLayout.Compute(LotKind.CulDeSac, baseId, mirrored, LotLayout.SeedFor(baseId));
                Assume.That(layout.Mirrored, Is.EqualTo(mirrored));
                var (low, high) = HousePieces.FenceConnectorEnds(baseId, HousePieces.LastPieceLevel, mirrored);
                var placement = layout.Placement;
                var half = layout.Envelope.Width / 2f;
                var connectors = layout.Reservations.Where(r => r.Kind == LotReservationKind.FenceConnector)
                    .Select(r => r.Shape.Bounds).ToList();
                var what = $"base {baseId} mirrored {mirrored}";
                Assert.That(connectors.Any(c => Math.Abs(c.MinX + half) < Epsilon
                                                && Math.Abs(c.MaxX - (placement.PivotAcross + low.X)) < Epsilon
                                                && Math.Abs((c.MinY + c.MaxY) / 2f - (placement.PivotDepth + low.Y)) < Epsilon),
                    Is.True, what + ": the -X connector runs from its fence to the house, on its depth");
                Assert.That(connectors.Any(c => Math.Abs(c.MinX - (placement.PivotAcross + high.X)) < Epsilon
                                                && Math.Abs(c.MaxX - half) < Epsilon
                                                && Math.Abs((c.MinY + c.MaxY) / 2f - (placement.PivotDepth + high.Y)) < Epsilon),
                    Is.True, what + ": the +X connector runs from the house to its fence, on its depth");
            }
        }

        private static bool EndsPartwayAlong(HouseAttachPoint end, HouseRect porch)
        {
            var onOrInside = end.X >= porch.MinX - Epsilon && end.X <= porch.MaxX + Epsilon
                             && end.Y >= porch.MinY - Epsilon && end.Y <= porch.MaxY + Epsilon;
            if (!onOrInside)
            {
                return false;
            }

            var atCornerX = Math.Abs(end.X - porch.MinX) < Epsilon || Math.Abs(end.X - porch.MaxX) < Epsilon;
            var atCornerY = Math.Abs(end.Y - porch.MinY) < Epsilon || Math.Abs(end.Y - porch.MaxY) < Epsilon;
            return !(atCornerX && atCornerY);
        }

        private static float Dot(GridPoint a, GridPoint b) => a.X * b.X + a.Z * b.Z;

        private static List<GridPoint> OpenEnds(IReadOnlyList<FenceRun> runs) => new List<GridPoint> { runs[0].A, runs[4].B };

        private static void AssertEndsOn(List<GridPoint> ends, (GridPoint Low, GridPoint High) expected, string what)
        {
            Assert.That(ends.Count(e => Near(e, expected.Low)), Is.EqualTo(1), what + ": one end on the low connector end");
            Assert.That(ends.Count(e => Near(e, expected.High)), Is.EqualTo(1), what + ": one end on the high connector end");
        }

        private static bool Near(GridPoint a, GridPoint b) =>
            Math.Abs(a.X - b.X) < JsonTolerance && Math.Abs(a.Z - b.Z) < JsonTolerance;
    }
}
