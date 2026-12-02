using Doggiehood.Core.Art;
using Doggiehood.Core.Ui;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #957: the imported vector chrome kit, checked the way Unity actually
    /// imports it (docs/engineering/unity-serialization.md): every catalog
    /// sprite exists at its pinned path and GUID with its pinned Sprite ID, is
    /// a Sprite with the README's 9-slice border (at 2x), draws at 1x on the
    /// reference canvas (200 pixels per unit), has no mipmaps and is clamped,
    /// and loads from Resources by its catalog path. The .meta text itself is
    /// guarded by Core's <c>UiChromeKitImportTests</c>.
    /// </summary>
    public class ChromeKitImportTests
    {
        private const long SpriteFileId = 21300000;
        private const float PixelsPerUnitAt1x = 100f;

        [Test]
        public void EveryKitSprite_ImportsAtItsPinnedGuidAndSpriteId()
        {
            foreach (var kit in UiChromeKit.All)
            {
                var path = UiChromeKit.AssetPath(kit);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.That(sprite, Is.Not.Null, path + " is missing or does not import as a Sprite");

                Assert.That(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out var guid, out long fileId), Is.True, path);
                Assert.That(guid, Is.EqualTo(ModelImportMeta.GuidForAssetPath(path)), path + " GUID drifted");
                Assert.That(fileId, Is.EqualTo(SpriteFileId), path + " Sprite ID is not pinned");
            }
        }

        [Test]
        public void EveryKitSprite_HasItsNineSliceBorder_NoMipmaps_Clamped_AndDrawsAt1x()
        {
            var scale = UiChromeKit.ExportScale;
            foreach (var kit in UiChromeKit.All)
            {
                var path = UiChromeKit.AssetPath(kit);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);

                // Unity's border order is left, bottom, right, top.
                Assert.That(sprite.border, Is.EqualTo(new Vector4(
                    kit.BorderLeft * scale, kit.BorderBottom * scale, kit.BorderRight * scale, kit.BorderTop * scale)), path);
                Assert.That(sprite.rect.width, Is.EqualTo(kit.ArtboardWidth * scale), path + " width");
                Assert.That(sprite.rect.height, Is.EqualTo(kit.ArtboardHeight * scale), path + " height");
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo(PixelsPerUnitAt1x * scale), path);
                Assert.That(sprite.texture.mipmapCount, Is.EqualTo(1), path + " has mipmaps");
                Assert.That(sprite.texture.wrapMode, Is.EqualTo(TextureWrapMode.Clamp), path);
            }
        }

        [Test]
        public void EveryKitSprite_LoadsFromResources_ByItsCatalogPath()
        {
            ChromeKitSprites.ResetLoader();
            foreach (var kit in UiChromeKit.All)
            {
                AssetDatabase.ImportAsset(UiChromeKit.AssetPath(kit), ImportAssetOptions.ForceSynchronousImport);
                Assert.That(ChromeKitSprites.Load(kit), Is.Not.Null, kit.ResourcePath);
            }
        }
    }
}
