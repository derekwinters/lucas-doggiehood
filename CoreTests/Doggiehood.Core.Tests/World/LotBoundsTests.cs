using System;
using System.Linq;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #222: a property (lot) is one quadrant of a tile. Bounds are sized
    /// to a tile-quadrant (WorldDimensions.TileSize / 2 per side) and
    /// positioned on the lot's own Quadrant, so the 4 starting lots'
    /// bounds exactly tile the FourWay's 60m tile with no gap or overlap.
    /// (#789 retired the Kenney front-yard / back-yard split and its tests.)
    /// </summary>
    public class LotBoundsTests
    {
        private const float Epsilon = 0.001f;

        [Test]
        public void QuadrantBounds_IsSizedToOneTileQuadrant()
        {
            var half = WorldDimensions.TileSize / 4f;
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var bounds = LotBounds.QuadrantBounds(lot);
                Assert.That(bounds.Width, Is.EqualTo(half * 2f).Within(Epsilon),
                    $"lot {lot.HouseId}: width must be half the tile size (one tile-quadrant)");
                Assert.That(bounds.Depth, Is.EqualTo(half * 2f).Within(Epsilon),
                    $"lot {lot.HouseId}: depth must be half the tile size (one tile-quadrant)");
            }
        }

        [Test]
        public void QuadrantBounds_IsPositionedOnTheLotsOwnQuadrant()
        {
            var half = WorldDimensions.TileSize / 4f;
            var expected = new[]
            {
                (Quadrant.NorthEast, new LotRect(0f, half * 2f, 0f, half * 2f)),
                (Quadrant.NorthWest, new LotRect(-half * 2f, 0f, 0f, half * 2f)),
                (Quadrant.SouthEast, new LotRect(0f, half * 2f, -half * 2f, 0f)),
                (Quadrant.SouthWest, new LotRect(-half * 2f, 0f, -half * 2f, 0f)),
            };

            foreach (var (quadrant, rect) in expected)
            {
                var lot = NeighborhoodLayout.HouseLots.Single(l => l.Quadrant == quadrant);
                var bounds = LotBounds.QuadrantBounds(lot);
                AssertRectsEqual(bounds, rect, $"lot {lot.HouseId} ({quadrant})");
            }
        }

        [Test]
        public void QuadrantBounds_StayWithinTheTile_AndDoNotOverlapAnyOtherLot()
        {
            var half = WorldDimensions.TileSize / 2f;
            var allBounds = NeighborhoodLayout.HouseLots
                .Select(lot => (lot, bounds: LotBounds.QuadrantBounds(lot)))
                .ToList();

            foreach (var (lot, bounds) in allBounds)
            {
                Assert.That(bounds.MinX, Is.GreaterThanOrEqualTo(-half),
                    $"lot {lot.HouseId}: bounds must not spill past the west tile edge");
                Assert.That(bounds.MaxX, Is.LessThanOrEqualTo(half),
                    $"lot {lot.HouseId}: bounds must not spill past the east tile edge");
                Assert.That(bounds.MinZ, Is.GreaterThanOrEqualTo(-half),
                    $"lot {lot.HouseId}: bounds must not spill past the south tile edge");
                Assert.That(bounds.MaxZ, Is.LessThanOrEqualTo(half),
                    $"lot {lot.HouseId}: bounds must not spill past the north tile edge");
            }

            foreach (var (lotA, boundsA) in allBounds)
            {
                foreach (var (lotB, boundsB) in allBounds)
                {
                    if (lotA.HouseId == lotB.HouseId)
                    {
                        continue;
                    }

                    Assert.That(boundsA.Overlaps(boundsB), Is.False,
                        $"lot {lotA.HouseId} bounds must not spill into lot {lotB.HouseId}'s quadrant"
                        + " (across the road)");
                }
            }
        }

        [Test]
        public void QuadrantBounds_DerivesFromTheLotsQuadrantField_NotItsHandPlacedPosition()
        {
            // #222: property = one tile-quadrant is a fact about the lot's
            // Quadrant, not about NeighborhoodLayout.LotDistanceFromCenter
            // (a separate, hand-picked house-placement choice) — so bounds
            // for two lots in the same quadrant must be identical even if
            // their (hypothetical) house-placement positions differ.
            var half = WorldDimensions.TileSize / 4f;
            var atStandardDistance = new HouseLot(101, Quadrant.NorthEast, new GridPoint(14f, 14f));
            var atADifferentDistance = new HouseLot(102, Quadrant.NorthEast, new GridPoint(20f, 9f));

            var boundsA = LotBounds.QuadrantBounds(atStandardDistance);
            var boundsB = LotBounds.QuadrantBounds(atADifferentDistance);

            AssertRectsEqual(boundsA, new LotRect(0f, half * 2f, 0f, half * 2f), "standard-distance lot");
            AssertRectsEqual(boundsB, boundsA, "different-distance lot in the same quadrant");
        }

        [Test]
        public void QuadrantBounds_ForALotOnANonStartingTile_ContainsTheLotsPosition()
        {
            // #405: a zone lot sits on its OWN tile (e.g. the first zone's
            // cul-de-sac at tile row 1, world Z ~= 60), not the starting
            // intersection at the origin. QuadrantBounds must surround that
            // tile's quadrant so the lot's house position falls inside it —
            // otherwise the yard is sliced around a house that is outside the
            // bounds, producing an inverted (maxZ < minZ) rect.
            foreach (var lot in FrontierTestWorld.FirstTileLots())
            {
                var bounds = LotBounds.QuadrantBounds(lot);
                Assert.That(bounds.Contains(lot.Position), Is.True,
                    $"zone lot {lot.HouseId} at {lot.Position} must fall inside its own quadrant bounds");
            }
        }

        [Test]
        public void RoadsFor_ByCoordinate_CombinesOriginRoadsWithTheTilesOwnSegments()
        {
            // #614: the coordinate overload lets open-space-tree placement clear
            // a tile's roads without inventing a HouseLot. It equals the origin's
            // fixed streets plus one Road per TileRoadGeometry segment.
            const TileType type = TileType.TurnSE;
            var coordinate = new TileCoordinate(0, 1);

            var roads = LotBounds.RoadsFor(coordinate, type);
            var segments = TileRoadGeometry.SegmentsFor(coordinate, type);

            Assert.That(roads.Count, Is.EqualTo(NeighborhoodLayout.Roads.Count + segments.Count));
            foreach (var segment in segments)
            {
                Assert.That(
                    roads.Any(r =>
                        r.Orientation == segment.Orientation
                        && Math.Abs(r.Center.X - segment.Center.X) < Epsilon
                        && Math.Abs(r.Center.Z - segment.Center.Z) < Epsilon
                        && Math.Abs(r.HalfLength - segment.Length / 2f) < Epsilon),
                    Is.True,
                    $"each tile road segment ({segment.Orientation}) appears as a Road");
            }
        }

        [Test]
        public void RoadsFor_ByCoordinate_MatchesTheHouseLotOverloadForALotOnThatTile()
        {
            // #455/#614: the two overloads resolve the same tile — the HouseLot
            // one via NearestTileCoordinate(lot.Position), the coordinate one
            // directly — so their road lists match for a lot on that tile.
            var coordinate = new TileCoordinate(0, 1);
            const TileType type = TileType.CulDeSacSouth;
            var center = TileGeometry.CenterOf(coordinate);
            var lot = new HouseLot(
                1,
                Quadrant.SouthEast,
                new GridPoint(
                    center.X + NeighborhoodLayout.LotDistanceFromCenter,
                    center.Z - NeighborhoodLayout.LotDistanceFromCenter));

            var byCoordinate = LotBounds.RoadsFor(coordinate, type);
            var byLot = LotBounds.RoadsFor(lot, type);

            Assert.That(byCoordinate.Count, Is.EqualTo(byLot.Count));
            foreach (var road in byLot)
            {
                Assert.That(
                    byCoordinate.Any(r =>
                        r.Orientation == road.Orientation
                        && Math.Abs(r.Center.X - road.Center.X) < Epsilon
                        && Math.Abs(r.Center.Z - road.Center.Z) < Epsilon
                        && Math.Abs(r.HalfLength - road.HalfLength) < Epsilon),
                    Is.True,
                    "the coordinate overload yields the same roads as the HouseLot overload");
            }
        }

        private static void AssertRectsEqual(LotRect actual, LotRect expected, string label)
        {
            Assert.That(actual.MinX, Is.EqualTo(expected.MinX).Within(Epsilon), label + " MinX");
            Assert.That(actual.MaxX, Is.EqualTo(expected.MaxX).Within(Epsilon), label + " MaxX");
            Assert.That(actual.MinZ, Is.EqualTo(expected.MinZ).Within(Epsilon), label + " MinZ");
            Assert.That(actual.MaxZ, Is.EqualTo(expected.MaxZ).Within(Epsilon), label + " MaxZ");
        }
    }
}
