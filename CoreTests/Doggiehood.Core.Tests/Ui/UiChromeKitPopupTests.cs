using System.Linq;
using Doggiehood.Core.Ui;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Ui
{
    /// <summary>#961: the popup art (#846) joins the #957 sprite catalog. The
    /// confirmation dialog and the welcome pop-up are composed from kit, HUD and
    /// shared exports, so the only new pieces are the shared ones #847 drew:
    /// the close button and the two round portrait rings (the welcome medal and
    /// the member chips), each under <c>UiChrome/shared/&lt;theme&gt;/</c>. The
    /// cost badge on Yes is the one coin token #958 imports. The retired
    /// onboarding reward panel gets no art (Derek, 2026-12-01). Sizes are the
    /// ones <c>art-source/ui/README.md</c> gives.</summary>
    public class UiChromeKitPopupTests
    {
        private const string SharedFolder = UiChromeKit.ResourceFolder + "/shared/";
        private const float MedalDiameterPx = 176f;      // WelcomePopup.PortraitDiameterPx
        private const float MemberChipDiameterPx = 72f;  // WelcomePopup.MemberChipDiameterPx
        private const float CloseButtonSizePx = 72f;     // WelcomePopup.CloseButtonSizePx
        private const float CostCoinDiameterPx = 40f;    // ConfirmationDialog.CostCoinDiameterPx
        private const float HudCoinDiameterPx = 60f;
        private const float SquarePortraitPx = 220f;     // DogProfileOverlay.PortraitSizePx
        private const float ResidentAvatarPx = 96f;

        [Test]
        public void TheCloseButton_ResolvesInBothThemes_ToThatThemesSharedExport_DrawnWhole()
        {
            // README: "close-button is 84×89 with its 72×72 tap rect at (6, 6)".
            foreach (var theme in UiThemeRegistry.All)
            {
                Assert.That(UiChromeKit.TryGet(theme, UiElement.CloseButton, CloseButtonSizePx, out var close), Is.True,
                    theme.ToString());
                Assert.That(close.ResourcePath,
                    Is.EqualTo(SharedFolder + UiThemeRegistry.SaveKey(theme) + "/close-button"), theme.ToString());
                Assert.That((close.ArtboardWidth, close.ArtboardHeight), Is.EqualTo((84, 89)), theme.ToString());
                Assert.That((close.TapX, close.TapY, close.TapWidth, close.TapHeight), Is.EqualTo((6, 6, 72, 72)),
                    theme.ToString());
                Assert.That((close.BorderLeft, close.BorderTop, close.BorderRight, close.BorderBottom),
                    Is.EqualTo((0, 0, 0, 0)), "not stretched");
                Assert.That(close.FixedHeight, Is.True, "scaled as a whole, never stretched out of round");
                Assert.That(close.Hollow, Is.False, "the disc is solid; the ✕ stays live text on it");
            }
        }

        [Test]
        public void TheWelcomeMedalRing_ResolvesInBothThemes_ToTheHollow176Ring()
        {
            // README: "portrait-ring-176 is 208×208 ... with its round opening
            // centred": the 176 px opening (the medal) inside Collar & Tag's
            // 8 + 16 px two-step ring, which sets the shared artboard.
            foreach (var theme in UiThemeRegistry.All)
            {
                Assert.That(UiChromeKit.TryGet(theme, UiElement.PortraitRing, MedalDiameterPx, out var ring), Is.True,
                    theme.ToString());
                Assert.That(ring.ResourcePath,
                    Is.EqualTo(SharedFolder + UiThemeRegistry.SaveKey(theme) + "/portrait-ring-176"), theme.ToString());
                Assert.That((ring.ArtboardWidth, ring.ArtboardHeight), Is.EqualTo((208, 208)), theme.ToString());
                Assert.That((ring.TapX, ring.TapY, ring.TapWidth, ring.TapHeight), Is.EqualTo((16, 16, 176, 176)),
                    theme.ToString());
                Assert.That((ring.BorderLeft, ring.BorderTop, ring.BorderRight, ring.BorderBottom), Is.EqualTo((0, 0, 0, 0)));
                Assert.That(ring.FixedHeight, Is.True);
                Assert.That(ring.Hollow, Is.True, "the portrait shows through the ring's opening");
            }
        }

        [Test]
        public void TheMemberChipRing_ResolvesInBothThemes_ToTheHollow72Ring()
        {
            // README: "portrait-ring-72 92×92": the 72 px opening inside the
            // 5 + 10 px two-step ring.
            foreach (var theme in UiThemeRegistry.All)
            {
                Assert.That(UiChromeKit.TryGet(theme, UiElement.PortraitRing, MemberChipDiameterPx, out var ring), Is.True,
                    theme.ToString());
                Assert.That(ring.ResourcePath,
                    Is.EqualTo(SharedFolder + UiThemeRegistry.SaveKey(theme) + "/portrait-ring-72"), theme.ToString());
                Assert.That((ring.ArtboardWidth, ring.ArtboardHeight), Is.EqualTo((92, 92)), theme.ToString());
                Assert.That((ring.TapX, ring.TapY, ring.TapWidth, ring.TapHeight), Is.EqualTo((10, 10, 72, 72)),
                    theme.ToString());
                Assert.That(ring.FixedHeight, Is.True);
                Assert.That(ring.Hollow, Is.True);
            }
        }

        [Test]
        public void APortraitRing_OfAnyOtherSize_IsNotARoundRing_SoTheProfileFramesKeepTheirOwnPaint()
        {
            // The square profile portrait frame (220) and the resident avatars
            // (96) are #962's, not round rings: a nearest-size match would put a
            // round ring on them.
            foreach (var theme in UiThemeRegistry.All)
            {
                Assert.That(UiChromeKit.TryGet(theme, UiElement.PortraitRing, SquarePortraitPx, out _), Is.False, theme.ToString());
                Assert.That(UiChromeKit.TryGet(theme, UiElement.PortraitRing, ResidentAvatarPx, out _), Is.False, theme.ToString());
            }
        }

        [Test]
        public void TheCostBadgeOnYes_IsTheSameCoinToken958Imports()
        {
            foreach (var theme in UiThemeRegistry.All)
            {
                Assert.That(UiChromeKit.TryGet(theme, UiElement.Coin, CostCoinDiameterPx, out var badge), Is.True, theme.ToString());
                UiChromeKit.TryGet(theme, UiElement.Coin, HudCoinDiameterPx, out var hudCoin);

                Assert.That(badge.ResourcePath, Is.EqualTo(hudCoin.ResourcePath), theme.ToString());
                Assert.That(badge.ResourcePath,
                    Is.EqualTo(UiChromeKit.ResourceFolder + "/hud/" + UiThemeRegistry.SaveKey(theme) + "/coin-60"));
            }
        }

        [Test]
        public void TheDialogShells_AreTheKitPieces_IncludingTheDisabledYes()
        {
            // No new export: both cards are the kit panel, the scrim is the
            // shared swatch, and the buttons are the kit's 96 px roles.
            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var element in new[]
                {
                    UiElement.Panel, UiElement.ButtonNeutral, UiElement.ButtonPositive, UiElement.ButtonDisabled,
                })
                {
                    Assert.That(UiChromeKit.TryGet(theme, element, 96f, out var piece), Is.True, theme + "/" + element);
                    Assert.That(piece.Hollow, Is.False, theme + "/" + element);
                }
            }
        }

        [Test]
        public void ThePopupPieces_AreInTheCatalog_SoTheImportGuardsCoverThem()
        {
            var paths = UiChromeKit.All.Select(s => s.ResourcePath).ToList();

            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var piece in new[] { "close-button", "portrait-ring-176", "portrait-ring-72" })
                {
                    Assert.That(paths.Count(p => p == SharedFolder + UiThemeRegistry.SaveKey(theme) + "/" + piece),
                        Is.EqualTo(1), theme + "/" + piece);
                }
            }
        }
    }
}
