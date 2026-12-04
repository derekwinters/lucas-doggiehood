namespace Doggiehood.Core.World
{
    /// <summary>How far a placed house is from each fence and the sidewalk (#778).</summary>
    public readonly struct LotClearances
    {
        public float Left { get; }
        public float Right { get; }
        public float Front { get; }
        public float Rear { get; }

        public LotClearances(float left, float right, float front, float rear)
        {
            Left = left;
            Right = right;
            Front = front;
            Rear = rear;
        }

        public bool AllNonNegative => Left >= 0f && Right >= 0f && Front >= 0f && Rear >= 0f;
    }

    /// <summary>Where a house sits on its lot (#778, amended by #978): its level-4
    /// footprint sits <see cref="GarageSideFenceClearance"/> from the fence on its
    /// garage (piece) side, so the other side of the back yard is as wide as it can
    /// be, and its front line sits at the 3.75 m setback. It takes no level, so
    /// nothing moves when a piece is added.</summary>
    public readonly struct HouseLotPlacement
    {
        /// <summary>The front line's distance from the sidewalk's outer edge, metres (#773).</summary>
        public const float FrontSetback = 3.75f;

        /// <summary>How far the level-4 footprint stands from the side fence on its
        /// garage side (#978), metres. Replaces #778's centring.</summary>
        public const float GarageSideFenceClearance = 1f;

        public int BaseId { get; }
        public bool Mirrored { get; }
        public LotKind Kind { get; }
        public float PivotAcross { get; }
        public float PivotDepth { get; }
        public LotClearances Clearances { get; }

        private HouseLotPlacement(int baseId, bool mirrored, LotKind kind,
            float pivotAcross, float pivotDepth, LotClearances clearances)
        {
            BaseId = baseId;
            Mirrored = mirrored;
            Kind = kind;
            PivotAcross = pivotAcross;
            PivotDepth = pivotDepth;
            Clearances = clearances;
        }

        public bool Fits => Clearances.AllNonNegative;

        public static HouseLotPlacement Compute(int baseId, bool mirrored, LotKind kind) =>
            Compute(baseId, mirrored, kind, LotEnvelopes.For(kind));

        /// <summary>The placement on a lot's real <paramref name="envelope"/> (#1111),
        /// read from its own roads and fences (<see cref="LotFrame"/>).</summary>
        public static HouseLotPlacement Compute(int baseId, bool mirrored, LotKind kind, LotEnvelope envelope)
        {
            var footprint = HousePieces.Level4Footprint(baseId, mirrored);
            var halfWidth = envelope.Width / 2f;
            var across = mirrored
                ? -halfWidth + GarageSideFenceClearance - footprint.MinX
                : halfWidth - GarageSideFenceClearance - footprint.MaxX;
            var frontLineY = HouseBases.Get(baseId).FrontLineY;
            var depth = envelope.FrontDepth + FrontSetback - frontLineY;
            var inLot = footprint.Translated(across, depth);
            var clearances = new LotClearances(
                inLot.MinX + envelope.Width / 2f,
                envelope.Width / 2f - inLot.MaxX,
                inLot.MinY - envelope.FrontDepth,
                envelope.RearDepth - inLot.MaxY);
            return new HouseLotPlacement(baseId, mirrored, kind, across, depth, clearances);
        }

        /// <summary>A house-local rectangle in lot space.</summary>
        public HouseRect ToLot(HouseRect houseLocal) => houseLocal.Translated(PivotAcross, PivotDepth);
    }
}
