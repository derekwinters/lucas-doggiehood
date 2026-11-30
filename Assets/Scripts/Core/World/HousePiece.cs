namespace Doggiehood.Core.World
{
    /// <summary>One upgrade piece fitted to one base (#778): which attach point
    /// it uses, which one it declares for the next piece, its model name and its
    /// footprint in house-local metres (already flipped when the house is
    /// mirrored).</summary>
    public sealed class HousePiece
    {
        private const string ModelNameFormat = "piece-{0}-base-{1:00}";

        public int BaseId { get; }
        public HousePieceType Type { get; }
        public HouseRect Footprint { get; }

        public HousePiece(int baseId, HousePieceType type, HouseRect footprint)
        {
            BaseId = baseId;
            Type = type;
            Footprint = footprint;
        }

        /// <summary>The attach point this piece sits on.</summary>
        public HouseAttachKind Attach
        {
            get
            {
                switch (Type)
                {
                    case HousePieceType.Garage: return HouseAttachKind.Side;
                    case HousePieceType.Deck: return HouseAttachKind.Back;
                    default: return HouseAttachKind.Patio;
                }
            }
        }

        /// <summary>The attach point this piece declares for later pieces
        /// (only the garage declares one: Patio).</summary>
        public HouseAttachKind? Declares => Type == HousePieceType.Garage ? HouseAttachKind.Patio : (HouseAttachKind?)null;

        /// <summary>The fitted model: <c>piece-garage-base-NN</c> etc.</summary>
        public string ModelName => string.Format(ModelNameFormat, Type.ToString().ToLowerInvariant(), BaseId);

        /// <summary>The house level that installs this piece (2, 3 or 4).</summary>
        public int InstalledAtLevel => HousePieces.LevelAddingPiece(Type);
    }
}
