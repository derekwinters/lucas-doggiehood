using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Onboarding;
using Doggiehood.Core.Quests;
using Doggiehood.Core.Ui;
using Doggiehood.Core.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #960: the conversation panel and the onboarding coach draw the active
    /// theme's approved #845 art through the #957 kit path, and fall back to the
    /// theme's procedural paint (#966) when a sprite cannot load. The coach bar
    /// is 9-sliced so it still grows to fit its message, the paw badge carries
    /// its paw in the art, the phase-title tab is the kit's name tag, and the
    /// gesture arrow is the one shared #845 arrow. Paint only: every rect is the
    /// same in both themes, and the dialogue, names, labels and the coach
    /// message stay live text.
    /// </summary>
    public class CoachAndConversationArtTests
    {
        private const float ScreenWidthPx = 1920f;
        private const float ScreenHeightPx = 1200f;
        private const float ReferenceScale = 1f;
        private const float DoubleScale = 2f;
        private const float ShortMessagePx = 300f;
        private const float MidMessagePx = 1100f;
        private const float LongMessagePx = 2400f;
        private const float TabLabelWidthPx = 180f;
        private const int CollarStudCount = 5;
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

        private static Sprite Load(UiKitSprite kit)
        {
            var sprite = ChromeKitSprites.Load(kit);
            Assert.That(sprite, Is.Not.Null, kit.ResourcePath + " does not load");
            return sprite;
        }

        private static UiKitSprite Kit(UiThemeId theme, UiElement element, float heightPx)
        {
            Assert.That(UiChromeKit.TryGet(theme, element, heightPx, out var kit), Is.True, theme + "/" + element);
            return kit;
        }

        private static Rect CoachRect(float messagePx)
        {
            return OnboardingOverlay.ComputeCoachRect(ScreenWidthPx, ScreenHeightPx,
                OnboardingOverlay.DesiredContentWidthPx(messagePx));
        }

        // --- Coach bar ---

        [Test]
        public void TheCoachBar_DrawsItsThemesSprite_NineSliced_InBothThemes()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var coach = CoachRect(ShortMessagePx);

                Assert.That(OnboardingOverlay.TryCoachBarArt(coach, ReferenceScale, out var draw), Is.True, theme.ToString());
                Assert.That(draw.Texture, Is.SameAs(Load(Kit(theme, UiElement.CoachCard, coach.height)).texture), theme.ToString());
                Assert.That(draw.Patches.Count, Is.EqualTo(9), theme + ": stretched both ways as nine slices");
                Assert.That(draw.Artboard.yMax, Is.GreaterThan(coach.yMax), theme + ": the shadow hangs below the bar");
            }
        }

        [Test]
        public void TheCoachBarArt_StillGrowsToFit_BetweenCoachWidthPxAndCoachMaxWidthPx()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var rim = UiTheme.Style(UiElement.CoachCard).RimWidthPx;

                foreach (var messagePx in new[] { ShortMessagePx, MidMessagePx, LongMessagePx })
                {
                    var coach = CoachRect(messagePx);
                    Assert.That(coach.width, Is.InRange(OnboardingOverlay.CoachWidthPx, OnboardingOverlay.CoachMaxWidthPx));

                    Assert.That(OnboardingOverlay.TryCoachBarArt(coach, ReferenceScale, out var draw), Is.True);
                    Assert.That(draw.Tap.width, Is.EqualTo(coach.width - rim * 2f).Within(Tolerance),
                        theme + ": the art's own rect spans the whole grown bar, inside the theme's rim");
                    Assert.That(draw.Tap.height, Is.EqualTo(coach.height - rim * 2f).Within(Tolerance),
                        theme + ": and grows taller with the tab and a wrapped message");
                    Assert.That(draw.Tap.xMin, Is.GreaterThanOrEqualTo(coach.xMin - Tolerance), theme.ToString());
                    Assert.That(draw.Tap.xMax, Is.LessThanOrEqualTo(coach.xMax + Tolerance), theme.ToString());
                }
            }
        }

        [Test]
        public void TheCoachBarArt_ScalesItsCornersWithTheScreen()
        {
            UiTheme.Set(UiThemeId.CollarAndTag);
            var coach = OnboardingOverlay.ComputeCoachRect(ScreenWidthPx * DoubleScale, ScreenHeightPx * DoubleScale,
                OnboardingOverlay.DesiredContentWidthPx(ShortMessagePx));

            Assert.That(OnboardingOverlay.TryCoachBarArt(coach, DoubleScale, out var draw), Is.True);

            var kit = Kit(UiThemeId.CollarAndTag, UiElement.CoachCard, coach.height);
            Assert.That(draw.Patches[0].Dest.Width, Is.EqualTo(kit.BorderLeft * DoubleScale).Within(Tolerance),
                "the 44 px corners are reference px, so they double on a screen twice the size");
        }

        [Test]
        public void TheCollarAndTagCoachBar_PlacesItsFiveStuds_JellyToyboxHasNone()
        {
            UiTheme.Set(UiThemeId.CollarAndTag);
            OnboardingOverlay.TryCoachBarArt(CoachRect(ShortMessagePx), ReferenceScale, out var collar);
            var studs = ThemedGui.CollarStudRects(collar, UiElement.CoachCard);
            Assert.That(studs.Count, Is.EqualTo(CollarStudCount), "studs are left out of the PNG and placed on the band");
            foreach (var stud in studs)
            {
                Assert.That(collar.Tap.Contains(stud.center), Is.True, "every stud sits on the bar");
            }

            UiTheme.Set(UiThemeId.JellyToybox);
            OnboardingOverlay.TryCoachBarArt(CoachRect(ShortMessagePx), ReferenceScale, out var jelly);
            Assert.That(ThemedGui.CollarStudRects(jelly, UiElement.CoachCard), Is.Empty, "Jelly Toybox has no collar");
        }

        [Test]
        public void WhenTheCoachBarSpriteIsMissing_TheBarFallsBackToTheProceduralPaint()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);

            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var coach = CoachRect(LongMessagePx);
                Assert.That(OnboardingOverlay.TryCoachBarArt(coach, ReferenceScale, out _), Is.False, theme.ToString());
                Assert.That(coach.width, Is.EqualTo(OnboardingOverlay.CoachMaxWidthPx).Within(Tolerance),
                    "the fallback bar keeps the grow-to-fit width");
            }
        }

        // --- Paw badge ---

        [Test]
        public void ThePawBadge_DrawsItsThemesSprite_Whole_WithThePawBakedIn()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var badge = OnboardingOverlay.ComputePawRect(CoachRect(ShortMessagePx), ReferenceScale);

                Assert.That(OnboardingOverlay.TryPawBadgeArt(badge, out var draw), Is.True, theme.ToString());
                Assert.That(draw.Texture, Is.SameAs(Load(UiChromeKit.PawBadge(theme)).texture), theme.ToString());
                Assert.That(draw.Patches.Count, Is.EqualTo(1), "drawn whole, never 9-sliced");
                Assert.That(draw.Tap.x, Is.EqualTo(badge.x).Within(Tolerance), theme + ": the disc fills the badge rect");
                Assert.That(draw.Tap.y, Is.EqualTo(badge.y).Within(Tolerance), theme.ToString());
                Assert.That(draw.Tap.width, Is.EqualTo(OnboardingOverlay.PawDiameterPx).Within(Tolerance), theme.ToString());
                Assert.That(draw.Artboard.yMax, Is.GreaterThan(badge.yMax), theme + ": its shadow hangs below");
            }
        }

        [Test]
        public void WhenThePawBadgeSpriteIsMissing_TheBadgeFallsBackToTheProceduralEmblemAndPaw()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);

            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var badge = OnboardingOverlay.ComputePawRect(CoachRect(ShortMessagePx), ReferenceScale);
                Assert.That(OnboardingOverlay.TryPawBadgeArt(badge, out _), Is.False, theme.ToString());
            }
        }

        // --- Phase-title tab ---

        [Test]
        public void ThePhaseTitleTab_DrawsTheKitNameTag_InBothThemes_AndFallsBack()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var tab = OnboardingOverlay.ComputePhaseTitleRect(CoachRect(ShortMessagePx), TabLabelWidthPx, ReferenceScale);

                Assert.That(ThemedGui.TryKit(tab, UiElement.NameTag, out var draw), Is.True, theme.ToString());
                Assert.That(draw.Texture, Is.SameAs(Load(Kit(theme, UiElement.NameTag, tab.height)).texture), theme.ToString());
            }

            ChromeKitSprites.OverrideLoaderForTests(_ => null);
            var fallback = OnboardingOverlay.ComputePhaseTitleRect(CoachRect(ShortMessagePx), TabLabelWidthPx, ReferenceScale);
            Assert.That(ThemedGui.TryKit(fallback, UiElement.NameTag, out _), Is.False);
        }

        // --- Gesture arrow ---

        [Test]
        public void TheGestureArrow_DrawsTheShared845Arrow_InBothThemes_AtTheWireframeSize()
        {
            var center = OnboardingOverlay.ComputePanArrowCenter(ScreenWidthPx, ScreenHeightPx, GestureBeat.LeftToRight, 0f);
            var sprites = new List<Texture2D>();

            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                Assert.That(OnboardingOverlay.TryGestureArrowArt(center, ReferenceScale, out var draw), Is.True, theme.ToString());
                Assert.That(draw.Texture, Is.SameAs(Load(UiChromeKit.GestureArrow).texture), theme.ToString());
                Assert.That(draw.Patches.Count, Is.EqualTo(1), "drawn whole and rotated, never sliced");

                var rect = OnboardingOverlay.ComputeArrowRect(center, ReferenceScale);
                Assert.That(draw.Tap.x, Is.EqualTo(rect.x).Within(Tolerance), theme + ": the art's arrow is the wireframe arrow");
                Assert.That(draw.Tap.y, Is.EqualTo(rect.y).Within(Tolerance), theme.ToString());
                Assert.That(draw.Tap.width, Is.EqualTo(rect.width).Within(Tolerance), theme.ToString());
                Assert.That(draw.Tap.height, Is.EqualTo(rect.height).Within(Tolerance), theme.ToString());
                Assert.That(rect.width, Is.EqualTo(OnboardingOverlay.ArrowLengthPx).Within(Tolerance));
                Assert.That(rect.height, Is.EqualTo(OnboardingOverlay.ArrowHeadSizePx).Within(Tolerance));
                Assert.That(rect.center.x, Is.EqualTo(center.x).Within(Tolerance), "centred where the beat puts it");
                Assert.That(rect.center.y, Is.EqualTo(center.y).Within(Tolerance));
                Assert.That(draw.Artboard.width, Is.GreaterThan(rect.width), "the ink outline hangs just outside");
                sprites.Add(draw.Texture);
            }

            Assert.That(sprites[1], Is.SameAs(sprites[0]), "one arrow for both themes");
        }

        [Test]
        public void WhenTheArrowSpriteIsMissing_NoArrowIsDrawn()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);
            var center = new Vector2(ScreenWidthPx / 2f, OnboardingOverlay.GestureCenterYPx);

            Assert.That(OnboardingOverlay.TryGestureArrowArt(center, ReferenceScale, out _), Is.False);
        }

        // --- Conversation panel ---

        [Test]
        public void TheConversationPanel_DrawsItsThemesKitArt_ForPanelNameTagAndButtons_WithLiveText()
        {
            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var (presenter, state) = NewPresenter();
                var dog = state.Dogs.First();
                state.Quests.GiveQuestTo(dog, QuestType.LostItem, new System.Random(1));
                Assert.That(presenter.TryOpen(dog), Is.True);

                var card = presenter.PanelRect.GetComponent<Image>();
                Assert.That(KitSprite(card), Is.SameAs(Load(Kit(theme, UiElement.Panel, 0f))), theme + ": the panel shell");
                var tag = presenter.NameTagLabel.transform.parent.GetComponent<Image>();
                Assert.That(KitSprite(tag), Is.SameAs(Load(Kit(theme, UiElement.NameTag, tag.rectTransform.rect.height))),
                    theme + ": the name tag");
                Assert.That(KitSprite(presenter.DeclinePill.Image),
                    Is.SameAs(Load(Kit(theme, UiElement.ButtonNeutral, ConversationPresenter.ButtonHeightPx))),
                    theme + ": Not now is the Neutral button");
                var accept = presenter.AcceptPills[0];
                Assert.That(KitSprite(accept.Image),
                    Is.SameAs(Load(Kit(theme, accept.Themed.Element, ConversationPresenter.ButtonHeightPx))),
                    theme + ": the accept pill is its role's button");

                Assert.That(presenter.NameTagLabel.text, Is.EqualTo(dog.Name), "the dog's name stays live text");
                Assert.That(presenter.BodyLabel.text, Is.Not.Empty, "the dialogue stays live text");
                Assert.That(accept.Label.text, Is.EqualTo(presenter.AcceptLabel), "the choice label stays live text");
                Assert.That(accept.Button.interactable, Is.True, "the choice is still a live button");

                presenter.Close();
            }
        }

        [Test]
        public void WhenTheConversationSpritesAreMissing_ThePanelFallsBackToTheProceduralPaint()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);

            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var (presenter, state) = NewPresenter();
                var dog = state.Dogs.First();
                state.Quests.GiveQuestTo(dog, QuestType.LostItem, new System.Random(1));
                presenter.TryOpen(dog);

                var card = presenter.PanelRect.GetComponent<Image>();
                Assert.That(KitSprite(card), Is.Null, theme + ": no kit art");
                Assert.That(card.color.a, Is.EqualTo(1f), theme + ": the procedural panel paints instead");
                Assert.That(KitSprite(presenter.DeclinePill.Image), Is.Null, theme.ToString());
                Assert.That(presenter.DeclinePill.Image.color.a, Is.EqualTo(1f), theme + ": the procedural button paints instead");

                presenter.Close();
            }
        }

        // --- Layout invariant (#966) ---

        [Test]
        public void BothOverlaysRects_AreTheSameInBothThemes()
        {
            var coachRects = new List<(Rect coach, Rect wrapped, Rect tab, Rect paw, Rect arrow)>();
            // The panel's frame (not the label-sized pills, whose widths follow
            // the live text, as ThemeSwitchingTests notes), repainted in place.
            var panelRects = new List<(Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, float width, Vector2 position)>();
            var center = new Vector2(ScreenWidthPx / 2f, OnboardingOverlay.GestureCenterYPx);
            var (presenter, _) = NewPresenter();

            foreach (var theme in Themes)
            {
                UiTheme.Set(theme);
                var coach = CoachRect(ShortMessagePx);
                coachRects.Add((
                    coach,
                    CoachRect(LongMessagePx),
                    OnboardingOverlay.ComputePhaseTitleRect(coach, TabLabelWidthPx, ReferenceScale),
                    OnboardingOverlay.ComputePawRect(coach, ReferenceScale),
                    OnboardingOverlay.ComputeArrowRect(center, ReferenceScale)));

                var panel = presenter.PanelRect;
                panelRects.Add((panel.anchorMin, panel.anchorMax, panel.pivot, panel.sizeDelta.x, panel.anchoredPosition));
            }

            Assert.That(coachRects[1], Is.EqualTo(coachRects[0]), "a theme changes the coach's paint, never its layout");
            Assert.That(panelRects[1], Is.EqualTo(panelRects[0]), "a theme changes the panel's paint, never its layout");
        }

        private static Sprite KitSprite(Image image)
        {
            var child = image.transform.Find(ThemedElement.KitSpriteName);
            if (child == null || !child.gameObject.activeSelf)
            {
                return null;
            }

            return child.GetComponent<Image>().sprite;
        }

        private (ConversationPresenter presenter, GameState state) NewPresenter()
        {
            var canvas = new GameObject("ui-canvas", typeof(Canvas));
            canvas.AddComponent<UiCanvas>().Configure();
            hosts.Add(canvas);

            var state = GameState.CreateNew();
            var host = new GameObject("conversation-presenter");
            host.transform.SetParent(canvas.transform, false);
            var presenter = host.AddComponent<ConversationPresenter>();
            presenter.State = state;
            presenter.Init();
            return (presenter, state);
        }
    }
}
