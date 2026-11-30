using System;

namespace Doggiehood.Core.World
{
    /// <summary>The two approved backyard pool models (#741).</summary>
    public enum PoolShape
    {
        Round,
        Oval,
    }

    /// <summary>A pool model's real ground footprint at yaw 0, metres (#741,
    /// docs/specs/world/world-art.md): width across X, depth along Z.</summary>
    public readonly struct PoolModel
    {
        public PoolShape Shape { get; }
        public float FootprintWidth { get; }
        public float FootprintDepth { get; }

        public PoolModel(PoolShape shape, float footprintWidth, float footprintDepth)
        {
            Shape = shape;
            FootprintWidth = footprintWidth;
            FootprintDepth = footprintDepth;
        }
    }

    public static class PoolModels
    {
        public const float RoundFootprintWidth = 5.21f;
        public const float RoundFootprintDepth = 5.99f;
        public const float OvalFootprintWidth = 6.21f;
        public const float OvalFootprintDepth = 3.97f;

        public static PoolModel For(PoolShape shape)
        {
            switch (shape)
            {
                case PoolShape.Round:
                    return new PoolModel(shape, RoundFootprintWidth, RoundFootprintDepth);
                case PoolShape.Oval:
                    return new PoolModel(shape, OvalFootprintWidth, OvalFootprintDepth);
                default:
                    throw new ArgumentOutOfRangeException(nameof(shape), shape, "Unknown pool shape.");
            }
        }
    }

    /// <summary>The pool's reserved slot on a lot (#978): its shape, centre, yaw and the
    /// rectangle its real footprint covers at that yaw. Lot space (see <see cref="LotShape"/>).</summary>
    public readonly struct PoolSlot
    {
        public PoolShape Shape { get; }
        public float CenterX { get; }
        public float CenterY { get; }
        public float YawDegrees { get; }
        public HouseRect Footprint { get; }

        public PoolSlot(PoolShape shape, float centerX, float centerY, float yawDegrees, HouseRect footprint)
        {
            Shape = shape;
            CenterX = centerX;
            CenterY = centerY;
            YawDegrees = yawDegrees;
            Footprint = footprint;
        }
    }
}
