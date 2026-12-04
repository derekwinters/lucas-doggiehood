using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #813 (rule from #831): each fenced lot picks one of the four approved
    /// fence styles at random from its seed, like the pool shape (#926/#978).
    /// Invariant — a lot's fence style never changes: the same lot shows the
    /// same style in every session and at every house level. The style's
    /// in-use pieces load from <c>Assets/Art/World/fences/Resources/</c>,
    /// unchanged from the approved exports, and the reference-only gate never
    /// ships.
    /// </summary>
    public class FenceStylesTests
    {
        private const float Tolerance = 0.0005f;

        /// <summary>Enough house ids to cover the starters and many zone houses.</summary>
        private const int HouseIdsChecked = 60;

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        private static string FenceSetFolder() =>
            Path.Combine(RepoRoot(), "art-source", "blender", "environment", "fences");

        private static JsonElement Stats() => JsonDocument.Parse(File.ReadAllText(Path.Combine(
            FenceSetFolder(), "exports", "fences_stats.json"))).RootElement;

        private static readonly FencePieceKind[] Kinds =
        {
            FencePieceKind.Panel, FencePieceKind.LinePost, FencePieceKind.CornerPost, FencePieceKind.EndPost,
        };

        [Test]
        public void ThereAreFourStyles()
        {
            Assert.That(FenceStyles.All, Is.EquivalentTo(new[]
            {
                FenceStyle.Privacy, FenceStyle.Picket, FenceStyle.SplitRail, FenceStyle.ChainLink,
            }));
        }

        [Test]
        public void ALotsStyle_IsTheSameOnEveryCall()
        {
            for (var houseId = 1; houseId <= HouseIdsChecked; houseId++)
            {
                var first = FenceStyles.ForHouse(houseId);
                for (var call = 0; call < 3; call++)
                {
                    Assert.That(FenceStyles.ForHouse(houseId), Is.EqualTo(first), $"house {houseId}");
                }
            }
        }

        [Test]
        public void ALotsStyle_FollowsTheLotSeed_TheSameRuleAsThePoolShape()
        {
            // #831: "seeded per lot" — two lots with the same seed get the same style.
            for (var houseId = 1; houseId <= HouseIdsChecked; houseId++)
            {
                Assert.That(FenceStyles.ForHouse(houseId), Is.EqualTo(FenceStyles.ForSeed(LotLayout.SeedFor(houseId))),
                    $"house {houseId}");
            }
        }

        [Test]
        public void AllFourStyles_OccurAcrossLots()
        {
            var seen = Enumerable.Range(1, HouseIdsChecked).Select(FenceStyles.ForHouse).Distinct().ToList();
            Assert.That(seen, Is.EquivalentTo(FenceStyles.All));
        }

        [TestCase(FenceStyle.Privacy, 1.83f)]
        [TestCase(FenceStyle.Picket, 1.07f)]
        [TestCase(FenceStyle.SplitRail, 1.35f)]
        [TestCase(FenceStyle.ChainLink, 1.22f)]
        public void EachStyle_HasItsApprovedHeight(FenceStyle style, float height)
        {
            Assert.That(FenceStyles.Height(style), Is.EqualTo(height).Within(Tolerance));
        }

        [Test]
        public void ThePanel_IsOneNominalBay_InEveryStyle()
        {
            // The panel runs post centre to post centre over FenceTiling's nominal bay,
            // so the whole-panel count per run is today's.
            var stats = Stats();
            foreach (var style in FenceStyles.All)
            {
                var panel = stats.GetProperty("fence_" + FenceStyles.Key(style) + "_panel");
                Assert.That((float)panel.GetProperty("size_xyz_m")[0].GetDouble(),
                    Is.EqualTo(FenceTiling.NominalPanelLength).Within(Tolerance), style.ToString());
            }
        }

        [Test]
        public void EveryInUsePiece_LoadsFromTheFencesResourcesFolder_AsTheApprovedExport()
        {
            foreach (var style in FenceStyles.All)
            {
                foreach (var kind in Kinds)
                {
                    var resource = FenceStyles.ResourcePath(style, kind);
                    Assert.That(resource, Is.EqualTo("exports/fence_" + FenceStyles.Key(style) + "_" + FenceStyles.Key(kind)));
                    var asset = FenceStyles.AssetPath(style, kind);
                    Assert.That(asset, Is.EqualTo("Assets/Art/World/fences/Resources/" + resource + ".gltf"));
                    foreach (var ext in new[] { ".gltf", ".bin" })
                    {
                        var path = Path.Combine(RepoRoot(), "Assets", "Art", "World", "fences", "Resources", resource + ext);
                        Assert.That(File.Exists(path), Is.True, path + " is committed");
                        Assert.That(File.ReadAllBytes(path), Is.EqualTo(File.ReadAllBytes(
                            Path.Combine(FenceSetFolder(), resource + ext))), path + " is the approved export, unchanged");
                    }
                }
            }
        }

        [TestCase(FenceStyle.Privacy, "privacy")]
        [TestCase(FenceStyle.Picket, "picket")]
        [TestCase(FenceStyle.SplitRail, "splitrail")]
        [TestCase(FenceStyle.ChainLink, "chainlink")]
        public void EachStyle_UsesItsArtSourceName(FenceStyle style, string key)
        {
            Assert.That(FenceStyles.Key(style), Is.EqualTo(key));
        }

        [Test]
        public void TheReferenceOnlyGate_NeverShipsUnderAssets()
        {
            // world-art.md: reference-only assets never ship in the build; the gate leaf is reference only.
            var shipped = Directory.GetFiles(Path.Combine(RepoRoot(), "Assets", "Art", "World", "fences"), "*",
                SearchOption.AllDirectories);
            Assert.That(shipped.Where(f => Path.GetFileName(f).Contains("gate", StringComparison.OrdinalIgnoreCase)),
                Is.Empty);
        }
    }
}
