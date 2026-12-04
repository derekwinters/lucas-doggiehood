using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #926: each approved pool model's figures in Core — its water (a rounded
    /// rectangle), its wall and lip, its footprint and where its pivot sits in
    /// that footprint — match the committed export's stats, so Core and
    /// Blender cannot drift.
    /// </summary>
    public class PoolModelsTests
    {
        private const float Tolerance = 0.0005f;

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        private static JsonElement Stats(string file) => JsonDocument.Parse(File.ReadAllText(Path.Combine(
            RepoRoot(), "art-source", "blender", "items", "pool", "exports", file))).RootElement;

        private static float At(JsonElement e, string key, int index) => (float)e.GetProperty(key)[index].GetDouble();

        private static readonly (PoolShape Shape, string Stats)[] Shapes =
        {
            (PoolShape.Round, "pool_circle_stats.json"),
            (PoolShape.Oval, "pool_oval_stats.json"),
        };

        [Test]
        public void EachModel_MatchesItsExportStats()
        {
            foreach (var (shape, file) in Shapes)
            {
                var stats = Stats(file);
                var model = PoolModels.For(shape);

                Assert.AreEqual(At(stats, "water_m", 0) / 2f, model.WaterHalfLength, Tolerance, $"{shape}: water along its long axis");
                Assert.AreEqual(At(stats, "water_m", 1) / 2f, model.WaterHalfWidth, Tolerance, $"{shape}: water across");
                var corner = stats.GetProperty("oval_corner_radius_m");
                var wantCorner = corner.ValueKind == JsonValueKind.Null ? At(stats, "water_m", 0) / 2f : (float)corner.GetDouble();
                Assert.AreEqual(wantCorner, model.WaterCornerRadius, Tolerance, $"{shape}: corner radius");
                Assert.AreEqual((At(stats, "rim_outer_m", 0) - At(stats, "water_m", 0)) / 2f, PoolModels.RimWidth, Tolerance,
                    $"{shape}: the rim outline is the water pushed out by the wall and lip");

                Assert.AreEqual(At(stats, "footprint_size_m", 0), model.FootprintWidth, Tolerance, $"{shape}: footprint width");
                Assert.AreEqual(At(stats, "footprint_size_m", 1), model.FootprintDepth, Tolerance, $"{shape}: footprint depth");
                // Blender -Y is the steps' side: the footprint reaches further from the pivot there.
                Assert.AreEqual(-At(stats, "footprint_y_m", 0), model.StepsReach, Tolerance, $"{shape}: reach on the steps' side");
                Assert.AreEqual(At(stats, "footprint_y_m", 1), model.BackReach, Tolerance, $"{shape}: reach on the far side");
                Assert.AreEqual(At(stats, "footprint_x_m", 1), model.FootprintWidth / 2f, Tolerance, $"{shape}: footprint centred across");
            }
        }

        [Test]
        public void ThePivot_IsOffTheFootprintCentre_ByHalfTheStepsOverhang_AwayFromTheSteps()
        {
            foreach (var (shape, _) in Shapes)
            {
                var model = PoolModels.For(shape);
                Assert.AreEqual((model.StepsReach - model.BackReach) / 2f, model.PivotOffsetFromCentre, Tolerance, shape.ToString());
                Assert.AreEqual(model.StepsReach + model.BackReach, model.FootprintDepth, Tolerance, shape.ToString());
            }

            Assert.AreEqual(0.391f, PoolModels.For(PoolShape.Round).PivotOffsetFromCentre, Tolerance);
            Assert.AreEqual(0.3775f, PoolModels.For(PoolShape.Oval).PivotOffsetFromCentre, Tolerance);
        }

        [Test]
        public void TheRoundPool_IsTheRoundedRectangleWhoseHalfExtentsEqualItsCornerRadius()
        {
            var round = PoolModels.For(PoolShape.Round);
            Assert.AreEqual(2.5f, round.WaterCornerRadius, Tolerance);
            Assert.AreEqual(round.WaterCornerRadius, round.WaterHalfLength, Tolerance);
            Assert.AreEqual(round.WaterCornerRadius, round.WaterHalfWidth, Tolerance);

            var oval = PoolModels.For(PoolShape.Oval);
            Assert.AreEqual(3.0f, oval.WaterHalfLength, Tolerance);
            Assert.AreEqual(1.5f, oval.WaterHalfWidth, Tolerance);
            Assert.AreEqual(0.45f, oval.WaterCornerRadius, Tolerance);
        }

        [Test]
        public void EachModel_LoadsFromTheItemsResourcesFolder_WithItsLevels()
        {
            Assert.AreEqual("pool_circle", PoolModels.For(PoolShape.Round).ResourcePath);
            Assert.AreEqual("pool_oval", PoolModels.For(PoolShape.Oval).ResourcePath);
            foreach (var (shape, _) in Shapes)
            {
                var model = PoolModels.For(shape);
                Assert.AreEqual("Assets/Art/Items/pool/Resources/" + model.ResourcePath + ".glb", model.AssetPath);
                foreach (var level in new[] { "", "_lod1", "_lod2" })
                {
                    var path = "Assets/Art/Items/pool/Resources/" + model.ResourcePath + level + ".glb";
                    Assert.IsTrue(File.Exists(Path.Combine(RepoRoot(), path)), path + " is committed");
                    Assert.AreEqual(
                        File.ReadAllBytes(Path.Combine(RepoRoot(), "art-source", "blender", "items", "pool", "exports",
                            model.ResourcePath + level + ".glb")),
                        File.ReadAllBytes(Path.Combine(RepoRoot(), path)), path + " is the approved export, unchanged");
                }
            }
        }
    }
}
