using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Doggiehood.Core.Art;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>Serialization guards for the committed model import settings
    /// (#776, docs/engineering/unity-serialization.md): every glb/gltf under
    /// the Doggiehood house and world art folders has a hand-authored .meta
    /// with a pinned deterministic GUID, glTFast's importer script GUID, and
    /// the settings keys verified against glTFast's GltfImporter source.</summary>
    public class ModelImportMetaTests
    {
        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        private static IEnumerable<string> Models()
        {
            var root = RepoRoot();
            foreach (var dir in ModelImportMeta.ModelRoots)
            {
                var abs = Path.Combine(root, dir);
                if (!Directory.Exists(abs)) continue;
                foreach (var f in Directory.EnumerateFiles(abs, "*.*", SearchOption.AllDirectories))
                {
                    var ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext == ".glb" || ext == ".gltf")
                        yield return Path.GetRelativePath(root, f).Replace('\\', '/');
                }
            }
        }

        [Test]
        public void GuidIsDeterministicThirtyTwoHexAndPerPath()
        {
            var a = ModelImportMeta.GuidForAssetPath("Assets/Art/Houses/Doggiehood/Resources/base-01-level1.glb");
            Assert.That(a, Does.Match("^[0-9a-f]{32}$"));
            Assert.AreEqual(a, ModelImportMeta.GuidForAssetPath("Assets/Art/Houses/Doggiehood/Resources/base-01-level1.glb"));
            Assert.AreNotEqual(a, ModelImportMeta.GuidForAssetPath("Assets/Art/Houses/Doggiehood/Resources/base-02-level1.glb"));
        }

        [Test]
        public void GuidMatchesKnownMd5()
        {
            // md5("Assets/Art/Houses/Doggiehood/Resources/base-01-level1.glb")
            Assert.AreEqual("ce071b56c1e274fdc6f0bfe92e4b1d50",
                ModelImportMeta.GuidForAssetPath("Assets/Art/Houses/Doggiehood/Resources/base-01-level1.glb"));
        }

        [Test]
        public void ThereAreModelsToGuard()
        {
            Assert.GreaterOrEqual(Models().Count(), 50);
        }

        [Test]
        public void EveryModelHasAMetaWithPinnedGuidAndGltfastImporter()
        {
            var root = RepoRoot();
            foreach (var model in Models())
            {
                var metaPath = Path.Combine(root, model + ".meta");
                Assert.IsTrue(File.Exists(metaPath), model + ".meta is missing; run art-source/blender/write_unity_meta.py");
                var text = File.ReadAllText(metaPath);
                StringAssert.Contains("guid: " + ModelImportMeta.GuidForAssetPath(model) + "\n", text, model);
                StringAssert.Contains("ScriptedImporter:", text, model);
                StringAssert.Contains("script: {fileID: 11500000, guid: " + ModelImportMeta.GltfastImporterGuid + ", type: 3}", text, model);
            }
        }

        [Test]
        public void EveryMetaImportsMeshesOnlyWithUnitScale()
        {
            var root = RepoRoot();
            foreach (var model in Models())
            {
                var text = File.ReadAllText(Path.Combine(root, model + ".meta"));
                // ComponentType.Mesh == 2: no cameras, lights or animation.
                Assert.That(text, Does.Match(@"(?m)^  instantiationSettings:\n    mask: 2\n"), model);
                StringAssert.Contains("    lightIntensityFactor: 1\n", text, model);
                StringAssert.Contains("    nodeNameMethod: 1\n", text, model);
                StringAssert.Contains("    generateMipMaps: 1\n", text, model);
                StringAssert.DoesNotContain("scale", text.ToLowerInvariant().Replace("lightintensityfactor", ""), model);
            }
        }

        [Test]
        public void GltfastIsPinnedToAnExactVersionInTheManifest()
        {
            var text = File.ReadAllText(Path.Combine(RepoRoot(), "Packages", "manifest.json"));
            var m = Regex.Match(text, "\"com\\.unity\\.cloud\\.gltfast\"\\s*:\\s*\"([^\"]+)\"");
            Assert.IsTrue(m.Success, "com.unity.cloud.gltfast is not in Packages/manifest.json");
            Assert.AreEqual(ModelImportMeta.GltfastVersion, m.Groups[1].Value);
            Assert.That(m.Groups[1].Value, Does.Match(@"^\d+\.\d+\.\d+$"));
        }

        [Test]
        public void TheImageConversionModuleIsEnabled_SoGltfastLoadsPngTextures()
        {
            // #809: glTFast compiles its PNG/JPEG texture loading only under
            // UNITY_IMAGECONVERSION, a version define set when the built-in
            // Image Conversion module is in the manifest. Without it every
            // texture is skipped (LogCode.ImageConversionNotEnabled) and the
            // road kit, the trees and the house roofs import untextured.
            var text = File.ReadAllText(Path.Combine(RepoRoot(), "Packages", "manifest.json"));
            Assert.That(text, Does.Match(
                "\"" + Regex.Escape(ModelImportMeta.ImageConversionModule) + "\"\\s*:\\s*\"1\\.0\\.0\""),
                ModelImportMeta.ImageConversionModule + " is not enabled in Packages/manifest.json");
        }
    }
}
