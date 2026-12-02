using System;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// #930: how far round a rolling wheel has turned, derived from the
    /// distance the vehicle has driven — a wheel of radius r turns
    /// <c>distance / r</c> radians — so the wheels turn in step with the
    /// truck's speed and stop when it stops. The Unity layer feeds it the
    /// distance moved each frame and sets the wheel's rotation from
    /// <see cref="AngleDegrees"/>.
    /// </summary>
    public sealed class WheelRoll
    {
        private const double DegreesPerTurn = 360.0;
        private const double DegreesPerRadian = 180.0 / Math.PI;

        private readonly float radius;
        private double angleDegrees;

        public WheelRoll(float radius)
        {
            this.radius = radius;
        }

        /// <summary>The wheel's turn, 0 (inclusive) to 360 (exclusive)
        /// degrees; positive rolls the vehicle forward.</summary>
        public float AngleDegrees => (float)angleDegrees;

        /// <summary>Rolls the wheel forward by <paramref name="distance"/>
        /// metres. A non-positive distance (standing still) leaves it as it is.</summary>
        public void Advance(float distance)
        {
            if (distance <= 0f || radius <= 0f)
            {
                return;
            }

            angleDegrees = (angleDegrees + distance / radius * DegreesPerRadian) % DegreesPerTurn;
        }
    }
}
