using System.Linq;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #809 / #837: the one Core rule naming each intersection's stopping
    /// approaches. A tee stops only its stem (the side street); a four-way is an
    /// all-way stop; every other tile has no intersection, so nothing stops.
    /// The road kit's stop lines and #812's stop signs both come from this rule
    /// (world-art.md: a stop line is drawn only where a stop sign stands).
    /// </summary>
    public class IntersectionStopsTests
    {
        [TestCase(TileType.TeeNorth, TileEdge.North)]
        [TestCase(TileType.TeeSouth, TileEdge.South)]
        [TestCase(TileType.TeeEast, TileEdge.East)]
        [TestCase(TileType.TeeWest, TileEdge.West)]
        public void Tee_StopsOnlyItsStem(TileType type, TileEdge stem)
        {
            Assert.That(IntersectionStops.StoppingApproaches(type), Is.EqualTo(new[] { stem }));
        }

        [Test]
        public void FourWay_StopsEveryApproach()
        {
            Assert.That(IntersectionStops.StoppingApproaches(TileType.FourWay),
                Is.EquivalentTo(new[] { TileEdge.North, TileEdge.South, TileEdge.East, TileEdge.West }));
        }

        [TestCase(TileType.StraightNS)]
        [TestCase(TileType.StraightEW)]
        [TestCase(TileType.TurnNE)]
        [TestCase(TileType.TurnNW)]
        [TestCase(TileType.TurnSE)]
        [TestCase(TileType.TurnSW)]
        [TestCase(TileType.CulDeSacNorth)]
        [TestCase(TileType.CulDeSacSouth)]
        [TestCase(TileType.CulDeSacEast)]
        [TestCase(TileType.CulDeSacWest)]
        [TestCase(TileType.GreenSpace)]
        public void NonIntersectionTiles_HaveNoStops(TileType type)
        {
            Assert.That(IntersectionStops.StoppingApproaches(type), Is.Empty);
        }

        [Test]
        public void EveryStoppingApproach_IsARoadEdgeOfItsTile()
        {
            foreach (var type in TileCatalog.Types)
            {
                var roads = TileCatalog.Get(type).RoadEdges.ToList();
                foreach (var edge in IntersectionStops.StoppingApproaches(type))
                {
                    Assert.That(roads, Does.Contain(edge), type + " stops on " + edge + ", which has no road");
                }
            }
        }
    }
}
