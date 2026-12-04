using System;
using System.Collections.Generic;
using Doggiehood.Core.Economy;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Art
{
    /// <summary>The in-game model families, as the level-of-detail rules group them (#975).</summary>
    public enum LodFamily
    {
        Dog,
        House,
        Tree,
        PestBug,
        LampPost,
        FireHydrant,
        StopSign,
        Mailbox,
        Bench,
        NewspaperBox,

        /// <summary>The privacy and picket panels: the fence pieces with levels (#1033).</summary>
        FenceBoardPanel,

        /// <summary>Every other fence piece: the posts and the split-rail and chain-link pieces.</summary>
        FencePiece,
        Pool,
        DeliveryTruck,
        Ball,
        Toy,
        ChewBone,
        Package,
        Bed,
        Cushion,
        Blanket,
        Road,
        Paving,
        Ground,
    }

    /// <summary>
    /// #975: the model-family table of docs/specs/world/art-style.md#level-of-detail-on-zoom-out
    /// (#970, #1030). Per family: whether its models are exempt (at most 300 triangles at LOD0, or
    /// a flat ground piece: LOD0 only) and whether they may be hidden when far away (below the
    /// 12 px LOD2 switch point). Everything else about a model's levels follows from those two:
    /// <list type="bullet">
    /// <item>levelled and always drawn: LOD0 → LOD1 → LOD2, the last reaching 0 (never hidden);</item>
    /// <item>levelled and may hide: LOD0 → LOD1 → hidden (it ships no LOD2);</item>
    /// <item>exempt and may hide: LOD0 → hidden;</item>
    /// <item>exempt and always drawn: no LODGroup at all, LOD0 at every zoom.</item>
    /// </list>
    /// The engine reads this table; it never decides a family's levels on its own.
    /// </summary>
    public static class ModelLod
    {
        /// <summary>The house kit names a level <c>&lt;name&gt;-lod1</c> (#972).</summary>
        public const string HouseLevelSeparator = "-lod";

        /// <summary>Every other set names a level <c>&lt;name&gt;_lod1</c>.</summary>
        public const string LevelSeparator = "_lod";

        private const int ExemptMeshLevels = 1;
        private const int MayHideMeshLevels = 2;
        private const int FullMeshLevels = 3;

        /// <summary>The last level's switch height when it is never hidden.</summary>
        private const float NeverHidden = 0f;

        private static readonly Dictionary<LodFamily, (bool Exempt, bool MayHide)> Table =
            new Dictionary<LodFamily, (bool, bool)>
            {
                // Always drawn, with levels.
                { LodFamily.Dog, (false, false) },
                { LodFamily.House, (false, false) },
                { LodFamily.Tree, (false, false) },
                { LodFamily.PestBug, (false, false) },
                { LodFamily.LampPost, (false, false) },
                { LodFamily.FenceBoardPanel, (false, false) },
                { LodFamily.Pool, (false, false) },
                { LodFamily.DeliveryTruck, (false, false) },

                // Always drawn, exempt.
                { LodFamily.FencePiece, (true, false) },
                { LodFamily.Road, (true, false) },
                { LodFamily.Paving, (true, false) },
                { LodFamily.Ground, (true, false) },

                // May hide, with LOD1.
                { LodFamily.FireHydrant, (false, true) },
                { LodFamily.Ball, (false, true) },
                { LodFamily.Toy, (false, true) },
                { LodFamily.Bed, (false, true) },
                { LodFamily.Cushion, (false, true) },
                { LodFamily.Blanket, (false, true) },

                // May hide, exempt.
                { LodFamily.StopSign, (true, true) },
                { LodFamily.Mailbox, (true, true) },
                { LodFamily.Bench, (true, true) },
                { LodFamily.NewspaperBox, (true, true) },
                { LodFamily.ChewBone, (true, true) },
                { LodFamily.Package, (true, true) },
            };

        /// <summary>Whether the family's models ship LOD0 only.</summary>
        public static bool IsExempt(LodFamily family) => Get(family).Exempt;

        /// <summary>Whether the family's models may be hidden below the 12 px switch point.</summary>
        public static bool MayHide(LodFamily family) => Get(family).MayHide;

        /// <summary>How many mesh levels the family's models ship (LOD0, LOD1, LOD2).</summary>
        public static int MeshLevelCount(LodFamily family) =>
            IsExempt(family) ? ExemptMeshLevels : MayHide(family) ? MayHideMeshLevels : FullMeshLevels;

        /// <summary>Whether the family's models carry a LODGroup: all but the exempt, always-drawn ones.</summary>
        public static bool HasLodGroup(LodFamily family) => !IsExempt(family) || MayHide(family);

        /// <summary>
        /// The screen-relative height at which each mesh level stops showing, one per level from
        /// LOD0: the next level shows below it, and below the last nothing shows. Derived only from
        /// <see cref="LodSwitch"/>'s switch points. Empty for a family with no LODGroup.
        /// </summary>
        public static IReadOnlyList<float> ScreenTransitions(LodFamily family)
        {
            if (!HasLodGroup(family))
            {
                return Array.Empty<float>();
            }

            if (IsExempt(family))
            {
                return new[] { LodSwitch.Lod2ScreenFraction };
            }

            return MayHide(family)
                ? new[] { LodSwitch.Lod1ScreenFraction, LodSwitch.Lod2ScreenFraction }
                : new[] { LodSwitch.Lod1ScreenFraction, LodSwitch.Lod2ScreenFraction, NeverHidden };
        }

        private static readonly Dictionary<StreetPropKind, LodFamily> StreetProps = new Dictionary<StreetPropKind, LodFamily>
        {
            { StreetPropKind.LampPost, LodFamily.LampPost },
            { StreetPropKind.FireHydrant, LodFamily.FireHydrant },
            { StreetPropKind.StopSign, LodFamily.StopSign },
            { StreetPropKind.Mailbox, LodFamily.Mailbox },
            { StreetPropKind.Bench, LodFamily.Bench },
            { StreetPropKind.NewspaperBox, LodFamily.NewspaperBox },
        };

        private static readonly Dictionary<string, LodFamily> Items = new Dictionary<string, LodFamily>
        {
            { ItemCatalog.ToyItemName, LodFamily.Toy },
            { ItemCatalog.BallItemName, LodFamily.Ball },
            { ItemCatalog.ChewBoneItemName, LodFamily.ChewBone },
            { ComfortItemModels.BedItemName, LodFamily.Bed },
            { ComfortItemModels.CushionItemName, LodFamily.Cushion },
            { ComfortItemModels.BlanketItemName, LodFamily.Blanket },
        };

        /// <summary>The family of an in-use street prop's model.</summary>
        public static LodFamily ForStreetProp(StreetPropKind kind) =>
            StreetProps.TryGetValue(kind, out var family)
                ? family
                : throw new ArgumentOutOfRangeException(nameof(kind), kind, null);

        /// <summary>The family of a fence piece: the privacy and picket panels have levels (#1033);
        /// every post, and every split-rail and chain-link piece, is exempt.</summary>
        public static LodFamily ForFencePiece(FenceStyle style, FencePieceKind kind) =>
            kind == FencePieceKind.Panel && (style == FenceStyle.Privacy || style == FenceStyle.Picket)
                ? LodFamily.FenceBoardPanel
                : LodFamily.FencePiece;

        /// <summary>The family of a yard item's model, by its <see cref="ItemCatalog"/> name.</summary>
        public static LodFamily ForItem(string itemName) =>
            itemName != null && Items.TryGetValue(itemName, out var family)
                ? family
                : throw new ArgumentOutOfRangeException(nameof(itemName), itemName, null);

        /// <summary>The Resources path of a model's <paramref name="level"/> (0 is the model itself),
        /// in its set's naming. Dogs name theirs per breed (<see cref="DogModelCatalog.LevelResourcePath"/>).</summary>
        public static string LevelResourcePath(LodFamily family, string lod0ResourcePath, int level) =>
            level == 0
                ? lod0ResourcePath
                : lod0ResourcePath + (family == LodFamily.House ? HouseLevelSeparator : LevelSeparator) + level;

        private static (bool Exempt, bool MayHide) Get(LodFamily family) =>
            Table.TryGetValue(family, out var entry)
                ? entry
                : throw new ArgumentOutOfRangeException(nameof(family), family, null);
    }
}
