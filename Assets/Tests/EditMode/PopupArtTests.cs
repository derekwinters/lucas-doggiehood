using System.Collections.Generic;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.Ui;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #961: the confirmation dialog and the welcome pop-up draw the active
    /// theme's approved #846 art through the #957 kit path, in both themes: the
    /// kit panel, buttons and scrim, the #958 coin token as Yes's cost badge, and
    /// the #847 close button and round portrait rings (the welcome medal and the
    /// member chips). The rings are hollow, so the portrait still shows through
    /// them. Costs, names, labels and the ✕ stay live text, a sprite that cannot
    /// load falls back to the theme's procedural paint (#966), and in each theme
    /// every rect is the same whether the art loads or not (the art is paint
    /// only). The retired onboarding reward panel gets no art.
    /// Each test builds its own canvas, so none depends on the loaded scene.
    /// </summary>
    public class PopupArtTests
    {
        private const string BundledFontPath = "Assets/UI/Fonts/Resources/DejaVuSans.ttf";
        private const float ButtonHeightPx = 96f;
        private const float CostCoinDiameterPx = 40f;
        private const float MedalDiameterPx = 176f;
        private const float MemberChipDiameterPx = 72f;
        private const float CloseButtonSizePx = 72f;
        private const int Cost = 100;
        private const string CostText = "100";
        private const string CloseGlyph = "✕";
        private const int HouseId = 3;
        private const float Tolerance = 0.001f;

        private static readonly UiThemeId[] Themes = { UiThemeId.CollarAndTag, UiThemeId.JellyToybox };

        private readonly List<GameObject> hosts = new List<GameObject>();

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
        }

        // --- builders ---

        private Transform NewCanvas()
        {
            var canvas = new GameObject("ui-canvas", typeof(Canvas));
            canvas.AddComponent<UiCanvas>().Configure();
            hosts.Add(canvas);
            return canvas.transform;
        }

        private ConfirmationDialog NewDialog()
        {
            var host = new GameObject("confirmation-dialog");
            host.transform.SetParent(NewCanvas(), false);
            var dialog = host.AddComponent<ConfirmationDialog>();
            dialog.Init();
            return dialog;
        }

        private WelcomePopup NewPopup()
        {
            var host = new GameObject("welcome-popup");
            host.transform.SetParent(NewCanvas(), false);
            var popup = host.AddComponent<WelcomePopup>();
            popup.Init();
            return popup;
        }

        private static WelcomeMessage Household()
        {
            return WelcomeMessage.ForHousehold(new List<Dog>
            {
                new Dog("Biscuit", Breed.FrenchBulldog, Personality.Brave, HouseId, isPuppy: false),
                new Dog("Pepper", Breed.FrenchBulldog, Personality.Excited, HouseId, isPuppy: true),
            });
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

        private static Image Disc(WelcomePopup popup, int index)
        {
            return popup.MemberRow.transform.GetChild(index).Find("Disc").GetComponent<Image>();
        }

        private static Image RingStep(Image fill)
        {
            var step = fill.transform.parent.Find(fill.name + ThemedRim.RingSuffix);
            return step != null ? step.GetComponent<Image>() : null;
        }

        // --- confirmation dialog ---

        [Test]
        public void TheConfirmationDialog_DrawsItsThemesShellButtonsScrimAndCostBadge_InBothThemes()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var dialog = NewDialog();
                dialog.Open("Unlock the park?", "It costs coins.", () => { }, Cost);

                AssertDrawnFrom(dialog.CardRect, Expected(theme, UiElement.Panel, 0f), theme + " card");
                AssertDrawnFrom(dialog.NoButtonImage, Expected(theme, UiElement.ButtonNeutral, ButtonHeightPx), theme + " No");
                AssertDrawnFrom(dialog.YesButtonImage, Expected(theme, UiElement.ButtonPositive, ButtonHeightPx), theme + " Yes");
                AssertDrawnFrom(dialog.CostCoinRect, Expected(theme, UiElement.Coin, CostCoinDiameterPx), theme + " cost badge");
                Assert.That(dialog.ScrimRect.GetComponent<Image>().sprite, Is.SameAs(ChromeKitSprites.Load(UiChromeKit.Scrim)),
                    theme + " scrim");

                Assert.That(dialog.CostAmountLabel.text, Is.EqualTo(CostText), theme + ": the cost stays live text");
                Assert.That(dialog.YesLabel.text, Is.EqualTo("Yes"), theme + ": the label stays live text");
            }
        }

        [Test]
        public void AnUnaffordableYes_ShowsTheDisabledSprite_IsNotPressable_AndStillShowsTheCost()
        {
            // #690: a spend button is never pressable when the spend cannot succeed.
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var dialog = NewDialog();
                dialog.Open("Unlock the park?", "You need more coins.", () => { }, Cost, confirmEnabled: false);

                AssertDrawnFrom(dialog.YesButtonImage, Expected(theme, UiElement.ButtonDisabled, ButtonHeightPx),
                    theme + " disabled Yes");
                Assert.That(dialog.YesButton.interactable, Is.False, theme + ": Yes cannot be pressed");
                Assert.That(dialog.CostGroup.activeSelf, Is.True, theme + ": the price stays visible");
                AssertDrawnFrom(dialog.CostCoinRect, Expected(theme, UiElement.Coin, CostCoinDiameterPx), theme + " cost badge");
                Assert.That(dialog.CostAmountLabel.text, Is.EqualTo(CostText), theme.ToString());
                AssertDrawnFrom(dialog.NoButtonImage, Expected(theme, UiElement.ButtonNeutral, ButtonHeightPx),
                    theme + ": No is never greyed");
                Assert.That(dialog.NoButton.interactable, Is.True, theme.ToString());
            }
        }

        // --- welcome pop-up ---

        [Test]
        public void TheWelcomePopup_DrawsItsMedalRingMemberChipRingsAndClose_WithLiveNames_InBothThemes()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var popup = NewPopup();
                popup.Show(Household(), () => { });

                AssertDrawnFrom(popup.CardRect, Expected(theme, UiElement.Panel, 0f), theme + " card");
                AssertDrawnFrom(popup.ActionButtonImage, Expected(theme, UiElement.ButtonPositive, ButtonHeightPx), theme + " Say hi!");
                AssertDrawnFrom(popup.PortraitImage, Expected(theme, UiElement.PortraitRing, MedalDiameterPx), theme + " medal");
                AssertDrawnFrom(popup.CloseButtonRect, Expected(theme, UiElement.CloseButton, CloseButtonSizePx), theme + " close");
                Assert.That(popup.ScrimRect.GetComponent<Image>().sprite, Is.SameAs(ChromeKitSprites.Load(UiChromeKit.Scrim)),
                    theme + " scrim");

                Assert.That(popup.MemberChipCount, Is.EqualTo(2), theme.ToString());
                for (var i = 0; i < popup.MemberChipCount; i++)
                {
                    AssertDrawnFrom(Disc(popup, i), Expected(theme, UiElement.PortraitRing, MemberChipDiameterPx),
                        theme + " member chip " + i);
                }

                Assert.That(popup.MemberChipNames, Is.EqualTo(new[] { "Biscuit", "Pepper" }), theme + ": names stay live text");
                Assert.That(popup.NameLabel.text, Is.EqualTo("Biscuit & Pepper"), theme.ToString());
                Assert.That(popup.ActionLabel.text, Is.EqualTo(WelcomePopup.ActionText), theme.ToString());
                Assert.That(popup.CloseButtonRect.Find("Glyph").GetComponent<Text>().text, Is.EqualTo(CloseGlyph),
                    theme + ": the ✕ stays live text over the art");
            }
        }

        [Test]
        public void ThePortraitRings_AreHollow_SoThePortraitStillShows_AndOnlyTheArtDrawsTheRing()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var popup = NewPopup();
                popup.Show(Household(), () => { });

                foreach (var fill in new[] { popup.PortraitImage, Disc(popup, 0) })
                {
                    var what = theme + " " + fill.name;
                    ThemeAssert.Role(fill, UiElement.PortraitRing, what);
                    Assert.That(fill.color.a, Is.EqualTo(1f).Within(Tolerance), what + ": the portrait fill shows through the ring");

                    var band = CandyChromeUgui.OutlineInk(fill.gameObject);
                    Assert.That(band, Is.Not.Null, what + " keeps its band geometry");
                    Assert.That(band.color.a, Is.EqualTo(0f), what + ": the ring is in the art, not painted under it");
                    var step = RingStep(fill);
                    Assert.That(step == null || step.color.a == 0f, Is.True,
                        what + ": Collar & Tag's outer step is in the art too");
                }
            }
        }

        [Test]
        public void TheCloseButtonArt_KeepsTheCloseTappable_AndClosingStillDismissesWithoutPanning()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var popup = NewPopup();
                var panned = false;
                popup.Show(Household(), () => panned = true);

                var closeImage = popup.CloseButtonRect.GetComponent<Image>();
                Assert.That(closeImage.raycastTarget, Is.True, theme + ": the whole 72 px rect still takes taps");
                Assert.That(popup.CloseButton.interactable, Is.True, theme.ToString());
                Assert.That(popup.CloseButtonRect.sizeDelta,
                    Is.EqualTo(new Vector2(WelcomePopup.CloseButtonSizePx, WelcomePopup.CloseButtonSizePx)), theme.ToString());

                popup.CloseButton.onClick.Invoke();

                Assert.That(popup.IsOpen, Is.False, theme + ": the ✕ dismisses");
                Assert.That(panned, Is.False, theme + ": without panning");
            }
        }

        // --- fallback ---

        [Test]
        public void WhenTheArtCannotLoad_EachPopupFallsBackToTheProceduralPaint()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);

            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var dialog = NewDialog();
                dialog.Open("Unlock the park?", "You need more coins.", () => { }, Cost, confirmEnabled: false);
                var popup = NewPopup();
                popup.Show(Household(), () => { });

                var painted = new Image[]
                {
                    dialog.CardRect.GetComponent<Image>(), dialog.NoButtonImage, dialog.YesButtonImage,
                    dialog.CostCoinRect.GetComponent<Image>(), popup.CardRect.GetComponent<Image>(),
                    popup.ActionButtonImage, popup.PortraitImage, popup.CloseButtonRect.GetComponent<Image>(),
                    Disc(popup, 0),
                };
                foreach (var image in painted)
                {
                    var what = theme + " " + image.name;
                    AssertNotDrawnFromKit(image, what);
                    Assert.That(image.color.a, Is.GreaterThan(0f), what + ": the procedural fill is drawn");
                }

                ThemeAssert.Role(dialog.YesButtonImage, UiElement.ButtonDisabled, theme + " disabled Yes fallback");
                Assert.That(dialog.YesButton.interactable, Is.False, theme.ToString());
                Assert.That(dialog.CostGroup.activeSelf, Is.True, theme.ToString());

                var medalBand = CandyChromeUgui.OutlineInk(popup.PortraitImage.gameObject);
                Assert.That(medalBand.color.a, Is.GreaterThan(0f), theme + ": the procedural ring is drawn");
                Assert.That(dialog.ScrimRect.GetComponent<Image>().sprite, Is.Null, theme + ": the flat scrim colour");
            }
        }

        // --- layout invariant ---

        // The art is paint only: in each theme, every popup rect is the same
        // whether the art loads or not. Not compared across themes: a card
        // laid out fresh grows with its text, measured in that theme's font
        // (Nunito vs Baloo 2), which predates this art; the live-switch layout
        // invariant is ThemeSwitchingTests'.
        [Test]
        public void EveryPopupRect_IsTheSame_WithOrWithoutTheArt_InEachTheme()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                ChromeKitSprites.ResetLoader();
                var withArt = PopupRects();

                ChromeKitSprites.OverrideLoaderForTests(_ => null);
                AssertSameRects(withArt, PopupRects(), theme + " procedural fallback");
            }
        }

        private List<(string, Rect, Vector2)> PopupRects()
        {
            var dialog = NewDialog();
            dialog.Open("Unlock the park?", "It costs coins.", () => { }, Cost, confirmEnabled: false);
            var popup = NewPopup();
            popup.Show(Household(), () => { });

            var rects = new RectTransform[]
            {
                dialog.CardRect, dialog.NoButtonImage.rectTransform, dialog.YesButtonImage.rectTransform,
                dialog.CostCoinRect, popup.CardRect, popup.PortraitRect, popup.CloseButtonRect,
                popup.ActionButtonRect, Disc(popup, 0).rectTransform, Disc(popup, 1).rectTransform,
            };
            var result = new List<(string, Rect, Vector2)>();
            foreach (var rect in rects)
            {
                result.Add((rect.name, rect.rect, rect.anchoredPosition));
            }

            return result;
        }

        private static void AssertSameRects(List<(string, Rect, Vector2)> expected, List<(string, Rect, Vector2)> actual,
            string what)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (var i = 0; i < expected.Count; i++)
            {
                var (name, rect, position) = expected[i];
                var (_, actualRect, actualPosition) = actual[i];
                Assert.That(actualRect.width, Is.EqualTo(rect.width).Within(Tolerance), what + " " + name + " width");
                Assert.That(actualRect.height, Is.EqualTo(rect.height).Within(Tolerance), what + " " + name + " height");
                Assert.That(actualPosition.x, Is.EqualTo(position.x).Within(Tolerance), what + " " + name + " x");
                Assert.That(actualPosition.y, Is.EqualTo(position.y).Within(Tolerance), what + " " + name + " y");
            }
        }
    }
}
