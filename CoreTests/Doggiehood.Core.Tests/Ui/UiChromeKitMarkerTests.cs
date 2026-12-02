using System.Linq;
using Doggiehood.Core.Ui;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Ui
{
    /// <summary>#959: the world markers (#844) join the #957 sprite catalog.
    /// The speech bubble, the gold lock and the grey lock each resolve in both
    /// themes to that theme's own export under <c>UiChrome/markers/&lt;theme&gt;/</c>,
    /// at the artboards <c>art-source/ui/README.md</c> ("World markers") gives.
    /// Markers are drawn whole, never 9-sliced.</summary>
    public class UiChromeKitMarkerTests
    {
        private static readonly UiMarker[] Markers = { UiMarker.SpeechBubble, UiMarker.LockGold, UiMarker.LockGrey };

        private static string FileFor(UiMarker marker)
        {
            switch (marker)
            {
                case UiMarker.SpeechBubble:
                    return "speech-bubble";
                case UiMarker.LockGold:
                    return "lock-gold";
                default:
                    return "lock-grey";
            }
        }

        [Test]
        public void EveryMarker_ResolvesInBothThemes_ToThatThemesMarkerExport()
        {
            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var marker in Markers)
                {
                    var sprite = UiChromeKit.Marker(theme, marker);
                    Assert.That(sprite.ResourcePath, Is.EqualTo(
                        UiChromeKit.ResourceFolder + "/markers/" + UiThemeRegistry.SaveKey(theme) + "/" + FileFor(marker)),
                        theme + "/" + marker);
                }
            }
        }

        [Test]
        public void TheTwoThemes_DrawDifferentMarkers()
        {
            foreach (var marker in Markers)
            {
                Assert.That(UiChromeKit.Marker(UiThemeId.CollarAndTag, marker).ResourcePath,
                    Is.Not.EqualTo(UiChromeKit.Marker(UiThemeId.JellyToybox, marker).ResourcePath), marker.ToString());
            }
        }

        [Test]
        public void TheSpeechBubble_Is104By109_ItsTapRectTheTop104PxDisc_NotStretched()
        {
            foreach (var theme in UiThemeRegistry.All)
            {
                var bubble = UiChromeKit.Marker(theme, UiMarker.SpeechBubble);
                Assert.That((bubble.ArtboardWidth, bubble.ArtboardHeight), Is.EqualTo((104, 109)), theme.ToString());
                Assert.That((bubble.TapX, bubble.TapY, bubble.TapWidth, bubble.TapHeight), Is.EqualTo((0, 0, 104, 104)),
                    "the 5 px shadow hangs below the disc");
                Assert.That((bubble.BorderLeft, bubble.BorderTop, bubble.BorderRight, bubble.BorderBottom),
                    Is.EqualTo((0, 0, 0, 0)), "drawn whole, never 9-sliced");
            }
        }

        [Test]
        public void BothLocks_Are100By100_TheSameArtboard_NotStretched()
        {
            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var marker in new[] { UiMarker.LockGold, UiMarker.LockGrey })
                {
                    var lockSprite = UiChromeKit.Marker(theme, marker);
                    Assert.That((lockSprite.ArtboardWidth, lockSprite.ArtboardHeight), Is.EqualTo((100, 100)), theme + "/" + marker);
                    Assert.That((lockSprite.TapX, lockSprite.TapY, lockSprite.TapWidth, lockSprite.TapHeight),
                        Is.EqualTo((0, 0, 100, 100)), "the whole lock box is the tap rect");
                    Assert.That((lockSprite.BorderLeft, lockSprite.BorderTop, lockSprite.BorderRight, lockSprite.BorderBottom),
                        Is.EqualTo((0, 0, 0, 0)), "drawn whole, never 9-sliced");
                }
            }
        }

        [Test]
        public void EveryMarker_IsInTheCatalog_SoTheImportGuardsCoverIt()
        {
            var paths = UiChromeKit.All.Select(s => s.ResourcePath).ToList();
            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var marker in Markers)
                {
                    Assert.That(paths, Does.Contain(UiChromeKit.Marker(theme, marker).ResourcePath), theme + "/" + marker);
                }
            }
        }

        [Test]
        public void MarkerAssetPath_IsUnderTheChromeResourcesFolder()
        {
            Assert.That(UiChromeKit.AssetPath(UiChromeKit.Marker(UiThemeId.JellyToybox, UiMarker.LockGrey)),
                Is.EqualTo("Assets/Art/UI/Chrome/Resources/UiChrome/markers/jelly-toybox/lock-grey.png"));
        }
    }
}
