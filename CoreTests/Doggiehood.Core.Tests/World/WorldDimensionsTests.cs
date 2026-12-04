using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    public class WorldDimensionsTests
    {
        [Test]
        public void LockedStandardDimensions_MatchTheDesignedValues()
        {
            // #105: the locked standard-world-dimension constants, in
            // meters, that the tile catalog (docs/specs/world/tile-catalog.md)
            // and future rendering (#106, #109) are built from.
            Assert.That(WorldDimensions.TileSize, Is.EqualTo(60f));
            Assert.That(WorldDimensions.RoadWidth, Is.EqualTo(6f));
            // 0.75m: Derek's midpoint request (2026-07-13, in conversation,
            // Editor review). At 0m verge (his earlier same-day decision,
            // superseding the original #106 1.5m) the dogs walked at 4m —
            // "a little too close to the road"; at the original 1.5m they
            // walked at 5.5m. The midpoint puts the sidewalk centerline at
            // RoadWidth/2 + 0.75 + SidewalkWidth/2 = 4.75m — still inside
            // the kit tile's modeled 3-5m pavement band, near its outer
            // edge. This is a logical setback for dog placement; the kit
            // tiles render no grass strip (visuals unchanged).
            Assert.That(WorldDimensions.GrassVergeWidth, Is.EqualTo(0.75f));
            Assert.That(WorldDimensions.SidewalkWidth, Is.EqualTo(2f));
            Assert.That(WorldDimensions.CrosswalkWidth, Is.EqualTo(3f));
            Assert.That(WorldDimensions.CulDeSacBulbRadius, Is.EqualTo(9f));
        }

        [Test]
        public void SidewalkSurfaceHeight_IsTheTopOfTheDrawnConcrete()
        {
            // #839: dogs walk on the approved flat-curb concrete (#803/#810),
            // whose top is 0.012 m above the lawn — not the retired Kenney
            // kit's 0.2 m raised curb. Invariant: a dog's walking height on a
            // paved surface equals the top of the model drawn there.
            Assert.That(WorldDimensions.SidewalkSurfaceHeight, Is.EqualTo(0.012f));
            Assert.That(WorldDimensions.SidewalkSurfaceHeight, Is.EqualTo(PavingNumbers.SurfaceHeight),
                "the walking height is the drawn paving's own top, not a second copy of it");
        }

        [Test]
        public void RoadBendCornerRadius_IsTheRoadKitBendsCentrelineArc()
        {
            // #581/#809: the plain Turn* corner radius. The Blender road kit
            // draws a bend's asphalt between the 2m and 8m arcs about the tile
            // corner, so its road centerline is the 5m midline arc.
            Assert.That(WorldDimensions.RoadBendCornerRadius, Is.EqualTo(5f));
            Assert.That(WorldDimensions.RoadBendCornerRadius - WorldDimensions.RoadWidth / 2f,
                Is.EqualTo(2f), "the bend's inner asphalt edge");
            Assert.That(WorldDimensions.RoadBendCornerRadius + WorldDimensions.RoadWidth / 2f,
                Is.EqualTo(8f), "the bend's outer asphalt edge");
        }
    }
}
