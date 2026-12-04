using System;
using System.Collections.Generic;

namespace Doggiehood.Core.World
{
    /// <summary>The fixed upgrade path and every piece's per-base footprint (#778).
    /// Numbers come from art-source/blender/bases_stats.json (bounds_finished,
    /// the piece dims and the attach points) and the base scripts (front door
    /// positions); HousePieceFootprintTests pins them to the JSON. Footprints are
    /// house-local rectangles, modelled with the pieces on +X and flipped when the
    /// house is mirrored.</summary>
    public static class HousePieces
    {
        public const int FirstPieceLevel = 2;
        public const int LastPieceLevel = 4;

        public const float SlabOverhang = 0.15f;
        public const float GarageWidth = 3.5f;
        public const float GarageDepth = 6.0f;
        public const float GarageApron = 0.8f;
        /// <summary>Roof and rake past the garage's slab on its end wall (bases_stats composite minus slab).</summary>
        public const float GarageRoofPastSlab = 0.24f;
        /// <summary>Reach past the garage's back wall: the slab overhang and the 0.35 m back step.</summary>
        public const float GarageBackReach = 0.5f;
        public const float DeckWidth = 6.0f;
        public const float DeckDepth = 4.0f;
        public const float DeckStairGap = 0.9f;
        public const float PatioWidth = 3.5f;
        public const float PatioDepth = 5.5f;

        /// <summary>#967: the patio's paver top above the grass (piece_patio height).</summary>
        public const float PatioHeight = 0.08f;

        /// <summary>#967: how wide the deck's stairs are (piece_deck stair_width).</summary>
        public const float DeckStairWidth = 1.6f;

        /// <summary>#967: how far each end of the stairs is kept in from the
        /// deck's and patio's shared depth range (dh_scene.fit_pieces).</summary>
        public const float DeckStairEndClearance = 0.15f;

        private readonly struct BaseData
        {
            public readonly HouseRect Finished;
            public readonly float FrontDoorX;
            public readonly float WrapPorchDepth;
            public readonly float WrapBackGap;

            /// <summary>#829: the centre (house-local y) of the outside chimney the
            /// connector meets, or null when none is in its way.</summary>
            public readonly float? SideChimneyY;

            public BaseData(float minX, float maxX, float minY, float maxY, float frontDoorX,
                float wrapPorchDepth = 0f, float wrapBackGap = 0f, float? sideChimneyY = null)
            {
                Finished = new HouseRect(minX, maxX, minY, maxY);
                FrontDoorX = frontDoorX;
                WrapPorchDepth = wrapPorchDepth;
                WrapBackGap = wrapBackGap;
                SideChimneyY = sideChimneyY;
            }

            public bool HasSidePorch => WrapPorchDepth > 0f;
        }

        /// <summary>How far the farmhouse's wrap porch stands out from its non-piece
        /// side wall (base 7's porch_depth; its side leg covers the fence's depth line).</summary>
        public const float FarmhouseWrapPorchDepth = 2.0f;

        /// <summary>#979: how far in front of the back wall the farmhouse's side porch
        /// stops (base 7's wrap_back_gap): the side porch's rear end.</summary>
        public const float FarmhouseWrapBackGap = 3.5f;

        /// <summary>#829: how far an outside chimney's footing stands out from the side
        /// wall (the footing box in the base scripts: x0 - 1.0 to x0).</summary>
        public const float OutsideChimneyFootingReach = 1.0f;

        /// <summary>#829: half an outside chimney's footing depth along the side wall
        /// (the footing box in the base scripts: cy - 0.8 to cy + 0.8).</summary>
        public const float OutsideChimneyFootingHalfDepth = 0.8f;

        // bounds_finished from bases_stats.json; door x from DOOR_X in the base scripts (0 = centred);
        // the side chimney's centre y from chimney_exterior in base_house_3/5.py (0 = the wall's middle).
        private static readonly BaseData[] Data =
        {
            new BaseData(-4.75f, 4.14f, -5.10f, 4.10f, 0f),
            new BaseData(-6.33f, 6.33f, -5.00f, 4.23f, 0.3f),
            new BaseData(-5.20f, 4.59f, -5.94f, 4.10f, 0f, sideChimneyY: 0f),
            new BaseData(-5.30f, 5.12f, -5.64f, 5.64f, 0f),
            new BaseData(-5.20f, 4.54f, -5.40f, 4.60f, 0f, sideChimneyY: 0f),
            new BaseData(-6.00f, 5.89f, -4.29f, 4.50f, 4.0f),
            new BaseData(-5.94f, 4.05f, -7.14f, 5.10f, 0f, FarmhouseWrapPorchDepth, FarmhouseWrapBackGap),
            new BaseData(-5.80f, 5.19f, -6.50f, 4.40f, -3.45f),
            new BaseData(-5.77f, 5.77f, -6.10f, 4.30f, 0f),
            new BaseData(-5.51f, 4.48f, -6.94f, 4.90f, 0.9f),
        };

        /// <summary>#810: each base's bottom front step, read from its geometry by
        /// dh_paving.front_steps: the frontmost box on the ground across the door, centred on the
        /// door. Its width (1.3–2.2 m) and its front edge's house-local Y; BottomStepTests pins
        /// both to paving_report.json.</summary>
        private static readonly (float Width, float FrontY)[] BottomSteps =
        {
            (1.6f, -5.10f),
            (1.4f, -5.00f),
            (2.2f, -5.94f),
            (2.0f, -5.64f),
            (1.6f, -5.40f),
            (1.4f, -3.70f),
            (2.0f, -7.14f),
            (1.3f, -6.50f),
            (1.8f, -6.10f),
            (1.6f, -6.94f),
        };

        /// <summary>#810: how wide base <paramref name="baseId"/>'s bottom front step is: its front
        /// walkway's width. The step is centred on the door (<see cref="FrontDoorX"/>).</summary>
        public static float BottomStepWidth(int baseId)
        {
            DataFor(baseId);
            return BottomSteps[baseId - HouseBases.FirstBaseId].Width;
        }

        /// <summary>#810: the house-local Y of base <paramref name="baseId"/>'s bottom front
        /// step's front edge, where its front walkway starts. A mirror leaves Y unchanged.</summary>
        public static float BottomStepFrontY(int baseId)
        {
            DataFor(baseId);
            return BottomSteps[baseId - HouseBases.FirstBaseId].FrontY;
        }

        private static BaseData DataFor(int baseId)
        {
            if (baseId < HouseBases.FirstBaseId || baseId > HouseBases.Count)
                throw new ArgumentOutOfRangeException(nameof(baseId), baseId, "Unknown house base id.");
            return Data[baseId - HouseBases.FirstBaseId];
        }

        /// <summary>The level at which a piece is installed.</summary>
        public static int LevelAddingPiece(HousePieceType type) => FirstPieceLevel + (int)type;

        /// <summary>The piece an upgrade to <paramref name="level"/> installs.</summary>
        public static HousePieceType PieceAddedAtLevel(int level)
        {
            if (level < FirstPieceLevel || level > LastPieceLevel)
                throw new ArgumentOutOfRangeException(nameof(level), level, "Only levels 2-4 add a piece.");
            return (HousePieceType)(level - FirstPieceLevel);
        }

        public static bool BaseDeclares(int baseId, HouseAttachKind kind)
        {
            DataFor(baseId);
            return kind == HouseAttachKind.Side || kind == HouseAttachKind.Back;
        }

        public static HouseAttachPoint AttachPoint(int baseId, HouseAttachKind kind, bool mirrored = false)
        {
            var part = HouseBases.Get(baseId);
            HouseAttachPoint p;
            switch (kind)
            {
                case HouseAttachKind.Side:
                    p = part.Side;
                    break;
                case HouseAttachKind.Back:
                    p = part.Back;
                    break;
                default:
                    p = new HouseAttachPoint(
                        part.Side.X + GarageWidth / 2f + SlabOverhang,
                        part.Side.Y + GarageDepth / 2f + SlabOverhang);
                    break;
            }

            return mirrored ? new HouseAttachPoint(-p.X, p.Y) : p;
        }

        public static float FrontDoorX(int baseId, bool mirrored = false)
        {
            var x = DataFor(baseId).FrontDoorX;
            return mirrored ? -x : x;
        }

        /// <summary>#810: the house-local X of the garage's middle, where its door is centred
        /// and its driveway runs (dh_scene.driveway: the side attach point plus half the
        /// garage's width; its slab overhang and roof are not part of it).</summary>
        public static float GarageCenterX(int baseId, bool mirrored = false)
        {
            var x = AttachPoint(baseId, HouseAttachKind.Side).X + GarageWidth / 2f;
            return mirrored ? -x : x;
        }

        public static HouseRect BaseFootprint(int baseId, bool mirrored = false)
        {
            var r = DataFor(baseId).Finished;
            return mirrored ? r.MirroredX() : r;
        }

        public static HousePiece Get(int baseId, HousePieceType type, bool mirrored = false)
        {
            DataFor(baseId);
            HouseRect r;
            switch (type)
            {
                case HousePieceType.Garage:
                {
                    var side = AttachPoint(baseId, HouseAttachKind.Side);
                    r = new HouseRect(
                        side.X, side.X + GarageWidth + SlabOverhang + GarageRoofPastSlab,
                        side.Y - GarageDepth / 2f - SlabOverhang - GarageApron,
                        side.Y + GarageDepth / 2f + GarageBackReach);
                    break;
                }
                case HousePieceType.Deck:
                {
                    var back = AttachPoint(baseId, HouseAttachKind.Back);
                    r = new HouseRect(
                        back.X - DeckWidth / 2f, back.X + DeckWidth / 2f + DeckStairGap,
                        back.Y, back.Y + DeckDepth);
                    break;
                }
                default:
                {
                    var patio = AttachPoint(baseId, HouseAttachKind.Patio);
                    r = new HouseRect(
                        patio.X - PatioWidth / 2f, patio.X + PatioWidth / 2f,
                        patio.Y, patio.Y + PatioDepth);
                    break;
                }
            }

            return new HousePiece(baseId, type, mirrored ? r.MirroredX() : r);
        }

        /// <summary>
        /// #967: the deck-stair landing on the patio, house-local: the band the
        /// stairs come down in (<see cref="DeckStairWidth"/> wide, centred where
        /// dh_scene.fit_pieces solves them, midway between the deck's and patio's
        /// shared depth range with each end inset by half the stair width plus
        /// <see cref="DeckStairEndClearance"/>), taken across the whole patio.
        /// <b>Invariant — a comfort item never overlaps the house, its pieces, or
        /// the deck-stair landing.</b>
        /// </summary>
        public static HouseRect StairLanding(int baseId, bool mirrored = false)
        {
            var deck = Get(baseId, HousePieceType.Deck).Footprint;
            var patio = Get(baseId, HousePieceType.Patio).Footprint;
            var inset = DeckStairWidth / 2f + DeckStairEndClearance;
            var low = Math.Max(patio.MinY, deck.MinY) + inset;
            var high = Math.Min(patio.MaxY, deck.MaxY) - inset;
            var centre = (low + high) / 2f;
            var r = new HouseRect(patio.MinX, patio.MaxX, centre - DeckStairWidth / 2f, centre + DeckStairWidth / 2f);
            return mirrored ? r.MirroredX() : r;
        }

        /// <summary>The pieces a house of this level has: the first level-1 of the path.</summary>
        public static IReadOnlyList<HousePiece> InstalledAt(int baseId, int level, bool mirrored = false)
        {
            var pieces = new List<HousePiece>();
            for (var l = FirstPieceLevel; l <= level && l <= LastPieceLevel; l++)
            {
                pieces.Add(Get(baseId, PieceAddedAtLevel(l), mirrored));
            }

            return pieces;
        }

        /// <summary>
        /// #979: the side leg of a base's wrap porch, house-local, on its non-piece side
        /// (flipped when mirrored): from the side wall out by the porch's depth, and from
        /// the front wall back to the porch's rear end. Null when the base has no side
        /// porch (only the farmhouse, base 7, has one).
        /// </summary>
        public static HouseRect? SidePorch(int baseId, bool mirrored = false)
        {
            var data = DataFor(baseId);
            if (!data.HasSidePorch)
            {
                return null;
            }

            var part = HouseBases.Get(baseId);
            var halfWidth = part.FootprintWidth / 2f;
            var halfDepth = part.FootprintDepth / 2f;
            var r = new HouseRect(-halfWidth - data.WrapPorchDepth, -halfWidth, -halfDepth, halfDepth - data.WrapBackGap);
            return mirrored ? r.MirroredX() : r;
        }

        /// <summary>
        /// #829: the footing of the outside chimney a base's non-piece-side connector
        /// would otherwise land on, house-local, on its non-piece side wall (flipped when
        /// mirrored): from the side wall out by <see cref="OutsideChimneyFootingReach"/>,
        /// and <see cref="OutsideChimneyFootingHalfDepth"/> either side of the chimney's
        /// centre. Its rear end is where that connector meets the side wall. Null on every
        /// other base: only the Colonial (base 3) and the Dutch colonial (base 5) declare
        /// one; the cottage's chimney (and bases 4 and 8's) stands behind the connector.
        /// </summary>
        public static HouseRect? SideChimney(int baseId, bool mirrored = false)
        {
            var data = DataFor(baseId);
            if (!data.SideChimneyY.HasValue)
            {
                return null;
            }

            var halfWidth = HouseBases.Get(baseId).FootprintWidth / 2f;
            var cy = data.SideChimneyY.Value;
            var r = new HouseRect(-halfWidth - OutsideChimneyFootingReach, -halfWidth,
                cy - OutsideChimneyFootingHalfDepth, cy + OutsideChimneyFootingHalfDepth);
            return mirrored ? r.MirroredX() : r;
        }

        /// <summary>
        /// #979 / #829: what stands in the non-piece-side connector's way, house-local
        /// (flipped when mirrored): the side porch, else the outside chimney it meets.
        /// The connector meets the side wall at its rear end. Null when nothing does.
        /// </summary>
        public static HouseRect? SideObstruction(int baseId, bool mirrored = false) =>
            SidePorch(baseId, mirrored) ?? SideChimney(baseId, mirrored);

        /// <summary>
        /// Where the backyard fence's two connectors end on the house as it stands at
        /// <paramref name="level"/> (#783), house-local: the end on the house's −X side,
        /// then the one on its +X side. Both sit on the depth line through the middle of
        /// the base's finished outline. The piece-side end is the garage's outer wall once
        /// the garage is installed (a fenced house always has one, #907), else the side
        /// wall; the other end is the side wall, moved back to the rear end of the side
        /// porch (#979) or outside chimney (#829) in its way
        /// (<see cref="SideObstruction"/>), so a connector never ends against either.
        /// </summary>
        public static (HouseAttachPoint Low, HouseAttachPoint High) FenceConnectorEnds(int baseId, int level,
            bool mirrored = false)
        {
            var data = DataFor(baseId);
            var halfWidth = HouseBases.Get(baseId).FootprintWidth / 2f;
            var depthLine = (data.Finished.MinY + data.Finished.MaxY) / 2f;
            var pieceSideX = level >= LevelAddingPiece(HousePieceType.Garage)
                ? AttachPoint(baseId, HouseAttachKind.Side).X + GarageWidth
                : halfWidth;
            var obstruction = SideObstruction(baseId);
            var otherY = obstruction.HasValue ? obstruction.Value.MaxY : depthLine;
            var low = new HouseAttachPoint(-halfWidth, otherY);
            var high = new HouseAttachPoint(pieceSideX, depthLine);
            return mirrored
                ? (new HouseAttachPoint(-high.X, high.Y), new HouseAttachPoint(-low.X, low.Y))
                : (low, high);
        }

        /// <summary>The base plus every piece on the path: what placement uses.</summary>
        public static HouseRect Level4Footprint(int baseId, bool mirrored = false)
        {
            var r = BaseFootprint(baseId, mirrored);
            foreach (var piece in InstalledAt(baseId, LastPieceLevel, mirrored))
            {
                r = r.Union(piece.Footprint);
            }

            return r;
        }
    }
}
