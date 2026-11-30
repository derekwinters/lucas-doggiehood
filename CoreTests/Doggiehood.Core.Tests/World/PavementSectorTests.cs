using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#838: the quarter-disc a bend's curved pavement occupies.</summary>
    public class PavementSectorTests
    {
        private const float Radius = 10f;
        private const float Tolerance = 0.001f;
        private const float InsideOffset = -3f;
        private const float BeyondRadius = -14f;
        private const float OutsideQuadrant = 4f;
        private const float RightAngleDistance = 3f;
        private const float HypotenuseOfThreeFour = 5f;
        private const float FourOffset = 4f;

        private static readonly PavementSector Sector =
            new PavementSector(new GridPoint(0f, 0f), Radius, 1f, 1f);

        [Test]
        public void DistanceTo_IsZero_InsideTheQuarterDisc()
        {
            Assert.That(Sector.DistanceTo(new GridPoint(InsideOffset, InsideOffset)), Is.EqualTo(0f));
        }

        [Test]
        public void DistanceTo_MeasuresFromTheArc_PastTheRadius()
        {
            Assert.That(Sector.DistanceTo(new GridPoint(BeyondRadius, 0f)),
                Is.EqualTo(-BeyondRadius - Radius).Within(Tolerance));
        }

        [Test]
        public void DistanceTo_MeasuresFromTheStraightEdge_OutsideTheQuadrant()
        {
            Assert.That(Sector.DistanceTo(new GridPoint(OutsideQuadrant, -RightAngleDistance)),
                Is.EqualTo(OutsideQuadrant).Within(Tolerance));
        }

        [Test]
        public void DistanceTo_IsPointToApex_InTheOppositeQuadrant()
        {
            Assert.That(Sector.DistanceTo(new GridPoint(RightAngleDistance, FourOffset)),
                Is.EqualTo(HypotenuseOfThreeFour).Within(Tolerance));
        }
    }
}
