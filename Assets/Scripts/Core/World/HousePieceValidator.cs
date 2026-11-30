namespace Doggiehood.Core.World
{
    public enum PieceRejection
    {
        None,
        /// <summary>The piece is not the next one on the fixed path.</summary>
        NotNextOnPath,
        /// <summary>The house does not declare the attach point the piece needs.</summary>
        AttachPointMissing,
        /// <summary>The piece is already installed on its attach point.</summary>
        AttachPointTaken,
        /// <summary>The footprint leaves the lot envelope (the sidewalk, a fence or a neighbour's lot).</summary>
        OutsideLot,
        /// <summary>The footprint covers the front walkway.</summary>
        CoversWalkway,
    }

    /// <summary>Whether a piece may be installed on a house (#778): it is the next
    /// on the path, its attach point exists and is free, and its footprint stays
    /// inside the lot envelope without covering the front walkway.</summary>
    public static class HousePieceValidator
    {
        /// <summary>The walkway is as wide as a sidewalk, centred on the front door.</summary>
        public const float WalkwayWidth = WorldDimensions.SidewalkWidth;

        public static PieceRejection Check(int baseId, bool mirrored, LotKind kind, int currentLevel, HousePiece piece)
        {
            if (piece.InstalledAtLevel <= currentLevel) return PieceRejection.AttachPointTaken;
            if (piece.InstalledAtLevel != currentLevel + 1) return PieceRejection.NotNextOnPath;

            // Side and Back come from the base; Patio only exists once the garage (level 2) is installed.
            if (piece.Attach != HouseAttachKind.Patio && !HousePieces.BaseDeclares(baseId, piece.Attach))
                return PieceRejection.AttachPointMissing;
            if (piece.Attach == HouseAttachKind.Patio && currentLevel < HousePieces.LevelAddingPiece(HousePieceType.Garage))
                return PieceRejection.AttachPointMissing;

            var placement = HouseLotPlacement.Compute(baseId, mirrored, kind);
            var envelope = LotEnvelopes.For(kind);
            var inLot = placement.ToLot(piece.Footprint);
            if (!envelope.Contains(inLot)) return PieceRejection.OutsideLot;

            var doorX = placement.PivotAcross + HousePieces.FrontDoorX(baseId, mirrored);
            var walkway = new HouseRect(
                doorX - WalkwayWidth / 2f, doorX + WalkwayWidth / 2f,
                envelope.FrontDepth, envelope.FrontDepth + HouseLotPlacement.FrontSetback);
            return inLot.Overlaps(walkway) ? PieceRejection.CoversWalkway : PieceRejection.None;
        }
    }
}
