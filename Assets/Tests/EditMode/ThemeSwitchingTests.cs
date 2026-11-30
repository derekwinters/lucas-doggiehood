using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Expansion;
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
    /// #966: the theme invariants, enforced on the real screens.
    /// "A theme changes how a screen is painted, never how it is laid out":
    /// every overlay's fixed rects are identical under both themes, and
    /// switching theme while a panel is open repaints it in place.
    /// Also the Collar &amp; Tag bone button's tap target and the bundled fonts.
    /// </summary>
    public class ThemeSwitchingTests
    {
        private const float ReferenceWidthPx = 1920f;
        private const float ReferenceHeightPx = 1200f;
        private const float SampleChipTextWidthPx = 240f;
        private const float BoneButtonHeightPx = 96f;
        private const float BoneButtonWidthPx = 420f;
        private const float RectTolerancePx = 0.01f;
        private const string SampleLabel = "12";

        private readonly List<GameObject> hosts = new List<GameObject>();

        [SetUp]
        public void Reset()
        {
            Doggiehood.Core.Cameras.ModalInputGate.Shared.Clear();
            foreach (var font in UiFontResources.All.Append(UiFontResources.Fallback))
            {
                AssetDatabase.ImportAsset("Assets/UI/Fonts/Resources/" + font + ".ttf",
                    ImportAssetOptions.ForceSynchronousImport);
            }

            UiTheme.ResetToDefault();
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var host in hosts)
            {
                Object.DestroyImmediate(host);
            }

            hosts.Clear();
            UiTheme.ResetToDefault();
        }

        private GameObject NewCanvas()
        {
            var canvas = new GameObject("ui-canvas", typeof(Canvas));
            canvas.AddComponent<UiCanvas>().Configure();
            hosts.Add(canvas);
            return canvas;
        }

        private T NewOverlay<T>(GameObject canvas) where T : Component
        {
            var host = new GameObject(typeof(T).Name);
            host.transform.SetParent(canvas.transform, false);
            return host.AddComponent<T>();
        }

        private static (Vector2, Vector2, Vector2, Vector2, Vector2) Snap(RectTransform r)
        {
            return (r.anchorMin, r.anchorMax, r.offsetMin, r.offsetMax, r.sizeDelta);
        }

        private static void AssertSameUnderBothThemes(string screen, System.Func<RectTransform[]> rects, System.Action prepare)
        {
            UiTheme.Set(UiThemeId.CollarAndTag);
            prepare();
            var collar = rects().Select(Snap).ToArray();

            UiTheme.Set(UiThemeId.JellyToybox);
            var jelly = rects().Select(Snap).ToArray();

            Assert.That(collar.Length, Is.GreaterThan(0), screen + " has rects to compare");
            for (var i = 0; i < collar.Length; i++)
            {
                Assert.That(jelly[i], Is.EqualTo(collar[i]),
                    screen + " rect " + i + " moved when only the theme changed");
            }
        }

        [Test]
        public void SettingsPanel_RectsAreTheSameUnderBothThemes()
        {
            var canvas = NewCanvas();
            var panel = NewOverlay<SettingsPanel>(canvas);
            panel.Init(GameState.CreateNew(), "test");

            AssertSameUnderBothThemes("settings",
                () => new[] { panel.PanelRect, panel.SidebarRect, panel.AboutTabRect, panel.ThemeTabRect,
                    panel.DebugTabRect, panel.CloseButtonRect, panel.ThemePaneRect,
                    panel.ThemeCardRect(UiThemeId.CollarAndTag), panel.ThemeCardRect(UiThemeId.JellyToybox) },
                () => { });
        }

        [Test]
        public void DogProfile_RectsAreTheSameUnderBothThemes()
        {
            var canvas = NewCanvas();
            var overlay = NewOverlay<DogProfileOverlay>(canvas);
            overlay.Init();
            overlay.Open(new Dog("Bailey", Breed.GoldenRetriever, Personality.Adventurous, 2, false));

            AssertSameUnderBothThemes("dog profile",
                () => new[] { overlay.CardRect, overlay.CloseButtonRect, overlay.HomeButtonRect,
                    overlay.PortraitImage.rectTransform },
                () => { });
        }

        [Test]
        public void HouseProfile_RectsAreTheSameUnderBothThemes()
        {
            var canvas = NewCanvas();
            var overlay = NewOverlay<HouseProfileOverlay>(canvas);
            overlay.Init();
            overlay.Open(new House(2, Quadrant.NorthWest, isVacant: false, level: 2),
                new List<Dog> { new Dog("Biscuit", Breed.FrenchBulldog, Personality.Brave, 2, false) });

            AssertSameUnderBothThemes("house profile",
                () => new[] { overlay.CardRect, overlay.CloseButtonRect, overlay.UpgradeButtonRect,
                    overlay.ThumbnailRect },
                () => { });
        }

        [Test]
        public void Welcome_RectsAreTheSameUnderBothThemes()
        {
            var canvas = NewCanvas();
            var popup = NewOverlay<WelcomePopup>(canvas);
            popup.Init();
            popup.Show(WelcomeMessage.ForHousehold(
                new List<Dog> { new Dog("Waffles", Breed.FrenchBulldog, Personality.Brave, 2, false) }), () => { });

            AssertSameUnderBothThemes("welcome",
                () => new[] { popup.CardRect, popup.PortraitRect },
                () => { });
        }

        [Test]
        public void RewardPanel_RectsAreTheSameUnderBothThemes()
        {
            var canvas = NewCanvas();
            var panel = NewOverlay<OnboardingRewardPanel>(canvas);
            panel.Init();
            panel.Show("You did it!", 100);

            AssertSameUnderBothThemes("reward",
                () => new[] { panel.CardRect, panel.MedalRect },
                () => { });
        }

        [Test]
        public void ConfirmationDialog_RectsAreTheSameUnderBothThemes()
        {
            var canvas = NewCanvas();
            var dialog = NewOverlay<ConfirmationDialog>(canvas);
            dialog.Init();
            dialog.Open("Title", "Body", () => { });

            AssertSameUnderBothThemes("confirmation",
                () => new[] { dialog.CardRect },
                () => { });
        }

        [Test]
        public void ConversationPanel_RectsAreTheSameUnderBothThemes()
        {
            var canvas = NewCanvas();
            var presenter = NewOverlay<ConversationPresenter>(canvas);
            presenter.State = GameState.CreateNew();
            presenter.Init();

            AssertSameUnderBothThemes("conversation",
                () => new[] { presenter.PanelRect },
                () => { });
        }

        [Test]
        public void ImguiLayoutFunctions_TakeNoTheme_SoTheirRectsNeverMove()
        {
            // The HUD, toast and onboarding coach are laid out by pure functions
            // of screen size and content width; the theme is not an input.
            UiTheme.Set(UiThemeId.CollarAndTag);
            var collar = ImguiRects();
            UiTheme.Set(UiThemeId.JellyToybox);
            var jelly = ImguiRects();

            Assert.That(jelly, Is.EqualTo(collar));
        }

        private static List<Rect> ImguiRects()
        {
            var chip = HudOverlay.ComputeChipRect(ReferenceWidthPx, ReferenceHeightPx,
                new Rect(0f, 0f, ReferenceWidthPx, ReferenceHeightPx), HudOverlay.ComputeChipWidth(SampleLabel));
            return new List<Rect>
            {
                chip,
                HudOverlay.ComputeGearRect(ReferenceWidthPx, ReferenceHeightPx),
                HudOverlay.ComputeToastLaneRect(),
                HudOverlay.ComputeNextQuestRect(chip, HudOverlay.ComputeNextQuestWidth(SampleLabel)),
                ToastView.ComputeToastRect(ToastView.ComputeToastWidth(SampleChipTextWidthPx)),
                OnboardingOverlay.ComputeCoachRect(ReferenceWidthPx, ReferenceHeightPx),
            };
        }

        [Test]
        public void SwitchingTheme_WhileADogProfileIsOpen_RepaintsItWithoutReopening()
        {
            var canvas = NewCanvas();
            var overlay = NewOverlay<DogProfileOverlay>(canvas);
            overlay.Init();
            overlay.Open(new Dog("Bailey", Breed.GoldenRetriever, Personality.Adventurous, 2, false));
            var card = overlay.CardRect.GetComponent<Image>();
            var before = card.color;
            var homeBefore = overlay.HomeButtonRect.GetComponent<Image>().color;

            UiTheme.Set(UiThemeId.JellyToybox);

            Assert.That(overlay.IsOpen, Is.True, "the profile stayed open");
            ThemeAssert.Role(card, UiElement.Panel, "the card repainted");
            Assert.That(card.color, Is.Not.EqualTo(before), "the card's paint changed");
            Assert.That(overlay.HomeButtonRect.GetComponent<Image>().color, Is.Not.EqualTo(homeBefore),
                "the button's paint changed");
        }

        [Test]
        public void SwitchingTheme_WhileAConfirmationIsOpen_RepaintsItsText()
        {
            var canvas = NewCanvas();
            var dialog = NewOverlay<ConfirmationDialog>(canvas);
            dialog.Init();
            dialog.Open("Title", "Body", () => { });
            var font = dialog.CardRect.GetComponentsInChildren<Text>(true).First().font;

            UiTheme.Set(UiThemeId.JellyToybox);

            Assert.That(dialog.IsOpen, Is.True);
            Assert.That(dialog.CardRect.GetComponentsInChildren<Text>(true).First().font, Is.Not.SameAs(font),
                "Jelly Toybox uses different fonts, repainted live");
        }

        [Test]
        public void SwitchingTheme_ChangesNoGameplayState_OnlyTheThemeLine()
        {
            var state = GameState.CreateNew();
            var canvas = NewCanvas();
            var panel = NewOverlay<SettingsPanel>(canvas);
            panel.Init(state, "test");
            var before = SaveCodec.Save(state);

            panel.SelectTheme(UiThemeId.JellyToybox);

            var after = SaveCodec.Save(state);
            var changed = before.Split('\n').Zip(after.Split('\n'), (a, b) => (a, b)).Where(p => p.a != p.b).ToList();
            Assert.That(after.Split('\n').Length, Is.EqualTo(before.Split('\n').Length));
            Assert.That(changed.Count, Is.EqualTo(1), "exactly one saved line changes");
            Assert.That(changed[0].b, Does.StartWith("theme="));
        }

        // --- Collar & Tag bone buttons ---

        [Test]
        public void BoneButton_BarIsAboutHalfTheHeight_KnobsStickOut_TapTargetIsTheFullRect()
        {
            var go = new GameObject("bone", typeof(RectTransform), typeof(Image));
            hosts.Add(go);
            var image = go.GetComponent<Image>();
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(BoneButtonWidthPx, BoneButtonHeightPx);

            var themed = ThemedElement.ApplyShaped(image, UiElement.ButtonPrimary, BoneButtonHeightPx);

            Assert.That(UiTheme.Style(UiElement.ButtonPrimary).Shape, Is.EqualTo(UiShape.Bone));
            var layout = BoneGeometry.Layout(BoneButtonWidthPx, BoneButtonHeightPx);
            Assert.That(layout.Bar.Height / BoneButtonHeightPx, Is.EqualTo(0.5f).Within(0.1f), "the bar is about half the height");
            Assert.That(layout.Knobs.All(k => k.Top <= layout.Bar.Top || k.Bottom >= layout.Bar.Bottom), Is.True,
                "knobs extend past the bar");
            var tap = BoneGeometry.TapRect(BoneButtonWidthPx, BoneButtonHeightPx);
            Assert.That(tap.Width, Is.EqualTo(BoneButtonWidthPx).Within(RectTolerancePx));
            Assert.That(tap.Height, Is.EqualTo(BoneButtonHeightPx).Within(RectTolerancePx));

            Assert.That(image.raycastTarget, Is.True, "the whole rect takes taps");
            Assert.That(image.alphaHitTestMinimumThreshold, Is.EqualTo(0f), "no alpha cut-out on the tap target");
            Assert.That(rt.sizeDelta, Is.EqualTo(new Vector2(BoneButtonWidthPx, BoneButtonHeightPx)));
            Assert.That(themed, Is.Not.Null);
        }

        [Test]
        public void BoneSprite_IsCached_AndNineSlicedAcrossTheKnobEnds()
        {
            var first = CandyChromeUgui.BoneSprite(BoneButtonHeightPx);
            var second = CandyChromeUgui.BoneSprite(BoneButtonHeightPx);

            Assert.That(second, Is.SameAs(first));
            var knob = BoneGeometry.KnobDiameter(BoneButtonHeightPx);
            Assert.That(first.border.x, Is.EqualTo(Mathf.RoundToInt(knob)).Within(1f));
            Assert.That(first.border.z, Is.EqualTo(first.border.x));
            Assert.That(first.border.y, Is.EqualTo(0f));
        }

        [Test]
        public void ColorOverloads_OfOutlineAndShadow_TakeTheGivenColourAndOffset()
        {
            var go = new GameObject("fill", typeof(RectTransform), typeof(Image));
            hosts.Add(go);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(BoneButtonWidthPx, BoneButtonHeightPx);
            var rim = new Color32(10, 20, 30, 255);

            var band = CandyChromeUgui.AddOutline(go, CandyChromeUgui.PanelRadiusPx, 4f, rim);
            var shadow = CandyChromeUgui.AddShadow(go, rim, 5f);

            Assert.That((Color32)band.color, Is.EqualTo(rim));
            Assert.That(shadow.effectColor, Is.EqualTo((Color)rim));
            Assert.That(shadow.effectDistance, Is.EqualTo(new Vector2(0f, -5f)));
        }

        // --- Bundled fonts ---

        [Test]
        public void EveryThemeFont_LoadsFromResources_AndTheFallbackToo()
        {
            foreach (var name in UiFontResources.All.Append(UiFontResources.Fallback))
            {
                Assert.That(Resources.Load<Font>(name), Is.Not.Null,
                    name + " must be bundled under Resources so it ships in the Android build (#291)");
            }
        }

        [Test]
        public void EveryTextRoleOfEveryTheme_ResolvesToABundledFont()
        {
            foreach (var id in UiThemeRegistry.All)
            {
                foreach (var role in System.Enum.GetValues(typeof(UiTextRole)).Cast<UiTextRole>())
                {
                    var style = UiThemes.For(id).Text(role);
                    Assert.That(UiTheme.LoadFont(style.FontResource), Is.Not.Null, id + "/" + role);
                }
            }
        }
    }
}
