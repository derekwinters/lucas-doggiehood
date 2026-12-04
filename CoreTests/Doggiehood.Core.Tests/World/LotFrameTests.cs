using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#1111: a lot's real envelope and garage side come from its own
    /// tile roads and side fences (<see cref="LotBounds.RoadsFor"/>), not from a
    /// fixed worst-case width per lot kind.</summary>
    public class LotFrameTests
    {
        private const float Tolerance = 0.001f;
        private static readonly TileCoordinate StraightTile = new TileCoordinate(1, 0);

        private static LotFrame StartingFrame(HouseLot lot) =>
            LotFrame.For(lot, NeighborhoodLayout.Roads, HousePlacement.FrontFacing(lot));

        private static IEnumerable<HouseLot> LotsOn(TileCoordinate coordinate, TileType type)
        {
            var center = TileGeometry.CenterOf(coordinate);
            return TileLotCatalog.LotsFor(type).Select(pair => new HouseLot(
                FrontierHouseId.For(coordinate, pair.Key), pair.Key,
                new GridPoint(center.X + pair.Value.X, center.Z + pair.Value.Z)));
        }

        private static GridPoint FacingToNearestRoad(HouseLot lot, IReadOnlyList<Road> roads, TileCoordinate coordinate)
        {
            // The lot's own tile roads, nearest centreline first.
            var road = roads.Skip(NeighborhoodLayout.Roads.Count)
                .OrderBy(r => r.Orientation == StreetOrientation.NorthSouth
                    ? Math.Abs(r.Center.X - lot.Position.X)
                    : Math.Abs(r.Center.Z - lot.Position.Z))
                .First();
            return road.Orientation == StreetOrientation.NorthSouth
                ? new GridPoint(Math.Sign(road.Center.X - lot.Position.X), 0f)
                : new GridPoint(0f, Math.Sign(road.Center.Z - lot.Position.Z));
        }

        [Test]
        public void AStartingLot_HasTheStarterEnvelope_FromItsRealFences()
        {
            var starter = LotEnvelopes.For(LotKind.Starter);
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var frame = StartingFrame(lot);
                Assert.That(frame.Envelope.Width, Is.EqualTo(starter.Width).Within(Tolerance), $"lot {lot.HouseId} width");
                Assert.That(frame.Envelope.FrontDepth, Is.EqualTo(starter.FrontDepth).Within(Tolerance), $"lot {lot.HouseId} front");
                Assert.That(frame.Envelope.RearDepth, Is.EqualTo(starter.RearDepth).Within(Tolerance), $"lot {lot.HouseId} rear");
            }
        }

        [Test]
        public void AStartingLot_HasItsSideStreetOnTheSideThatBordersTheCrossRoad()
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var frame = StartingFrame(lot);
                Assert.That(frame.SideStreet, Is.Not.EqualTo(LotSideStreet.None), $"lot {lot.HouseId} is a corner lot");

                // The side fence on the side-street side is 7.75 m from the cross road's centre line (x = 0 or z = 0).
                var sign = frame.SideStreet == LotSideStreet.PositiveX ? 1f : -1f;
                var fenceOnStreetSide = frame.ToWorld(sign * frame.Envelope.Width / 2f, frame.Envelope.FrontDepth);
                var crossDistance = frame.Facing.X != 0f ? Math.Abs(fenceOnStreetSide.Z) : Math.Abs(fenceOnStreetSide.X);
                Assert.That(crossDistance, Is.EqualTo(LotBounds.StreetCorridorInset + LotFence.BoundaryOffset).Within(Tolerance),
                    $"lot {lot.HouseId}: the side-street fence is one corridor plus one fence offset from the cross road");
            }
        }

        [Test]
        public void TheLotsFront_IsTheSidewalksOuterEdge_AndItsDepthRunsAwayFromTheStreet()
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var frame = StartingFrame(lot);
                var front = frame.ToWorld(0f, frame.Envelope.FrontDepth);
                var faced = frame.Facing.X != 0f ? Math.Abs(front.X) : Math.Abs(front.Z);
                Assert.That(faced, Is.EqualTo(LotBounds.StreetCorridorInset).Within(Tolerance),
                    $"lot {lot.HouseId}: lot-space front depth is the sidewalk's outer edge");

                var deeper = frame.ToWorld(0f, frame.Envelope.FrontDepth + 1f);
                var along = (deeper.X - front.X) * frame.Facing.X + (deeper.Z - front.Z) * frame.Facing.Z;
                Assert.That(along, Is.EqualTo(-1f).Within(Tolerance), "depth grows away from the street");
            }
        }

        [Test]
        public void ALotBetweenTwoNeighbours_IsItsRealWidth_NotTheWorstCase()
        {
            var roads = LotBounds.RoadsFor(StraightTile, TileType.StraightEW);
            foreach (var lot in LotsOn(StraightTile, TileType.StraightEW))
            {
                var frame = LotFrame.For(lot, roads, FacingToNearestRoad(lot, roads, StraightTile));
                Assert.That(frame.Envelope.Width, Is.EqualTo(LotEnvelopes.For(LotKind.CulDeSac).Width).Within(Tolerance),
                    $"lot {lot.HouseId} on a straight tile is 26 m wide");
                Assert.That(frame.SideStreet, Is.EqualTo(LotSideStreet.None), $"lot {lot.HouseId} has no side street");
            }
        }

        [Test]
        public void LotSpaceX_IsAProperRotationOfTheFacing()
        {
            // Lot +X must be the facing turned the same way the Blender model is turned,
            // so a base drawn by yaw alone lands its +X pieces on lot +X.
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var frame = StartingFrame(lot);
                Assert.That(frame.Right.X, Is.EqualTo(-frame.Facing.Z).Within(Tolerance));
                Assert.That(frame.Right.Z, Is.EqualTo(frame.Facing.X).Within(Tolerance));
            }
        }
    }
}
