using System.Linq;
using Doggiehood.Core.Ui;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Ui
{
    /// <summary>#963: the Settings menu art (#848) joins the #957 sprite
    /// catalog, under <c>UiChrome/settings/&lt;theme&gt;/</c>: the sidebar tab
    /// (96 px) and Debug sub-tab (72 px) in their active and inactive paint,
    /// the toggle track on and off, the toggle knob, and the plain and
    /// selected theme card. Paired states share one artboard so the game swaps
    /// the state in place. The panel, pane, rows, action pills and close button
    /// are kit and #961 art already in the catalog. Sizes are the ones
    /// <c>art-source/ui/README.md</c> gives. The debug tuning menu is not drawn
    /// (Derek, 2026-12-01), so nothing here is for it.</summary>
    public class UiChromeKitSettingsTests
    {
        private const string SettingsFolder = UiChromeKit.ResourceFolder + "/settings/";
        private const float SidebarTabHeightPx = 96f;   // SettingsPanel.TabHeightPx
        private const float SubTabHeightPx = 72f;       // SettingsPanel.DebugSubTabHeightPx
        private const float ToggleTrackHeightPx = 56f;  // SettingsPanel.ToggleTrackHeightPx
        private const float ToggleKnobPx = 44f;         // SettingsPanel.ToggleKnobPx
        private const float ThemeCardShapeHeightPx = 56f; // ApplyRounded(ThemeCardRadiusPx 28) passes twice the radius
        private const float DebugActionHeightPx = 72f;  // SettingsPanel.DebugActionHeightPx
        private const float CloseButtonSizePx = 72f;    // SettingsPanel.CloseButtonSizePx

        private static string Key(UiThemeId theme) => UiThemeRegistry.SaveKey(theme);

        [Test]
        public void TheTabs_ResolveInBothThemes_ToTheSizedActiveAndInactiveExports()
        {
            // README: "settings/<theme>/tab-active-96 | 54 | 54 | 54 | 62 | 372×116 | 360×96 at (6, 6)"
            // and "tab-active-72 | 42 | 42 | 42 | 50 | 202×92 | 190×72 at (6, 6)".
            var tabs = new[]
            {
                (UiElement.TabActive, SidebarTabHeightPx, "tab-active-96", 372, 116, 360, 96, 54, 62),
                (UiElement.TabInactive, SidebarTabHeightPx, "tab-inactive-96", 372, 116, 360, 96, 54, 62),
                (UiElement.TabActive, SubTabHeightPx, "tab-active-72", 202, 92, 190, 72, 42, 50),
                (UiElement.TabInactive, SubTabHeightPx, "tab-inactive-72", 202, 92, 190, 72, 42, 50),
            };

            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var (element, height, file, artW, artH, tapW, tapH, border, bottom) in tabs)
                {
                    var what = theme + "/" + file;
                    Assert.That(UiChromeKit.TryGet(theme, element, height, out var tab), Is.True, what);
                    Assert.That(tab.ResourcePath, Is.EqualTo(SettingsFolder + Key(theme) + "/" + file), what);
                    Assert.That((tab.ArtboardWidth, tab.ArtboardHeight), Is.EqualTo((artW, artH)), what);
                    Assert.That((tab.TapX, tab.TapY, tab.TapWidth, tab.TapHeight), Is.EqualTo((6, 6, tapW, tapH)), what);
                    Assert.That((tab.BorderLeft, tab.BorderTop, tab.BorderRight, tab.BorderBottom),
                        Is.EqualTo((border, border, border, bottom)), what);
                    Assert.That(tab.FixedHeight, Is.True, what + ": a tab stretches sideways only");
                    Assert.That(tab.ScaleFor(height), Is.EqualTo(1f), what + ": drawn at its own height");
                }
            }
        }

        [Test]
        public void ATabHeightBetweenTheExports_PicksTheNearestOne()
        {
            foreach (var theme in UiThemeRegistry.All)
            {
                UiChromeKit.TryGet(theme, UiElement.TabActive, 90f, out var tall);
                UiChromeKit.TryGet(theme, UiElement.TabActive, 74f, out var small);
                Assert.That(tall.ResourcePath, Does.EndWith("/tab-active-96"), theme.ToString());
                Assert.That(small.ResourcePath, Does.EndWith("/tab-active-72"), theme.ToString());
            }
        }

        [Test]
        public void TheToggleTracks_ResolveInBothThemes_OnOneSharedArtboard()
        {
            // README: "toggle-track-on | 34 | 34 | 34 | 34 | 116×68 | 104×56 at (6, 6)".
            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var (element, file) in new[]
                {
                    (UiElement.ToggleTrackOn, "toggle-track-on"), (UiElement.ToggleTrackOff, "toggle-track-off"),
                })
                {
                    var what = theme + "/" + file;
                    Assert.That(UiChromeKit.TryGet(theme, element, ToggleTrackHeightPx, out var track), Is.True, what);
                    Assert.That(track.ResourcePath, Is.EqualTo(SettingsFolder + Key(theme) + "/" + file), what);
                    Assert.That((track.ArtboardWidth, track.ArtboardHeight), Is.EqualTo((116, 68)), what);
                    Assert.That((track.TapX, track.TapY, track.TapWidth, track.TapHeight), Is.EqualTo((6, 6, 104, 56)), what);
                    Assert.That((track.BorderLeft, track.BorderTop, track.BorderRight, track.BorderBottom),
                        Is.EqualTo((34, 34, 34, 34)), what);
                    Assert.That(track.ScaleFor(ToggleTrackHeightPx), Is.EqualTo(1f), what);
                }
            }
        }

        [Test]
        public void TheToggleKnob_IsExactlyItsSize_InBothThemes()
        {
            // README: "toggle-knob is exactly 44×44".
            foreach (var theme in UiThemeRegistry.All)
            {
                Assert.That(UiChromeKit.TryGet(theme, UiElement.ToggleKnob, ToggleKnobPx, out var knob), Is.True, theme.ToString());
                Assert.That(knob.ResourcePath, Is.EqualTo(SettingsFolder + Key(theme) + "/toggle-knob"), theme.ToString());
                Assert.That((knob.ArtboardWidth, knob.ArtboardHeight), Is.EqualTo((44, 44)), theme.ToString());
                Assert.That((knob.TapX, knob.TapY, knob.TapWidth, knob.TapHeight), Is.EqualTo((0, 0, 44, 44)), theme.ToString());
                Assert.That((knob.BorderLeft, knob.BorderTop, knob.BorderRight, knob.BorderBottom),
                    Is.EqualTo((0, 0, 0, 0)), "not stretched");
                Assert.That(knob.HasMargin, Is.False, "the knob fills its rect exactly");
            }
        }

        [Test]
        public void TheThemeCards_ResolveInBothThemes_WithRoomForTheSelectedRim()
        {
            // README: "theme-card | 36 | 36 | 36 | 36 | 404×396 | 388×380 at (8, 8)":
            // the selected card's 8 px rim sits outside the card.
            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var (element, file) in new[]
                {
                    (UiElement.ThemeCard, "theme-card"), (UiElement.ThemeCardSelected, "theme-card-selected"),
                })
                {
                    var what = theme + "/" + file;
                    Assert.That(UiChromeKit.TryGet(theme, element, ThemeCardShapeHeightPx, out var card), Is.True, what);
                    Assert.That(card.ResourcePath, Is.EqualTo(SettingsFolder + Key(theme) + "/" + file), what);
                    Assert.That((card.ArtboardWidth, card.ArtboardHeight), Is.EqualTo((404, 396)), what);
                    Assert.That((card.TapX, card.TapY, card.TapWidth, card.TapHeight), Is.EqualTo((8, 8, 388, 380)), what);
                    Assert.That((card.BorderLeft, card.BorderTop, card.BorderRight, card.BorderBottom),
                        Is.EqualTo((36, 36, 36, 36)), what);
                    Assert.That(card.FixedHeight, Is.False, what + ": 9-sliced both ways to the card's own size");
                    Assert.That(card.Hollow, Is.False, what);
                }
            }
        }

        [Test]
        public void TheRestOfSettings_IsKitAndCloseButtonArtAlreadyInTheCatalog()
        {
            var pieces = new[]
            {
                (UiElement.Panel, 0f, "/panel"),
                (UiElement.Pane, 0f, "/pane"),
                (UiElement.Row, 0f, "/row"),
                (UiElement.ButtonPrimary, DebugActionHeightPx, "/button-primary-72"),
                (UiElement.ButtonNeutral, DebugActionHeightPx, "/button-neutral-72"),
                (UiElement.CloseButton, CloseButtonSizePx, "/close-button"),
            };

            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var (element, height, file) in pieces)
                {
                    Assert.That(UiChromeKit.TryGet(theme, element, height, out var sprite), Is.True, theme + "/" + element);
                    Assert.That(sprite.ResourcePath, Does.EndWith(Key(theme) + file), theme + "/" + element);
                }
            }
        }

        [Test]
        public void TheSettingsPieces_AreInTheCatalogOnce_SoTheImportGuardsCoverThem()
        {
            var paths = UiChromeKit.All.Select(s => s.ResourcePath).ToList();
            var files = new[]
            {
                "tab-active-96", "tab-inactive-96", "tab-active-72", "tab-inactive-72", "toggle-track-on",
                "toggle-track-off", "toggle-knob", "theme-card", "theme-card-selected",
            };

            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var file in files)
                {
                    var path = SettingsFolder + Key(theme) + "/" + file;
                    Assert.That(paths.Count(p => p == path), Is.EqualTo(1), path);
                }
            }
        }
    }
}
