using System;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// #921: the part of a backyard pool a swimming dog cares about — where its
    /// centre is, the radius of its water (inside the shell wall) and of its
    /// outside, how high its water surface is and how high its rim. The pool
    /// has no collider (#703), so this is how a swimming dog knows the water.
    /// </summary>
    public readonly struct PoolWater
    {
        public GridPoint Centre { get; }

        /// <summary>Radius of the water, inside the shell wall.</summary>
        public float InteriorRadius { get; }

        /// <summary>Radius of the pool's outside: its footprint.</summary>
        public float OuterRadius { get; }

        /// <summary>Height of the water surface above the ground.</summary>
        public float SurfaceHeight { get; }

        /// <summary>Height of the shell's rim above the ground.</summary>
        public float RimHeight { get; }

        public PoolWater(GridPoint centre, float interiorRadius, float outerRadius, float surfaceHeight, float rimHeight)
        {
            if (interiorRadius <= 0f || outerRadius < interiorRadius)
            {
                throw new ArgumentOutOfRangeException(nameof(interiorRadius),
                    "A pool's water is inside its outside, and not empty.");
            }

            Centre = centre;
            InteriorRadius = interiorRadius;
            OuterRadius = outerRadius;
            SurfaceHeight = surfaceHeight;
            RimHeight = rimHeight;
        }

        /// <summary>The graybox pool (#740) standing at <paramref name="centre"/>,
        /// with <see cref="PoolPlacement"/>'s own figures.</summary>
        public static PoolWater Graybox(GridPoint centre)
        {
            return new PoolWater(
                centre,
                PoolPlacement.PoolInnerDiameter / 2f,
                PoolPlacement.PoolFootprintRadius,
                PoolPlacement.PoolWaterSurfaceHeight,
                PoolPlacement.PoolHeight);
        }

        /// <summary>The water of the pool in <paramref name="lot"/>'s back yard,
        /// at the spot the pool view stands
        /// (<see cref="PoolPlacement.TryPositionFor"/>); false when the house
        /// has no delivered pool or the pool has no spot.</summary>
        public static bool TryFor(HouseLot lot, GameState state, out PoolWater water)
        {
            if (lot == null)
            {
                throw new ArgumentNullException(nameof(lot));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (PoolPlacement.HasPool(lot.HouseId, state) && PoolPlacement.TryPositionFor(lot, state, out var centre))
            {
                water = Graybox(centre);
                return true;
            }

            water = default;
            return false;
        }
    }
}
