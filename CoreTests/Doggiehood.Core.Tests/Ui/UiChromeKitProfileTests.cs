using System.Linq;
using Doggiehood.Core.Ui;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Ui
{
    /// <summary>#962: the profile card art (#847) joins the #957 sprite
    /// catalog. Most of each card is kit art already in the game (panel, chip,
    /// stat tile, row, buttons) and #961 brought the close button; the two
    /// pieces the kit lacks are the square, hollow portrait frame (under
    /// <c>UiChrome/shared/&lt;theme&gt;/</c>, 9-sliced down to the resident
    /// avatars) and the level pips (under
    /// <c>UiChrome/profiles/&lt;theme&gt;/</c>, drawn whole). Sizes are the
    /// ones <c>art-source/ui/README.md</c> gives.</summary>
    public class UiChromeKitProfileTests
    {
        private const string SharedFolder = UiChromeKit.ResourceFolder + "/shared/";
        private const string ProfilesFolder = UiChromeKit.ResourceFolder + "/profiles/";
        private const float PipDiameterPx = 28f;          // HouseProfileOverlay.LevelPipDiameterPx
        private const float CloseButtonSizePx = 72f;      // the profiles' CloseButtonSizePx
        private const float BreedChipHeightPx = 56f;      // DogProfileOverlay breed chip, the Lv badge
        private const float ResidentChipHeightPx = 52f;   // HouseProfileOverlay resident (link) chip
        private const float StatTileHeightPx = 104f;
        private const float ResidentRowHeightPx = 120f;

        [Test]
        public void TheSquarePortraitFrame_ResolvesInBothThemes_ToTheHollow9SlicedSharedExport()
        {
            // README: "shared/<theme>/portrait-frame | 12 | 12 | 12 | 12 | 244×244 |
            // 220×220 opening at (12, 12)": Collar & Tag's 6 px rim plus its
            // 12 px outer step sets the shared margin.
            foreach (var theme in UiThemeRegistry.All)
            {
                Assert.That(UiChromeKit.TryGetFrame(theme, UiElement.PortraitRing, out var frame), Is.True, theme.ToString());
                Assert.That(frame.ResourcePath,
                    Is.EqualTo(SharedFolder + UiThemeRegistry.SaveKey(theme) + "/portrait-frame"), theme.ToString());
                Assert.That((frame.ArtboardWidth, frame.ArtboardHeight), Is.EqualTo((244, 244)), theme.ToString());
                Assert.That((frame.TapX, frame.TapY, frame.TapWidth, frame.TapHeight), Is.EqualTo((12, 12, 220, 220)),
                    theme.ToString());
                Assert.That((frame.BorderLeft, frame.BorderTop, frame.BorderRight, frame.BorderBottom),
                    Is.EqualTo((12, 12, 12, 12)), theme.ToString());
                Assert.That(frame.FixedHeight, Is.False,
                    "9-sliced both ways, so the 220 px portrait and the 96 px avatars share one export");
                Assert.That(frame.Hollow, Is.True, "the live render shows through the opening");
                Assert.That(frame.ScaleFor(96f), Is.EqualTo(1f), "the bands keep their width on a smaller box");
            }
        }

        [Test]
        public void OnlyThePortraitRing_HasASquareFrame()
        {
            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var element in new[] { UiElement.Chip, UiElement.Panel, UiElement.CloseButton, UiElement.StatTile })
                {
                    Assert.That(UiChromeKit.TryGetFrame(theme, element, out _), Is.False, theme + "/" + element);
                }
            }
        }

        [Test]
        public void TheLevelPips_ResolveInBothThemes_ToTheWhole28pxProfileExports()
        {
            // README: "the pips are exactly 28×28".
            var pips = new[] { (UiElement.PipFilled, "pip-filled"), (UiElement.PipEmpty, "pip-empty") };
            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var (element, file) in pips)
                {
                    Assert.That(UiChromeKit.TryGet(theme, element, PipDiameterPx, out var pip), Is.True, theme + "/" + element);
                    Assert.That(pip.ResourcePath,
                        Is.EqualTo(ProfilesFolder + UiThemeRegistry.SaveKey(theme) + "/" + file), theme + "/" + element);
                    Assert.That((pip.ArtboardWidth, pip.ArtboardHeight), Is.EqualTo((28, 28)), theme + "/" + element);
                    Assert.That((pip.TapX, pip.TapY, pip.TapWidth, pip.TapHeight), Is.EqualTo((0, 0, 28, 28)),
                        theme + "/" + element);
                    Assert.That((pip.BorderLeft, pip.BorderTop, pip.BorderRight, pip.BorderBottom),
                        Is.EqualTo((0, 0, 0, 0)), "not stretched");
                    Assert.That(pip.HasMargin, Is.False, "any rim is inside the art, so the pip fills its rect exactly");
                    Assert.That(pip.Hollow, Is.False, theme + "/" + element);
                }
            }
        }

        [Test]
        public void TheRestOfEachCard_IsKitArtAlreadyInTheCatalog_InBothThemes()
        {
            // The breed chip, the Lv badge and the resident (link) chip are the
            // kit chip; the stat tiles and resident rows the kit cards; Home and
            // Upgrade the kit 96 px buttons (Upgrade greys to Disabled); the ✕
            // the #961 close button.
            var pieces = new[]
            {
                (UiElement.Panel, 0f, "/panel"),
                (UiElement.Chip, BreedChipHeightPx, "/chip-56"),
                (UiElement.Chip, ResidentChipHeightPx, "/chip-56"),
                (UiElement.StatTile, StatTileHeightPx, "/stat-tile"),
                (UiElement.Row, ResidentRowHeightPx, "/row"),
                (UiElement.ButtonPositive, 96f, "/button-positive-96"),
                (UiElement.ButtonPrimary, 96f, "/button-primary-96"),
                (UiElement.ButtonDisabled, 96f, "/button-disabled-96"),
                (UiElement.CloseButton, CloseButtonSizePx, "/close-button"),
            };

            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var (element, height, file) in pieces)
                {
                    Assert.That(UiChromeKit.TryGet(theme, element, height, out var sprite), Is.True, theme + "/" + element);
                    Assert.That(sprite.ResourcePath, Does.EndWith(UiThemeRegistry.SaveKey(theme) + file), theme + "/" + element);
                }
            }
        }

        [Test]
        public void TheProfilePieces_AreInTheCatalog_SoTheImportGuardsCoverThem()
        {
            var paths = UiChromeKit.All.Select(s => s.ResourcePath).ToList();

            foreach (var theme in UiThemeRegistry.All)
            {
                var key = UiThemeRegistry.SaveKey(theme);
                foreach (var path in new[]
                {
                    SharedFolder + key + "/portrait-frame", ProfilesFolder + key + "/pip-filled", ProfilesFolder + key + "/pip-empty",
                })
                {
                    Assert.That(paths.Count(p => p == path), Is.EqualTo(1), path);
                }
            }
        }
    }
}
