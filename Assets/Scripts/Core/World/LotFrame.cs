using System;
using System.Collections.Generic;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// A lot's own lot-space frame in the world (#1111): its real envelope and
    /// side street, read from the lot's own roads and side fences rather than a
    /// worst-case width per lot kind (docs/specs/world/house-design.md#placement-on-the-lot).
    ///
    /// Lot space is the one <see cref="LotLayout"/> and <see cref="HouseLotPlacement"/>
    /// use: X across from the centre line between the two side fences, Y the
    /// distance from the faced road's centre line. Lot +X is the facing turned
    /// the way a Blender model is turned (<see cref="Art.BlenderModelAxes"/>), so
    /// a base drawn by its yaw alone has its +X pieces on lot +X.
    /// </summary>
    public readonly struct LotFrame
    {
        private const float SideStreetTolerance = 0.001f;

        /// <summary>The street-ward facing, a cardinal unit direction.</summary>
        public GridPoint Facing { get; }

        /// <summary>Lot +X in the world.</summary>
        public GridPoint Right { get; }

        /// <summary>Lot (0, 0) in the world: the faced road's centre line, on the lot's centre line.</summary>
        public GridPoint Origin { get; }

        public LotEnvelope Envelope { get; }
        public LotSideStreet SideStreet { get; }

        private LotFrame(GridPoint facing, GridPoint right, GridPoint origin, LotEnvelope envelope, LotSideStreet sideStreet)
        {
            Facing = facing;
            Right = right;
            Origin = origin;
            Envelope = envelope;
            SideStreet = sideStreet;
        }

        /// <summary>The frame of <paramref name="lot"/>, facing <paramref name="facing"/>,
        /// with its fences traced against <paramref name="roads"/> (<see cref="LotBounds.RoadsFor"/>).</summary>
        public static LotFrame For(HouseLot lot, IReadOnlyList<Road> roads, GridPoint facing)
        {
            if (lot == null) throw new ArgumentNullException(nameof(lot));
            if (roads == null) throw new ArgumentNullException(nameof(roads));

            var right = new GridPoint(-facing.Z, facing.X);
            var quadrant = LotBounds.QuadrantBounds(lot);
            var cleared = LotBounds.ClearRoadCorridors(quadrant, roads);
            var fence = new LotRect(
                cleared.MinX + LotFence.BoundaryOffset, cleared.MaxX - LotFence.BoundaryOffset,
                cleared.MinZ + LotFence.BoundaryOffset, cleared.MaxZ - LotFence.BoundaryOffset);

            var street = Extent(quadrant, facing).Max;
            var fenceAlong = Extent(fence, facing);
            var fenceAcross = Extent(fence, right);
            var quadrantAcross = Extent(quadrant, right);
            var clearedAcross = Extent(cleared, right);

            var centreAcross = (fenceAcross.Min + fenceAcross.Max) / 2f;
            var origin = new GridPoint(
                facing.X * street + right.X * centreAcross,
                facing.Z * street + right.Z * centreAcross);
            var envelope = new LotEnvelope(
                fenceAcross.Max - fenceAcross.Min,
                LotBounds.StreetCorridorInset,
                street - fenceAlong.Min);

            var sideStreet = LotSideStreet.None;
            if (clearedAcross.Max < quadrantAcross.Max - SideStreetTolerance)
            {
                sideStreet = LotSideStreet.PositiveX;
            }
            else if (clearedAcross.Min > quadrantAcross.Min + SideStreetTolerance)
            {
                sideStreet = LotSideStreet.NegativeX;
            }

            return new LotFrame(facing, right, origin, envelope, sideStreet);
        }

        /// <summary>A lot-space point in the world.</summary>
        public GridPoint ToWorld(float x, float y) => new GridPoint(
            Origin.X + Right.X * x - Facing.X * y,
            Origin.Z + Right.Z * x - Facing.Z * y);

        /// <summary>A lot-space rectangle in the world (the frame is axis-aligned).</summary>
        public LotRect ToWorld(HouseRect rect)
        {
            var a = ToWorld(rect.MinX, rect.MinY);
            var b = ToWorld(rect.MaxX, rect.MaxY);
            return new LotRect(Math.Min(a.X, b.X), Math.Max(a.X, b.X), Math.Min(a.Z, b.Z), Math.Max(a.Z, b.Z));
        }

        private static (float Min, float Max) Extent(LotRect rect, GridPoint axis)
        {
            var a = rect.MinX * axis.X + rect.MinZ * axis.Z;
            var b = rect.MaxX * axis.X + rect.MaxZ * axis.Z;
            return (Math.Min(a, b), Math.Max(a, b));
        }
    }
}
