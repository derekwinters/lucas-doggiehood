using System;
using System.Collections.Generic;

namespace Doggiehood.Core.World
{
    /// <summary>The six in-use street props (#797, #812; docs/specs/world/world-art.md#street-props).</summary>
    public enum StreetPropKind
    {
        StopSign,
        LampPost,
        Mailbox,
        FireHydrant,
        Bench,
        NewspaperBox,
    }

    /// <summary>
    /// #812: where each in-use street prop's approved model loads from, and its plan size. The
    /// models are copied into <see cref="ResourcesFolder"/> by the one-command export, each with
    /// its origin on the ground at the post base or footprint centre and its front facing
    /// model-local +Z (Blender −Y, <see cref="Art.BlenderModelAxes"/>). Width runs across the
    /// front (model X), depth front to back (model Z); the sizes are the exports' own figures
    /// (art-source/blender/environment/street-props/exports/street_props_stats.json).
    /// </summary>
    public static class StreetPropModels
    {
        public const string ResourcesFolder = "Assets/Art/World/street-props/Resources/";
        public const string ExportsSubfolder = "exports/";
        public const string ModelExtension = ".gltf";

        /// <summary>The lantern's glass, the only emissive material; the world draws it unlit.</summary>
        public const string LampGlassMaterialName = "DH_Prop_lamp_glass";

        public static readonly IReadOnlyList<StreetPropKind> All = new[]
        {
            StreetPropKind.StopSign, StreetPropKind.LampPost, StreetPropKind.Mailbox,
            StreetPropKind.FireHydrant, StreetPropKind.Bench, StreetPropKind.NewspaperBox,
        };

        private static readonly Dictionary<StreetPropKind, (string Key, double Width, double Depth, double Height)> Models =
            new Dictionary<StreetPropKind, (string, double, double, double)>
            {
                { StreetPropKind.StopSign, ("stop_sign", 0.874, 0.094, 3.174) },
                { StreetPropKind.LampPost, ("lamp_post_lantern", 0.428, 0.495, 5.014) },
                { StreetPropKind.Mailbox, ("mailbox", 0.227, 0.6, 1.472) },
                { StreetPropKind.FireHydrant, ("fire_hydrant", 0.483, 0.445, 0.92) },
                { StreetPropKind.Bench, ("bench_park", 1.84, 0.675, 1.019) },
                { StreetPropKind.NewspaperBox, ("newspaper_box", 0.605, 0.523, 1.255) },
            };

        /// <summary>The model's name in the street-props set.</summary>
        public static string Key(StreetPropKind kind) => Get(kind).Key;

        /// <summary>The Resources key the world loads the model by.</summary>
        public static string ResourcePath(StreetPropKind kind) => ExportsSubfolder + Key(kind);

        /// <summary>The model's asset path in the project.</summary>
        public static string AssetPath(StreetPropKind kind) => ResourcesFolder + ResourcePath(kind) + ModelExtension;

        /// <summary>The plan size across the model's front, metres.</summary>
        public static double Width(StreetPropKind kind) => Get(kind).Width;

        /// <summary>The plan size from the model's front to its back, metres.</summary>
        public static double Depth(StreetPropKind kind) => Get(kind).Depth;

        /// <summary>The model's height, metres.</summary>
        public static double Height(StreetPropKind kind) => Get(kind).Height;

        private static (string Key, double Width, double Depth, double Height) Get(StreetPropKind kind) =>
            Models.TryGetValue(kind, out var model)
                ? model
                : throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
    }
}
