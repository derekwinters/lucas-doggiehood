using System;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Decorations
{
    /// <summary>
    /// Automatic decoration placement (#48): a small deterministic grid of
    /// spots beside each house, on the side away from the intersection so
    /// decorations never land in the street. No manual arranging exists.
    ///
    /// #1115: <b>Invariant — a lot's reserved pool slot is never used by anything
    /// else, whether or not a pool has been delivered yet.</b> A grid spot whose
    /// decoration would overlap the lot's pool slot (<see cref="LotLayout.PoolSlot"/>)
    /// moves to the nearest spot clear of it (<see cref="NearestSpotClearOf"/>), and
    /// an older save with a decoration already inside the slot is moved the same way
    /// on load (<see cref="GameState.MoveDecorationsOutOfPoolSlots"/>).
    /// </summary>
    public static class YardPlacement
    {
        private const float SideOffset = 4.5f;
        private const float SlotSpacing = 2f;

        /// <summary>A starting house's spot, clear of its starting site's pool slot by the
        /// largest decoration reserve (<see cref="PoolPlacement.DecorationFootprintRadius"/>).
        /// Delivery uses <see cref="PositionFor(GameState, int, int, string)"/>.</summary>
        public static GridPoint PositionFor(int houseId, int slotIndex)
        {
            var site = HouseSite.For(NeighborhoodLayout.GetHouseLot(houseId));
            return NearestSpotClearOf(PoolSlotIn(site), GridSpot(site.Lot, slotIndex),
                PoolPlacement.DecorationFootprintRadius);
        }

        /// <summary>Where a delivered <paramref name="itemName"/> goes in
        /// <paramref name="houseId"/>'s yard: the house's stored base on its real lot.</summary>
        public static GridPoint PositionFor(GameState state, int houseId, int slotIndex, string itemName)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            return PositionFor(HouseSite.For(state.GetHouseLot(houseId), state), slotIndex, itemName);
        }

        /// <summary>Grid spot <paramref name="slotIndex"/> on <paramref name="site"/>'s lot,
        /// clear of its pool slot by <paramref name="itemName"/>'s own reserve
        /// (<see cref="PoolPlacement.DecorationFootprintRadiusFor"/>).</summary>
        public static GridPoint PositionFor(HouseSite site, int slotIndex, string itemName)
        {
            if (site == null) throw new ArgumentNullException(nameof(site));
            return NearestSpotClearOf(PoolSlotIn(site), GridSpot(site.Lot, slotIndex),
                PoolPlacement.DecorationFootprintRadiusFor(itemName));
        }

        /// <summary>The world rectangle <paramref name="site"/>'s pool slot reserves.</summary>
        public static LotRect PoolSlotIn(HouseSite site)
        {
            if (site == null) throw new ArgumentNullException(nameof(site));
            return site.Frame.ToWorld(site.Layout.PoolSlot.Footprint);
        }

        /// <summary>
        /// The nearest point to <paramref name="point"/> at which a decoration of
        /// <paramref name="radius"/> stays clear of <paramref name="slot"/>:
        /// <paramref name="point"/> itself when it already is, else pushed straight away
        /// from the slot's nearest point, or, from inside the slot, out through its
        /// nearest edge. A spot clear of one rectangle always exists, so this never fails.
        /// </summary>
        public static GridPoint NearestSpotClearOf(LotRect slot, GridPoint point, float radius)
        {
            if (slot.DistanceTo(point) >= radius)
            {
                return point;
            }

            var nearestX = Math.Max(slot.MinX, Math.Min(point.X, slot.MaxX));
            var nearestZ = Math.Max(slot.MinZ, Math.Min(point.Z, slot.MaxZ));
            var dx = point.X - nearestX;
            var dz = point.Z - nearestZ;
            var outside = (float)Math.Sqrt(dx * dx + dz * dz);
            if (outside > 0f)
            {
                var scale = radius / outside;
                return new GridPoint(nearestX + dx * scale, nearestZ + dz * scale);
            }

            // Inside (or on the edge): out through the nearest edge, in a fixed order on a tie.
            var toMinX = point.X - slot.MinX;
            var toMaxX = slot.MaxX - point.X;
            var toMinZ = point.Z - slot.MinZ;
            var toMaxZ = slot.MaxZ - point.Z;
            var nearest = Math.Min(Math.Min(toMinX, toMaxX), Math.Min(toMinZ, toMaxZ));
            if (nearest == toMinX) return new GridPoint(slot.MinX - radius, point.Z);
            if (nearest == toMaxX) return new GridPoint(slot.MaxX + radius, point.Z);
            if (nearest == toMinZ) return new GridPoint(point.X, slot.MinZ - radius);
            return new GridPoint(point.X, slot.MaxZ + radius);
        }

        private static GridPoint GridSpot(HouseLot lot, int slotIndex)
        {
            // Push outward from the intersection, fan slots along the house.
            var outwardX = Math.Sign(lot.Position.X) * SideOffset;
            var alongZ = (slotIndex - 1) * SlotSpacing;

            return new GridPoint(lot.Position.X + outwardX, lot.Position.Z + alongZ);
        }
    }
}
