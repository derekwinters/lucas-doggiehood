using System.Collections.Generic;
using System.IO;
using System.Linq;
using Doggiehood.Core.Art;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// Alpha-cutout texture import (#1134, docs/engineering/blender-pipeline.md).
    /// Invariant: every texture a cut-out (MASK) material samples as base colour
    /// imports with coverage-preserving mipmaps at that material's alpha
    /// cut-off. The set comes from the committed glTF files through Core
    /// (<see cref="ModelImportMeta.CutoutTextureSet"/>), never a hand-kept
    /// list, and glTFast's Editor import must sample those project texture
    /// assets, or their importer settings would not reach the game. Needs the
    /// Unity Editor, so CI runs it.
    /// </summary>
    public class CutoutTextureImportTests
    {
        private const string ChainLinkPanelPath = "Assets/Art/World/fences/Resources/exports/fence_chainlink_panel.gltf";
        private const string ChainLinkMaterialName = "DH_Fence_chainlink";
        private const string MapleTreePath = "Assets/Art/World/trees/Resources/exports/tree-maple-large.gltf";
        private const string MapleLeavesMaterialName = "DH_Tree_maple_leaves";

        /// <summary>Unity's default import (averaged alpha mipmaps), used to
        /// show the check catches a cut-out texture without coverage.</summary>
        private const string UnityDefaultTexturePath = "Assets/Art/Icon/app-icon-background.png";

        private static IReadOnlyList<CutoutTexture> CutoutTextures()
        {
            var gltfs = new List<(string, string)>();
            foreach (var root in ModelImportMeta.ModelRoots.Where(Directory.Exists))
            {
                foreach (var file in Directory.EnumerateFiles(root, "*.gltf", SearchOption.AllDirectories))
                {
                    var path = file.Replace('\\', '/');
                    gltfs.Add((path, File.ReadAllText(path)));
                }
            }

            return ModelImportMeta.CutoutTextureSet(gltfs);
        }

        /// <summary>Everything wrong with one cut-out texture's importer,
        /// empty when it mipmaps with coverage preserved at its cut-off.</summary>
        private static List<string> Problems(string texturePath, float cutoff)
        {
            var problems = new List<string>();
            var importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (importer == null)
            {
                problems.Add(texturePath + ": no TextureImporter");
                return problems;
            }

            if (!importer.mipmapEnabled) problems.Add(texturePath + ": mipmaps off");
            if (!importer.mipMapsPreserveCoverage) problems.Add(texturePath + ": coverage not preserved");
            if (importer.alphaTestReferenceValue != cutoff)
                problems.Add(texturePath + ": alphaTestReferenceValue " + importer.alphaTestReferenceValue + " is not " + cutoff);
            return problems;
        }

        [Test]
        public void TheCommittedExportsHaveCutoutTextures()
        {
            Assert.That(CutoutTextures(), Is.Not.Empty);
        }

        [Test]
        public void EveryCutoutTexture_ImportsWithCoveragePreservingMipmapsAtItsCutoff()
        {
            foreach (var texture in CutoutTextures())
            {
                Assert.That(Problems(texture.AssetPath, texture.AlphaCutoff), Is.Empty, texture.AssetPath);
            }
        }

        [Test]
        public void ATextureOnUnitysDefaultImport_FailsTheCheck()
        {
            Assert.That(Problems(UnityDefaultTexturePath, ModelImportMeta.DefaultAlphaCutoff),
                Has.Some.Contains("coverage not preserved"));
        }

        [TestCase(ChainLinkPanelPath, ChainLinkMaterialName)]
        [TestCase(MapleTreePath, MapleLeavesMaterialName)]
        public void GltfastSamplesTheProjectCutoutTexture_NotAnEmbeddedCopy(string modelPath, string materialName)
        {
            var expected = CutoutTextures().Where(t => ModelImportMeta.CutoutTextures(modelPath, File.ReadAllText(modelPath))
                .Contains(t)).Select(t => t.AssetPath).ToList();
            Assert.That(expected, Has.Count.EqualTo(1), modelPath);

            var material = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Material>()
                .FirstOrDefault(m => m.name == materialName);
            Assert.IsNotNull(material, modelPath + " has no material " + materialName);
            Assert.IsNotNull(material.mainTexture, materialName + " has no base colour texture");
            Assert.AreEqual(expected[0], AssetDatabase.GetAssetPath(material.mainTexture),
                materialName + " does not sample the project texture asset");
        }
    }
}
