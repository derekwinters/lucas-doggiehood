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
    /// #812: the six in-use street props (docs/specs/world/world-art.md#street-props) load from
    /// <c>Assets/Art/World/street-props/Resources/</c>, unchanged from the approved exports, and
    /// each prop's footprint is its model's plan size. Invariant — reference-only assets never
    /// ship in the build.
    /// </summary>
    public class StreetPropModelsTests
    {
        private const double Tolerance = 1e-6;

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        private static string SetFolder() =>
            Path.Combine(RepoRoot(), "art-source", "blender", "environment", "street-props");

        private static JsonElement Stats() => JsonDocument.Parse(File.ReadAllText(Path.Combine(
            SetFolder(), "exports", "street_props_stats.json"))).RootElement;

        [Test]
        public void ThereAreSixProps()
        {
            Assert.That(StreetPropModels.All, Is.EquivalentTo(new[]
            {
                StreetPropKind.StopSign, StreetPropKind.LampPost, StreetPropKind.Mailbox,
                StreetPropKind.FireHydrant, StreetPropKind.Bench, StreetPropKind.NewspaperBox,
            }));
        }

        [TestCase(StreetPropKind.StopSign, "stop_sign")]
        [TestCase(StreetPropKind.LampPost, "lamp_post_lantern")]
        [TestCase(StreetPropKind.Mailbox, "mailbox")]
        [TestCase(StreetPropKind.FireHydrant, "fire_hydrant")]
        [TestCase(StreetPropKind.Bench, "bench_park")]
        [TestCase(StreetPropKind.NewspaperBox, "newspaper_box")]
        public void EachProp_LoadsItsApprovedModel_FromTheStreetPropsResourcesFolder(StreetPropKind kind, string key)
        {
            Assert.That(StreetPropModels.Key(kind), Is.EqualTo(key));
            Assert.That(StreetPropModels.ResourcePath(kind), Is.EqualTo("exports/" + key));
            Assert.That(StreetPropModels.AssetPath(kind),
                Is.EqualTo("Assets/Art/World/street-props/Resources/exports/" + key + ".gltf"));
            foreach (var ext in new[] { ".gltf", ".bin" })
            {
                var path = Path.Combine(RepoRoot(), "Assets", "Art", "World", "street-props", "Resources", "exports",
                    key + ext);
                Assert.That(File.Exists(path), Is.True, path + " is committed");
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(File.ReadAllBytes(
                    Path.Combine(SetFolder(), "exports", key + ext))), path + " is the approved export, unchanged");
            }
        }

        [Test]
        public void EachPropsFootprint_IsItsModelsPlanSize()
        {
            var stats = Stats();
            foreach (var kind in StreetPropModels.All)
            {
                var size = stats.GetProperty(StreetPropModels.Key(kind)).GetProperty("size_xyz_m");
                Assert.That(StreetPropModels.Width(kind), Is.EqualTo(size[0].GetDouble()).Within(Tolerance), kind.ToString());
                Assert.That(StreetPropModels.Depth(kind), Is.EqualTo(size[1].GetDouble()).Within(Tolerance), kind.ToString());
                Assert.That(StreetPropModels.Height(kind), Is.EqualTo(size[2].GetDouble()).Within(Tolerance), kind.ToString());
            }
        }

        [Test]
        public void TheLampsGlass_IsTheOneEmissiveMaterial()
        {
            // world-art.md: lamps don't glow, so the world turns this material's emission off.
            var stats = Stats();
            var emissive = StreetPropModels.All
                .SelectMany(k => stats.GetProperty(StreetPropModels.Key(k)).GetProperty("materials").EnumerateObject())
                .Where(m => m.Value.GetProperty("emissive").GetBoolean())
                .Select(m => m.Name)
                .Distinct()
                .ToList();
            Assert.That(emissive, Is.EqualTo(new[] { StreetPropModels.LampGlassMaterialName }));
        }

        [Test]
        public void OnlyTheInUseProps_ShipUnderAssets()
        {
            // world-art.md: reference-only assets never ship in the build.
            var shipped = Directory.GetFiles(
                    Path.Combine(RepoRoot(), "Assets", "Art", "World", "street-props", "Resources", "exports"), "*.gltf")
                .Select(Path.GetFileNameWithoutExtension)
                .ToList();
            var inUse = StreetPropModels.All.Select(StreetPropModels.Key).ToList();
            Assert.That(shipped.Where(s => !inUse.Any(k => s == k || s.StartsWith(k + "_lod", StringComparison.Ordinal))),
                Is.Empty);
        }
    }
}
