using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Doggiehood.Core.Art;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>Alpha-cutout texture import settings (#1134,
    /// docs/engineering/blender-pipeline.md). Invariant: every texture a
    /// cut-out (MASK) material samples as base colour imports with
    /// coverage-preserving mipmaps at that material's alpha cut-off. The set
    /// is derived from the committed glTF files, never a hand-kept list.</summary>
    public class CutoutTextureImportTests
    {
        private const string SampleGltfPath = "Assets/Art/World/sample/Resources/exports/sample.gltf";

        // One of each case: a MASK material with a base-colour texture and no
        // alphaCutoff, a MASK material with its own alphaCutoff, an OPAQUE and
        // a BLEND material with base-colour textures, and a MASK material
        // whose only texture is a normal map.
        private const string SampleGltf = @"{
  ""asset"": {""version"": ""2.0""},
  ""materials"": [
    {""name"": ""leaves"", ""alphaMode"": ""MASK"",
     ""pbrMetallicRoughness"": {""baseColorTexture"": {""index"": 0}}},
    {""name"": ""wire"", ""alphaMode"": ""MASK"", ""alphaCutoff"": 0.25,
     ""pbrMetallicRoughness"": {""baseColorTexture"": {""index"": 1}}},
    {""name"": ""bark"", ""pbrMetallicRoughness"": {""baseColorTexture"": {""index"": 2}}},
    {""name"": ""glass"", ""alphaMode"": ""BLEND"",
     ""pbrMetallicRoughness"": {""baseColorTexture"": {""index"": 3}}},
    {""name"": ""bumpy"", ""alphaMode"": ""MASK"", ""normalTexture"": {""index"": 4}}
  ],
  ""textures"": [
    {""source"": 0}, {""source"": 1}, {""source"": 2}, {""source"": 3}, {""source"": 4}
  ],
  ""images"": [
    {""uri"": ""../textures/leaf_atlas.png""},
    {""uri"": ""../textures/wire%20color.png""},
    {""uri"": ""../textures/bark.png""},
    {""uri"": ""../textures/glass.png""},
    {""uri"": ""../textures/leaf_normal.png""}
  ]
}";

        private static readonly string[] ExpectedCommittedCutouts =
        {
            "Assets/Art/World/fences/Resources/textures/fence_chainlink_color.png",
            "Assets/Art/World/fences/Resources/textures/fence_wire_color.png",
            "Assets/Art/World/trees/Resources/textures/cherry_blossom_atlas.png",
            "Assets/Art/World/trees/Resources/textures/column_leaf_atlas.png",
            "Assets/Art/World/trees/Resources/textures/maple_leaf_atlas.png",
            "Assets/Art/World/trees/Resources/textures/spruce_needle_atlas.png",
        };

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        private static IEnumerable<(string assetPath, string json)> CommittedGltfs()
        {
            var root = RepoRoot();
            foreach (var dir in ModelImportMeta.ModelRoots)
            {
                var abs = Path.Combine(root, dir);
                if (!Directory.Exists(abs)) continue;
                foreach (var f in Directory.EnumerateFiles(abs, "*.gltf", SearchOption.AllDirectories))
                    yield return (Path.GetRelativePath(root, f).Replace('\\', '/'), File.ReadAllText(f));
            }
        }

        [Test]
        public void TheScanReturnsOnlyBaseColourImagesOfMaskMaterials_WithTheGltfDefaultCutoff()
        {
            var found = ModelImportMeta.CutoutTextures(SampleGltfPath, SampleGltf);

            Assert.That(found.Select(t => t.AssetPath), Is.EquivalentTo(new[]
            {
                "Assets/Art/World/sample/Resources/textures/leaf_atlas.png",
                "Assets/Art/World/sample/Resources/textures/wire color.png",
            }));
            Assert.That(found.Single(t => t.AssetPath.EndsWith("leaf_atlas.png")).AlphaCutoff,
                Is.EqualTo(ModelImportMeta.DefaultAlphaCutoff));
            Assert.That(found.Single(t => t.AssetPath.EndsWith("wire color.png")).AlphaCutoff,
                Is.EqualTo(0.25f));
        }

        [Test]
        public void TheGltfDefaultAlphaCutoffIsOneHalf()
        {
            Assert.That(ModelImportMeta.DefaultAlphaCutoff, Is.EqualTo(0.5f));
        }

        [Test]
        public void OneTextureCutAtTwoDifferentCutoffs_IsRejected()
        {
            // One importer can hold only one reference value, so two MASK
            // materials disagreeing about one texture cannot both be honoured.
            var other = SampleGltf.Replace("\"alphaCutoff\": 0.25,", "")
                .Replace("wire%20color.png", "leaf_atlas.png");
            var gltfs = new[]
            {
                (SampleGltfPath, SampleGltf),
                ("Assets/Art/World/sample/Resources/exports/other.gltf",
                    SampleGltf.Replace("wire%20color.png", "leaf_atlas.png")),
            };
            Assert.That(() => ModelImportMeta.CutoutTextureSet(gltfs),
                Throws.InvalidOperationException.With.Message.Contains("leaf_atlas.png"));
            Assert.That(ModelImportMeta.CutoutTextureSet(new[] { (SampleGltfPath, other) }).Count, Is.EqualTo(1));
        }

        [Test]
        public void TheCommittedExportsCutOutExactlyTheFenceWireAndLeafAtlases()
        {
            var set = ModelImportMeta.CutoutTextureSet(CommittedGltfs());

            Assert.That(set.Select(t => t.AssetPath), Is.EqualTo(ExpectedCommittedCutouts));
            Assert.That(set.Select(t => t.AlphaCutoff), Is.All.EqualTo(ModelImportMeta.DefaultAlphaCutoff));
        }

        [Test]
        public void EveryCommittedCutoutTexture_HasACoveragePreservingMetaAtItsCutoff()
        {
            var root = RepoRoot();
            var set = ModelImportMeta.CutoutTextureSet(CommittedGltfs());
            Assert.That(set, Is.Not.Empty);
            foreach (var texture in set)
            {
                var metaPath = Path.Combine(root, texture.AssetPath + ".meta");
                Assert.IsTrue(File.Exists(metaPath),
                    texture.AssetPath + ".meta is missing; run art-source/blender/write_unity_meta.py");
                Assert.That(MetaProblems(texture, File.ReadAllText(metaPath)), Is.Empty, texture.AssetPath);
            }
        }

        [Test]
        public void ACutoutMetaWithoutPreservedCoverage_FailsTheCheck()
        {
            // The invariant's teeth: Unity's own default TextureImporter meta
            // (the committed app icon background) mipmaps with averaged alpha.
            var texture = new CutoutTexture(ExpectedCommittedCutouts[0], ModelImportMeta.DefaultAlphaCutoff);
            var unityDefault = File.ReadAllText(Path.Combine(RepoRoot(), "Assets/Art/Icon/app-icon-background.png.meta"));

            var problems = MetaProblems(texture, unityDefault);

            Assert.That(problems, Has.Some.Contains("mipMapsPreserveCoverage"));
            Assert.That(problems, Has.Some.Contains("guid"));
        }

        [Test]
        public void ACutoutMetaAtTheWrongReferenceValue_FailsTheCheck()
        {
            var texture = new CutoutTexture(ExpectedCommittedCutouts[0], 0.25f);
            var meta = File.ReadAllText(Path.Combine(RepoRoot(), ExpectedCommittedCutouts[0] + ".meta"));

            Assert.That(MetaProblems(texture, meta), Has.Some.Contains("alphaTestReferenceValue"));
        }

        /// <summary>Everything wrong with one cut-out texture's committed
        /// .meta; empty when it imports with coverage-preserving mipmaps at
        /// the texture's cut-off under its MD5-pinned GUID. Keys and
        /// serializedVersion are Unity 6's TextureImporter's, as in the
        /// Unity-generated Assets/Art/Icon/app-icon-background.png.meta.</summary>
        private static List<string> MetaProblems(CutoutTexture texture, string meta)
        {
            var problems = new List<string>();
            void Require(string line)
            {
                if (!Regex.IsMatch(meta, "(?m)^" + Regex.Escape(line) + "\r?$")) problems.Add("missing '" + line.Trim() + "'");
            }

            Require("guid: " + ModelImportMeta.GuidForAssetPath(texture.AssetPath));
            Require("TextureImporter:");
            Require("  serializedVersion: " + ModelImportMeta.TextureImporterSerializedVersion);
            Require("    enableMipMap: 1");
            Require("    mipMapsPreserveCoverage: 1");

            var m = Regex.Match(meta, @"(?m)^    alphaTestReferenceValue: ([0-9.eE+-]+)\r?$");
            if (!m.Success)
                problems.Add("missing alphaTestReferenceValue");
            else if (float.Parse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture) != texture.AlphaCutoff)
                problems.Add("alphaTestReferenceValue " + m.Groups[1].Value + " is not the cut-off " +
                    texture.AlphaCutoff.ToString(CultureInfo.InvariantCulture));
            return problems;
        }
    }
}
