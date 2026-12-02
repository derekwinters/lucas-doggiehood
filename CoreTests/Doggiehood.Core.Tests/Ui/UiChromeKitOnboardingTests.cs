using System.Linq;
using Doggiehood.Core.Ui;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Ui
{
    /// <summary>#960: the onboarding coach art (#845) joins the #957 sprite
    /// catalog. The coach bar (the <see cref="UiElement.CoachCard"/>) and the
    /// paw badge resolve in both themes to that theme's export under
    /// <c>UiChrome/onboarding/&lt;theme&gt;/</c>; the gesture arrow is one
    /// shared export for both. The phase-title tab is the kit's name tag and
    /// the conversation panel is the kit's panel, name tag and buttons, so
    /// they need no new export. Sizes are the ones
    /// <c>art-source/ui/README.md</c> gives.</summary>
    public class UiChromeKitOnboardingTests
    {
        private const string OnboardingFolder = UiChromeKit.ResourceFolder + "/onboarding/";

        [Test]
        public void TheCoachBar_ResolvesInBothThemes_ToThatThemesCoachBarExport()
        {
            foreach (var theme in UiThemeRegistry.All)
            {
                Assert.That(UiChromeKit.TryGet(theme, UiElement.CoachCard, 152f, out var bar), Is.True, theme.ToString());
                Assert.That(bar.ResourcePath,
                    Is.EqualTo(OnboardingFolder + UiThemeRegistry.SaveKey(theme) + "/coach-bar"), theme.ToString());
            }
        }

        [Test]
        public void TheCoachBar_StretchesBothWays_SoItCanGrowToFitItsMessage()
        {
            // README: 912×108 artboard, 900×88 tap rect at (6, 6), borders 50/50/50/58.
            foreach (var theme in UiThemeRegistry.All)
            {
                UiChromeKit.TryGet(theme, UiElement.CoachCard, 88f, out var bar);

                Assert.That(bar.FixedHeight, Is.False, theme + ": the bar grows taller for the tab and a wrapped message");
                Assert.That((bar.ArtboardWidth, bar.ArtboardHeight), Is.EqualTo((912, 108)), theme.ToString());
                Assert.That((bar.TapX, bar.TapY, bar.TapWidth, bar.TapHeight), Is.EqualTo((6, 6, 900, 88)), theme.ToString());
                Assert.That((bar.BorderLeft, bar.BorderTop, bar.BorderRight, bar.BorderBottom),
                    Is.EqualTo((50, 50, 50, 58)), theme.ToString());
            }
        }

        [Test]
        public void ThePawBadge_ResolvesInBothThemes_DrawnWhole_ItsDiscAtTheTopLeft()
        {
            // README: "paw-badge is 52×57 with its disc at (0, 0)".
            foreach (var theme in UiThemeRegistry.All)
            {
                var badge = UiChromeKit.PawBadge(theme);

                Assert.That(badge.ResourcePath,
                    Is.EqualTo(OnboardingFolder + UiThemeRegistry.SaveKey(theme) + "/paw-badge"), theme.ToString());
                Assert.That((badge.ArtboardWidth, badge.ArtboardHeight), Is.EqualTo((52, 57)), theme.ToString());
                Assert.That((badge.TapX, badge.TapY, badge.TapWidth, badge.TapHeight), Is.EqualTo((0, 0, 52, 52)), theme.ToString());
                Assert.That((badge.BorderLeft, badge.BorderTop, badge.BorderRight, badge.BorderBottom), Is.EqualTo((0, 0, 0, 0)));
                Assert.That(badge.FixedHeight, Is.True, "scaled as a whole, never stretched out of round");
            }

            Assert.That(UiChromeKit.PawBadge(UiThemeId.CollarAndTag).ResourcePath,
                Is.Not.EqualTo(UiChromeKit.PawBadge(UiThemeId.JellyToybox).ResourcePath));
        }

        [Test]
        public void ThePawBadge_IsNotTheEmblemElement_SoOtherEmblemsKeepTheirOwnPaint()
        {
            // The onboarding reward medal is an Emblem too; only the coach's
            // badge carries a paw.
            Assert.That(UiChromeKit.TryGet(UiThemeId.CollarAndTag, UiElement.Emblem, 52f, out _), Is.False);
        }

        [Test]
        public void TheGestureArrow_IsOneSharedExport_ItsTapRectTheWireframeArrow()
        {
            // README: "gesture-arrow is 206×62 and only rotated": the 200 px
            // arrow (ArrowLengthPx) by its 56 px head (ArrowHeadSizePx), with
            // the 6 px outline centred on its edge, 3 px out on every side.
            var arrow = UiChromeKit.GestureArrow;

            Assert.That(arrow.ResourcePath, Is.EqualTo(OnboardingFolder + "shared/gesture-arrow"));
            Assert.That((arrow.ArtboardWidth, arrow.ArtboardHeight), Is.EqualTo((206, 62)));
            Assert.That((arrow.TapX, arrow.TapY, arrow.TapWidth, arrow.TapHeight), Is.EqualTo((3, 3, 200, 56)));
            Assert.That((arrow.BorderLeft, arrow.BorderTop, arrow.BorderRight, arrow.BorderBottom), Is.EqualTo((0, 0, 0, 0)));
            Assert.That(arrow.FixedHeight, Is.True, "scaled as a whole, never stretched");
        }

        [Test]
        public void TheCoachArt_IsInTheCatalog_SoTheImportGuardsCoverIt()
        {
            var paths = UiChromeKit.All.Select(s => s.ResourcePath).ToList();

            foreach (var theme in UiThemeRegistry.All)
            {
                Assert.That(paths, Does.Contain(OnboardingFolder + UiThemeRegistry.SaveKey(theme) + "/coach-bar"));
                Assert.That(paths, Does.Contain(OnboardingFolder + UiThemeRegistry.SaveKey(theme) + "/paw-badge"));
            }

            Assert.That(paths.Count(p => p == OnboardingFolder + "shared/gesture-arrow"), Is.EqualTo(1),
                "the arrow is imported once, for both themes");
        }

        [Test]
        public void ThePhaseTitleTab_AndTheConversationPanel_UseTheKitPieces()
        {
            // No new export: the tab is the kit's name tag; the dialogue box is
            // the kit's panel, name tag and 96 px buttons.
            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var element in new[]
                {
                    UiElement.NameTag, UiElement.Panel, UiElement.ButtonNeutral, UiElement.ButtonPositive,
                    UiElement.ButtonPrimary, UiElement.ButtonDisabled,
                })
                {
                    Assert.That(UiChromeKit.TryGet(theme, element, 96f, out _), Is.True, theme + "/" + element);
                }
            }
        }

        [Test]
        public void CollarStuds_SitAtSixthsOfTheBand_AsTheCoachBarSvgPlacesThem()
        {
            // coach-bar.svg: tap rect at (6, 6); the band 18 px in from each
            // side and 12 px down, 16 px tall; studs r=4 at x = 168, 312, 456,
            // 600, 744 and y = 26 on the artboard.
            var tap = new UiRect(6f, 6f, 906f, 94f);

            var studs = UiChromeKit.CollarStudRects(tap, 1f);

            Assert.That(studs.Count, Is.EqualTo(5));
            var expectedX = new[] { 168f, 312f, 456f, 600f, 744f };
            for (var i = 0; i < studs.Count; i++)
            {
                Assert.That((studs[i].Left + studs[i].Right) / 2f, Is.EqualTo(expectedX[i]).Within(1e-4f), "stud " + i);
                Assert.That((studs[i].Top + studs[i].Bottom) / 2f, Is.EqualTo(26f).Within(1e-4f), "stud " + i);
                Assert.That(studs[i].Width, Is.EqualTo(8f).Within(1e-4f));
                Assert.That(studs[i].Height, Is.EqualTo(8f).Within(1e-4f));
            }
        }

        [Test]
        public void CollarStuds_ScaleWithTheBar()
        {
            var tap = new UiRect(0f, 0f, 1800f, 176f);

            var studs = UiChromeKit.CollarStudRects(tap, 2f);

            // The band is 36 px in from each side at 2x: 1800 - 72 = 1728 wide.
            Assert.That((studs[0].Left + studs[0].Right) / 2f, Is.EqualTo(36f + 1728f / 6f).Within(1e-3f));
            Assert.That((studs[0].Top + studs[0].Bottom) / 2f, Is.EqualTo(40f).Within(1e-3f));
            Assert.That(studs[0].Width, Is.EqualTo(16f).Within(1e-4f));
        }
    }
}
