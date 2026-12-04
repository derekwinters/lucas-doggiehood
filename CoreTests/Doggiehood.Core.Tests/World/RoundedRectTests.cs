using System;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#926: the one outline both pools' water, rim and swim loop are drawn with —
    /// a rectangle's core grown by a radius, turned to an axis. A circle is the case whose
    /// core is a point.</summary>
    public class RoundedRectTests
    {
        private const float Tolerance = 0.0005f;

        private static readonly GridPoint Centre = new GridPoint(4f, -7f);

        // Long axis along world +Z: local +u is world +Z, local +v is world -X.
        private static readonly GridPoint AlongZ = new GridPoint(0f, 1f);

        private static readonly RoundedRect Oval = new RoundedRect(Centre, AlongZ, 2.55f, 1.05f, 0.45f);
        private static readonly RoundedRect Circle = new RoundedRect(Centre, new GridPoint(1f, 0f), 0f, 0f, 2.5f);

        private static float Distance(GridPoint a, GridPoint b) =>
            (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

        [Test]
        public void SignedDistance_IsNegativeInside_ZeroOnTheOutline_AndTheGapOutside()
        {
            Assert.AreEqual(-1.5f, Oval.SignedDistance(Centre), Tolerance, "the short half-width in from the middle");
            Assert.AreEqual(0f, Oval.SignedDistance(new GridPoint(Centre.X, Centre.Z + 3f)), Tolerance, "the end of the long axis");
            Assert.AreEqual(0f, Oval.SignedDistance(new GridPoint(Centre.X + 1.5f, Centre.Z)), Tolerance, "the side");
            Assert.AreEqual(1f, Oval.SignedDistance(new GridPoint(Centre.X - 2.5f, Centre.Z + 1f)), Tolerance, "a metre off the side");
            var corner = new GridPoint(Centre.X - 1.05f - 0.6f, Centre.Z + 2.55f + 0.8f);
            Assert.AreEqual(1f - 0.45f, Oval.SignedDistance(corner), Tolerance, "off a rounded corner, measured to the arc");
            Assert.AreEqual(1f, Circle.SignedDistance(new GridPoint(Centre.X + 3.5f, Centre.Z)), Tolerance);
        }

        [Test]
        public void Grown_PushesTheOutlineOutAllRound()
        {
            var rim = Oval.Grown(0.105f);
            foreach (var angle in new[] { 0f, 0.7f, 1.6f, 2.9f, 4.1f, 5.5f })
            {
                var p = new GridPoint(Centre.X + 5f * (float)Math.Cos(angle), Centre.Z + 5f * (float)Math.Sin(angle));
                Assert.AreEqual(Oval.SignedDistance(p) - 0.105f, rim.SignedDistance(p), Tolerance, angle.ToString());
            }
        }

        [Test]
        public void ThePerimeter_IsTheCoresSidesAndOneFullCircle()
        {
            Assert.AreEqual(4f * 2.55f + 4f * 1.05f + 2f * (float)Math.PI * 0.45f, Oval.Perimeter, Tolerance);
            Assert.AreEqual(2f * (float)Math.PI * 2.5f, Circle.Perimeter, Tolerance);
        }

        [Test]
        public void PointAt_WalksTheOutlineAnticlockwise_OnItWithItsOutwardNormal_AndBackToTheStart()
        {
            foreach (var shape in new[] { Oval, Circle })
            {
                const int samples = 400;
                var previous = shape.PointAt(0f);
                for (var i = 1; i <= samples; i++)
                {
                    var p = shape.PointAt((float)i / samples);
                    Assert.AreEqual(0f, shape.SignedDistance(p.Point), Tolerance, "on the outline");
                    Assert.AreEqual(1f, (float)Math.Sqrt(p.Normal.X * p.Normal.X + p.Normal.Z * p.Normal.Z), Tolerance);
                    var probe = new GridPoint(p.Point.X + p.Normal.X * 0.3f, p.Point.Z + p.Normal.Z * 0.3f);
                    Assert.AreEqual(0.3f, shape.SignedDistance(probe), Tolerance, "the normal points straight out");
                    // Anticlockwise from +X toward +Z: the tangent is the normal turned a quarter that way.
                    Assert.AreEqual(-p.Normal.Z, p.Tangent.X, Tolerance);
                    Assert.AreEqual(p.Normal.X, p.Tangent.Z, Tolerance);
                    Assert.Less(Distance(p.Point, previous.Point), shape.Perimeter / samples * 1.01f, "evenly by length");
                    previous = p;
                }

                Assert.Less(Distance(shape.PointAt(1f).Point, shape.PointAt(0f).Point), Tolerance, "a closed loop");
            }
        }

        [Test]
        public void ParamOf_FindsThePointOfTheOutlineNearestAPoint()
        {
            foreach (var shape in new[] { Oval, Circle })
            {
                foreach (var angle in new[] { 0.1f, 1.2f, 2.2f, 3.3f, 4.6f, 5.8f })
                {
                    var far = new GridPoint(Centre.X + 6f * (float)Math.Cos(angle), Centre.Z + 6f * (float)Math.Sin(angle));
                    var nearest = shape.PointAt(shape.ParamOf(far)).Point;
                    Assert.AreEqual(shape.SignedDistance(far), Distance(far, nearest), Tolerance,
                        $"{angle}: the outline point it names is the nearest one");
                }
            }
        }
    }
}
