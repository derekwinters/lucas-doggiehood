using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#811: the 8 in-use textured tree models, their crown widths and how a tree's
    /// model is picked. The crown widths are pinned to
    /// art-source/blender/environment/trees/exports/trees_textured_stats.json so Core and
    /// Blender cannot drift.</summary>
    public class TreeModelsTests
    {
        private const float JsonTolerance = 0.001f;
        private const int RollSeeds = 500;

        private static readonly YardTreeKind[] Sizes = { YardTreeKind.TreeLarge, YardTreeKind.TreeSmall };

        private static JsonElement LoadStats()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "art-source")))
            {
                dir = dir.Parent;
            }

            Assert.IsNotNull(dir, "art-source/ not found above the test binaries");
            var path = Path.Combine(dir.FullName, "art-source", "blender", "environment", "trees", "exports",
                "trees_textured_stats.json");
            return JsonDocument.Parse(File.ReadAllText(path)).RootElement;
        }

        [Test]
        public void TheInUseSpeciesAreMapleCherrySpruceAndColumnar()
        {
            CollectionAssert.AreEquivalent(
                new[] { TreeSpecies.Maple, TreeSpecies.Cherry, TreeSpecies.Spruce, TreeSpecies.Columnar },
                TreeModels.InUseSpecies);
        }

        [Test]
        public void EachInUseModelsCrownWidth_IsItsWidestHorizontalSize_InTheStatsFile()
        {
            var stats = LoadStats();
            foreach (var species in TreeModels.InUseSpecies)
            foreach (var size in Sizes)
            {
                var name = TreeModels.ModelName(species, size);
                Assert.IsTrue(stats.TryGetProperty(name, out var model), $"{name} is not in trees_textured_stats.json");
                var xyz = model.GetProperty("size_xyz_m");
                var widest = Math.Max(xyz[0].GetSingle(), xyz[1].GetSingle());
                Assert.That(TreeModels.CrownWidth(species, size), Is.EqualTo(widest).Within(JsonTolerance), name);
            }
        }

        [Test]
        public void LargeMapsToTheLargeModel_AndSmallToTheYoungModel()
        {
            Assert.AreEqual("tree-maple-large", TreeModels.ModelName(TreeSpecies.Maple, YardTreeKind.TreeLarge));
            Assert.AreEqual("tree-maple-small", TreeModels.ModelName(TreeSpecies.Maple, YardTreeKind.TreeSmall));
            Assert.AreEqual("tree-cherry-large", TreeModels.ModelName(TreeSpecies.Cherry, YardTreeKind.TreeLarge));
            Assert.AreEqual("tree-spruce-small", TreeModels.ModelName(TreeSpecies.Spruce, YardTreeKind.TreeSmall));
            Assert.AreEqual("tree-columnar-small", TreeModels.ModelName(TreeSpecies.Columnar, YardTreeKind.TreeSmall));
        }

        [Test]
        public void EachModelLoadsFromTheCopiedExportsFolder()
        {
            foreach (var species in TreeModels.InUseSpecies)
            foreach (var size in Sizes)
            {
                Assert.AreEqual("exports/" + TreeModels.ModelName(species, size), TreeModels.ResourceKey(species, size));
            }
        }

        [Test]
        public void TheCrownRadius_IsHalfTheWidthTimesTheDrawnScale()
        {
            const float scale = 1.2f;
            Assert.That(TreeModels.CrownRadius(TreeSpecies.Cherry, YardTreeKind.TreeLarge, scale),
                Is.EqualTo(TreeModels.CrownWidth(TreeSpecies.Cherry, YardTreeKind.TreeLarge) * scale / 2f).Within(1e-5f));
        }

        [Test]
        public void TheYoungColumnarTree_IsTheNarrowestInUseModel()
        {
            var narrowest = TreeModels.CrownWidth(TreeSpecies.Columnar, YardTreeKind.TreeSmall);
            foreach (var species in TreeModels.InUseSpecies)
            foreach (var size in Sizes)
            {
                Assert.That(TreeModels.CrownWidth(species, size), Is.GreaterThanOrEqualTo(narrowest));
            }
        }

        [Test]
        public void TheSpeciesRoll_UsesOnlyTheFourInUseSpecies_AndReachesEachOfThem()
        {
            var seen = new HashSet<TreeSpecies>();
            for (var seed = 0; seed < RollSeeds; seed++)
            {
                var species = TreeModels.RollSpecies(new Random(seed));
                CollectionAssert.Contains(TreeModels.InUseSpecies, species);
                seen.Add(species);
            }

            CollectionAssert.AreEquivalent(TreeModels.InUseSpecies, seen);
        }

        [Test]
        public void TheSpeciesRoll_IsTheSameForTheSameSeed()
        {
            for (var seed = 0; seed < RollSeeds; seed++)
            {
                Assert.AreEqual(TreeModels.RollSpecies(new Random(seed)), TreeModels.RollSpecies(new Random(seed)));
            }
        }

        [Test]
        public void TheFallback_IsTheRolledTree_ThenColumnarAtTheSameSize_ThenYoungColumnar()
        {
            CollectionAssert.AreEqual(
                new[]
                {
                    (TreeSpecies.Maple, YardTreeKind.TreeLarge),
                    (TreeSpecies.Columnar, YardTreeKind.TreeLarge),
                    (TreeSpecies.Columnar, YardTreeKind.TreeSmall),
                },
                TreeModels.FallbackChain(TreeSpecies.Maple, YardTreeKind.TreeLarge));
            CollectionAssert.AreEqual(
                new[] { (TreeSpecies.Spruce, YardTreeKind.TreeSmall), (TreeSpecies.Columnar, YardTreeKind.TreeSmall) },
                TreeModels.FallbackChain(TreeSpecies.Spruce, YardTreeKind.TreeSmall));
            CollectionAssert.AreEqual(
                new[] { (TreeSpecies.Columnar, YardTreeKind.TreeLarge), (TreeSpecies.Columnar, YardTreeKind.TreeSmall) },
                TreeModels.FallbackChain(TreeSpecies.Columnar, YardTreeKind.TreeLarge));
            CollectionAssert.AreEqual(
                new[] { (TreeSpecies.Columnar, YardTreeKind.TreeSmall) },
                TreeModels.FallbackChain(TreeSpecies.Columnar, YardTreeKind.TreeSmall));
        }
    }
}
