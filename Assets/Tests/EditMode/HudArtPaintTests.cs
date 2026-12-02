using System.Collections.Generic;
using Doggiehood.Core.Economy;
using Doggiehood.Core.Ui;
using Doggiehood.Core.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #958: the HUD's currency chip, coin token, Settings gear and the toast
    /// card draw the active theme's approved vector art (#843) through the
    /// #957 kit path, and fall back to the theme's procedural paint (#966) when
    /// a sprite cannot load. Paint only: every rect, and so the gear's and the
    /// toast's tap targets, is the same in both themes, and the balance and the
    /// toast message stay live text.
    /// </summary>
    public class HudArtPaintTests
    {
        private const float ScreenWidthPx = 1920f;
        private const float ScreenHeightPx = 1200f;
        private const float ShortToastTextPx = 120f;
        private const float LongToastTextPx = 4000f;
        private const float CostBadgeDiameterPx = 40f;
        private const float GearArtboardWidthPx = 100f;   // README: gear-button is 100x105
        private const float GearArtboardHeightPx = 105f;
        private const float GearTapSizePx = 88f;          // settings.md GearButtonSizePx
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

            ChromeKitSprites.ResetLoader();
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
            ChromeKitSprites.ResetLoader();
            UiTheme.ResetToDefault();
        }

        private static Sprite Expected(UiThemeId theme, UiElement element, float heightPx)
        {
            Assert.That(UiChromeKit.TryGet(theme, element, heightPx, out var kit), Is.True, theme + "/" + element);
            var sprite = ChromeKitSprites.Load(kit);
            Assert.That(sprite, Is.Not.Null, kit.ResourcePath + " does not load");
            return sprite;
        }

        private static Rect ChipRect()
        {
            return HudOverlay.ComputeChipRect(ScreenWidthPx, ScreenHeightPx,
                new Rect(0f, 0f, ScreenWidthPx, ScreenHeightPx), HudOverlay.ComputeChipWidth("128"));
        }

        private static Rect ChipCoinRect(Rect chip)
        {
            return new Rect(
                chip.x + HudOverlay.OutlineThicknessPx + HudOverlay.PaddingLeftPx,
                chip.center.y - HudOverlay.CoinDiameterPx / 2f,
                HudOverlay.CoinDiameterPx,
                HudOverlay.CoinDiameterPx);
        }

        private static Rect GearRect()
        {
            return HudOverlay.ComputeGearRect(ScreenWidthPx, ScreenHeightPx);
        }

        // The rect the art's own tap rect covers: its artboard less its margins
        // (scaled with the piece's height; these pieces stretch sideways only).
        private static Rect ArtTapRect(ThemedGui.KitDraw draw, UiKitSprite kit)
        {
            var scale = draw.Artboard.height / kit.ArtboardHeight;
            return Rect.MinMaxRect(
                draw.Artboard.xMin + kit.MarginLeft * scale,
                draw.Artboard.yMin + kit.MarginTop * scale,
                draw.Artboard.xMax - kit.MarginRight * scale,
                draw.Artboard.yMax - kit.MarginBottom * scale);
        }

        // --- Coin chip, coin token, gear ---

        [Test]
        public void TheCoinChip_DrawsItsThemesSprite_NineSliced_InBothThemes()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var chip = ChipRect();

                Assert.That(ThemedGui.TryKit(chip, UiElement.HudChip, out var draw), Is.True, theme.ToString());
                Assert.That(draw.Texture, Is.SameAs(Expected(theme, UiElement.HudChip, chip.height).texture), theme.ToString());
                Assert.That(draw.Patches.Count, Is.GreaterThan(1), "stretched sideways as slices, not one image");
                Assert.That(draw.Artboard.yMax, Is.GreaterThan(chip.yMax), "the shadow hangs below the chip");
            }
        }

        [Test]
        public void TheCoinToken_DrawsItsThemesSprite_FillingTheTokenRectExactly()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var coin = ChipCoinRect(ChipRect());

                Assert.That(ThemedGui.TryKit(coin, UiElement.Coin, out var draw), Is.True, theme.ToString());
                Assert.That(draw.Texture, Is.SameAs(Expected(theme, UiElement.Coin, coin.height).texture), theme.ToString());
                Assert.That(draw.Artboard.x, Is.EqualTo(coin.x).Within(Tolerance), theme + ": the coin's rim is in the art");
                Assert.That(draw.Artboard.y, Is.EqualTo(coin.y).Within(Tolerance), theme.ToString());
                Assert.That(draw.Artboard.width, Is.EqualTo(HudOverlay.CoinDiameterPx).Within(Tolerance), theme.ToString());
                Assert.That(draw.Artboard.height, Is.EqualTo(HudOverlay.CoinDiameterPx).Within(Tolerance), theme.ToString());
            }
        }

        [Test]
        public void TheGear_DrawsItsThemesSprite_Whole_WithItsGlyphBakedIn()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var gear = GearRect();

                Assert.That(ThemedGui.TryKit(gear, UiElement.GearButton, out var draw), Is.True, theme.ToString());
                Assert.That(draw.Texture, Is.SameAs(Expected(theme, UiElement.GearButton, gear.height).texture), theme.ToString());
                Assert.That(draw.Patches.Count, Is.EqualTo(1), "the gear is drawn whole, never 9-sliced");
                Assert.That(draw.Artboard.width / draw.Artboard.height, Is.EqualTo(GearArtboardWidthPx / GearArtboardHeightPx).Within(Tolerance),
                    "scaled as a whole, never squashed out of round");
                Assert.That(HudOverlay.DrawsProceduralGearGlyph(gear), Is.False,
                    theme + ": the art carries the glyph, so the code-drawn one is not drawn over it");
            }
        }

        [Test]
        public void WhenTheHudSpritesAreMissing_ChipCoinAndGear_FallBackToTheProceduralPaint()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);

            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var chip = ChipRect();

                Assert.That(ThemedGui.TryKit(chip, UiElement.HudChip, out _), Is.False, theme.ToString());
                Assert.That(ThemedGui.TryKit(ChipCoinRect(chip), UiElement.Coin, out _), Is.False, theme.ToString());
                Assert.That(ThemedGui.TryKit(GearRect(), UiElement.GearButton, out _), Is.False, theme.ToString());
                Assert.That(HudOverlay.DrawsProceduralGearGlyph(GearRect()), Is.True,
                    theme + ": the procedural gear keeps its code-drawn glyph");
            }
        }

        [Test]
        public void TheUguiCoinToken_DrawsTheSameSprite_WithNoCodeDrawnPawOverIt()
        {
            // #961 reuses this one coin sprite on the confirmation's cost badge.
            var image = NewImage("coin", CostBadgeDiameterPx);

            ThemedElement.ApplyShaped(image, UiElement.Coin, CostBadgeDiameterPx);

            var art = image.transform.Find(ThemedElement.KitSpriteName);
            Assert.That(art, Is.Not.Null);
            Assert.That(art.GetComponent<Image>().sprite,
                Is.SameAs(Expected(UiThemeId.CollarAndTag, UiElement.Coin, CostBadgeDiameterPx)));
            var paw = image.transform.Find(ThemedElement.PawName);
            Assert.That(paw == null || !paw.gameObject.activeSelf, Is.True, "the Bone Coin art has no paw");
        }

        [Test]
        public void WhenTheCoinSpriteIsMissing_TheUguiCoinToken_KeepsItsProceduralPaw()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);
            var image = NewImage("coin", CostBadgeDiameterPx);

            ThemedElement.ApplyShaped(image, UiElement.Coin, CostBadgeDiameterPx);

            var paw = image.transform.Find(ThemedElement.PawName);
            Assert.That(paw, Is.Not.Null);
            Assert.That(paw.gameObject.activeSelf, Is.True, "Collar & Tag's procedural coin carries the paw");
            Assert.That(image.color.a, Is.EqualTo(1f));
        }

        // --- Toast ---

        [Test]
        public void TheToast_DrawsItsThemesSpriteCard_AndGrowsWithItsText_UpToTheLaneCap()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var shortToast = ToastView.ComputeToastRect(ToastView.ComputeToastWidth(ShortToastTextPx));
                var longToast = ToastView.ComputeToastRect(ToastView.ComputeToastWidth(LongToastTextPx));

                Assert.That(ThemedGui.TryKit(shortToast, UiElement.Toast, out var shortDraw), Is.True, theme.ToString());
                Assert.That(ThemedGui.TryKit(longToast, UiElement.Toast, out var longDraw), Is.True, theme.ToString());
                Assert.That(shortDraw.Texture, Is.SameAs(Expected(theme, UiElement.Toast, shortToast.height).texture));
                Assert.That(shortDraw.Patches.Count, Is.GreaterThan(1), "9-sliced, so the card stretches with the text");

                Assert.That(longToast.width, Is.EqualTo(ToastView.ToastMaxWidthPx), "capped at the reserved lane");
                Assert.That(longDraw.Artboard.width - shortDraw.Artboard.width,
                    Is.EqualTo(longToast.width - shortToast.width).Within(Tolerance), "the card grows with the toast");
                Assert.That(ArtTapRect(longDraw, Kit(theme, UiElement.Toast)).xMax, Is.LessThanOrEqualTo(longToast.xMax + Tolerance),
                    "the card's own rect never runs past the capped toast");
            }
        }

        [Test]
        public void TheToastsTextRect_StaysInsideTheCappedCard_OnOneLine()
        {
            // The #578 guard, with the art drawn: the label is clipped to one
            // line inside the card, whichever theme paints it.
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var toast = ToastView.ComputeToastRect(ToastView.ComputeToastWidth(LongToastTextPx));
                var text = ToastView.ComputeTextRect(toast);

                Assert.That(text.xMax, Is.LessThanOrEqualTo(toast.xMax));
                Assert.That(ToastView.LabelStyle().wordWrap, Is.False);
                Assert.That(ToastView.LabelStyle().clipping, Is.EqualTo(TextClipping.Clip));
            }
        }

        [Test]
        public void WhenTheToastSpriteIsMissing_TheToastFallsBackToTheProceduralPill()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);
            var toast = ToastView.ComputeToastRect(ToastView.ComputeToastWidth(ShortToastTextPx));

            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                Assert.That(ThemedGui.TryKit(toast, UiElement.Toast, out _), Is.False, theme.ToString());
            }
        }

        // --- Layout invariant (#966) and live text ---

        [Test]
        public void TheHudAndToastRects_AndTheGearTapTarget_AreTheSameInBothThemes_AndHoldTheArt()
        {
            var rects = new List<(Rect chip, Rect gear, Rect toast, Rect lane)>();
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var chip = ChipRect();
                var gear = GearRect();
                var toast = ToastView.ComputeToastRect(ToastView.ComputeToastWidth(ShortToastTextPx));
                rects.Add((chip, gear, toast, HudOverlay.ComputeToastLaneRect()));

                // The art's own rect sits inside the element's rect, so the
                // tap target (the element's rect) covers all of it.
                foreach (var (rect, element) in new[]
                         {
                             (chip, UiElement.HudChip), (gear, UiElement.GearButton), (toast, UiElement.Toast),
                             (ChipCoinRect(chip), UiElement.Coin),
                         })
                {
                    Assert.That(ThemedGui.TryKit(rect, element, out var draw), Is.True, theme + "/" + element);
                    var art = ArtTapRect(draw, Kit(theme, element));
                    Assert.That(art.xMin, Is.GreaterThanOrEqualTo(rect.xMin - Tolerance), theme + "/" + element);
                    Assert.That(art.yMin, Is.GreaterThanOrEqualTo(rect.yMin - Tolerance), theme + "/" + element);
                    Assert.That(art.xMax, Is.LessThanOrEqualTo(rect.xMax + Tolerance), theme + "/" + element);
                    Assert.That(art.yMax, Is.LessThanOrEqualTo(rect.yMax + Tolerance), theme + "/" + element);
                }
            }

            Assert.That(rects[1], Is.EqualTo(rects[0]), "a theme changes paint, never layout");
            Assert.That(rects[0].gear.size, Is.EqualTo(new Vector2(GearTapSizePx, GearTapSizePx)), "the gear's tap target stays 88 px");
        }

        [Test]
        public void TheBalanceAndTheToastMessage_StayLiveText_OverTheArt()
        {
            var hud = NewHost("hud").AddComponent<HudOverlay>();
            var state = GameState.CreateNew();
            hud.Init(state);
            Assert.That(ThemedGui.TryKit(ChipRect(), UiElement.HudChip, out _), Is.True);

            state.Wallet.Deposit(EconomyNumbers.QuestPayout);
            Assert.That(hud.Label, Is.EqualTo(EconomyNumbers.QuestPayout.ToString()));

            var queue = new ToastQueue<ToastRequest>();
            var toast = NewHost("toast").AddComponent<ToastView>();
            toast.Init(queue);
            queue.Enqueue(new ToastRequest("Quest complete!"));
            Assert.That(toast.CurrentMessage, Is.EqualTo("Quest complete!"));
        }

        private static UiKitSprite Kit(UiThemeId theme, UiElement element)
        {
            UiChromeKit.TryGet(theme, element, HudOverlay.HeightPx, out var kit);
            return kit;
        }

        private GameObject NewHost(string name)
        {
            var go = new GameObject(name);
            hosts.Add(go);
            return go;
        }

        private Image NewImage(string name, float sizePx)
        {
            var canvas = new GameObject("ui-canvas", typeof(Canvas));
            canvas.AddComponent<UiCanvas>().Configure();
            hosts.Add(canvas);
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvas.transform, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(sizePx, sizePx);
            return go.GetComponent<Image>();
        }
    }
}
