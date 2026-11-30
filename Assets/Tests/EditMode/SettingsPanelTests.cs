using System.Linq;
using System.Reflection;
using Doggiehood.Core.Debugging;
using Doggiehood.Core.Economy;
using Doggiehood.Core.Ui;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #219: the in-game Settings panel, built under the #256 CanvasScaler and
    /// asserted against the approved wireframe's named constants
    /// (docs/specs/ui/settings.md / mockups/settings.html, #161/#218). Covers
    /// the About tab + version display, the 10-tap Debug unlock, and the first
    /// debug toggle driving WorldBuilder.ForceFencesVisible.
    /// </summary>
    public class SettingsPanelTests
    {
        private const string TestVersion = "0.4.0-abc1234";
        private const string BundledFontPath = "Assets/UI/Fonts/Resources/DejaVuSans.ttf";

        private GameObject canvasHost;
        private GameObject panelHost;
        private SettingsPanel panel;
        private GameState state;
        private bool forceFencesAtStart;
        private bool showDebugColorsAtStart;

        [SetUp]
        public void CreatePanel()
        {
            // #291: the panel binds its bundled UI font via Resources.Load in
            // Build(); force-import it so a fresh CI Library resolves it before
            // the panel is constructed (docs/engineering/unity-serialization.md §4).
            AssetDatabase.ImportAsset(BundledFontPath, ImportAssetOptions.ForceSynchronousImport);
            UiTheme.ResetToDefault();

            forceFencesAtStart = WorldBuilder.ForceFencesVisible;
            WorldBuilder.ForceFencesVisible = false;
            showDebugColorsAtStart = WorldBuilder.ShowDebugElementColors;
            WorldBuilder.ShowDebugElementColors = false;

            canvasHost = new GameObject("ui-canvas", typeof(Canvas));
            canvasHost.AddComponent<UiCanvas>().Configure();

            state = GameState.CreateNew();

            panelHost = new GameObject("settings-panel");
            panelHost.transform.SetParent(canvasHost.transform, false);
            panel = panelHost.AddComponent<SettingsPanel>();
            panel.Init(state, TestVersion);
        }

        [TearDown]
        public void Cleanup()
        {
            UiTheme.ResetToDefault();
            WorldBuilder.ForceFencesVisible = forceFencesAtStart;
            WorldBuilder.ShowDebugElementColors = showDebugColorsAtStart;
            Object.DestroyImmediate(canvasHost);
        }

        // --- wireframe constants are locked to the approved #218 values ---

        [Test]
        public void LayoutConstants_MatchTheApprovedWireframe()
        {
            Assert.That(SettingsPanel.SettingsPanelWidthPx, Is.EqualTo(1400f));
            Assert.That(SettingsPanel.SettingsPanelHeightPx, Is.EqualTo(820f));
            Assert.That(SettingsPanel.SettingsPanelPaddingPx, Is.EqualTo(48f));
            Assert.That(SettingsPanel.SidebarWidthPx, Is.EqualTo(360f));
            Assert.That(SettingsPanel.SidebarContentGapPx, Is.EqualTo(40f));
            Assert.That(SettingsPanel.TabHeightPx, Is.EqualTo(96f));
            Assert.That(SettingsPanel.TabGapPx, Is.EqualTo(16f));
            Assert.That(SettingsPanel.TabRadiusPx, Is.EqualTo(24f));
            Assert.That(SettingsPanel.VersionFontSizePx, Is.EqualTo(44));
            Assert.That(SettingsPanel.ToggleTrackWidthPx, Is.EqualTo(104f));
            Assert.That(SettingsPanel.ToggleTrackHeightPx, Is.EqualTo(56f));
            Assert.That(SettingsPanel.ToggleKnobPx, Is.EqualTo(44f));
            Assert.That(SettingsPanel.DebugRowHeightPx, Is.EqualTo(96f));
            Assert.That(SettingsPanel.CloseButtonSizePx, Is.EqualTo(72f));
        }

        // --- built UI is sized from those constants ---

        [Test]
        public void Panel_IsCenteredAtTheWireframeSize()
        {
            var rect = panel.PanelRect;

            Assert.That(rect.sizeDelta.x, Is.EqualTo(SettingsPanel.SettingsPanelWidthPx));
            Assert.That(rect.sizeDelta.y, Is.EqualTo(SettingsPanel.SettingsPanelHeightPx));
            Assert.That(rect.anchorMin, Is.EqualTo(new Vector2(0.5f, 0.5f)),
                "the panel is centered over the scrim (SettingsPanelAnchor = Center)");
            Assert.That(rect.anchorMax, Is.EqualTo(new Vector2(0.5f, 0.5f)));
        }

        [Test]
        public void Scrim_StretchesAcrossTheWholeCanvas()
        {
            Assert.That(panel.ScrimRect.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(panel.ScrimRect.anchorMax, Is.EqualTo(Vector2.one));
        }

        [Test]
        public void Sidebar_IsTheWireframeWidth()
        {
            Assert.That(panel.SidebarRect.sizeDelta.x, Is.EqualTo(SettingsPanel.SidebarWidthPx));
        }

        [Test]
        public void AboutTab_IsTheWireframeHeight()
        {
            Assert.That(panel.AboutTabRect.sizeDelta.y, Is.EqualTo(SettingsPanel.TabHeightPx));
        }

        // --- #467: the tab-to-tab vertical gap and the tab-label stretch ---

        [Test]
        public void DebugTab_SitsOneTabAndGapBelowTheThemeTab()
        {
            Assert.That(panel.DebugTabRect.anchoredPosition.y,
                Is.EqualTo(panel.AboutTabRect.anchoredPosition.y
                    - 2f * (SettingsPanel.TabHeightPx + SettingsPanel.TabGapPx)),
                "the Debug tab pill stacks one tab-height-and-gap below the Theme tab, which sits below About (#467, #966)");
        }

        [Test]
        public void SidebarTabLabels_AreStretchedToTheirTab_NotTheZeroSizeDefault()
        {
            foreach (var tab in new[] { panel.AboutTabRect, panel.DebugTabRect })
            {
                var label = tab.Find("Label") as RectTransform;
                Assert.That(label, Is.Not.Null, tab.name + " has no Label child");
                Assert.That(label.anchorMin, Is.EqualTo(Vector2.zero),
                    tab.name + " label must stretch to the full tab, not the un-stretched (0,0) default (#467)");
                Assert.That(label.anchorMax, Is.EqualTo(Vector2.one),
                    tab.name + " label must stretch to the full tab, not the un-stretched (0,0) default (#467)");
            }
        }

        [Test]
        public void CloseButton_IsTheWireframeSizeAndAnchoredTopRight()
        {
            Assert.That(panel.CloseButtonRect.sizeDelta.x, Is.EqualTo(SettingsPanel.CloseButtonSizePx));
            Assert.That(panel.CloseButtonRect.sizeDelta.y, Is.EqualTo(SettingsPanel.CloseButtonSizePx));
            Assert.That(panel.CloseButtonRect.anchorMin, Is.EqualTo(Vector2.one),
                "the close affordance sits at the panel's top-right corner");
            Assert.That(panel.CloseButtonRect.anchorMax, Is.EqualTo(Vector2.one));
        }

        // --- About tab: version display ---

        [Test]
        public void AboutTab_ShowsTheBuildVersionString()
        {
            Assert.That(panel.VersionLabel.text, Is.EqualTo(TestVersion));
        }

        [Test]
        public void VersionLabel_UsesTheWireframeFontSize()
        {
            Assert.That(panel.VersionLabel.fontSize, Is.EqualTo(SettingsPanel.VersionFontSizePx));
        }

        // --- #328: About-pane copy (tagline reads "Designed by Lucas"; no credit line) ---

        [Test]
        public void AboutPane_TaglineReadsDesignedByLucas()
        {
            var tagline = FindAboutLabel("Tagline");

            Assert.That(tagline, Is.Not.Null, "the About pane still shows a tagline line");
            Assert.That(tagline.text, Is.EqualTo("Designed by Lucas"),
                "the About-pane tagline reads the #328 copy");
        }

        [Test]
        public void AboutPane_HasNoCreditLine()
        {
            Assert.That(FindAboutLabel("Credits"), Is.Null,
                "the 'Made by Derek & Lucas' credit line was dropped (#328)");

            foreach (var label in panel.AboutPaneRect.GetComponentsInChildren<Text>(true))
            {
                Assert.That(label.text, Does.Not.Contain("Made by"),
                    "no About-pane label carries the removed 'Made by …' credit copy (#328)");
            }
        }

        private Text FindAboutLabel(string name)
        {
            foreach (var label in panel.AboutPaneRect.GetComponentsInChildren<Text>(true))
            {
                if (label.gameObject.name == name)
                {
                    return label;
                }
            }

            return null;
        }

        // --- #291: labels use a bundled font, not an Editor-only built-in lookup ---

        [Test]
        public void Labels_UseTheBundledFont_NotAnEditorOnlyBuiltinLookup()
        {
            var font = panel.VersionLabel.font;

            Assert.That(font, Is.Not.Null,
                "the version label has no font — it would draw nothing in the Android build (#291)");
            Assert.That(font.name, Does.Not.Contain("Arial"),
                "labels must use a bundled font; Resources.GetBuiltinResource " +
                "(Arial/LegacyRuntime) is Editor-only and gets stripped from the build (#291)");
            Assert.That(font.name, Does.Not.Contain("Arial"));
            Assert.That(font.name, Does.Not.Contain("LegacyRuntime"));
        }

        // --- open / close ---

        [Test]
        public void Panel_StartsClosed()
        {
            Assert.That(panel.IsOpen, Is.False);
        }

        [Test]
        public void Open_ShowsThePanel_Close_HidesIt()
        {
            panel.Open();
            Assert.That(panel.IsOpen, Is.True);

            panel.Close();
            Assert.That(panel.IsOpen, Is.False);
        }

        // --- Debug unlock gesture ---

        [Test]
        public void DebugTab_IsHiddenUntilUnlocked()
        {
            Assert.That(panel.DebugTabVisible, Is.False);
        }

        [Test]
        public void TappingTheVersionTenTimesWithinTheWindow_RevealsTheDebugTab()
        {
            for (var i = 0; i < DebugUnlockGesture.TapsToUnlock; i++)
            {
                panel.TapVersion(i * 0.5);
            }

            Assert.That(panel.DebugTabVisible, Is.True);
        }

        [Test]
        public void NineTaps_DoesNotRevealTheDebugTab()
        {
            for (var i = 0; i < DebugUnlockGesture.TapsToUnlock - 1; i++)
            {
                panel.TapVersion(i * 0.5);
            }

            Assert.That(panel.DebugTabVisible, Is.False);
        }

        [Test]
        public void TenTapsSpreadPastTheWindow_DoesNotRevealTheDebugTab()
        {
            for (var i = 0; i < DebugUnlockGesture.TapsToUnlock; i++)
            {
                panel.TapVersion(i * 2.0);
            }

            Assert.That(panel.DebugTabVisible, Is.False);
        }

        // --- first debug toggle drives the fence seam ---

        [Test]
        public void FenceToggle_DrivesWorldBuilderForceFencesVisible()
        {
            UnlockDebug();

            Assert.That(WorldBuilder.ForceFencesVisible, Is.False);

            panel.ToggleFence();
            Assert.That(panel.FenceToggleOn, Is.True);
            Assert.That(WorldBuilder.ForceFencesVisible, Is.True,
                "flipping the toggle drives the existing WorldBuilder.ForceFencesVisible seam (#152)");

            panel.ToggleFence();
            Assert.That(panel.FenceToggleOn, Is.False);
            Assert.That(WorldBuilder.ForceFencesVisible, Is.False);
        }

        [Test]
        public void FenceToggle_RequestsAWorldRebuildSoFencesShowHideLive()
        {
            UnlockDebug();
            var rebuilds = 0;
            panel.WorldRebuild = () => rebuilds++;

            panel.ToggleFence();

            Assert.That(rebuilds, Is.EqualTo(1),
                "the live build must rebuild so the fences actually appear/disappear");
        }

        [Test]
        public void FenceToggleTrack_IsTheWireframeSize()
        {
            Assert.That(panel.FenceToggleRect.sizeDelta.x, Is.EqualTo(SettingsPanel.ToggleTrackWidthPx));
            Assert.That(panel.FenceToggleRect.sizeDelta.y, Is.EqualTo(SettingsPanel.ToggleTrackHeightPx));
        }

        // --- #286: Debug-tab "Add coins" action ---

        [Test]
        public void AddCoinsAmount_IsTheNamedConstant()
        {
            Assert.That(SettingsPanel.DebugAddCoinsAmount, Is.EqualTo(100));
        }

        [Test]
        public void DebugPane_RendersAnAddCoinsRow_BelowTheFenceRow()
        {
            Assert.That(panel.AddCoinsRowRect, Is.Not.Null,
                "the Debug pane lists an Add coins action row (#286)");
            Assert.That(panel.AddCoinsRowRect.sizeDelta.y, Is.EqualTo(SettingsPanel.DebugRowHeightPx),
                "the action row reuses the approved debug-row height (#218)");
            Assert.That(panel.AddCoinsRowRect.anchoredPosition.y,
                Is.EqualTo(-(SettingsPanel.DebugRowHeightPx + SettingsPanel.DebugRowGapPx)),
                "it stacks one row-and-gap below the fence toggle, inventing no new layout");
        }

        [Test]
        public void AddCoinsButton_IsPresentInTheAddCoinsRow()
        {
            Assert.That(panel.AddCoinsButtonRect, Is.Not.Null);
            Assert.That(panel.AddCoinsButtonRect.sizeDelta.y, Is.EqualTo(SettingsPanel.DebugActionHeightPx));
        }

        [Test]
        public void AddCoins_DepositsTheNamedConstantIntoTheLiveWallet()
        {
            var before = state.Wallet.Coins;

            panel.AddCoins();

            Assert.That(state.Wallet.Coins, Is.EqualTo(before + SettingsPanel.DebugAddCoinsAmount),
                "the action grants coins via the Core wallet's Deposit seam (#286)");
        }

        [Test]
        public void AddCoins_IsRepeatable_EachTapStacks()
        {
            panel.AddCoins();
            panel.AddCoins();

            Assert.That(state.Wallet.Coins,
                Is.EqualTo(2 * SettingsPanel.DebugAddCoinsAmount));
        }

        [Test]
        public void HudCurrencyChip_ReflectsTheBalanceAfterADebugDeposit()
        {
            var hudHost = new GameObject("hud");
            var hud = hudHost.AddComponent<HudOverlay>();
            hud.Init(state);
            var before = hud.Label;

            panel.AddCoins();

            Assert.That(hud.Label, Is.EqualTo(CurrencyChip.Label(state.Wallet.Coins)),
                "the HUD chip reads the live wallet, so it shows the debug payout immediately");
            Assert.That(hud.Label, Is.Not.EqualTo(before));

            Object.DestroyImmediate(hudHost);
        }

        // --- #457: Debug-tab "Refresh quests now" action ---

        [Test]
        public void DebugPane_RendersARefreshQuestsRow_BelowTheAddCoinsRow()
        {
            Assert.That(panel.RefreshQuestsRowRect, Is.Not.Null,
                "the Debug pane lists a Refresh quests now action row (#457)");
            Assert.That(panel.RefreshQuestsRowRect.sizeDelta.y, Is.EqualTo(SettingsPanel.DebugRowHeightPx),
                "the action row reuses the approved debug-row height — no new constant (#218)");
            Assert.That(panel.RefreshQuestsRowRect.anchoredPosition.y,
                Is.EqualTo(-2f * (SettingsPanel.DebugRowHeightPx + SettingsPanel.DebugRowGapPx)),
                "it stacks two rows-and-gaps below the fence toggle, inventing no new layout");
        }

        [Test]
        public void RefreshQuestsButton_IsPresent_SizedFromTheExistingActionConstants()
        {
            Assert.That(panel.RefreshQuestsButtonRect, Is.Not.Null);
            Assert.That(panel.RefreshQuestsButtonRect.sizeDelta.x, Is.EqualTo(SettingsPanel.DebugActionWidthPx));
            Assert.That(panel.RefreshQuestsButtonRect.sizeDelta.y, Is.EqualTo(SettingsPanel.DebugActionHeightPx));
        }

        [Test]
        public void RefreshQuestsRow_IsGatedBehindTheDebugUnlock_LikeTheOtherRows()
        {
            // The row lives in the same Debug pane as Add coins, so it is
            // unreachable until the Debug tab is unlocked and selected.
            Assert.That(panel.RefreshQuestsRowRect.parent, Is.EqualTo(panel.AddCoinsRowRect.parent),
                "the refresh row shares the Debug pane, so it is gated identically");
            Assert.That(panel.RefreshQuestsRowRect.gameObject.activeInHierarchy, Is.False,
                "it stays hidden until the Debug tab is unlocked, like the existing rows");
        }

        [Test]
        public void RefreshQuests_ForcesAQuestRotation_ViaTheCoreSeam()
        {
            // #543/#624: quests trickle in hourly (target/4 per hour), so top the
            // roster up to a 1.5/hr population (18 dogs -> target 6) to make a
            // single forced tick add a whole quest deterministically.
            for (var i = state.Dogs.Count; i < 18; i++)
            {
                state.AddDog(new Doggiehood.Core.Dogs.Dog(
                    $"extra-{i}", Doggiehood.Core.Dogs.Breed.GermanShepherd,
                    Doggiehood.Core.Dogs.Personality.Brave, 1, false));
            }

            Assert.That(state.LastRotationUtc, Is.Null, "precondition: no rotation has happened yet");
            Assert.That(state.Quests.ActiveQuests.Count(), Is.EqualTo(0), "precondition: no active quests yet");

            var before = System.DateTime.UtcNow;
            panel.RefreshQuests();
            var after = System.DateTime.UtcNow;

            Assert.That(state.Quests.ActiveQuests.Count(), Is.GreaterThan(0),
                "tapping the action forces a new-quest top-up through QuestManager.ForceRefresh (#457)");
            Assert.That(state.LastRotationUtc, Is.Not.Null,
                "the forced refresh records its instant, restarting the hourly window");
            Assert.That(state.LastRotationUtc.Value, Is.InRange(before, after),
                "it passes DateTime.UtcNow to the Core seam exactly once");
        }

        // --- #611: Debug-tab "Show debug element colors" toggle ---

        [Test]
        public void DebugPane_RendersADebugColorsRow_FirstOnTheVisualsAndToolsSubTab()
        {
            // #611 built this as the fourth row of a flat list; #716 regrouped the
            // pane into sub-tabs, so it is now the first row of Visuals & Tools —
            // still at the existing DebugRowHeightPx/DebugRowGapPx metrics.
            Assert.That(panel.DebugColorsRowRect, Is.Not.Null,
                "the Debug pane lists a Show debug element colors toggle row (#611)");
            Assert.That(panel.DebugColorsRowRect.sizeDelta.y, Is.EqualTo(SettingsPanel.DebugRowHeightPx),
                "the row reuses the approved debug-row height — no new constant");
            Assert.That(panel.DebugColorsRowRect.parent,
                Is.EqualTo(panel.SubTabGroupRect(DebugSubTab.VisualsAndTools)),
                "the roster puts it on the Visuals & Tools sub-tab (#716)");
            Assert.That(panel.DebugColorsRowRect.anchoredPosition.y, Is.EqualTo(0f),
                "it is the first row of its sub-tab, so it sits at the top of that list");
        }

        [Test]
        public void DebugColorsToggle_IsRegistered_InTheDebugToggleRegistry()
        {
            Assert.That(panel.Toggles.Contains(SettingsPanel.DebugColorsToggleKey), Is.True,
                "the toggle plugs into the shared Core DebugToggleRegistry (#219), like the fence switch");
        }

        [Test]
        public void DebugColorsToggleTrack_IsTheWireframeSize()
        {
            Assert.That(panel.DebugColorsToggleRect.sizeDelta.x, Is.EqualTo(SettingsPanel.ToggleTrackWidthPx));
            Assert.That(panel.DebugColorsToggleRect.sizeDelta.y, Is.EqualTo(SettingsPanel.ToggleTrackHeightPx));
        }

        [Test]
        public void DebugColorsToggle_DrivesWorldBuilderShowDebugElementColors()
        {
            UnlockDebug();

            Assert.That(WorldBuilder.ShowDebugElementColors, Is.False);

            panel.ToggleDebugColors();
            Assert.That(panel.DebugColorsToggleOn, Is.True);
            Assert.That(WorldBuilder.ShowDebugElementColors, Is.True,
                "flipping the toggle drives the WorldBuilder.ShowDebugElementColors seam (#611)");

            panel.ToggleDebugColors();
            Assert.That(panel.DebugColorsToggleOn, Is.False);
            Assert.That(WorldBuilder.ShowDebugElementColors, Is.False);
        }

        [Test]
        public void DebugColorsToggle_RequestsARefresh_SoTheColorSwapIsLive()
        {
            UnlockDebug();
            var refreshes = 0;
            panel.DebugColorsRefresh = () => refreshes++;

            panel.ToggleDebugColors();

            Assert.That(refreshes, Is.EqualTo(1),
                "the live build must repaint the ground and reconfigure the camera so the colours actually swap");
        }

        [Test]
        public void DebugColorsRow_IsGatedBehindTheDebugUnlock_LikeTheOtherRows()
        {
            Assert.That(panel.DebugColorsRowRect.parent.parent, Is.EqualTo(panel.DebugPaneRect),
                "the debug-colors row shares the Debug pane (via its #716 sub-tab row list), "
                + "so it is gated identically");
            Assert.That(panel.DebugColorsRowRect.gameObject.activeInHierarchy, Is.False,
                "it stays hidden until the Debug tab is unlocked, like the existing rows");
        }

        // --- #298 / #966: themed chrome (CandyChromeUgui + the active UiTheme) ---

        [Test]
        public void Panel_IsAThemedPanel_WithRimRadiusAndShadowFromTheTheme()
        {
            var image = panel.PanelRect.GetComponent<Image>();

            ThemeAssert.Role(image, UiElement.Panel, "the panel");
            Assert.That(image.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(image.sprite, Is.Not.Null);
            Assert.That(image.sprite.border,
                Is.EqualTo(new Vector4(CandyChromeUgui.PanelRadiusPx, CandyChromeUgui.PanelRadiusPx,
                    CandyChromeUgui.PanelRadiusPx, CandyChromeUgui.PanelRadiusPx)),
                "the panel corner radius is the shared PanelRadiusPx = 40");

            ThemeAssert.RimBand(panel.PanelRect.gameObject);
            ThemeAssert.Shadow(panel.PanelRect.gameObject);
        }

        [Test]
        public void CloseButton_IsAThemedCloseButton()
        {
            ThemeAssert.RimBand(panel.CloseButtonRect.gameObject);
            ThemeAssert.Shadow(panel.CloseButtonRect.gameObject);
            ThemeAssert.Role(panel.CloseButtonRect.GetComponent<Image>(), UiElement.CloseButton,
                "the close affordance");
        }

        [Test]
        public void SidebarTabs_AreThemedTabs_ActiveVersusInactive()
        {
            // Built default: About is the active tab, Theme and Debug inactive.
            ThemeAssert.Role(panel.AboutTabRect.GetComponent<Image>(), UiElement.TabActive, "the active tab");
            ThemeAssert.Role(panel.ThemeTabRect.GetComponent<Image>(), UiElement.TabInactive, "an inactive tab");
            ThemeAssert.Role(panel.DebugTabRect.GetComponent<Image>(), UiElement.TabInactive, "an inactive tab");

            ThemeAssert.RimBand(panel.AboutTabRect.gameObject);
            ThemeAssert.RimBand(panel.ThemeTabRect.gameObject);
            ThemeAssert.RimBand(panel.DebugTabRect.gameObject);
        }

        [Test]
        public void AddCoinsAction_IsAThemedPrimaryButton()
        {
            ThemeAssert.Role(panel.AddCoinsButtonRect.GetComponent<Image>(), UiElement.ButtonPrimary,
                "the Add coins action (#286/#298)");
            ThemeAssert.RimBand(panel.AddCoinsButtonRect.gameObject);
            ThemeAssert.Shadow(panel.AddCoinsButtonRect.gameObject);
        }

        [Test]
        public void RefreshQuestsAction_IsStyledLikeAddCoins()
        {
            ThemeAssert.Role(panel.RefreshQuestsButtonRect.GetComponent<Image>(), UiElement.ButtonPrimary,
                "the Refresh quests action, styled like Add coins (#457/#298)");
            ThemeAssert.RimBand(panel.RefreshQuestsButtonRect.gameObject);
            ThemeAssert.Shadow(panel.RefreshQuestsButtonRect.gameObject);
        }

        [Test]
        public void FenceSwitch_TrackAndKnobAreThemed_AndTheTrackFollowsOnOff()
        {
            ThemeAssert.RimBand(panel.FenceToggleRect.gameObject);
            ThemeAssert.RimBand(panel.FenceKnobRect.gameObject);
            ThemeAssert.Role(panel.FenceToggleRect.GetComponent<Image>(), UiElement.ToggleTrackOff,
                "the switch reads as off by default");

            UnlockDebug();
            panel.ToggleFence();
            ThemeAssert.Role(panel.FenceToggleRect.GetComponent<Image>(), UiElement.ToggleTrackOn,
                "the switch reads as on after toggling");
        }

        // --- #966: the Theme tab ---

        [Test]
        public void ThemeTab_SitsBetweenAboutAndDebug()
        {
            var about = panel.AboutTabRect.anchoredPosition.y;
            var theme = panel.ThemeTabRect.anchoredPosition.y;
            var debug = panel.DebugTabRect.anchoredPosition.y;

            Assert.That(theme, Is.LessThan(about), "Theme is below About in the sidebar");
            Assert.That(debug, Is.LessThan(theme), "Debug is below Theme in the sidebar");
        }

        [Test]
        public void ThemeTab_ShowsOneCardPerTheme_WithTheActiveOneMarked()
        {
            panel.Open();
            panel.ThemeTabRect.GetComponent<Button>().onClick.Invoke();

            Assert.That(panel.ThemePaneRect.gameObject.activeInHierarchy, Is.True);
            Assert.That(UiThemeRegistry.All.Count, Is.EqualTo(2));
            foreach (var id in UiThemeRegistry.All)
            {
                Assert.That(panel.ThemeCardRect(id), Is.Not.Null, id + " has a card");
            }

            Assert.That(panel.ThemeCardIsSelected(UiThemeRegistry.Default), Is.True,
                "Collar & Tag is the default and starts marked");
            Assert.That(panel.ThemeCardSelectedLabel(UiThemeRegistry.Default).gameObject.activeSelf, Is.True);
            Assert.That(panel.ThemeCardIsSelected(UiThemeId.JellyToybox), Is.False);
            Assert.That(panel.ThemeCardSelectedLabel(UiThemeId.JellyToybox).gameObject.activeSelf, Is.False);
        }

        [Test]
        public void ThemeCards_AreEqualSize()
        {
            var a = panel.ThemeCardRect(UiThemeId.CollarAndTag).sizeDelta;
            var b = panel.ThemeCardRect(UiThemeId.JellyToybox).sizeDelta;

            Assert.That(a, Is.EqualTo(b), "the two theme cards are equal");
        }

        [Test]
        public void TappingTheOtherCard_AppliesTheTheme_MovesTheMark_AndSaves()
        {
            GameState saved = null;
            panel.SaveRequested = s => saved = s;
            panel.ThemeTabRect.GetComponent<Button>().onClick.Invoke();

            panel.ThemeCardRect(UiThemeId.JellyToybox).GetComponent<Button>().onClick.Invoke();

            Assert.That(UiTheme.Active, Is.EqualTo(UiThemeId.JellyToybox), "the theme applies live");
            Assert.That(state.Theme, Is.EqualTo(UiThemeId.JellyToybox), "the choice is on the game state");
            Assert.That(saved, Is.SameAs(state), "a save is requested immediately");
            Assert.That(panel.ThemeCardIsSelected(UiThemeId.JellyToybox), Is.True);
            Assert.That(panel.ThemeCardIsSelected(UiThemeId.CollarAndTag), Is.False);
        }

        [Test]
        public void SwitchingTheme_RepaintsTheOpenPanel_WithoutReopening()
        {
            var image = panel.PanelRect.GetComponent<Image>();
            ThemeAssert.Role(image, UiElement.Panel, "the panel before");
            var before = image.color;

            panel.SelectTheme(UiThemeId.JellyToybox);

            ThemeAssert.Role(image, UiElement.Panel, "the panel after");
            Assert.That(image.color, Is.Not.EqualTo(before), "the open panel changed paint");
            ThemeAssert.RimBand(panel.PanelRect.gameObject);
            ThemeAssert.Shadow(panel.PanelRect.gameObject);
        }

        [Test]
        public void SwitchingTheme_DoesNotMoveTheLayout()
        {
            var rects = new[] { panel.PanelRect, panel.SidebarRect, panel.AboutTabRect, panel.ThemeTabRect,
                panel.DebugTabRect, panel.CloseButtonRect, panel.ThemeCardRect(UiThemeId.CollarAndTag),
                panel.ThemeCardRect(UiThemeId.JellyToybox) };
            var before = rects.Select(r => (r.anchoredPosition, r.sizeDelta)).ToArray();

            panel.SelectTheme(UiThemeId.JellyToybox);
            var after = rects.Select(r => (r.anchoredPosition, r.sizeDelta)).ToArray();

            Assert.That(after, Is.EqualTo(before), "a theme changes how a screen is painted, never how it is laid out");
        }

        [Test]
        public void AllChromeImages_UseTheDefaultUiMaterial_DeviceSafeNoStrippedShader()
        {
            // #291 by construction: no chrome Image assigns a custom material, so
            // each renders through the always-included UI/Default material.
            foreach (var image in panel.PanelRect.GetComponentsInChildren<Image>(true))
            {
                Assert.That(image.material, Is.EqualTo(image.defaultMaterial),
                    image.name + " must render through the always-included UI/Default material (#291)");
            }

            Assert.That(panel.ScrimRect.GetComponent<Image>().material,
                Is.EqualTo(panel.ScrimRect.GetComponent<Image>().defaultMaterial));
        }

        private void UnlockDebug()
        {
            for (var i = 0; i < DebugUnlockGesture.TapsToUnlock; i++)
            {
                panel.TapVersion(i * 0.2);
            }
        }

        // ---------------------------------------------------------------
        // #622/#656: the "Tune balance…" Debug-tab entry row. It ships in
        // EVERY build (development, release-candidate and release alike) and
        // is gated by the 10-tap Debug unlock alone — the same gate as the
        // rest of the Debug tab, with no build-configuration gate on top
        // (docs/specs/ui/debug-tuning-menu.md, docs/specs/ui/settings.md).
        // ---------------------------------------------------------------

        [Test]
        public void TuneBalanceRow_IsADebugRowAtTheSharedRowMetrics()
        {
            UnlockDebug();

            Assert.That(panel.TuneBalanceRowRect, Is.Not.Null);
            Assert.That(panel.TuneBalanceRowRect.sizeDelta.y, Is.EqualTo(SettingsPanel.DebugRowHeightPx));
            Assert.That(panel.TuneBalanceButtonRect.sizeDelta,
                Is.EqualTo(new Vector2(SettingsPanel.DebugActionWidthPx, SettingsPanel.DebugActionHeightPx)),
                "the entry row is a Debug action row like Add coins / Refresh quests now");

            // #716: stacked one row below the #611 debug-colors switch, both on
            // the Visuals & Tools sub-tab.
            Assert.That(panel.TuneBalanceRowRect.parent,
                Is.EqualTo(panel.SubTabGroupRect(DebugSubTab.VisualsAndTools)));
            Assert.That(panel.TuneBalanceRowRect.anchoredPosition.y,
                Is.LessThan(panel.DebugColorsRowRect.anchoredPosition.y));
        }

        [Test]
        public void TuneBalanceRow_RaisesTheOpenRequest()
        {
            UnlockDebug();
            var opened = 0;
            panel.TuneBalanceRequested = () => opened++;

            panel.TuneBalanceButtonRect.GetComponent<Button>().onClick.Invoke();

            Assert.That(opened, Is.EqualTo(1));
        }

        [Test]
        public void TuneBalanceRow_IsBuiltWithNoDevBuildFlagInvolved()
        {
            // #656: the panel is built by the one and only Init(state, version)
            // — the same call every other Debug row goes through — and the row
            // is there. Nothing about the build configuration is consulted.
            Assert.That(panel.TuneBalanceRowRect, Is.Not.Null);
            Assert.That(panel.TuneBalanceButtonRect, Is.Not.Null);
            Assert.That(
                panelHost.GetComponentsInChildren<Text>(true).Any(t => t.text.StartsWith("Tune balance")),
                Is.True);
        }

        [Test]
        public void SettingsPanel_ExposesNoDevBuildGateOnItsApi()
        {
            // #656 retires the injected dev-build flag entirely: one Init
            // overload, and no DevBuild* member left implying a rule the
            // project no longer has.
            var type = typeof(SettingsPanel);

            Assert.That(
                type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .Count(m => m.Name == nameof(SettingsPanel.Init)),
                Is.EqualTo(1),
                "the Init(state, version, devBuild) overload is retired");

            Assert.That(
                type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                    .Select(m => m.Name)
                    .Where(n => n.IndexOf("DevBuild", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToArray(),
                Is.Empty,
                "no dev-build member survives on the Settings panel");
        }

        [Test]
        public void TuneBalanceRow_IsUnreachableUntilTheTenTapUnlock()
        {
            // #656: with the dev-build gate gone, the 10-tap unlock is the ONLY
            // gate on the tuning menu in a shipping build, so it has to
            // genuinely hold. Open the panel and prove nothing an untrained tap
            // can reach leads to the row.
            panel.Open();

            Assert.That(panel.DebugTabVisible, Is.False, "the Debug tab starts locked");
            Assert.That(panel.TuneBalanceRowRect.gameObject.activeInHierarchy, Is.False);
            Assert.That(panel.TuneBalanceButtonRect.gameObject.activeInHierarchy, Is.False);
            Assert.That(panel.TuneBalanceRowRect.parent, Is.EqualTo(panel.DebugColorsRowRect.parent),
                "it shares the Debug pane, so it is gated identically to the other rows");

            // Nothing live in the open panel is the entry row, and nothing live
            // is the Debug tab that would reveal it.
            var live = panelHost.GetComponentsInChildren<Button>(true)
                .Where(b => b.gameObject.activeInHierarchy)
                .ToArray();
            Assert.That(live, Has.No.Member(panel.TuneBalanceButtonRect.GetComponent<Button>()),
                "the entry pill must not be tappable before the unlock");
            Assert.That(live.Any(b => b.gameObject == panel.DebugTabRect.gameObject), Is.False,
                "the Debug tab is hidden too, so the gesture is the only way in");

            // One tap short of the gesture still gets you nowhere.
            for (var i = 0; i < DebugUnlockGesture.TapsToUnlock - 1; i++)
            {
                panel.TapVersion(i * 0.2);
            }

            Assert.That(panel.DebugTabVisible, Is.False);
            Assert.That(panel.TuneBalanceButtonRect.gameObject.activeInHierarchy, Is.False);
        }

        [Test]
        public void TuneBalanceRow_BecomesReachableOnlyAfterTheUnlockRevealsTheDebugTab()
        {
            panel.Open();
            UnlockDebug();

            // Revealed, but still not on screen until the Debug tab is selected.
            Assert.That(panel.DebugTabVisible, Is.True);
            Assert.That(panel.TuneBalanceButtonRect.gameObject.activeInHierarchy, Is.False);

            panel.DebugTabRect.GetComponent<Button>().onClick.Invoke();

            // #716: the Debug pane opens on General, so the row also needs its own
            // sub-tab selected — it is still reachable, just one tap further in.
            Assert.That(panel.TuneBalanceButtonRect.gameObject.activeInHierarchy, Is.False,
                "the Debug pane opens on the General sub-tab");

            panel.SubTabRect(DebugSubTab.VisualsAndTools).GetComponent<Button>().onClick.Invoke();

            Assert.That(panel.TuneBalanceRowRect.gameObject.activeInHierarchy, Is.True);
            Assert.That(panel.TuneBalanceButtonRect.gameObject.activeInHierarchy, Is.True);
        }

        [Test]
        public void OpeningTheTuningMenu_LeavesSettingsOpenOnTheDebugTab()
        {
            // The tuning panel layers OVER Settings; it does not replace it
            // (docs/specs/ui/debug-tuning-menu.md, "layer, don't replace").
            UnlockDebug();
            panel.Open();
            panel.TuneBalanceRequested = () => { };

            panel.TuneBalanceButtonRect.GetComponent<Button>().onClick.Invoke();

            Assert.That(panel.IsOpen, Is.True);
            Assert.That(panel.DebugTabVisible, Is.True);
        }
    }
}
