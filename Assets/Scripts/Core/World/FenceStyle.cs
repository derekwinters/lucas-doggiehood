using System;
using System.Collections.Generic;

namespace Doggiehood.Core.World
{
    /// <summary>The four approved backyard fence styles (#806, #986;
    /// art-source/blender/environment/fences/README.md).</summary>
    public enum FenceStyle
    {
        /// <summary>A. Cedar privacy, 1.83 m.</summary>
        Privacy,

        /// <summary>B. White picket, 1.07 m.</summary>
        Picket,

        /// <summary>C. Split rail with wire, 1.35 m.</summary>
        SplitRail,

        /// <summary>D. Black chain link with a plain top rail, 1.22 m.</summary>
        ChainLink,
    }

    /// <summary>
    /// #813: which style a fenced lot draws, and where each style's pieces
    /// load from. The rule is #831's: each fenced lot picks one of the four
    /// styles at random from its seed (<see cref="LotLayout.SeedFor"/>), the
    /// way the lot layout picks a pool shape (#926/#978). Nothing is saved and
    /// the pick reads nothing but the lot's seed, so
    /// <b>a lot's fence style never changes: the same lot shows the same style
    /// in every session and at every house level</b> (world-art.md → Fences).
    /// </summary>
    public static class FenceStyles
    {
        public static readonly IReadOnlyList<FenceStyle> All = new[]
        {
            FenceStyle.Privacy, FenceStyle.Picket, FenceStyle.SplitRail, FenceStyle.ChainLink,
        };

        /// <summary>The folder every fence piece is copied into by the one-command export.</summary>
        public const string ResourcesFolder = "Assets/Art/World/fences/Resources/";

        /// <summary>The fence pieces' exports subfolder under <see cref="ResourcesFolder"/>,
        /// beside the shared textures/ folder their relative URIs point at.</summary>
        public const string ExportsSubfolder = "exports/";

        public const string ModelExtension = ".gltf";

        private const string PiecePrefix = "fence_";
        private const string KeySeparator = "_";

        /// <summary>Salt mixed into the lot seed for the style pick, apart from
        /// <see cref="LotLayout"/>'s own salts (pool shape 2, toys 3, trees 4 and 5).</summary>
        private const int StyleSalt = 6;

        // The approved heights (world-art.md → Fences).
        public const float PrivacyHeight = 1.83f;
        public const float PicketHeight = 1.07f;
        public const float SplitRailHeight = 1.35f;
        public const float ChainLinkHeight = 1.22f;

        /// <summary>The style the lot of <paramref name="houseId"/> draws.</summary>
        public static FenceStyle ForHouse(int houseId) => ForSeed(LotLayout.SeedFor(houseId));

        /// <summary>The style a lot with this layout seed draws: one of the four at random.</summary>
        public static FenceStyle ForSeed(int seed) =>
            All[new Random(LotLayout.Mix(seed, StyleSalt)).Next(All.Count)];

        /// <summary>The style's approved height, metres.</summary>
        public static float Height(FenceStyle style)
        {
            switch (style)
            {
                case FenceStyle.Privacy:
                    return PrivacyHeight;
                case FenceStyle.Picket:
                    return PicketHeight;
                case FenceStyle.SplitRail:
                    return SplitRailHeight;
                case FenceStyle.ChainLink:
                    return ChainLinkHeight;
                default:
                    throw new ArgumentOutOfRangeException(nameof(style), style, "Unknown fence style.");
            }
        }

        /// <summary>The style's name in the art-source set (fence_&lt;key&gt;_&lt;piece&gt;).</summary>
        public static string Key(FenceStyle style)
        {
            switch (style)
            {
                case FenceStyle.Privacy:
                    return "privacy";
                case FenceStyle.Picket:
                    return "picket";
                case FenceStyle.SplitRail:
                    return "splitrail";
                case FenceStyle.ChainLink:
                    return "chainlink";
                default:
                    throw new ArgumentOutOfRangeException(nameof(style), style, "Unknown fence style.");
            }
        }

        /// <summary>The piece's name in the art-source set.</summary>
        public static string Key(FencePieceKind kind)
        {
            switch (kind)
            {
                case FencePieceKind.Panel:
                    return "panel";
                case FencePieceKind.LinePost:
                    return "line_post";
                case FencePieceKind.CornerPost:
                    return "corner_post";
                case FencePieceKind.EndPost:
                    return "end_post";
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown fence piece.");
            }
        }

        /// <summary>The piece's <c>Resources.Load</c> path.</summary>
        public static string ResourcePath(FenceStyle style, FencePieceKind kind) =>
            ExportsSubfolder + PiecePrefix + Key(style) + KeySeparator + Key(kind);

        /// <summary>The piece's asset path.</summary>
        public static string AssetPath(FenceStyle style, FencePieceKind kind) =>
            ResourcesFolder + ResourcePath(style, kind) + ModelExtension;
    }
}
