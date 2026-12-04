using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.World;
using NUnit.Framework;
using static Doggiehood.Core.Tests.World.StreetPropFixtures;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #812: mailboxes, lamps at property lines and fire hydrants
    /// (docs/specs/world/world-art.md#street-props). <b>Invariant — a fire hydrant never stands in
    /// front of a driveway.</b> <b>Invariant — a lamp post on a curve stands only on grass.</b>
    /// </summary>
    public class StreetPropStripTests
    {
        private const double Tolerance = 1e-6;
        private const double ArcTolerance = 0.05;
        private const double StepTolerance = 0.011;
        private const int FirstBase = 1;

        private static IEnumerable<StreetProp> Of(IEnumerable<StreetProp> props, StreetPropKind kind) =>
            props.Where(p => p.Kind == kind);

        private static bool HasLampAt(IEnumerable<StreetProp> props, PavingPoint local, double tolerance) =>
            Of(props, StreetPropKind.LampPost).Any(p => Near(Local(p.Position, At), local, tolerance));

        [Test]
        public void EveryBuiltHouse_HasOneMailbox_BesideItsWalkway_AwayFromTheDriveway_CentredInTheGrass()
        {
            foreach (var config in Configurations())
            {
                var at = Describe(config.Type, config.BaseId, config.Mirrored, config.LastFacing);
                var lots = Lots(config.Type, At, config.BaseId, config.Mirrored, config.LastFacing);
                var mailboxes = Of(StreetPropLayout.ForTile(config.Type, At, lots, _ => null), StreetPropKind.Mailbox).ToList();
                Assert.That(mailboxes, Has.Count.EqualTo(lots.Count), at);
                foreach (var lot in lots)
                {
                    var site = lot.Site;
                    var frame = site.Frame;
                    var walkway = LotPaving.For(site, false).WalkwayLot;
                    var garageX = site.Layout.Placement.PivotAcross + HousePieces.GarageCenterX(site.BaseId, site.Mirrored);
                    var x = garageX > walkway.CenterX ? walkway.MinX - 0.6 : walkway.MaxX + 0.6;
                    var expected = new PavingPoint(
                        frame.Origin.X + frame.Right.X * x - frame.Facing.X * 3.45,
                        frame.Origin.Z + frame.Right.Z * x - frame.Facing.Z * 3.45);
                    var mine = mailboxes.Where(m => Near(m.Position, expected, 1e-4)).ToList();
                    Assert.That(mine, Has.Count.EqualTo(1), $"{at}: lot {site.Lot.Quadrant}");
                    Assert.That(Near(mine[0].Front, new PavingPoint(frame.Facing.X, frame.Facing.Z), Tolerance),
                        $"{at}: the mailbox faces the road");
                }
            }
        }

        [Test]
        public void AnUnbuiltLot_HasNoMailbox()
        {
            foreach (var type in RoadTypes())
            {
                Assert.That(Of(Props(type, At, FirstBase, false, built: false), StreetPropKind.Mailbox), Is.Empty,
                    type.ToString());
            }
        }

        [Test]
        public void AStraightTile_LampsItsCentreLine_AndOwnsOnlyItsNorthEdge()
        {
            // At (3, -2) the north neighbour (3, -1) comes after it in row-major order, the south one before.
            var props = Props(TileType.StraightNS, At, FirstBase, false);
            foreach (var x in new[] { 3.45, -3.45 })
            {
                Assert.That(HasLampAt(props, new PavingPoint(x, 0), Tolerance), $"the centre line at x {x}");
                Assert.That(HasLampAt(props, new PavingPoint(x, 30), Tolerance), $"the north edge at x {x}");
                Assert.That(HasLampAt(props, new PavingPoint(x, -30), Tolerance), Is.False, $"the south edge at x {x}");
            }

            var eastWest = Props(TileType.StraightEW, At, FirstBase, false);
            foreach (var z in new[] { 3.45, -3.45 })
            {
                Assert.That(HasLampAt(eastWest, new PavingPoint(30, z), Tolerance), $"the east edge at z {z}");
                Assert.That(HasLampAt(eastWest, new PavingPoint(-30, z), Tolerance), Is.False, $"the west edge at z {z}");
            }
        }

        [Test]
        public void ATeesClosedSide_HasALamp_WhereItsTwoLotsMeet()
        {
            var props = Props(TileType.TeeNorth, At, FirstBase, false);
            Assert.That(HasLampAt(props, new PavingPoint(0, -3.45), Tolerance));
            Assert.That(HasLampAt(props, new PavingPoint(0, 3.45), Tolerance), Is.False, "the stem has no lamp at its centre");
        }

        [Test]
        public void ALampOnASharedEdge_IsPlacedOnce_ByTheTileFirstInRowMajorOrder()
        {
            var lower = new TileCoordinate(0, 1);
            var upper = new TileCoordinate(0, 2);
            TileType? Map(TileCoordinate c) => c.Equals(lower) || c.Equals(upper) ? TileType.StraightNS : (TileType?)null;
            var below = StreetPropLayout.ForTile(TileType.StraightNS, lower, Lots(TileType.StraightNS, lower, FirstBase, false), Map);
            var above = StreetPropLayout.ForTile(TileType.StraightNS, upper, Lots(TileType.StraightNS, upper, FirstBase, false), Map);
            var shared = TileGeometry.CenterOf(lower).Z + 30;
            foreach (var x in new[] { 3.45, -3.45 })
            {
                var spot = new PavingPoint(x, shared);
                Assert.That(Of(below, StreetPropKind.LampPost).Count(p => Near(p.Position, spot, Tolerance)), Is.EqualTo(1));
                Assert.That(Of(above, StreetPropKind.LampPost).Count(p => Near(p.Position, spot, Tolerance)), Is.EqualTo(0));
            }
        }

        [Test]
        public void ATileEdgeLine_IsAPropertyLine_WhenALotIsOnEitherSide()
        {
            // A TurnNE keeps NW and SE: at its north edge the east verge is beside its open NE quarter.
            var bend = new TileCoordinate(5, 5);
            var north = new TileCoordinate(5, 6);
            var lots = Lots(TileType.TurnNE, bend, FirstBase, false);
            var alone = StreetPropLayout.ForTile(TileType.TurnNE, bend, lots, _ => null);
            var centre = TileGeometry.CenterOf(bend);
            var east = new PavingPoint(centre.X + 3.45, centre.Z + 30);
            var west = new PavingPoint(centre.X - 3.45, centre.Z + 30);
            Assert.That(Of(alone, StreetPropKind.LampPost).Any(p => Near(p.Position, west, Tolerance)), "its own lot's line");
            Assert.That(Of(alone, StreetPropKind.LampPost).Any(p => Near(p.Position, east, Tolerance)), Is.False,
                "open space on both sides is no property line");

            // A cul-de-sac to the north keeps its SE and SW lots, so its SE lot meets the bend's open NE quarter.
            TileType? Map(TileCoordinate c) => c.Equals(north) ? TileType.CulDeSacSouth : (TileType?)null;
            var withNeighbour = StreetPropLayout.ForTile(TileType.TurnNE, bend, lots, Map);
            Assert.That(Of(withNeighbour, StreetPropKind.LampPost).Any(p => Near(p.Position, east, Tolerance)),
                "a lot on the far side makes it a property line");
        }

        [Test]
        public void LampsOnCurves_StandOnTheGrassStripsCentre_AndOnlyOnGrass()
        {
            var radius = WorldDimensions.RoadBendCornerRadius;
            var outer = radius + 3.45;
            var bendSpot = radius - Math.Sqrt(outer * outer - radius * radius);
            var bend = Props(TileType.TurnNE, At, FirstBase, false);
            Assert.That(HasLampAt(bend, new PavingPoint(0, bendSpot), ArcTolerance), "the NW|SW... SE|SW line on the outer curve");
            Assert.That(HasLampAt(bend, new PavingPoint(bendSpot, 0), ArcTolerance), "the NW|SW line on the outer curve");

            var bulb = WorldDimensions.CulDeSacBulbRadius;
            var back = Math.Sqrt(bulb * bulb - 4.75 * 4.75);
            var ring = bulb - 1.3;
            var bulbSpot = Math.Sqrt(ring * ring - back * back);
            var culDeSac = Props(TileType.CulDeSacNorth, At, FirstBase, false);
            Assert.That(HasLampAt(culDeSac, new PavingPoint(bulbSpot, 0), ArcTolerance), "the NE|SE line round the bulb");
            Assert.That(HasLampAt(culDeSac, new PavingPoint(-bulbSpot, 0), ArcTolerance), "the NW|SW line round the bulb");

            foreach (var config in Configurations().Where(c => TileCatalog.Get(c.Type).RoadEdges.Count <= 2))
            {
                var lots = Lots(config.Type, At, config.BaseId, config.Mirrored, config.LastFacing);
                var surface = StreetSurface.For(config.Type, At, lots.Select(l => StreetPropLayout.ApronOf(l.Site)));
                foreach (var lamp in Of(StreetPropLayout.ForTile(config.Type, At, lots, _ => null), StreetPropKind.LampPost))
                {
                    Assert.That(surface.IsOnGrass(lamp.GroundFootprint),
                        $"{Describe(config.Type, config.BaseId, config.Mirrored, config.LastFacing)}: {lamp}");
                }
            }
        }

        [TestCase(TileType.FourWay, Quadrant.NorthEast)]
        [TestCase(TileType.TeeWest, Quadrant.SouthWest)]
        [TestCase(TileType.StraightNS, Quadrant.NorthEast)]
        [TestCase(TileType.StraightEW, Quadrant.NorthEast)]
        [TestCase(TileType.TurnNE, Quadrant.NorthEast)]
        [TestCase(TileType.TurnSW, Quadrant.SouthEast)]
        [TestCase(TileType.CulDeSacNorth, Quadrant.NorthEast)]
        [TestCase(TileType.CulDeSacSouth, Quadrant.SouthEast)]
        public void TheHydrant_TakesTheFirstCornerWithRoom_ClockwiseFromNorthEast(TileType type, Quadrant corner)
        {
            var hydrants = Of(Props(type, At, FirstBase, false), StreetPropKind.FireHydrant).ToList();
            Assert.That(hydrants, Has.Count.EqualTo(1));
            var local = Local(hydrants[0].Position, At);
            Assert.That(Math.Sign(local.X) == Signs(corner).X && Math.Sign(local.Z) == Signs(corner).Z,
                $"{type}: the hydrant at {local}");
        }

        [Test]
        public void OnAStraight_TheHydrantStandsByTheTileEdge_ClearOfTheEdgesLamp()
        {
            var hydrant = Of(Props(TileType.StraightNS, At, FirstBase, false), StreetPropKind.FireHydrant).Single();
            var lampHalf = StreetPropModels.Width(StreetPropKind.LampPost) / 2.0;
            var hydrantHalf = StreetPropModels.Width(StreetPropKind.FireHydrant) / 2.0;
            var expected = new PavingPoint(3.45, 30 - lampHalf - 0.5 - hydrantHalf);
            Assert.That(Distance(Local(hydrant.Position, At), expected), Is.LessThanOrEqualTo(StepTolerance),
                $"{Local(hydrant.Position, At)}");
            Assert.That(Near(hydrant.Front, new PavingPoint(-1, 0), Tolerance), "facing the road");
        }

        [Test]
        public void OnAFourWay_TheHydrantStandsJustPastTheNewspaperBox()
        {
            foreach (var lastFacing in new[] { false, true })
            {
                var props = Props(TileType.FourWay, At, FirstBase, false, lastFacing);
                var hydrant = Of(props, StreetPropKind.FireHydrant).Single();
                var box = Of(props, StreetPropKind.NewspaperBox).Single();
                var others = props.Where(p => p.Kind != StreetPropKind.FireHydrant).ToList();
                var nearest = others.Min(p => StreetProp.Distance(p.Footprint, hydrant.Footprint));
                Assert.That(nearest, Is.EqualTo(0.5).Within(StepTolerance), $"{hydrant}: as close as the clearance allows");
                var alongBox = Abs(Local(box.Position, At).X) + Abs(Local(box.Position, At).Z) - 3.45;
                var alongHydrant = Abs(Local(hydrant.Position, At).X) + Abs(Local(hydrant.Position, At).Z) - 3.45;
                Assert.That(alongHydrant, Is.GreaterThan(alongBox), "past the box");
            }
        }

        [Test]
        public void EveryRoadTile_HasOneHydrant_ClearOfLandingsEdgesApronsAndProps()
        {
            foreach (var config in Configurations())
            {
                var at = Describe(config.Type, config.BaseId, config.Mirrored, config.LastFacing);
                var lots = Lots(config.Type, At, config.BaseId, config.Mirrored, config.LastFacing);
                var props = StreetPropLayout.ForTile(config.Type, At, lots, _ => null);
                var hydrant = Of(props, StreetPropKind.FireHydrant).ToList();
                Assert.That(hydrant, Has.Count.EqualTo(1), at);
                var footprint = hydrant[0].Footprint;
                foreach (var apron in lots.Select(l => StreetPropLayout.ApronOf(l.Site)))
                {
                    Assert.That(StreetProp.Distance(apron, footprint), Is.GreaterThanOrEqualTo(0.5 - Tolerance),
                        $"{at}: the hydrant in front of a driveway");
                }

                foreach (var other in props.Where(p => p.Kind != StreetPropKind.FireHydrant))
                {
                    Assert.That(StreetProp.Distance(other.Footprint, footprint), Is.GreaterThanOrEqualTo(0.5 - Tolerance),
                        $"{at}: the hydrant by {other}");
                }

                var half = WorldDimensions.TileSize / 2.0;
                foreach (var p in footprint.Select(q => Local(q, At)))
                {
                    Assert.That(Abs(p.X), Is.LessThanOrEqualTo(half - 0.5 + Tolerance), $"{at}: by a tile edge");
                    Assert.That(Abs(p.Z), Is.LessThanOrEqualTo(half - 0.5 + Tolerance), $"{at}: by a tile edge");
                }
            }
        }
    }
}
