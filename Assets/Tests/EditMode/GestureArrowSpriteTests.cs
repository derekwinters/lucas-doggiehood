using System.IO;
using Doggiehood.Core.Art;
using Doggiehood.Core.Ui;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #960: the onboarding gesture arrow is the approved #845 vector arrow,
    /// one export for both themes, imported through the #957 chrome-kit path
    /// (<see cref="UiChromeKit.GestureArrow"/>, loaded by
    /// <see cref="ChromeKitSprites"/>). The Kenney <c>arrowRight</c> sprite it
    /// replaces (#615, tinted gold in code) is gone: nothing loads it and the
    /// file is deleted. Serialization-level guards, per
    /// docs/engineering/unity-serialization.md.
    /// </summary>
    public class GestureArrowSpriteTests
    {
        private const string RetiredKenneyArrowPath =
            "Assets/Art/UI/Onboarding/GestureArrow/Resources/arrowRight.png";
        private const string RetiredKenneyArrowResource = "arrowRight";
        private const long SpriteFileId = 21300000;

        [Test]
        public void TheNewArrow_ImportsAtItsPinnedPathGuidAndSpriteId()
        {
            var path = UiChromeKit.AssetPath(UiChromeKit.GestureArrow);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            Assert.That(sprite, Is.Not.Null, path + " is missing or does not import as a Sprite");

            Assert.That(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out var guid, out long fileId), Is.True);
            Assert.That(guid, Is.EqualTo(ModelImportMeta.GuidForAssetPath(path)), "the arrow's GUID drifted");
            Assert.That(fileId, Is.EqualTo(SpriteFileId), "the arrow's Sprite ID is not pinned");
            Assert.That(sprite.border, Is.EqualTo(Vector4.zero), "drawn whole and rotated, never 9-sliced");
        }

        [Test]
        public void TheGestureGroup_LoadsTheNewArrow()
        {
            ChromeKitSprites.ResetLoader();
            AssetDatabase.ImportAsset(UiChromeKit.AssetPath(UiChromeKit.GestureArrow), ImportAssetOptions.ForceSynchronousImport);
            var center = new Vector2(OnboardingOverlay.CoachWidthPx, OnboardingOverlay.GestureCenterYPx);

            Assert.That(OnboardingOverlay.TryGestureArrowArt(center, 1f, out var draw), Is.True);
            Assert.That(draw.Sprite, Is.SameAs(ChromeKitSprites.Load(UiChromeKit.GestureArrow)));
        }

        [Test]
        public void NothingLoadsTheKenneyArrowAnyMore_TheFileIsDeleted()
        {
            Assert.That(File.Exists(RetiredKenneyArrowPath), Is.False, "the Kenney arrowRight.png is retired (#960)");
            Assert.That(File.Exists(RetiredKenneyArrowPath + ".meta"), Is.False);
            Assert.That(Resources.Load<Texture2D>(RetiredKenneyArrowResource), Is.Null,
                "no arrowRight Resources key is left to load");

            var overlaySource = File.ReadAllText("Assets/Scripts/Unity/OnboardingOverlay.cs");
            Assert.That(overlaySource, Does.Not.Contain("\"" + RetiredKenneyArrowResource + "\""),
                "the overlay no longer names the Kenney arrow");
        }
    }
}
