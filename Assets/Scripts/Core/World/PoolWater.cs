using System;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// #921: the part of a backyard pool a swimming dog cares about — its water, the wall
    /// round it, how high its water surface is and how high its rim. The pool has no
    /// collider (#703), so this is how a swimming dog knows the water.
    ///
    /// #926: it is the drawn model's own water. Both pools' water is a rounded rectangle —
    /// half-extents along the model's long axis and across it, and a corner radius — at the
    /// model's pivot (<see cref="PoolPose.Position"/>), turned with it; the round pool is
    /// the case whose half-extents both equal its corner radius. The wall and rim outline is
    /// the water outline pushed out by <see cref="RimWidth"/>.
    /// </summary>
    public readonly struct PoolWater
    {
        /// <summary>The centre of the water: the model's pivot.</summary>
        public GridPoint Centre { get; }

        /// <summary>The unit direction of the water's long axis on the ground.</summary>
        public GridPoint Axis { get; }

        public float HalfLength { get; }
        public float HalfWidth { get; }
        public float CornerRadius { get; }

        /// <summary>How far the rim's outside stands out from the water's edge, all round.</summary>
        public float RimWidth { get; }

        /// <summary>Height of the water surface above the ground.</summary>
        public float SurfaceHeight { get; }

        /// <summary>Height of the rim above the ground.</summary>
        public float RimHeight { get; }

        public PoolWater(GridPoint centre, GridPoint axis, float halfLength, float halfWidth, float cornerRadius,
            float rimWidth, float surfaceHeight, float rimHeight)
        {
            if (halfWidth <= 0f || halfLength <= 0f || cornerRadius < 0f
                || cornerRadius > Math.Min(halfLength, halfWidth) || rimWidth < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(cornerRadius),
                    "A pool's water is a rounded rectangle that is not empty, inside its wall.");
            }

            Centre = centre;
            Water = new RoundedRect(centre, axis, halfLength - cornerRadius, halfWidth - cornerRadius, cornerRadius);
            Axis = Water.Axis;
            HalfLength = halfLength;
            HalfWidth = halfWidth;
            CornerRadius = cornerRadius;
            RimWidth = rimWidth;
            SurfaceHeight = surfaceHeight;
            RimHeight = rimHeight;
        }

        /// <summary>The water's edge.</summary>
        public RoundedRect Water { get; }

        /// <summary>The rim's outside: the water's edge pushed out by the wall and lip.</summary>
        public RoundedRect Rim => Water.Grown(RimWidth);

        /// <summary>The water of a <paramref name="shape"/> pool model whose pivot stands at
        /// <paramref name="pivot"/> with its steps facing <paramref name="stepsDirection"/>:
        /// its long axis runs across the way its steps face.</summary>
        public static PoolWater For(PoolShape shape, GridPoint pivot, GridPoint stepsDirection)
        {
            var model = PoolModels.For(shape);
            return new PoolWater(
                pivot,
                new GridPoint(-stepsDirection.Z, stepsDirection.X),
                model.WaterHalfLength,
                model.WaterHalfWidth,
                model.WaterCornerRadius,
                PoolModels.RimWidth,
                PoolPlacement.PoolWaterSurfaceHeight,
                PoolPlacement.PoolHeight);
        }

        /// <summary>The water of a pool model standing as <paramref name="pose"/>.</summary>
        public static PoolWater For(PoolPose pose) => For(pose.Shape, pose.Position, pose.StepsDirection);

        /// <summary>The water of the pool in <paramref name="lot"/>'s back yard, as the pool
        /// view draws it (<see cref="PoolPlacement.TryPoseFor"/>); false when the house has no
        /// delivered pool.</summary>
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

            if (PoolPlacement.HasPool(lot.HouseId, state) && PoolPlacement.TryPoseFor(lot, state, out var pose))
            {
                water = For(pose);
                return true;
            }

            water = default;
            return false;
        }
    }
}
