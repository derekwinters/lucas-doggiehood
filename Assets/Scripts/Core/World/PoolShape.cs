using System;

namespace Doggiehood.Core.World
{
    /// <summary>The two approved backyard pool models (#741).</summary>
    public enum PoolShape
    {
        Round,
        Oval,
    }

    /// <summary>
    /// A pool model's real figures, metres (#741, #926; art-source/blender/items/pool/README.md).
    /// In the model's own plan its long axis is X and its steps stand out on its front (-Y)
    /// side; its pivot is on the ground at the centre of the water. The water is a rounded
    /// rectangle (half-extents and a corner radius); the round pool is the case whose
    /// half-extents both equal its corner radius. The wall and rim outline is the water
    /// outline pushed out by <see cref="PoolModels.RimWidth"/>.
    /// </summary>
    public readonly struct PoolModel
    {
        public PoolShape Shape { get; }

        /// <summary>Half the water's length, along the model's long axis.</summary>
        public float WaterHalfLength { get; }

        /// <summary>Half the water's width, across the long axis.</summary>
        public float WaterHalfWidth { get; }

        public float WaterCornerRadius { get; }

        /// <summary>How far the footprint reaches from the pivot on the steps' side.</summary>
        public float StepsReach { get; }

        /// <summary>The model's <c>Resources.Load</c> path.</summary>
        public string ResourcePath { get; }

        public PoolModel(PoolShape shape, float waterHalfLength, float waterHalfWidth, float waterCornerRadius,
            float stepsReach, string resourcePath)
        {
            Shape = shape;
            WaterHalfLength = waterHalfLength;
            WaterHalfWidth = waterHalfWidth;
            WaterCornerRadius = waterCornerRadius;
            StepsReach = stepsReach;
            ResourcePath = resourcePath;
        }

        /// <summary>How far the footprint reaches from the pivot on the side away from the
        /// steps: the rim's outside.</summary>
        public float BackReach => WaterHalfWidth + PoolModels.RimWidth;

        /// <summary>The footprint along the long axis: the rim's outside, end to end.</summary>
        public float FootprintWidth => 2f * (WaterHalfLength + PoolModels.RimWidth);

        /// <summary>The footprint across the long axis, steps included.</summary>
        public float FootprintDepth => StepsReach + BackReach;

        /// <summary>How far the pivot sits from the footprint's centre, away from the steps.</summary>
        public float PivotOffsetFromCentre => (StepsReach - BackReach) / 2f;

        /// <summary>The model's asset path, under the items model root.</summary>
        public string AssetPath => PoolModels.ResourcesFolder + ResourcePath + PoolModels.ModelExtension;
    }

    public static class PoolModels
    {
        /// <summary>The wall (8 cm) and the rim's lip (2.5 cm): how far the rim's outside
        /// stands out from the water's edge, all round.</summary>
        public const float RimWidth = 0.105f;

        public const float RoundWaterRadius = 2.5f;
        public const float RoundStepsReach = 3.3871f;
        public const float OvalWaterHalfLength = 3.0f;
        public const float OvalWaterHalfWidth = 1.5f;
        public const float OvalWaterCornerRadius = 0.45f;
        public const float OvalStepsReach = 2.36f;

        public const string RoundResourcePath = "pool_circle";
        public const string OvalResourcePath = "pool_oval";
        public const string ResourcesFolder = "Assets/Art/Items/pool/Resources/";
        public const string ModelExtension = ".glb";

        public static PoolModel For(PoolShape shape)
        {
            switch (shape)
            {
                case PoolShape.Round:
                    return new PoolModel(shape, RoundWaterRadius, RoundWaterRadius, RoundWaterRadius,
                        RoundStepsReach, RoundResourcePath);
                case PoolShape.Oval:
                    return new PoolModel(shape, OvalWaterHalfLength, OvalWaterHalfWidth, OvalWaterCornerRadius,
                        OvalStepsReach, OvalResourcePath);
                default:
                    throw new ArgumentOutOfRangeException(nameof(shape), shape, "Unknown pool shape.");
            }
        }
    }

    /// <summary>The pool's reserved slot on a lot (#978): its shape, centre, yaw and the
    /// rectangle its real footprint covers at that yaw. Lot space (see <see cref="LotShape"/>).
    ///
    /// #926: the model is drawn with its footprint centred on the slot. At yaw 0 it is drawn
    /// as authored, its steps toward the lot's street side (lot −Y); yaw +90 turns the steps
    /// to lot +X and −90 to lot −X, so a quarter-turned pool's steps face the house.</summary>
    public readonly struct PoolSlot
    {
        private const double DegreesToRadians = Math.PI / 180.0;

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

        /// <summary>The way the model's steps face, in lot space (X across, Z the lot's Y).</summary>
        public GridPoint StepsDirection
        {
            get
            {
                var yaw = YawDegrees * DegreesToRadians;
                return new GridPoint((float)Math.Round(Math.Sin(yaw), RoundingDigits),
                    -(float)Math.Round(Math.Cos(yaw), RoundingDigits));
            }
        }

        /// <summary>The model's pivot (the centre of its water, on the ground), in lot space:
        /// off the slot's centre by <see cref="PoolModel.PivotOffsetFromCentre"/>, away from the steps.</summary>
        public GridPoint Pivot
        {
            get
            {
                var steps = StepsDirection;
                var offset = PoolModels.For(Shape).PivotOffsetFromCentre;
                return new GridPoint(CenterX - steps.X * offset, CenterY - steps.Z * offset);
            }
        }

        /// <summary>Digits the yaw's sine and cosine are rounded to, so a quarter turn is exact.</summary>
        private const int RoundingDigits = 6;
    }

    /// <summary>#926: how a lot's pool model stands in the world: its shape, its pivot (the
    /// centre of its water, on the ground), the way its steps face, the yaw it is drawn at
    /// and the footprint rectangle it covers (its slot's).</summary>
    public readonly struct PoolPose
    {
        public PoolShape Shape { get; }
        public GridPoint Position { get; }
        public GridPoint StepsDirection { get; }
        public float YawDegrees { get; }
        public LotRect Footprint { get; }

        public PoolPose(PoolShape shape, GridPoint position, GridPoint stepsDirection, float yawDegrees, LotRect footprint)
        {
            Shape = shape;
            Position = position;
            StepsDirection = stepsDirection;
            YawDegrees = yawDegrees;
            Footprint = footprint;
        }
    }
}
