using System.Collections.Generic;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Ui;
using Doggiehood.Core.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #962: the dog profile and house profile cards draw the active theme's
    /// approved #847 art through the #957 kit path, in both themes: the kit
    /// panel, chips, stat tiles, rows and buttons, the #961 close button, the
    /// square hollow portrait frame around every live render (the portrait,
    /// the house thumbnail, each resident avatar) and the filled and empty
    /// level pips. Names, stats, levels and the ✕ stay live text, the portraits
    /// stay live renders showing through the frame, Upgrade still greys to the
    /// Disabled art exactly when the step can't be bought, a sprite that cannot
    /// load falls back to the theme's procedural paint (#966), and in each
    /// theme every rect and tap target is the same with or without the art.
    /// Each test builds its own canvas, so none depends on the loaded scene.
    /// </summary>
    public class ProfileArtTests
    {
        private const string BundledFontPath = "Assets/UI/Fonts/Resources/DejaVuSans.ttf";
        private const float ButtonHeightPx = 96f;
        private const float DogChipHeightPx = 56f;
        private const float ResidentChipHeightPx = 52f;
        private const float StatTileHeightPx = 104f;
        private const float ResidentRowHeightPx = 120f;
        private const float CloseButtonSizePx = 72f;
        private const int HouseId = 2;
        private const int SampleLevel = 2;
        private const int MaxLevel = 4;
        private const int Rich = 10000;
        private const int Broke = 0;
        private const string CloseGlyph = "✕";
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

        private DogProfileOverlay NewDogProfile()
        {
            var host = new GameObject("dog-profile-overlay");
            host.transform.SetParent(NewCanvas(), false);
            var overlay = host.AddComponent<DogProfileOverlay>();
            overlay.Init();
            return overlay;
        }

        private HouseProfileOverlay NewHouseProfile(int balance, bool eligible = true)
        {
            var host = new GameObject("house-profile-overlay");
            host.transform.SetParent(NewCanvas(), false);
            var overlay = host.AddComponent<HouseProfileOverlay>();
            overlay.Init();
            overlay.ConfigureUpgrade(() => balance, _ => false, _ => eligible);
            return overlay;
        }

        private static Dog Bailey()
        {
            return new Dog("Bailey", Breed.GoldenRetriever, Personality.Adventurous, HouseId, isPuppy: false);
        }

        private static List<Dog> Residents()
        {
            return new List<Dog>
            {
                new Dog("Biscuit", Breed.FrenchBulldog, Personality.Brave, HouseId, isPuppy: false),
                new Dog("Pepper", Breed.Beagle, Personality.Excited, HouseId, isPuppy: true),
            };
        }

        private static House HouseAt(int level)
        {
            return new House(HouseId, Quadrant.NorthWest, isVacant: false, level: level);
        }

        // --- helpers ---

        private static Sprite Expected(UiThemeId theme, UiElement element, float heightPx)
        {
            Assert.That(UiChromeKit.TryGet(theme, element, heightPx, out var kit), Is.True, theme + "/" + element);
            var sprite = ChromeKitSprites.Load(kit);
            Assert.That(sprite, Is.Not.Null, kit.ResourcePath + " does not load");
            return sprite;
        }

        private static Sprite ExpectedFrame(UiThemeId theme)
        {
            Assert.That(UiChromeKit.TryGetFrame(theme, UiElement.PortraitRing, out var kit), Is.True, theme.ToString());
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

        private static Image RingStep(GameObject fill)
        {
            var step = fill.transform.parent.Find(fill.name + ThemedRim.RingSuffix);
            return step != null ? step.GetComponent<Image>() : null;
        }

        // A live render framed by the art: the snapshot is still there and
        // visible, the frame art hangs around the box (the bands sit outside
        // the opening), and only the art draws the bands.
        private static void AssertFramedLiveRender(RawImage render, UiThemeId theme, string what)
        {
            Assert.That(render.texture, Is.Not.Null, what + ": the live render is still in the box");
            Assert.That(render.color.a, Is.EqualTo(1f).Within(Tolerance), what + ": the render shows through the frame");
            AssertDrawnFrom(render, ExpectedFrame(theme), what + " frame");

            UiChromeKit.TryGetFrame(theme, UiElement.PortraitRing, out var info);
            var art = KitChild(render).rectTransform;
            Assert.That(art.rect.width, Is.EqualTo(render.rectTransform.rect.width + info.MarginLeft + info.MarginRight)
                .Within(Tolerance), what + ": the opening is the box, the bands hang outside it");
            Assert.That(art.rect.height, Is.EqualTo(render.rectTransform.rect.height + info.MarginTop + info.MarginBottom)
                .Within(Tolerance), what);
            Assert.That(KitChild(render).type, Is.EqualTo(Image.Type.Sliced), what + ": 9-sliced to any box size");

            var band = CandyChromeUgui.OutlineInk(render.gameObject);
            Assert.That(band, Is.Not.Null, what + " keeps its band geometry");
            Assert.That(band.color.a, Is.EqualTo(0f), what + ": the bands are in the art, not painted under it");
            var step = RingStep(render.gameObject);
            Assert.That(step == null || step.color.a == 0f, Is.True, what + ": Collar & Tag's outer step is in the art too");
        }

        // --- dog profile ---

        [Test]
        public void TheDogProfile_DrawsItsThemesArt_WithLiveTextAndALiveFramedPortrait_InBothThemes()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var overlay = NewDogProfile();
                var dog = Bailey();
                overlay.Open(dog);

                AssertDrawnFrom(overlay.CardRect, Expected(theme, UiElement.Panel, 0f), theme + " card");
                AssertDrawnFrom(overlay.CloseButtonRect, Expected(theme, UiElement.CloseButton, CloseButtonSizePx), theme + " close");
                AssertDrawnFrom(overlay.BreedChip, Expected(theme, UiElement.Chip, DogChipHeightPx), theme + " breed chip");
                AssertDrawnFrom(overlay.AgeTile, Expected(theme, UiElement.StatTile, StatTileHeightPx), theme + " age tile");
                AssertDrawnFrom(overlay.PersonalityTile, Expected(theme, UiElement.StatTile, StatTileHeightPx),
                    theme + " personality tile");
                AssertDrawnFrom(overlay.HomeButtonRect, Expected(theme, UiElement.ButtonPositive, ButtonHeightPx), theme + " Home");
                AssertFramedLiveRender(overlay.PortraitImage, theme, theme + " portrait");
                Assert.That(overlay.PortraitRect.sizeDelta,
                    Is.EqualTo(new Vector2(DogProfileOverlay.PortraitSizePx, DogProfileOverlay.PortraitSizePx)),
                    theme + ": the portrait box keeps its size");

                var profile = DogProfile.For(dog);
                Assert.That(overlay.NameLabel.text, Is.EqualTo(profile.Name), theme + ": the name stays live text");
                Assert.That(overlay.BreedChipLabel.text, Is.EqualTo(profile.Breed), theme.ToString());
                Assert.That(overlay.AgeValueLabel.text, Is.EqualTo(profile.Age), theme.ToString());
                Assert.That(overlay.PersonalityValueLabel.text, Is.EqualTo(profile.Personality), theme.ToString());
                Assert.That(overlay.CloseButtonRect.Find("Glyph").GetComponent<Text>().text, Is.EqualTo(CloseGlyph),
                    theme + ": the ✕ stays live text over the art");
            }
        }

        [Test]
        public void WhenTheArtCannotLoad_TheDogProfileFallsBackToTheProceduralPaint()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);

            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var overlay = NewDogProfile();
                overlay.Open(Bailey());

                foreach (var image in new[]
                {
                    overlay.CardRect.GetComponent<Image>(), overlay.CloseButtonRect.GetComponent<Image>(), overlay.BreedChip,
                    overlay.AgeTile, overlay.PersonalityTile, overlay.HomeButtonRect.GetComponent<Image>(),
                })
                {
                    AssertNotDrawnFromKit(image, theme + " " + image.name);
                    Assert.That(image.color.a, Is.GreaterThan(0f), theme + " " + image.name + ": the procedural fill is drawn");
                }

                AssertNotDrawnFromKit(overlay.PortraitImage, theme + " portrait");
                var band = CandyChromeUgui.OutlineInk(overlay.PortraitImage.gameObject);
                Assert.That(band.color.a, Is.GreaterThan(0f), theme + ": the procedural frame is drawn");
                Assert.That(overlay.PortraitImage.texture, Is.Not.Null, theme + ": the live render is still shown");
            }
        }

        // --- house profile ---

        [Test]
        public void TheHouseProfile_DrawsItsThemesArt_WithLiveLevelPipsAndResidentRows_InBothThemes()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var overlay = NewHouseProfile(Rich);
                overlay.Open(HouseAt(SampleLevel), Residents());

                AssertDrawnFrom(overlay.CardRect, Expected(theme, UiElement.Panel, 0f), theme + " card");
                AssertDrawnFrom(overlay.CloseButtonRect, Expected(theme, UiElement.CloseButton, CloseButtonSizePx), theme + " close");
                AssertDrawnFrom(overlay.LevelBadge, Expected(theme, UiElement.Chip, DogChipHeightPx), theme + " level badge");
                AssertFramedLiveRender(overlay.ThumbnailImage, theme, theme + " thumbnail");
                Assert.That(overlay.LevelLabel.text, Is.EqualTo("Level " + SampleLevel), theme + ": the level stays live text");

                Assert.That(overlay.LevelPips.Count, Is.EqualTo(HouseProfileOverlay.LevelPipCount), theme.ToString());
                for (var i = 0; i < overlay.LevelPips.Count; i++)
                {
                    var element = i < SampleLevel ? UiElement.PipFilled : UiElement.PipEmpty;
                    AssertDrawnFrom(overlay.LevelPips[i], Expected(theme, element, HouseProfileOverlay.LevelPipDiameterPx),
                        theme + " pip " + i);
                }

                var dogs = Residents();
                Assert.That(overlay.Residents.Count, Is.EqualTo(dogs.Count), theme.ToString());
                for (var i = 0; i < dogs.Count; i++)
                {
                    var row = overlay.Residents[i];
                    var what = theme + " resident " + i;
                    AssertDrawnFrom(row.Rect, Expected(theme, UiElement.Row, ResidentRowHeightPx), what + " row");
                    AssertDrawnFrom(row.BreedChip, Expected(theme, UiElement.Chip, ResidentChipHeightPx), what + " chip");
                    AssertFramedLiveRender(row.Avatar, theme, what + " avatar");
                    Assert.That(row.NameLabel.text, Is.EqualTo(DogProfile.For(dogs[i]).Name), what + ": live name");
                    Assert.That(row.BreedChipLabel.text, Is.EqualTo(DogProfile.For(dogs[i]).Breed), what + ": live breed");
                    Assert.That(row.Button.interactable, Is.True, what + ": the row is still a link");
                }

                AssertDrawnFrom(overlay.UpgradeButtonRect, Expected(theme, UiElement.ButtonPrimary, ButtonHeightPx),
                    theme + " affordable Upgrade");
                Assert.That(overlay.UpgradeButton.interactable, Is.True, theme.ToString());
            }
        }

        [Test]
        public void ThePipArt_FollowsTheLiveLevel()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                for (var level = 1; level <= MaxLevel; level++)
                {
                    var overlay = NewHouseProfile(Rich);
                    overlay.Open(HouseAt(level), Residents());

                    for (var i = 0; i < overlay.LevelPips.Count; i++)
                    {
                        var element = i < level ? UiElement.PipFilled : UiElement.PipEmpty;
                        AssertDrawnFrom(overlay.LevelPips[i], Expected(theme, element, HouseProfileOverlay.LevelPipDiameterPx),
                            theme + " level " + level + " pip " + i);
                    }
                }
            }
        }

        [Test]
        public void Upgrade_ShowsTheDisabledArt_ExactlyWhenItCannotBeBought()
        {
            // Unchanged rule (#294/#469): Primary only when the step is affordable,
            // not at Max, and the house is eligible; otherwise Disabled.
            var cases = new[]
            {
                (level: SampleLevel, balance: Rich, eligible: true, enabled: true, what: "affordable and eligible"),
                (level: SampleLevel, balance: Broke, eligible: true, enabled: false, what: "unaffordable"),
                (level: SampleLevel, balance: Rich, eligible: false, enabled: false, what: "not the eligible house"),
                (level: MaxLevel, balance: Rich, eligible: true, enabled: false, what: "at Max level"),
            };

            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                foreach (var c in cases)
                {
                    var overlay = NewHouseProfile(c.balance, c.eligible);
                    overlay.Open(HouseAt(c.level), Residents());

                    var element = c.enabled ? UiElement.ButtonPrimary : UiElement.ButtonDisabled;
                    AssertDrawnFrom(overlay.UpgradeButtonRect, Expected(theme, element, ButtonHeightPx), theme + " " + c.what);
                    Assert.That(overlay.UpgradeButton.interactable, Is.EqualTo(c.enabled), theme + " " + c.what);
                    Assert.That(overlay.UpgradeButtonLabel.text, Is.EqualTo(HouseProfile.For(HouseAt(c.level)).UpgradeButtonText),
                        theme + " " + c.what + ": the label stays live text");
                }
            }
        }

        [Test]
        public void WhenTheArtCannotLoad_TheHouseProfileFallsBackToTheProceduralPaint()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);

            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var overlay = NewHouseProfile(Broke);
                overlay.Open(HouseAt(SampleLevel), Residents());

                var painted = new List<Image>
                {
                    overlay.CardRect.GetComponent<Image>(), overlay.CloseButtonRect.GetComponent<Image>(), overlay.LevelBadge,
                    overlay.UpgradeButtonRect.GetComponent<Image>(), overlay.Residents[0].Rect.GetComponent<Image>(),
                    overlay.Residents[0].BreedChip,
                };
                painted.AddRange(overlay.LevelPips);
                foreach (var image in painted)
                {
                    AssertNotDrawnFromKit(image, theme + " " + image.name);
                    Assert.That(image.color.a, Is.GreaterThan(0f), theme + " " + image.name + ": the procedural fill is drawn");
                }

                ThemeAssert.Role(overlay.LevelPips[0], UiElement.PipFilled, theme + " filled pip fallback");
                ThemeAssert.Role(overlay.LevelPips[SampleLevel], UiElement.PipEmpty, theme + " empty pip fallback");
                ThemeAssert.Role(overlay.UpgradeButtonRect.GetComponent<Image>(), UiElement.ButtonDisabled,
                    theme + " disabled Upgrade fallback");

                foreach (var render in new[] { overlay.ThumbnailImage, overlay.Residents[0].Avatar })
                {
                    AssertNotDrawnFromKit(render, theme + " " + render.name);
                    Assert.That(CandyChromeUgui.OutlineInk(render.gameObject).color.a, Is.GreaterThan(0f),
                        theme + " " + render.name + ": the procedural frame is drawn");
                }
            }
        }

        // --- a theme switch swaps the frame art live ---

        [Test]
        public void SwitchingTheme_SwapsTheFrameArtInPlace()
        {
            UiTheme.Set(UiThemeId.CollarAndTag);
            var overlay = NewDogProfile();
            overlay.Open(Bailey());
            AssertDrawnFrom(overlay.PortraitImage, ExpectedFrame(UiThemeId.CollarAndTag), "Collar & Tag frame");

            UiTheme.Set(UiThemeId.JellyToybox);

            AssertDrawnFrom(overlay.PortraitImage, ExpectedFrame(UiThemeId.JellyToybox), "Jelly Toybox frame after a switch");
        }

        // --- layout invariant (#966) ---

        // The art is paint only: in each theme, every rect and tap target on
        // both cards is the same whether the art loads or not. Not compared
        // across themes: label-sized text measures in that theme's font
        // (Nunito vs Baloo 2, #1079); the live-switch invariant is
        // ThemeSwitchingTests'.
        [Test]
        public void EveryProfileRectAndTapTarget_IsTheSame_WithOrWithoutTheArt_InEachTheme()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                ChromeKitSprites.ResetLoader();
                var withArt = ProfileRects();

                ChromeKitSprites.OverrideLoaderForTests(_ => null);
                AssertSameRects(withArt, ProfileRects(), theme + " procedural fallback");
            }
        }

        private List<(string, Rect, Vector2, bool)> ProfileRects()
        {
            var dog = NewDogProfile();
            dog.Open(Bailey());
            var house = NewHouseProfile(Rich);
            house.Open(HouseAt(SampleLevel), Residents());

            var rects = new List<RectTransform>
            {
                dog.CardRect, dog.CloseButtonRect, dog.PortraitRect, dog.BreedChip.rectTransform, dog.AgeTile.rectTransform,
                dog.PersonalityTile.rectTransform, dog.HomeButtonRect,
                house.CardRect, house.CloseButtonRect, house.ThumbnailRect, house.LevelBadge.rectTransform,
                house.UpgradeButtonRect,
            };
            foreach (var pip in house.LevelPips)
            {
                rects.Add(pip.rectTransform);
            }

            foreach (var row in house.Residents)
            {
                rects.Add(row.Rect);
                rects.Add(row.Avatar.rectTransform);
                rects.Add(row.BreedChip.rectTransform);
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
    }
}
