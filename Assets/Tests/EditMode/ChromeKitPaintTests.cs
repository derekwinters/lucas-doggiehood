using System.Collections.Generic;
using Doggiehood.Core.Ui;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #957: the theme painters draw the shared chrome from the active theme's
    /// approved vector kit sprites, and fall back to that theme's procedural
    /// paint (#966) when a sprite cannot load. Paint only: the element's rect,
    /// and so its tap target, never changes.
    /// </summary>
    public class ChromeKitPaintTests
    {
        private const float ButtonHeightPx = 96f;
        private const float ButtonWidthPx = 420f;
        private const float SmallButtonHeightPx = 72f;
        private const float TagHeightPx = 48f;
        private const float PanelWidthPx = 900f;
        private const float PanelHeightPx = 500f;
        private const float PanelRadiusPx = 40f;
        private const float RewardScrimAlpha = 0.42f;
        private const float Tolerance = 0.001f;

        private static readonly Color ModalScrim = new Color(46f / 255f, 42f / 255f, 38f / 255f, 0.46f);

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

        private Image NewImage(string name, float width, float height)
        {
            var canvas = new GameObject("ui-canvas", typeof(Canvas));
            canvas.AddComponent<UiCanvas>().Configure();
            hosts.Add(canvas);
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvas.transform, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, height);
            return go.GetComponent<Image>();
        }

        private static Sprite Expected(UiThemeId theme, UiElement element, float heightPx)
        {
            Assert.That(UiChromeKit.TryGet(theme, element, heightPx, out var kit), Is.True);
            return ChromeKitSprites.Load(kit);
        }

        private static Image KitChild(Image image)
        {
            var child = image.transform.Find(ThemedElement.KitSpriteName);
            return child != null ? child.GetComponent<Image>() : null;
        }

        // --- UGUI: button, panel, scrim ---

        [Test]
        public void AButton_DrawsItsThemesKitSprite_SlicedAroundItsRect()
        {
            var image = NewImage("button", ButtonWidthPx, ButtonHeightPx);

            ThemedElement.ApplyShaped(image, UiElement.ButtonPrimary, ButtonHeightPx);

            var kit = KitChild(image);
            Assert.That(kit, Is.Not.Null, "the button has no kit sprite");
            Assert.That(kit.gameObject.activeSelf, Is.True);
            Assert.That(kit.sprite, Is.SameAs(Expected(UiThemeId.CollarAndTag, UiElement.ButtonPrimary, ButtonHeightPx)));
            Assert.That(kit.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(kit.color, Is.EqualTo(Color.white));
            Assert.That(kit.raycastTarget, Is.False, "the kit art never takes taps");
            Assert.That(kit.material, Is.EqualTo(kit.defaultMaterial), "device-safe default UI material (#291)");
            Assert.That(kit.transform.GetSiblingIndex(), Is.EqualTo(0), "drawn behind the label");

            // The artboard hangs around the rect: 6 px rim on three sides, rim
            // plus the 8 px shadow (14 px) below.
            UiChromeKit.TryGet(UiThemeId.CollarAndTag, UiElement.ButtonPrimary, ButtonHeightPx, out var info);
            Assert.That(kit.rectTransform.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(kit.rectTransform.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(kit.rectTransform.offsetMin, Is.EqualTo(new Vector2(-info.MarginLeft, -info.MarginBottom)));
            Assert.That(kit.rectTransform.offsetMax, Is.EqualTo(new Vector2(info.MarginRight, info.MarginTop)));
        }

        [Test]
        public void AButtonDrawnFromTheKit_HidesItsProceduralPaint_ButKeepsTheFullRectTappable()
        {
            var image = NewImage("button", ButtonWidthPx, ButtonHeightPx);

            ThemedElement.ApplyShaped(image, UiElement.ButtonPositive, ButtonHeightPx);

            Assert.That(image.color.a, Is.EqualTo(0f), "the procedural fill does not draw over or under the kit art");
            var band = CandyChromeUgui.OutlineInk(image.gameObject);
            Assert.That(band == null || band.color.a == 0f, Is.True, "no procedural rim around the kit art");
            Assert.That(image.raycastTarget, Is.True, "the whole rect still takes taps");
            Assert.That(image.alphaHitTestMinimumThreshold, Is.EqualTo(0f), "no alpha cut-out on the tap target");
            Assert.That(image.rectTransform.sizeDelta, Is.EqualTo(new Vector2(ButtonWidthPx, ButtonHeightPx)),
                "paint never resizes the element");
            var highlight = image.transform.Find(ThemedElement.HighlightName);
            Assert.That(highlight == null || !highlight.gameObject.activeSelf, Is.True, "the gloss is in the kit art");
        }

        [Test]
        public void ASmallerButton_UsesTheSmallExport_AndAShortTag_ScalesItsPiece()
        {
            var small = NewImage("small", ButtonWidthPx, SmallButtonHeightPx);
            var tag = NewImage("tag", ButtonWidthPx, TagHeightPx);

            ThemedElement.ApplyShaped(small, UiElement.ButtonNeutral, SmallButtonHeightPx);
            ThemedElement.ApplyShaped(tag, UiElement.NameTag, TagHeightPx);

            Assert.That(KitChild(small).sprite,
                Is.SameAs(Expected(UiThemeId.CollarAndTag, UiElement.ButtonNeutral, SmallButtonHeightPx)));
            Assert.That(KitChild(small).pixelsPerUnitMultiplier, Is.EqualTo(1f).Within(Tolerance));

            UiChromeKit.TryGet(UiThemeId.CollarAndTag, UiElement.NameTag, TagHeightPx, out var info);
            var scale = info.ScaleFor(TagHeightPx);
            Assert.That(KitChild(tag).pixelsPerUnitMultiplier, Is.EqualTo(1f / scale).Within(Tolerance),
                "a 48 px tag draws the 56 px piece at 48/56, borders included");
            Assert.That(KitChild(tag).rectTransform.offsetMax.y, Is.EqualTo(info.MarginTop * scale).Within(Tolerance));
        }

        [Test]
        public void APanel_DrawsItsThemesKitShell_AndCollarAndTagStudsFromTheStudSprite()
        {
            var image = NewImage("panel", PanelWidthPx, PanelHeightPx);

            ThemedElement.ApplyRounded(image, UiElement.Panel, PanelRadiusPx);

            var kit = KitChild(image);
            Assert.That(kit, Is.Not.Null);
            Assert.That(kit.sprite, Is.SameAs(Expected(UiThemeId.CollarAndTag, UiElement.Panel, 0f)));
            Assert.That(kit.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(kit.pixelsPerUnitMultiplier, Is.EqualTo(1f), "a panel stretches at its own size");
            Assert.That(image.color.a, Is.EqualTo(0f));

            // The collar band is baked into the panel art; the five studs are
            // placed on it from the stud sprite (baking them would smear them).
            var band = image.transform.Find(ThemedElement.CollarBandName).GetComponent<Image>();
            Assert.That(band.color.a, Is.EqualTo(0f), "the band is in the kit art");
            UiChromeKit.TryGetCollarStud(UiThemeId.CollarAndTag, out var studInfo);
            var stud = ChromeKitSprites.Load(studInfo);
            var studs = band.GetComponentsInChildren<Image>(true);
            var placed = 0;
            foreach (var s in studs)
            {
                if (s == band)
                {
                    continue;
                }

                placed++;
                Assert.That(s.sprite, Is.SameAs(stud), s.name);
                Assert.That(s.color, Is.EqualTo(Color.white), s.name);
            }

            Assert.That(placed, Is.EqualTo(5));
        }

        [Test]
        public void TheScrim_DrawsTheSharedKitSwatch_AtTheScreensDim()
        {
            var modal = NewImage("scrim", PanelWidthPx, PanelHeightPx);
            var reward = NewImage("reward scrim", PanelWidthPx, PanelHeightPx);

            ThemedScrim.Apply(modal, ModalScrim);
            ThemedScrim.Apply(reward, new Color(ModalScrim.r, ModalScrim.g, ModalScrim.b, RewardScrimAlpha));

            var swatch = ChromeKitSprites.Load(UiChromeKit.Scrim);
            Assert.That(swatch, Is.Not.Null);
            Assert.That(modal.sprite, Is.SameAs(swatch));
            Assert.That(modal.color.a, Is.EqualTo(1f).Within(Tolerance), "the swatch carries the 0.46 dim itself");
            Assert.That((modal.color.r, modal.color.g, modal.color.b), Is.EqualTo((1f, 1f, 1f)));
            Assert.That(reward.color.a, Is.EqualTo(RewardScrimAlpha / UiChromeKit.ScrimAlpha).Within(Tolerance),
                "a lighter dim is the same swatch faded");
            Assert.That(modal.raycastTarget, Is.True, "tapping the scrim still dismisses");
        }

        [Test]
        public void EveryModalsScrim_DrawsTheSharedKitSwatch()
        {
            var canvas = new GameObject("ui-canvas", typeof(Canvas));
            canvas.AddComponent<UiCanvas>().Configure();
            hosts.Add(canvas);
            T Overlay<T>() where T : Component
            {
                var host = new GameObject(typeof(T).Name);
                host.transform.SetParent(canvas.transform, false);
                return host.AddComponent<T>();
            }

            var confirmation = Overlay<ConfirmationDialog>();
            confirmation.Init();
            var dog = Overlay<DogProfileOverlay>();
            dog.Init();
            var house = Overlay<HouseProfileOverlay>();
            house.Init();
            var welcome = Overlay<WelcomePopup>();
            welcome.Init();
            var reward = Overlay<OnboardingRewardPanel>();
            reward.Init();
            var settings = Overlay<SettingsPanel>();
            settings.Init(Doggiehood.Core.World.GameState.CreateNew(), "test");

            var swatch = ChromeKitSprites.Load(UiChromeKit.Scrim);
            foreach (var scrim in new[] { confirmation.ScrimRect, dog.ScrimRect, house.ScrimRect, welcome.ScrimRect,
                         reward.ScrimRect, settings.ScrimRect })
            {
                var image = scrim.GetComponent<Image>();
                Assert.That(image.sprite, Is.SameAs(swatch), scrim.transform.parent.name + " scrim");
                Assert.That(image.raycastTarget, Is.True, scrim.transform.parent.name + " scrim still takes taps");
            }
        }

        // --- Fallback: a sprite that cannot load ---

        [Test]
        public void WhenTheKitSpriteIsMissing_AButtonAndPanel_FallBackToTheProceduralPaint()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);
            var button = NewImage("button", ButtonWidthPx, ButtonHeightPx);
            var panel = NewImage("panel", PanelWidthPx, PanelHeightPx);

            ThemedElement.ApplyShaped(button, UiElement.ButtonPrimary, ButtonHeightPx);
            ThemedElement.ApplyRounded(panel, UiElement.Panel, PanelRadiusPx);

            foreach (var image in new[] { button, panel })
            {
                var kit = KitChild(image);
                Assert.That(kit == null || !kit.gameObject.activeSelf, Is.True, image.name + " still shows kit art");
                Assert.That(image.color.a, Is.EqualTo(1f), image.name + " procedural fill is visible");
                ThemeAssert.Role(image, image == button ? UiElement.ButtonPrimary : UiElement.Panel, image.name);
            }

            Assert.That(button.sprite, Is.SameAs(CandyChromeUgui.BoneSprite(ButtonHeightPx)), "the procedural bone");
        }

        [Test]
        public void WhenTheScrimSwatchIsMissing_TheScrimIsTheFlatDim()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);
            var scrim = NewImage("scrim", PanelWidthPx, PanelHeightPx);

            ThemedScrim.Apply(scrim, ModalScrim);

            Assert.That(scrim.sprite, Is.Null);
            Assert.That(scrim.color, Is.EqualTo(ModalScrim));
        }

        // --- IMGUI: the coach's name-tag tab and other OnGUI chrome ---

        [Test]
        public void TheImguiPath_DrawsAKitElement_FromItsSprite_NineSliced()
        {
            var rect = new Rect(100f, 200f, 260f, 56f);

            Assert.That(ThemedGui.TryKit(rect, UiElement.NameTag, out var draw), Is.True);

            var expected = Expected(UiThemeId.CollarAndTag, UiElement.NameTag, rect.height);
            Assert.That(draw.Texture, Is.SameAs(expected.texture));
            Assert.That(draw.Patches.Count, Is.GreaterThan(1), "drawn as slices, not one stretched image");
            Assert.That(draw.Artboard.xMin, Is.LessThanOrEqualTo(rect.xMin));
            Assert.That(draw.Artboard.yMax, Is.GreaterThan(rect.yMax), "the shadow hangs below the rect");
        }

        [Test]
        public void TheImguiPath_FallsBackToTheProceduralShape_WhenTheSpriteIsMissing_OrTheKitHasNone()
        {
            var rect = new Rect(0f, 0f, 260f, 56f);

            // #963: the Settings tabs are kit art now; the generic emblem still is not.
            Assert.That(ThemedGui.TryKit(rect, UiElement.Emblem, out _), Is.False,
                "an element the kit does not draw stays procedural");

            ChromeKitSprites.OverrideLoaderForTests(_ => null);
            Assert.That(ThemedGui.TryKit(rect, UiElement.NameTag, out _), Is.False);
        }

        [Test]
        public void TheImguiTexCoords_FlipTheSpritesYDownSourceIntoTextureSpace()
        {
            var textureRect = new Rect(0f, 0f, 200f, 100f);
            var source = new UiRect(0.25f, 0f, 0.75f, 0.5f);

            var coords = ThemedGui.TexCoords(textureRect, new Vector2(200f, 100f), source);

            Assert.That(coords.x, Is.EqualTo(0.25f).Within(Tolerance));
            Assert.That(coords.width, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(coords.y, Is.EqualTo(0.5f).Within(Tolerance), "the sprite's top half is the texture's upper half");
            Assert.That(coords.height, Is.EqualTo(0.5f).Within(Tolerance));
        }

        // --- Live theme switching and previews ---

        [Test]
        public void SwitchingTheme_SwapsAnOpenElementToTheOtherThemesSprite_InPlace()
        {
            var image = NewImage("button", ButtonWidthPx, ButtonHeightPx);
            ThemedElement.ApplyShaped(image, UiElement.ButtonPrimary, ButtonHeightPx);
            var kit = KitChild(image);
            var rectBefore = (image.rectTransform.anchoredPosition, image.rectTransform.sizeDelta);

            UiTheme.Set(UiThemeId.JellyToybox);

            Assert.That(KitChild(image), Is.SameAs(kit), "the same object repainted, not rebuilt");
            Assert.That(kit.sprite, Is.SameAs(Expected(UiThemeId.JellyToybox, UiElement.ButtonPrimary, ButtonHeightPx)));
            Assert.That((image.rectTransform.anchoredPosition, image.rectTransform.sizeDelta), Is.EqualTo(rectBefore));

            UiTheme.Set(UiThemeId.CollarAndTag);
            Assert.That(kit.sprite, Is.SameAs(Expected(UiThemeId.CollarAndTag, UiElement.ButtonPrimary, ButtonHeightPx)));
        }

        [Test]
        public void SwitchingTheme_HidesTheCollarStudsUnderJellyToybox()
        {
            var image = NewImage("panel", PanelWidthPx, PanelHeightPx);
            ThemedElement.ApplyRounded(image, UiElement.Panel, PanelRadiusPx);

            UiTheme.Set(UiThemeId.JellyToybox);

            Assert.That(KitChild(image).sprite, Is.SameAs(Expected(UiThemeId.JellyToybox, UiElement.Panel, 0f)));
            var band = image.transform.Find(ThemedElement.CollarBandName);
            Assert.That(band == null || !band.gameObject.activeSelf, Is.True, "Jelly Toybox has no collar");
        }

        [Test]
        public void APinnedPreview_DrawsItsOwnThemesSprite_WhateverIsActive()
        {
            var image = NewImage("preview", ButtonWidthPx, SmallButtonHeightPx);

            ThemedElement.ApplyShaped(image, UiElement.ButtonPrimary, SmallButtonHeightPx).PinTheme(UiThemeId.JellyToybox);

            Assert.That(KitChild(image).sprite,
                Is.SameAs(Expected(UiThemeId.JellyToybox, UiElement.ButtonPrimary, SmallButtonHeightPx)));
        }

        [Test]
        public void ARoleChange_SwapsTheSprite_ToTheNewRolesArt()
        {
            var image = NewImage("button", ButtonWidthPx, ButtonHeightPx);
            var themed = ThemedElement.ApplyShaped(image, UiElement.ButtonPrimary, ButtonHeightPx);

            themed.SetElement(UiElement.ButtonDisabled);

            Assert.That(KitChild(image).sprite,
                Is.SameAs(Expected(UiThemeId.CollarAndTag, UiElement.ButtonDisabled, ButtonHeightPx)));
        }

        [Test]
        public void AnElementTheKitDoesNotDraw_KeepsItsProceduralPaint()
        {
            // #963: the Settings toggle knob is kit art now; the generic emblem is not.
            var image = NewImage("emblem", ButtonHeightPx, ButtonHeightPx);

            ThemedElement.ApplyShaped(image, UiElement.Emblem, ButtonHeightPx);

            Assert.That(KitChild(image), Is.Null);
            Assert.That(image.color.a, Is.EqualTo(1f));
        }
    }
}
