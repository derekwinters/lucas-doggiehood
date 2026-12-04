using System;

namespace Doggiehood.Core.World
{
    /// <summary>An axis-aligned rectangle on the ground, in metres (#778).
    /// In house-local space X runs across the house (piece side +X) and Y
    /// front to back, as in art-source/blender/bases_stats.json; in lot space
    /// X runs across the lot from its centre line and Y is the distance from
    /// the faced road's centre line.</summary>
    public readonly struct HouseRect
    {
        public float MinX { get; }
        public float MaxX { get; }
        public float MinY { get; }
        public float MaxY { get; }

        public HouseRect(float minX, float maxX, float minY, float maxY)
        {
            if (maxX < minX) throw new ArgumentException("MaxX must not be below MinX.", nameof(maxX));
            if (maxY < minY) throw new ArgumentException("MaxY must not be below MinY.", nameof(maxY));
            MinX = minX;
            MaxX = maxX;
            MinY = minY;
            MaxY = maxY;
        }

        public float CenterX => (MinX + MaxX) / 2f;

        /// <summary>The size across (X).</summary>
        public float Width => MaxX - MinX;

        /// <summary>The size front to back (Y).</summary>
        public float Height => MaxY - MinY;

        /// <summary>The same rectangle flipped left to right (X negated).</summary>
        public HouseRect MirroredX() => new HouseRect(-MaxX, -MinX, MinY, MaxY);

        public HouseRect Translated(float dx, float dy) => new HouseRect(MinX + dx, MaxX + dx, MinY + dy, MaxY + dy);

        public HouseRect Union(HouseRect other) => new HouseRect(
            Math.Min(MinX, other.MinX), Math.Max(MaxX, other.MaxX),
            Math.Min(MinY, other.MinY), Math.Max(MaxY, other.MaxY));

        /// <summary>True when <paramref name="other"/> lies inside this rectangle (touching edges count).</summary>
        public bool Contains(HouseRect other) =>
            other.MinX >= MinX - ContainsTolerance && other.MaxX <= MaxX + ContainsTolerance
            && other.MinY >= MinY - ContainsTolerance && other.MaxY <= MaxY + ContainsTolerance;

        private const float ContainsTolerance = 0.0001f;

        /// <summary>True when the two rectangles share area (touching edges do not count).</summary>
        public bool Overlaps(HouseRect other) =>
            MinX < other.MaxX && other.MinX < MaxX && MinY < other.MaxY && other.MinY < MaxY;
    }
}
