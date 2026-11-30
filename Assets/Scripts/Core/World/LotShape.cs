using System;

namespace Doggiehood.Core.World
{
    /// <summary>A rectangle or a circle on the ground in lot space (#978): X across
    /// from the lot's centre line, Y the distance from the faced road's centre line.
    /// What a lot layout reserves is one of these.</summary>
    public readonly struct LotShape
    {
        /// <summary>Overlaps smaller than this are touching, not overlapping.</summary>
        private const float Tolerance = 0.0001f;

        public HouseRect Bounds { get; }
        public bool IsCircle { get; }
        public float CenterX { get; }
        public float CenterY { get; }
        public float Radius { get; }

        private LotShape(HouseRect bounds, bool isCircle, float centerX, float centerY, float radius)
        {
            Bounds = bounds;
            IsCircle = isCircle;
            CenterX = centerX;
            CenterY = centerY;
            Radius = radius;
        }

        public static LotShape Rect(HouseRect rect) =>
            new LotShape(rect, false, rect.CenterX, (rect.MinY + rect.MaxY) / 2f, 0f);

        public static LotShape Circle(float centerX, float centerY, float radius) =>
            new LotShape(new HouseRect(centerX - radius, centerX + radius, centerY - radius, centerY + radius),
                true, centerX, centerY, radius);

        public bool Overlaps(LotShape other)
        {
            if (IsCircle && other.IsCircle)
            {
                var dx = CenterX - other.CenterX;
                var dy = CenterY - other.CenterY;
                var reach = Radius + other.Radius - Tolerance;
                return dx * dx + dy * dy < reach * reach;
            }

            if (IsCircle) return CircleOverlapsRect(this, other.Bounds);
            if (other.IsCircle) return CircleOverlapsRect(other, Bounds);

            return Bounds.MinX < other.Bounds.MaxX - Tolerance && other.Bounds.MinX < Bounds.MaxX - Tolerance
                && Bounds.MinY < other.Bounds.MaxY - Tolerance && other.Bounds.MinY < Bounds.MaxY - Tolerance;
        }

        private static bool CircleOverlapsRect(LotShape circle, HouseRect rect)
        {
            var nearestX = Math.Max(rect.MinX, Math.Min(circle.CenterX, rect.MaxX));
            var nearestY = Math.Max(rect.MinY, Math.Min(circle.CenterY, rect.MaxY));
            var dx = circle.CenterX - nearestX;
            var dy = circle.CenterY - nearestY;
            var reach = circle.Radius - Tolerance;
            return dx * dx + dy * dy < reach * reach;
        }

        public override string ToString() => IsCircle
            ? $"circle({CenterX:0.##}, {CenterY:0.##}, r{Radius:0.##})"
            : $"rect(x {Bounds.MinX:0.##}..{Bounds.MaxX:0.##}, y {Bounds.MinY:0.##}..{Bounds.MaxY:0.##})";
    }
}
