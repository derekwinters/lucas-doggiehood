using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Doggiehood.Core.World;
using NUnit.Framework;
using static Doggiehood.Core.Tests.World.StreetPropFixtures;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #812: the props at intersections (docs/specs/world/world-art.md#street-props): a stop sign
    /// on every stopping approach and nowhere else, a lamp on each corner's side strip, one
    /// newspaper box and one bench per intersection on different corners, none in front of a
    /// house.
    /// </summary>
    public class StreetPropCornerTests
    {
        private const double Tolerance = 1e-6;
        private const int FirstBase = 1;

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        [Test]
        public void TheGrassStripsCentre_AndTheSpecsStations()
        {
            Assert.That(StreetPropNumbers.GrassCentre, Is.EqualTo(3.45).Within(Tolerance));
            Assert.That(StreetPropNumbers.LandingEnd, Is.EqualTo(5.75).Within(Tolerance));
            Assert.That(StreetPropNumbers.CornerLampStation, Is.EqualTo(6.25).Within(Tolerance));
            Assert.That(StreetPropNumbers.NewspaperBoxStation, Is.EqualTo(7.75).Within(Tolerance));
            Assert.That(StreetPropNumbers.BenchStation, Is.EqualTo(7.75).Within(Tolerance));
            Assert.That(StreetPropNumbers.StopLineOuterEdge, Is.EqualTo(7.25).Within(Tolerance));
            Assert.That(StreetPropNumbers.StopSignStation, Is.EqualTo(8.25).Within(Tolerance));
        }

        [Test]
        public void TheStopLine_IsTheRoadKitsOwn()
        {
            // The road kit paints the stop line (dh_road_geom.MARKS); the sign is placed from it.
            var source = File.ReadAllText(Path.Combine(RepoRoot(), "art-source", "blender", "environment", "roads",
                "dh_road_geom.py"));
            double Mark(string name) => double.Parse(Regex.Match(source, "\"" + name + "\": ([0-9.]+)").Groups[1].Value,
                System.Globalization.CultureInfo.InvariantCulture);
            Assert.That(StreetPropNumbers.StopLineGap, Is.EqualTo(Mark("stop_gap")).Within(Tolerance));
            Assert.That(StreetPropNumbers.StopLineWidth, Is.EqualTo(Mark("stop_w")).Within(Tolerance));
        }

        [TestCase(TileType.FourWay, new[] { Quadrant.NorthEast, Quadrant.SouthEast, Quadrant.SouthWest, Quadrant.NorthWest })]
        [TestCase(TileType.TeeNorth, new[] { Quadrant.NorthEast, Quadrant.NorthWest })]
        [TestCase(TileType.TeeSouth, new[] { Quadrant.SouthEast, Quadrant.SouthWest })]
        [TestCase(TileType.TeeEast, new[] { Quadrant.NorthEast, Quadrant.SouthEast })]
        [TestCase(TileType.TeeWest, new[] { Quadrant.SouthWest, Quadrant.NorthWest })]
        [TestCase(TileType.StraightNS, new Quadrant[0])]
        [TestCase(TileType.TurnNE, new Quadrant[0])]
        [TestCase(TileType.CulDeSacNorth, new Quadrant[0])]
        public void AnIntersectionsCorners_AreItsRealCorners_ClockwiseFromNorthEast(TileType type, Quadrant[] corners)
        {
            Assert.That(StreetPropLayout.IntersectionCorners(type), Is.EqualTo(corners));
        }

        [Test]
        public void EveryIntersectionCorner_HasALot()
        {
            // So no bench ever stands on an open-space corner today (world-art.md).
            foreach (var type in IntersectionTypes())
            {
                foreach (var corner in StreetPropLayout.IntersectionCorners(type))
                {
                    Assert.That(TileLotCatalog.LotsFor(type).ContainsKey(corner), $"{type} {corner}");
                }
            }
        }

        [Test]
        public void StopSigns_StandOnExactlyTheStoppingApproaches_InTheRightHandStrip_OneMetreBehindTheStopLine()
        {
            foreach (var type in RoadTypes())
            {
                var signs = Props(type, At, FirstBase, false).Where(p => p.Kind == StreetPropKind.StopSign).ToList();
                var stops = IntersectionStops.StoppingApproaches(type);
                Assert.That(signs, Has.Count.EqualTo(stops.Count), $"{type}: one sign per stop line");
                foreach (var edge in stops)
                {
                    var d = Dir(edge);
                    var right = new PavingPoint(-d.Z, d.X);
                    var expected = d * 8.25 + right * 3.45;
                    var sign = signs.Where(s => Near(Local(s.Position, At), expected, Tolerance)).ToList();
                    Assert.That(sign, Has.Count.EqualTo(1), $"{type} {edge}: the sign on the stop line's right");
                    Assert.That(Near(sign[0].Front, d, Tolerance), $"{type} {edge}: it faces the traffic coming in");
                }
            }
        }

        [Test]
        public void EveryIntersection_HasOneNewspaperBoxAndOneBench_OnDifferentCorners()
        {
            foreach (var type in IntersectionTypes())
            {
                var corners = StreetPropLayout.IntersectionCorners(type);
                Assert.That(StreetPropLayout.NewspaperBoxCorner(type), Is.EqualTo(corners[0]), type.ToString());
                for (var col = -4; col <= 4; col++)
                {
                    var at = new TileCoordinate(col, col * 3 + 1);
                    var bench = StreetPropLayout.BenchCorner(type, at);
                    Assert.That(bench, Is.Not.Null, type.ToString());
                    Assert.That(corners, Does.Contain(bench.Value), type.ToString());
                    Assert.That(bench, Is.Not.EqualTo(StreetPropLayout.NewspaperBoxCorner(type)), $"{type}: never shared");
                    Assert.That(StreetPropLayout.BenchCorner(type, at), Is.EqualTo(bench), "the same seed, the same corner");

                    var props = Props(type, at, FirstBase, false);
                    Assert.That(props.Count(p => p.Kind == StreetPropKind.Bench), Is.EqualTo(1), type.ToString());
                    Assert.That(props.Count(p => p.Kind == StreetPropKind.NewspaperBox), Is.EqualTo(1), type.ToString());
                }
            }

            foreach (var type in RoadTypes().Except(IntersectionTypes()))
            {
                Assert.That(StreetPropLayout.NewspaperBoxCorner(type), Is.Null, type.ToString());
                Assert.That(StreetPropLayout.BenchCorner(type, At), Is.Null, type.ToString());
                var props = Props(type, At, FirstBase, false);
                Assert.That(props.Where(p => p.Kind == StreetPropKind.Bench || p.Kind == StreetPropKind.NewspaperBox),
                    Is.Empty, type.ToString());
            }
        }

        [Test]
        public void TheBenchCorner_VariesWithTheTile()
        {
            var seen = new HashSet<Quadrant>();
            for (var col = -6; col <= 6; col++)
            for (var row = -6; row <= 6; row++)
            {
                seen.Add(StreetPropLayout.BenchCorner(TileType.FourWay, new TileCoordinate(col, row)).Value);
            }

            Assert.That(seen, Is.EquivalentTo(new[] { Quadrant.SouthEast, Quadrant.SouthWest, Quadrant.NorthWest }));
        }

        /// <summary>The corner's side strip: along the road the corner lot's house does not face,
        /// on the lot's side.</summary>
        private static (PavingPoint Along, PavingPoint Side) SideStrip(StreetPropLot lot)
        {
            var (sx, sz) = Signs(lot.Site.Lot.Quadrant);
            var ns = new PavingPoint(0, sz);
            var ew = new PavingPoint(sx, 0);
            // A lot facing east or west looks at the north–south road, so its side street runs east–west.
            return lot.Site.Frame.Facing.X != 0f ? (ew, ns) : (ns, ew);
        }

        [Test]
        public void CornerLampsAndTheNewspaperBox_StandOnTheCornersSideStrip_CentredInTheGrass()
        {
            foreach (var type in IntersectionTypes())
            foreach (var lastFacing in new[] { false, true })
            {
                var lots = Lots(type, At, FirstBase, false, lastFacing);
                var props = StreetPropLayout.ForTile(type, At, lots, _ => null);
                foreach (var corner in StreetPropLayout.IntersectionCorners(type))
                {
                    var (along, side) = SideStrip(lots.Single(l => l.Site.Lot.Quadrant == corner));
                    var at = $"{type} {corner} {(lastFacing ? "last" : "first")} facing";
                    var lamp = along * 6.25 + side * 3.45;
                    Assert.That(props.Count(p => p.Kind == StreetPropKind.LampPost && Near(Local(p.Position, At), lamp, Tolerance)),
                        Is.EqualTo(1), at + ": the corner lamp");
                    Assert.That(props.Single(p => p.Kind == StreetPropKind.LampPost && Near(Local(p.Position, At), lamp, Tolerance)).Front,
                        Is.EqualTo(side * -1.0).Using<PavingPoint>((a, b) => Near(a, b, Tolerance)), at + ": facing the road");
                    if (corner == StreetPropLayout.NewspaperBoxCorner(type))
                    {
                        var box = props.Single(p => p.Kind == StreetPropKind.NewspaperBox);
                        Assert.That(Near(Local(box.Position, At), along * 7.75 + side * 3.45, Tolerance), at + ": the box");
                    }

                    if (corner == StreetPropLayout.BenchCorner(type, At))
                    {
                        var bench = props.Single(p => p.Kind == StreetPropKind.Bench);
                        var across = 5.75 + 0.3 + StreetPropModels.Depth(StreetPropKind.Bench) / 2.0;
                        Assert.That(Near(Local(bench.Position, At), along * 7.75 + side * across, Tolerance), at + ": the bench");
                        Assert.That(Near(bench.Front, side * -1.0, Tolerance), at + ": the bench faces the road");
                    }
                }
            }
        }

        [Test]
        public void NoCornerProp_StandsInFrontOfAHouse()
        {
            foreach (var config in Configurations().Where(c => IntersectionTypes().Contains(c.Type)))
            {
                var lots = Lots(config.Type, At, config.BaseId, config.Mirrored, config.LastFacing);
                var props = StreetPropLayout.ForTile(config.Type, At, lots, _ => null);
                foreach (var prop in props.Where(p => p.Kind == StreetPropKind.LampPost || p.Kind == StreetPropKind.NewspaperBox
                             || p.Kind == StreetPropKind.Bench || p.Kind == StreetPropKind.FireHydrant))
                {
                    var local = Local(prop.Position, At);
                    var lot = lots.SingleOrDefault(l =>
                    {
                        var (sx, sz) = Signs(l.Site.Lot.Quadrant);
                        return local.X * sx > 0 && local.Z * sz > 0;
                    });
                    if (lot == null) continue; // a tile-edge or property-line lamp off the corners' lots
                    var frame = lot.Site.Frame;
                    var fromFacedRoad = -((prop.Position.X - frame.Origin.X) * frame.Facing.X
                        + (prop.Position.Z - frame.Origin.Z) * frame.Facing.Z);
                    if (prop.Kind == StreetPropKind.LampPost && Abs(fromFacedRoad - 3.45) < Tolerance
                        && Abs(Abs(local.X) + Abs(local.Z) - 3.45 - 30) < Tolerance)
                    {
                        continue; // a tile-edge lamp at the lot's corner of the tile
                    }

                    Assert.That(fromFacedRoad, Is.GreaterThan(StreetPropNumbers.LandingEnd),
                        $"{Describe(config.Type, config.BaseId, config.Mirrored, config.LastFacing)}: {prop.Kind} at {local}");
                }
            }
        }
    }
}
