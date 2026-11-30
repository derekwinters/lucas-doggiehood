namespace Doggiehood.Core.World
{
    /// <summary>The three lot kinds a house can stand on (#778).</summary>
    public enum LotKind
    {
        /// <summary>The four lots on the origin four-way.</summary>
        Starter,
        /// <summary>A lot on an unlocked tile that is not a dead end; worst case a corner lot.</summary>
        Zone,
        /// <summary>A kept quadrant of a dead-end tile.</summary>
        CulDeSac,
    }

    /// <summary>The rectangle a house and its pieces must stay inside (#778):
    /// across the lot between the side fences (centred on 0), and in depth from
    /// the faced road's centre line (sidewalk's outer edge to the rear fence).</summary>
    public readonly struct LotEnvelope
    {
        public float Width { get; }
        public float FrontDepth { get; }
        public float RearDepth { get; }

        public LotEnvelope(float width, float frontDepth, float rearDepth)
        {
            Width = width;
            FrontDepth = frontDepth;
            RearDepth = rearDepth;
        }

        public float Depth => RearDepth - FrontDepth;

        /// <summary>True when a lot-space rectangle (X across from the centre line, Y depth) is inside.</summary>
        public bool Contains(HouseRect lotRect) =>
            lotRect.MinX >= -Width / 2f && lotRect.MaxX <= Width / 2f
            && lotRect.MinY >= FrontDepth && lotRect.MaxY <= RearDepth;
    }

    /// <summary>The envelope of each lot kind, derived from the fence and street
    /// numbers Core already has (docs/specs/world/house-design.md#lot-envelopes).</summary>
    public static class LotEnvelopes
    {
        private const float QuadrantSide = WorldDimensions.TileSize / 2f;

        /// <summary>The rear fence, from the faced road's centre line.</summary>
        public const float RearFenceDepth = QuadrantSide - LotFence.BoundaryOffset;

        private const float SideRoadFenceOffset = LotBounds.StreetCorridorInset + LotFence.BoundaryOffset;
        private const float NeighbourFenceOffset = LotFence.BoundaryOffset;
        private const float NoSideRoadWidth = QuadrantSide - NeighbourFenceOffset - NeighbourFenceOffset;
        private const float SideRoadWidth = QuadrantSide - LotFence.BoundaryOffset - SideRoadFenceOffset;

        public static LotEnvelope For(LotKind kind)
        {
            var width = kind == LotKind.CulDeSac ? NoSideRoadWidth : SideRoadWidth;
            return new LotEnvelope(width, LotBounds.StreetCorridorInset, RearFenceDepth);
        }
    }
}
