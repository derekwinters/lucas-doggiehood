using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#930: the delivery truck's wheels turn in step with how far it
    /// has driven, and not at all while it stands still.</summary>
    public class WheelRollTests
    {
        private const float Radius = 0.5f;
        private const float Tolerance = 0.001f;

        [Test]
        public void ANewWheelHasNotTurned()
        {
            Assert.That(new WheelRoll(Radius).AngleDegrees, Is.EqualTo(0f));
        }

        [Test]
        public void RollingHalfACircumference_TurnsTheWheelHalfAWay()
        {
            var wheel = new WheelRoll(Radius);

            wheel.Advance((float)System.Math.PI * Radius);

            Assert.That(wheel.AngleDegrees, Is.EqualTo(180f).Within(Tolerance));
        }

        [Test]
        public void TheAngleIsTheDistanceDrivenOverTheRadius_HoweverTheDistanceIsSplitUp()
        {
            var once = new WheelRoll(Radius);
            var inSteps = new WheelRoll(Radius);

            once.Advance(Radius);
            for (var i = 0; i < 4; i++)
            {
                inSteps.Advance(Radius / 4f);
            }

            var oneRadian = (float)(180.0 / System.Math.PI);
            Assert.That(once.AngleDegrees, Is.EqualTo(oneRadian).Within(Tolerance));
            Assert.That(inSteps.AngleDegrees, Is.EqualTo(once.AngleDegrees).Within(Tolerance));
        }

        [Test]
        public void AFullTurnWrapsBackToZero_SoTheAngleNeverGrowsWithoutBound()
        {
            var wheel = new WheelRoll(Radius);

            wheel.Advance(2f * (float)System.Math.PI * Radius * 3f + Radius);

            Assert.That(wheel.AngleDegrees, Is.GreaterThanOrEqualTo(0f).And.LessThan(360f));
            Assert.That(wheel.AngleDegrees, Is.EqualTo((float)(180.0 / System.Math.PI)).Within(Tolerance));
        }

        [Test]
        public void StandingStill_LeavesTheWheelWhereItIs()
        {
            var wheel = new WheelRoll(Radius);
            wheel.Advance(Radius);
            var before = wheel.AngleDegrees;

            wheel.Advance(0f);
            wheel.Advance(-1f);

            Assert.That(wheel.AngleDegrees, Is.EqualTo(before),
                "a stopped truck's wheels stop; a non-positive step never turns them");
        }

        [Test]
        public void TheTruckWheelUsesTheModelsWheelRadius()
        {
            Assert.That(Doggiehood.Core.Art.DeliveryTruckModel.WheelRadius, Is.EqualTo(0.42f),
                "the Blender truck's wheels are 0.42 m in radius (#924)");
        }
    }
}
