using System;
using System.Collections.Generic;

namespace Doggiehood.Core.World
{
    /// <summary>The species of an in-use textured tree (#811). The approved street tree and
    /// Japanese maple are reference-only and have no entry.</summary>
    public enum TreeSpecies
    {
        Maple,
        Cherry,
        Spruce,
        Columnar,
    }

    /// <summary>
    /// The 8 in-use textured tree models (#811, docs/specs/world/world-art.md#trees): maple,
    /// cherry, spruce and columnar, each large and young. A tree's large/small pick
    /// (<see cref="YardTreeKind"/>) sets the size and its species is rolled per tree. The
    /// models are real-size in metres, drawn at scale 1 × the tree's #458 size, and each is
    /// fitted by its own crown: a circle on the trunk whose diameter is the model's widest
    /// horizontal size (pinned to trees_textured_stats.json) × its drawn scale.
    /// </summary>
    public static class TreeModels
    {
        /// <summary>Where the copied exports sit under the trees' Resources folder.</summary>
        public const string ResourcePrefix = "exports/";

        private const string ModelPrefix = "tree-";
        private const string LargeSuffix = "-large";
        private const string YoungSuffix = "-small";

        // Widest horizontal size (max of X and Y) of each model, metres, from
        // art-source/blender/environment/trees/exports/trees_textured_stats.json.
        public const float MapleLargeCrownWidth = 7.71f;
        public const float MapleYoungCrownWidth = 4.7f;
        public const float CherryLargeCrownWidth = 8.23f;
        public const float CherryYoungCrownWidth = 4.77f;
        public const float SpruceLargeCrownWidth = 6.19f;
        public const float SpruceYoungCrownWidth = 3.4f;
        public const float ColumnarLargeCrownWidth = 2.9f;
        public const float ColumnarYoungCrownWidth = 1.87f;

        /// <summary>The species a tree may roll, in roll order.</summary>
        public static IReadOnlyList<TreeSpecies> InUseSpecies { get; } = new[]
        {
            TreeSpecies.Maple, TreeSpecies.Cherry, TreeSpecies.Spruce, TreeSpecies.Columnar,
        };

        /// <summary>The model's export name: large picks the "large" model, small the "young" one.</summary>
        public static string ModelName(TreeSpecies species, YardTreeKind size) =>
            ModelPrefix + SpeciesName(species) + (size == YardTreeKind.TreeLarge ? LargeSuffix : YoungSuffix);

        /// <summary>The Resources key the model loads by.</summary>
        public static string ResourceKey(TreeSpecies species, YardTreeKind size) =>
            ResourcePrefix + ModelName(species, size);

        /// <summary>The model's widest horizontal size at scale 1, metres.</summary>
        public static float CrownWidth(TreeSpecies species, YardTreeKind size)
        {
            var large = size == YardTreeKind.TreeLarge;
            switch (species)
            {
                case TreeSpecies.Maple: return large ? MapleLargeCrownWidth : MapleYoungCrownWidth;
                case TreeSpecies.Cherry: return large ? CherryLargeCrownWidth : CherryYoungCrownWidth;
                case TreeSpecies.Spruce: return large ? SpruceLargeCrownWidth : SpruceYoungCrownWidth;
                case TreeSpecies.Columnar: return large ? ColumnarLargeCrownWidth : ColumnarYoungCrownWidth;
                default: throw new ArgumentOutOfRangeException(nameof(species), species, null);
            }
        }

        /// <summary>The crown circle's radius for a tree drawn at <paramref name="scale"/>.</summary>
        public static float CrownRadius(TreeSpecies species, YardTreeKind size, float scale) =>
            CrownWidth(species, size) * scale / 2f;

        /// <summary>One species, rolled from the tree's own seeded stream.</summary>
        public static TreeSpecies RollSpecies(Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            return InUseSpecies[rng.Next(InUseSpecies.Count)];
        }

        /// <summary>The models a tree tries, in order, until its crown fits: the rolled tree,
        /// then a columnar tree at the same size, then a young columnar tree.</summary>
        public static IReadOnlyList<(TreeSpecies Species, YardTreeKind Size)> FallbackChain(
            TreeSpecies species, YardTreeKind size)
        {
            var chain = new List<(TreeSpecies, YardTreeKind)> { (species, size) };
            foreach (var next in new[] { (TreeSpecies.Columnar, size), (TreeSpecies.Columnar, YardTreeKind.TreeSmall) })
            {
                if (!chain.Contains(next)) chain.Add(next);
            }

            return chain;
        }

        private static string SpeciesName(TreeSpecies species)
        {
            switch (species)
            {
                case TreeSpecies.Maple: return "maple";
                case TreeSpecies.Cherry: return "cherry";
                case TreeSpecies.Spruce: return "spruce";
                case TreeSpecies.Columnar: return "columnar";
                default: throw new ArgumentOutOfRangeException(nameof(species), species, null);
            }
        }
    }
}
