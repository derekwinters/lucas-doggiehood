using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#810: each base's bottom front step, which sets its front walkway's width and
    /// where the walkway starts. Pinned to the paving check's report
    /// (art-source/blender/environment/paving/paving_report.json, read from each base's Blender
    /// geometry by dh_paving.front_steps) so Core and Blender cannot drift.</summary>
    public class BottomStepTests
    {
        private const float ReportTolerance = 0.006f; // the report rounds to 0.01 m

        /// <summary>The lot scene the report measures puts each base's front line this far from
        /// the sidewalk's outer edge (the one setback rule, #852), and tucks the walkway this
        /// far under the step (dh_paving.WALK_TUCK).</summary>
        private const float SceneSetback = 3.75f;
        private const float SceneTuck = 0.05f;

        private static readonly int[] AllBases = Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count).ToArray();

        internal static JsonElement LoadReport()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "art-source")))
            {
                dir = dir.Parent;
            }

            Assert.IsNotNull(dir, "art-source/ not found above the test binaries");
            var path = Path.Combine(dir.FullName, "art-source", "blender", "environment", "paving", "paving_report.json");
            return JsonDocument.Parse(File.ReadAllText(path)).RootElement;
        }

        [Test]
        public void EachBasesBottomStepWidth_MatchesItsBlenderGeometry()
        {
            var lots = LoadReport().GetProperty("lot_p1");
            foreach (var baseId in AllBases)
            {
                var expected = lots.GetProperty("base_" + baseId).GetProperty("step_width_m").GetSingle();
                Assert.That(HousePieces.BottomStepWidth(baseId), Is.EqualTo(expected).Within(ReportTolerance),
                    $"base {baseId}");
            }
        }

        [Test]
        public void EachBasesBottomStepFront_GivesTheReportedWalkwayLength()
        {
            var lots = LoadReport().GetProperty("lot_p1");
            foreach (var baseId in AllBases)
            {
                var walkway = lots.GetProperty("base_" + baseId).GetProperty("walkway_m").GetSingle();
                var stepAheadOfFrontLine = HouseBases.Get(baseId).FrontLineY - HousePieces.BottomStepFrontY(baseId);
                Assert.That(SceneSetback - stepAheadOfFrontLine + SceneTuck, Is.EqualTo(walkway).Within(ReportTolerance),
                    $"base {baseId}");
            }
        }

        [Test]
        public void TheBottomStepNeverStandsInFrontOfTheBasesFinishedOutline()
        {
            foreach (var baseId in AllBases)
            {
                Assert.That(HousePieces.BottomStepFrontY(baseId),
                    Is.GreaterThanOrEqualTo(HousePieces.BaseFootprint(baseId).MinY - ReportTolerance), $"base {baseId}");
            }
        }
    }
}
