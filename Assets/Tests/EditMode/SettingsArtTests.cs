using System.Collections.Generic;
using System.IO;
using Doggiehood.Core.Debugging;
using Doggiehood.Core.Ui;
using Doggiehood.Core.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #963: the Settings menu draws the active theme's approved #848 art
    /// through the #957 kit path, in both themes: the sidebar tabs and Debug
    /// sub-tabs (active and inactive), the toggle switches (track on and off,
    /// knob) and the Theme tab's plain and selected cards, beside the kit
    /// panel, pane, rows, action pills and the #961 close button. Labels, the
    /// version label, the "Selected" mark and the theme names stay live text;
    /// every switch, action row, the 10-tap Debug unlock and the theme cards
    /// still work exactly as before; a sprite that cannot load falls back to the
    /// theme's procedural paint (#966); in each theme every rect and tap target
    /// is the same with or without the art; and the debug tuning menu stays
    /// drawn in code (Derek, 2026-12-01). Each test builds its own canvas, so
    /// none depends on the loaded scene.
    /// </summary>
    public class SettingsArtTests
    {
        private const string BundledFontPath = "Assets/UI/Fonts/Resources/DejaVuSans.ttf";
        private const string TestVersion = "0.18.0-test";
        private const string FakeReport = "bug report";
        private const string SelectedText = "Selected";
        private const string CloseGlyph = "✕";
        private const double UnlockTapSpacingSeconds = 0.2;
        private const float Tolerance = 0.001f;

        private static readonly UiThemeId[] Themes = { UiThemeId.CollarAndTag, UiThemeId.JellyToybox };

        private readonly List<GameObject> hosts = new List<GameObject>();
        private bool forceFencesAtStart;
        private bool showDebugColorsAtStart;

        [SetUp]
        public void Reset()
        {
            foreach (var kit in UiChromeKit.All)
            {
                AssetDatabase.ImportAsset(UiChromeKit.AssetPath(kit), ImportAssetOptions.ForceSynchronousImport);
            }

            AssetDatabase.ImportAsset(BundledFontPath, ImportAssetOptions.ForceSynchronousImport);
            ChromeKitSprites.ResetLoader();
            UiTheme.ResetToDefault();
            Doggiehood.Core.Cameras.ModalInputGate.Shared.Clear();
            forceFencesAtStart = WorldBuilder.ForceFencesVisible;
            WorldBuilder.ForceFencesVisible = false;
            showDebugColorsAtStart = WorldBuilder.ShowDebugElementColors;
            WorldBuilder.ShowDebugElementColors = false;
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var host in hosts)
            {
                Object.DestroyImmediate(host);
            }

            hosts.Clear();
            ChromeKitSprites.ResetLoader();
            UiTheme.ResetToDefault();
            Doggiehood.Core.Cameras.ModalInputGate.Shared.Clear();
            WorldBuilder.ForceFencesVisible = forceFencesAtStart;
            WorldBuilder.ShowDebugElementColors = showDebugColorsAtStart;
        }

        // --- builders ---

        private Transform NewCanvas()
        {
            var canvas = new GameObject("ui-canvas", typeof(Canvas));
            canvas.AddComponent<UiCanvas>().Configure();
            hosts.Add(canvas);
            return canvas.transform;
        }

        private SettingsPanel NewPanel(GameState state = null)
        {
            var host = new GameObject("settings-panel");
            host.transform.SetParent(NewCanvas(), false);
            var panel = host.AddComponent<SettingsPanel>();
            panel.Init(state ?? GameState.CreateNew(), TestVersion);
            panel.BugReportProvider = () => FakeReport;
            panel.Open();
            return panel;
        }

        private static void UnlockDebug(SettingsPanel panel)
        {
            for (var i = 0; i < DebugUnlockGesture.TapsToUnlock; i++)
            {
                panel.TapVersion(i * UnlockTapSpacingSeconds);
            }
        }

        // --- helpers ---

        private static Sprite Expected(UiThemeId theme, UiElement element, float heightPx)
        {
            Assert.That(UiChromeKit.TryGet(theme, element, heightPx, out var kit), Is.True, theme + "/" + element);
            var sprite = ChromeKitSprites.Load(kit);
            Assert.That(sprite, Is.Not.Null, kit.ResourcePath + " does not load");
            return sprite;
        }

        private static Image KitChild(Component element)
        {
            var child = element.transform.Find(ThemedElement.KitSpriteName);
            return child != null ? child.GetComponent<Image>() : null;
        }

        private static void AssertDrawnFrom(Component element, Sprite expected, string what)
        {
            var kit = KitChild(element);
            Assert.That(kit, Is.Not.Null, what + " has no kit sprite");
            Assert.That(kit.gameObject.activeSelf, Is.True, what + " kit sprite is hidden");
            Assert.That(kit.sprite, Is.SameAs(expected), what);
            Assert.That(kit.raycastTarget, Is.False, what + ": the art never takes taps");
        }

        private static void AssertNotDrawnFromKit(Component element, string what)
        {
            var kit = KitChild(element);
            Assert.That(kit == null || !kit.gameObject.activeSelf, Is.True, what + " still shows a kit sprite");
        }

        private static RectTransform PerfKnob(SettingsPanel panel)
        {
            return (RectTransform)panel.PerfReadoutToggleRect.Find("Knob");
        }

        // Every switch on the Debug pane: (track, knob, is it on now, flip it).
        private static IEnumerable<(string, RectTransform, RectTransform, System.Func<bool>)> Switches(SettingsPanel panel)
        {
            yield return ("fence", panel.FenceToggleRect, panel.FenceKnobRect, () => panel.FenceToggleOn);
            yield return ("debug colors", panel.DebugColorsToggleRect, panel.DebugColorsKnobRect, () => panel.DebugColorsToggleOn);
            yield return ("perf readout", panel.PerfReadoutToggleRect, PerfKnob(panel), () => panel.PerfReadoutToggleOn);
        }

        private static void AssertSwitchArt(UiThemeId theme, RectTransform track, RectTransform knob, bool on, string what)
        {
            var element = on ? UiElement.ToggleTrackOn : UiElement.ToggleTrackOff;
            AssertDrawnFrom(track, Expected(theme, element, SettingsPanel.ToggleTrackHeightPx), what + " track");
            AssertDrawnFrom(knob, Expected(theme, UiElement.ToggleKnob, SettingsPanel.ToggleKnobPx), what + " knob");
        }

        private static void AssertSettingsArt(SettingsPanel panel, UiThemeId theme)
        {
            AssertDrawnFrom(panel.PanelRect, Expected(theme, UiElement.Panel, 0f), theme + " panel");
            AssertDrawnFrom(panel.CloseButtonRect, Expected(theme, UiElement.CloseButton, SettingsPanel.CloseButtonSizePx),
                theme + " close");

            foreach (var tab in new[] { panel.AboutTabRect, panel.ThemeTabRect, panel.DebugTabRect })
            {
                var element = tab.GetComponent<ThemedElement>().Element;
                AssertDrawnFrom(tab, Expected(theme, element, SettingsPanel.TabHeightPx), theme + " " + tab.name);
                Assert.That(KitChild(tab).sprite.name, Does.EndWith("-96"), theme + " " + tab.name + ": the sidebar-size tab");
            }

            foreach (var subTab in DebugSubTabRoster.Order)
            {
                var rect = panel.SubTabRect(subTab);
                var element = subTab == panel.ActiveDebugSubTab ? UiElement.TabActive : UiElement.TabInactive;
                Assert.That(rect.GetComponent<ThemedElement>().Element, Is.EqualTo(element), theme + " " + rect.name);
                AssertDrawnFrom(rect, Expected(theme, element, SettingsPanel.DebugSubTabHeightPx), theme + " " + rect.name);
                Assert.That(KitChild(rect).sprite.name, Does.EndWith("-72"), theme + " " + rect.name + ": the sub-tab size");
            }

            foreach (var (name, track, knob, isOn) in Switches(panel))
            {
                AssertSwitchArt(theme, track, knob, isOn(), theme + " " + name);
            }

            foreach (var row in panel.BuiltDebugRowKeys)
            {
                AssertDrawnFrom(panel.DebugRowRect(row), Expected(theme, UiElement.Row, SettingsPanel.DebugRowHeightPx),
                    theme + " row " + row);
            }

            foreach (var card in Themes)
            {
                var element = card == theme ? UiElement.ThemeCardSelected : UiElement.ThemeCard;
                AssertDrawnFrom(panel.ThemeCardRect(card), Expected(theme, element, SettingsPanel.ThemeCardHeightPx),
                    theme + " " + card + " card");

                // The previews stay in the card's own theme, whatever is active.
                AssertDrawnFrom(panel.ThemeCardRect(card).Find("PreviewButton"),
                    Expected(card, UiElement.ButtonPrimary, SettingsPanel.ThemePreviewButtonHeightPx), theme + " " + card + " preview");
                AssertDrawnFrom(panel.ThemeCardRect(card).Find("PreviewTag"),
                    Expected(card, UiElement.NameTag, SettingsPanel.ThemePreviewTagHeightPx), theme + " " + card + " preview tag");
            }
        }

        // --- the art ---

        [Test]
        public void Settings_DrawsItsTabsSubTabsTogglesAndThemeCards_FromTheActiveThemesArt_InBothThemes()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var panel = NewPanel();
                UnlockDebug(panel);

                AssertSettingsArt(panel, theme);

                Assert.That(panel.AboutTabRect.Find("Label").GetComponent<Text>().text, Is.Not.Empty,
                    theme + ": tab labels stay live text");
                Assert.That(panel.VersionLabel.text, Is.EqualTo(TestVersion), theme + ": the version stays live text");
                Assert.That(panel.ThemeCardSelectedLabel(theme).text, Is.EqualTo(SelectedText),
                    theme + ": the Selected mark stays live text");
                Assert.That(panel.ThemeCardSelectedLabel(theme).gameObject.activeSelf, Is.True, theme.ToString());
                Assert.That(panel.CloseButtonRect.Find("Glyph").GetComponent<Text>().text, Is.EqualTo(CloseGlyph),
                    theme + ": the ✕ stays live text over the art");
            }
        }

        [Test]
        public void TheActiveTabAndSubTab_ShowTheActiveArt_AndFollowTheSelection()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var panel = NewPanel();
                UnlockDebug(panel);

                AssertDrawnFrom(panel.AboutTabRect, Expected(theme, UiElement.TabActive, SettingsPanel.TabHeightPx),
                    theme + " About starts active");

                panel.DebugTabRect.GetComponent<Button>().onClick.Invoke();
                AssertDrawnFrom(panel.DebugTabRect, Expected(theme, UiElement.TabActive, SettingsPanel.TabHeightPx),
                    theme + " Debug after a tap");
                AssertDrawnFrom(panel.AboutTabRect, Expected(theme, UiElement.TabInactive, SettingsPanel.TabHeightPx),
                    theme + " About after the Debug tap");

                foreach (var subTab in DebugSubTabRoster.Order)
                {
                    panel.SubTabRect(subTab).GetComponent<Button>().onClick.Invoke();
                    foreach (var other in DebugSubTabRoster.Order)
                    {
                        var element = other == subTab ? UiElement.TabActive : UiElement.TabInactive;
                        AssertDrawnFrom(panel.SubTabRect(other), Expected(theme, element, SettingsPanel.DebugSubTabHeightPx),
                            theme + " " + other + " after tapping " + subTab);
                    }
                }
            }
        }

        [Test]
        public void WhenTheArtCannotLoad_SettingsFallsBackToTheProceduralPaint()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);

            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var panel = NewPanel();
                UnlockDebug(panel);

                var painted = new List<Component>
                {
                    panel.PanelRect, panel.CloseButtonRect, panel.AboutTabRect, panel.ThemeTabRect, panel.DebugTabRect,
                    panel.ThemeCardRect(UiThemeId.CollarAndTag), panel.ThemeCardRect(UiThemeId.JellyToybox),
                };
                foreach (var subTab in DebugSubTabRoster.Order)
                {
                    painted.Add(panel.SubTabRect(subTab));
                }

                foreach (var (_, track, knob, _) in Switches(panel))
                {
                    painted.Add(track);
                    painted.Add(knob);
                }

                foreach (var element in painted)
                {
                    AssertNotDrawnFromKit(element, theme + " " + element.name);
                    Assert.That(element.GetComponent<Image>().color.a, Is.GreaterThan(0f),
                        theme + " " + element.name + ": the procedural fill is drawn");
                }

                ThemeAssert.Role(panel.AboutTabRect.GetComponent<Image>(), UiElement.TabActive, theme + " active tab fallback");
                ThemeAssert.Role(panel.FenceToggleRect.GetComponent<Image>(), UiElement.ToggleTrackOff,
                    theme + " off track fallback");
                ThemeAssert.Role(panel.ThemeCardRect(theme).GetComponent<Image>(), UiElement.ThemeCardSelected,
                    theme + " selected card fallback");
                Assert.That(CandyChromeUgui.OutlineInk(panel.ThemeCardRect(theme).gameObject).color.a, Is.GreaterThan(0f),
                    theme + ": the selected card's procedural rim is drawn");
            }
        }

        // --- every setting still works the same ---

        [Test]
        public void EveryDebugSwitch_StillFlipsItsSetting_AndShowsTheOnOrOffArt()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                WorldBuilder.ForceFencesVisible = false;
                WorldBuilder.ShowDebugElementColors = false;
                var panel = NewPanel();
                UnlockDebug(panel);
                var rebuilds = 0;
                var refreshes = 0;
                var perfVisible = new List<bool>();
                panel.WorldRebuild = () => rebuilds++;
                panel.DebugColorsRefresh = () => refreshes++;
                panel.PerfReadoutVisibleChanged = visible => perfVisible.Add(visible);

                foreach (var (name, track, knob, isOn) in Switches(panel))
                {
                    Assert.That(isOn(), Is.False, theme + " " + name + " starts off");
                    AssertSwitchArt(theme, track, knob, false, theme + " " + name + " off");

                    track.GetComponent<Button>().onClick.Invoke();
                    Assert.That(isOn(), Is.True, theme + " " + name + " flips on");
                    AssertSwitchArt(theme, track, knob, true, theme + " " + name + " on");
                    Assert.That(knob.anchorMin.x, Is.EqualTo(1f).Within(Tolerance), theme + " " + name + ": the knob slides right");

                    track.GetComponent<Button>().onClick.Invoke();
                    Assert.That(isOn(), Is.False, theme + " " + name + " flips back off");
                    AssertSwitchArt(theme, track, knob, false, theme + " " + name + " off again");
                    Assert.That(knob.anchorMin.x, Is.EqualTo(0f).Within(Tolerance), theme + " " + name + ": the knob slides back");
                }

                Assert.That(rebuilds, Is.EqualTo(2), theme + ": the fence switch still rebuilds the world each flip");
                Assert.That(refreshes, Is.EqualTo(2), theme + ": the colours switch still refreshes each flip");
                Assert.That(perfVisible, Is.EqualTo(new[] { true, false }), theme + ": the readout still shows and hides");
                Assert.That(WorldBuilder.ForceFencesVisible, Is.False, theme.ToString());
                Assert.That(WorldBuilder.ShowDebugElementColors, Is.False, theme.ToString());
            }
        }

        [Test]
        public void EveryDebugActionRow_StillFires_FromItsArtPill()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var state = GameState.CreateNew();
                var panel = NewPanel(state);
                UnlockDebug(panel);
                var tuning = 0;
                var fills = 0;
                panel.TuneBalanceRequested = () => tuning++;
                panel.FillLotsRequested = () => fills++;
                panel.ShareTarget = null;

                var pills = new[]
                {
                    (panel.AddCoinsButtonRect, UiElement.ButtonPrimary), (panel.RefreshQuestsButtonRect, UiElement.ButtonPrimary),
                    (panel.TuneBalanceButtonRect, UiElement.ButtonNeutral), (panel.CopyBugReportButtonRect, UiElement.ButtonPrimary),
                    (panel.SaveBugReportButtonRect, UiElement.ButtonPrimary), (panel.ShareBugReportButtonRect, UiElement.ButtonPrimary),
                    (panel.FillLotsButtonRect, UiElement.ButtonPrimary),
                };
                foreach (var (pill, element) in pills)
                {
                    Assert.That(pill.GetComponent<ThemedElement>().Element, Is.EqualTo(element), theme + " " + pill.name);
                    AssertDrawnFrom(pill, Expected(theme, element, SettingsPanel.DebugActionHeightPx), theme + " " + pill.name);
                }

                var coins = state.Wallet.Coins;
                panel.AddCoinsButtonRect.GetComponent<Button>().onClick.Invoke();
                Assert.That(state.Wallet.Coins, Is.EqualTo(coins + SettingsPanel.DebugAddCoinsAmount), theme + " Add coins");

                panel.RefreshQuestsButtonRect.GetComponent<Button>().onClick.Invoke();
                Assert.That(state.LastRotationUtc, Is.Not.Null, theme + " Refresh quests");

                panel.TuneBalanceButtonRect.GetComponent<Button>().onClick.Invoke();
                Assert.That(tuning, Is.EqualTo(1), theme + " Tune balance");

                panel.CopyBugReportButtonRect.GetComponent<Button>().onClick.Invoke();
                Assert.That(panel.LastCopiedBugReport, Is.EqualTo(FakeReport), theme + " Copy bug report");

                panel.FillLotsButtonRect.GetComponent<Button>().onClick.Invoke();
                Assert.That(fills, Is.EqualTo(1), theme + " Fill lots");

                foreach (var file in new[] { panel.SaveBugReportButtonRect, panel.ShareBugReportButtonRect })
                {
                    file.GetComponent<Button>().onClick.Invoke();
                    var path = panel.LastSavedBugReportPath;
                    try
                    {
                        Assert.That(path != null && File.Exists(path), Is.True, theme + " " + file.name + " writes the report");
                    }
                    finally
                    {
                        if (!string.IsNullOrEmpty(path) && File.Exists(path))
                        {
                            File.Delete(path);
                        }
                    }
                }
            }
        }

        [Test]
        public void TheTenTapVersionUnlock_StillRevealsTheDebugTab_InItsArt()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var panel = NewPanel();
                Assert.That(panel.DebugTabVisible, Is.False, theme + ": hidden before the unlock");

                UnlockDebug(panel);

                Assert.That(panel.DebugTabVisible, Is.True, theme + ": ten taps reveal Debug");
                AssertDrawnFrom(panel.DebugTabRect, Expected(theme, UiElement.TabInactive, SettingsPanel.TabHeightPx),
                    theme + " the revealed Debug tab");
            }
        }

        // --- the Theme tab ---

        [Test]
        public void TappingAThemeCard_AppliesAndSavesIt_AndTheOpenPanelRepaintsInTheNewThemesArt()
        {
            var state = GameState.CreateNew();
            var panel = NewPanel(state);
            UnlockDebug(panel);
            GameState saved = null;
            panel.SaveRequested = s => saved = s;
            panel.ThemeTabRect.GetComponent<Button>().onClick.Invoke();
            AssertSettingsArt(panel, UiThemeId.CollarAndTag);

            panel.ThemeCardRect(UiThemeId.JellyToybox).GetComponent<Button>().onClick.Invoke();

            Assert.That(UiTheme.Active, Is.EqualTo(UiThemeId.JellyToybox), "the theme applies live");
            Assert.That(state.Theme, Is.EqualTo(UiThemeId.JellyToybox), "the choice is on the game state");
            Assert.That(saved, Is.SameAs(state), "a save is requested immediately");
            Assert.That(panel.ThemeCardIsSelected(UiThemeId.JellyToybox), Is.True);
            Assert.That(panel.ThemeCardSelectedLabel(UiThemeId.JellyToybox).gameObject.activeSelf, Is.True);
            Assert.That(panel.ThemeCardSelectedLabel(UiThemeId.CollarAndTag).gameObject.activeSelf, Is.False);
            AssertSettingsArt(panel, UiThemeId.JellyToybox);
            AssertDrawnFrom(panel.ThemeTabRect, Expected(UiThemeId.JellyToybox, UiElement.TabActive, SettingsPanel.TabHeightPx),
                "the Theme tab stays the active one, in the new art");

            panel.ThemeCardRect(UiThemeId.CollarAndTag).GetComponent<Button>().onClick.Invoke();

            Assert.That(state.Theme, Is.EqualTo(UiThemeId.CollarAndTag));
            AssertSettingsArt(panel, UiThemeId.CollarAndTag);
        }

        // --- layout invariant (#966) ---

        // The art is paint only: in each theme, every Settings rect and tap
        // target is the same whether the art loads or not. Not compared across
        // themes: text measures in each theme's own font (#1079); the
        // live-switch invariant is SettingsPanelTests' and ThemeSwitchingTests'.
        [Test]
        public void EverySettingsRectAndTapTarget_IsTheSame_WithOrWithoutTheArt_InEachTheme()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                ChromeKitSprites.ResetLoader();
                var withArt = SettingsRects();

                ChromeKitSprites.OverrideLoaderForTests(_ => null);
                AssertSameRects(withArt, SettingsRects(), theme + " procedural fallback");
            }
        }

        private List<(string, Rect, Vector2, bool)> SettingsRects()
        {
            // The fence switch seeds from (and writes) a static seam, so each
            // build starts it off; otherwise the tap below flips the knob the
            // other way on the second pass.
            WorldBuilder.ForceFencesVisible = false;
            WorldBuilder.ShowDebugElementColors = false;
            var panel = NewPanel();
            UnlockDebug(panel);
            panel.FenceToggleRect.GetComponent<Button>().onClick.Invoke();
            Assert.That(panel.FenceToggleOn, Is.True, "both builds compare the same switch state");

            var rects = new List<RectTransform>
            {
                panel.PanelRect, panel.CloseButtonRect, panel.SidebarRect, panel.AboutTabRect, panel.ThemeTabRect,
                panel.DebugTabRect, panel.ContentPaneRect, panel.AboutPaneRect, panel.ThemePaneRect, panel.DebugPaneRect,
                panel.DebugSubTabBarRect, panel.VersionLabel.rectTransform,
                panel.FenceToggleRect, panel.FenceKnobRect, panel.DebugColorsToggleRect, panel.DebugColorsKnobRect,
                panel.PerfReadoutToggleRect, PerfKnob(panel),
                panel.AddCoinsButtonRect, panel.RefreshQuestsButtonRect, panel.TuneBalanceButtonRect,
                panel.CopyBugReportButtonRect, panel.SaveBugReportButtonRect, panel.ShareBugReportButtonRect,
                panel.FillLotsButtonRect,
            };
            foreach (var theme in Themes)
            {
                var card = panel.ThemeCardRect(theme);
                rects.Add(card);
                rects.Add((RectTransform)card.Find("PreviewButton"));
                rects.Add((RectTransform)card.Find("PreviewTag"));
            }

            foreach (var subTab in DebugSubTabRoster.Order)
            {
                rects.Add(panel.SubTabRect(subTab));
            }

            foreach (var row in panel.BuiltDebugRowKeys)
            {
                rects.Add(panel.DebugRowRect(row));
            }

            var result = new List<(string, Rect, Vector2, bool)>();
            foreach (var rect in rects)
            {
                var graphic = rect.GetComponent<Graphic>();
                result.Add((rect.name, rect.rect, rect.anchoredPosition, graphic != null && graphic.raycastTarget));
            }

            return result;
        }

        private static void AssertSameRects(List<(string, Rect, Vector2, bool)> expected,
            List<(string, Rect, Vector2, bool)> actual, string what)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (var i = 0; i < expected.Count; i++)
            {
                var (name, rect, position, taps) = expected[i];
                var (_, actualRect, actualPosition, actualTaps) = actual[i];
                Assert.That(actualRect.width, Is.EqualTo(rect.width).Within(Tolerance), what + " " + name + " width");
                Assert.That(actualRect.height, Is.EqualTo(rect.height).Within(Tolerance), what + " " + name + " height");
                Assert.That(actualPosition.x, Is.EqualTo(position.x).Within(Tolerance), what + " " + name + " x");
                Assert.That(actualPosition.y, Is.EqualTo(position.y).Within(Tolerance), what + " " + name + " y");
                Assert.That(actualTaps, Is.EqualTo(taps), what + " " + name + " tap target");
            }
        }

        // --- the debug tuning menu stays drawn in code ---

        [Test]
        public void TheDebugTuningMenu_DrawsNoKitArt_InEitherTheme()
        {
            var kitSprites = new HashSet<Sprite>();
            foreach (var kit in UiChromeKit.All)
            {
                var sprite = ChromeKitSprites.Load(kit);
                if (sprite != null)
                {
                    kitSprites.Add(sprite);
                }
            }

            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var overlay = TuningMenuOverlay.Create(NewCanvas());
                overlay.Open();

                Assert.That(overlay.GetComponentsInChildren<ThemedElement>(true), Is.Empty,
                    theme + ": the tuning menu is not themed (Derek, 2026-11-30)");
                foreach (var image in overlay.GetComponentsInChildren<Image>(true))
                {
                    Assert.That(image.name, Is.Not.EqualTo(ThemedElement.KitSpriteName), theme + " " + image.name);
                    Assert.That(image.sprite == null || !kitSprites.Contains(image.sprite), Is.True,
                        theme + " " + image.name + ": the tuning menu stays drawn in code (Derek, 2026-12-01)");
                }

                overlay.Close();
            }
        }
    }
}
