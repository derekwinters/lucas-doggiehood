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
    /// garage's outer wall; the other ends at the side wall, or at the porch edge
    /// on the farmhouse's wrap porch. Both stay on the depth line they used before
    /// #783: the middle of the base's finished outline. Expected numbers come from
    /// art-source/blender/bases_stats.json so Core and Blender cannot drift.
    /// </summary>
    public class FenceConnectorOutlineTests
    {
        private const float JsonTolerance = 0.011f; // the JSON rounds to 0.01 m
        private const float Epsilon = 0.001f;
        private const int GarageLevel = 2;
        private static readonly int[] AllBases = Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count).ToArray();

        /// <summary>What the stats say the connectors meet on one base, house-local and unmirrored.</summary>
        private readonly struct Expected
        {
            public readonly float GarageOuterWallX;
            public readonly float PieceSideWallX;
            public readonly float OtherEndX;
            public readonly float DepthLineY;

            public Expected(float garageOuterWallX, float pieceSideWallX, float otherEndX, float depthLineY)
            {
                GarageOuterWallX = garageOuterWallX;
                PieceSideWallX = pieceSideWallX;
                OtherEndX = otherEndX;
                DepthLineY = depthLineY;
            }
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

            var otherEnd = -halfWidth;
            if (dims.TryGetProperty("wrap_back_gap", out var wrapBackGap))
            {
                // The wrap porch runs down the non-piece side from the facade to
                // wrap_back_gap in front of the back wall; the depth line must cross it.
                Assert.That(depthLine, Is.InRange(-halfDepth, halfDepth - wrapBackGap.GetSingle()),
                    $"base {baseId}: the depth line meets the wrap porch's side leg");
                otherEnd -= dims.GetProperty("porch_depth").GetSingle();
            }
            else
            {
                Assert.That(depthLine, Is.InRange(-halfDepth, halfDepth), $"base {baseId}: the depth line meets the side wall");
            }

            return new Expected(side[0].GetSingle() + garage.GetProperty("width").GetSingle(), halfWidth, otherEnd, depthLine);
        }

        [Test]
        public void TheFenceOutline_AtEveryLevel_MatchesTheStats_OnEveryBase_MirroredOrNot()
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
                        var outline = HousePieces.FenceOutline(baseId, level, mirrored);
                        var what = $"base {baseId} level {level} mirrored {mirrored}";
                        var (lo, hi) = mirrored ? (-pieceSide, -expected.OtherEndX) : (expected.OtherEndX, pieceSide);
                        Assert.That(outline.MinX, Is.EqualTo(lo).Within(JsonTolerance), what + ": min X end");
                        Assert.That(outline.MaxX, Is.EqualTo(hi).Within(JsonTolerance), what + ": max X end");
                        Assert.That((outline.MinY + outline.MaxY) / 2f, Is.EqualTo(expected.DepthLineY).Within(JsonTolerance),
                            what + ": the same depth line as before #783");
                    }
                }
            }
        }

        [Test]
        public void AFencedHousesConnectors_EndAtTheGaragesOuterWall_AndTheSideWallOrPorchEdge_OnEveryBase()
        {
            var stats = HousePieceFootprintTests.LoadStats();
            foreach (var baseId in AllBases)
            {
                var expected = ExpectedFor(stats, baseId);
                foreach (var lot in NeighborhoodLayout.HouseLots)
                foreach (var kind in new[] { LotKind.Starter, LotKind.Zone })
                {
                    // A zone layout on a corner lot puts the garage away from the side
                    // street, so across the four lots both mirror states are covered.
                    var site = HouseSite.Resolve(lot, baseId, kind, NeighborhoodLayout.Roads, HousePlacement.FrontFacing(lot));
                    var runs = LotFence.BackyardRuns(LotBounds.QuadrantBounds(lot), site.FenceOutline(GarageLevel),
                        site.Frame.Facing, NeighborhoodLayout.Roads);
                    var what = $"base {baseId} on lot {lot.HouseId} ({kind}, mirrored {site.Mirrored})";

                    var sign = site.Mirrored ? -1f : 1f;
                    var placement = site.Layout.Placement;
                    var garageEnd = site.Frame.ToWorld(placement.PivotAcross + sign * expected.GarageOuterWallX,
                        placement.PivotDepth + expected.DepthLineY);
                    var otherEnd = site.Frame.ToWorld(placement.PivotAcross + sign * expected.OtherEndX,
                        placement.PivotDepth + expected.DepthLineY);

                    var ends = new[] { runs[0].A, runs[4].B };
                    Assert.That(ends.Count(e => Near(e, garageEnd)), Is.EqualTo(1),
                        $"{what}: one connector ends exactly at the garage's outer wall");
                    Assert.That(ends.Count(e => Near(e, otherEnd)), Is.EqualTo(1),
                        $"{what}: the other ends exactly at the side wall or porch edge");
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
            AssertEndsOn(levelOne, site.FenceOutline(House.InitialLevel), site, "level 1: the base's side walls");

            state.Wallet.Deposit(Doggiehood.Core.Expansion.HouseUpgradeNumbers.CostToReach(GarageLevel));
            Assert.That(state.TryUpgradeHouse(lot.HouseId), Is.True, "the garage is installed");
            var withGarage = OpenEnds(LotFence.GeometryFor(lot, state));
            AssertEndsOn(withGarage, site.FenceOutline(GarageLevel), site, "level 2: the garage's outer wall");

            Assert.That(withGarage.Count(e => levelOne.Any(b => Near(e, b))), Is.EqualTo(1),
                "only the piece-side connector moves when the garage goes in");
        }

        [Test]
        public void TheLotLayout_ReservesTheConnectorsTheFencedHouseDraws()
        {
            // world.md: the layout's connector strips are "the same runs the world's
            // fence draws"; a fenced house always has a garage, so the layout reserves
            // them out to the garage's outer wall and the far side wall or porch edge.
            foreach (var baseId in AllBases)
            foreach (var mirrored in new[] { false, true })
            {
                var layout = LotLayout.Compute(LotKind.CulDeSac, baseId,
                    mirrored ? LotSideStreet.PositiveX : LotSideStreet.NegativeX, LotLayout.SeedFor(baseId));
                Assume.That(layout.Mirrored, Is.EqualTo(mirrored));
                var outline = layout.Placement.ToLot(HousePieces.FenceOutline(baseId, HousePieces.LastPieceLevel, mirrored));
                var half = layout.Envelope.Width / 2f;
                var connectors = layout.Reservations.Where(r => r.Kind == LotReservationKind.FenceConnector)
                    .Select(r => r.Shape.Bounds).ToList();
                var what = $"base {baseId} mirrored {mirrored}";
                Assert.That(connectors.Any(c => Math.Abs(c.MinX + half) < Epsilon && Math.Abs(c.MaxX - outline.MinX) < Epsilon),
                    Is.True, what + ": the -X connector runs from its fence to the outline");
                Assert.That(connectors.Any(c => Math.Abs(c.MinX - outline.MaxX) < Epsilon && Math.Abs(c.MaxX - half) < Epsilon),
                    Is.True, what + ": the +X connector runs from the outline to its fence");
            }
        }

        private static List<GridPoint> OpenEnds(IReadOnlyList<FenceRun> runs) => new List<GridPoint> { runs[0].A, runs[4].B };

        private static void AssertEndsOn(List<GridPoint> ends, LotRect outline, HouseSite site, string what)
        {
            var facing = site.Frame.Facing;
            var alongMid = facing.X != 0f ? outline.Center.X : outline.Center.Z;
            var acrossMin = facing.X != 0f ? outline.MinZ : outline.MinX;
            var acrossMax = facing.X != 0f ? outline.MaxZ : outline.MaxX;
            var across = ends.Select(e => facing.X != 0f ? e.Z : e.X).OrderBy(v => v).ToList();
            Assert.That(ends.Select(e => facing.X != 0f ? e.X : e.Z), Has.All.EqualTo(alongMid).Within(Epsilon), what + ": on the depth line");
            Assert.That(across[0], Is.EqualTo(acrossMin).Within(Epsilon), what + ": low end on the outline");
            Assert.That(across[1], Is.EqualTo(acrossMax).Within(Epsilon), what + ": high end on the outline");
        }

        private static bool Near(GridPoint a, GridPoint b) =>
            Math.Abs(a.X - b.X) < JsonTolerance && Math.Abs(a.Z - b.Z) < JsonTolerance;
    }
}
