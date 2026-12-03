using System;
using System.Linq;
using Doggiehood.Core.Ui;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Ui
{
    /// <summary>#966: the two switchable UI themes, their registry and the
    /// invariants the spec states about them.</summary>
    public class UiThemeRegistryTests
    {
        [Test]
        public void Registry_ListsExactlyCollarAndTagAndJellyToybox()
        {
            Assert.That(UiThemeRegistry.All, Is.EquivalentTo(new[] { UiThemeId.CollarAndTag, UiThemeId.JellyToybox }));
            Assert.That(UiThemeRegistry.All.Select(UiThemeRegistry.DisplayName),
                Is.EqualTo(new[] { "Collar & Tag", "Jelly Toybox" }));
        }

        [Test]
        public void Default_IsCollarAndTag()
        {
            Assert.That(UiThemeRegistry.Default, Is.EqualTo(UiThemeId.CollarAndTag));
        }

        [Test]
        public void SaveKeys_RoundTripEveryTheme_AndUnknownKeysAreRejected()
        {
            foreach (var id in UiThemeRegistry.All)
            {
                Assert.That(UiThemeRegistry.TryParseSaveKey(UiThemeRegistry.SaveKey(id), out var parsed), Is.True);
                Assert.That(parsed, Is.EqualTo(id));
            }

            Assert.That(UiThemeRegistry.TryParseSaveKey("candy-cottage", out _), Is.False,
                "Candy Cottage is retired as a player-facing look");
            Assert.That(UiThemeRegistry.TryParseSaveKey(string.Empty, out _), Is.False);
            Assert.That(UiThemeRegistry.TryParseSaveKey(null, out _), Is.False);
        }

        // Invariant — Every themed element has a definition in every theme.
        [Test]
        public void EveryThemedElement_ResolvesInEveryTheme()
        {
            foreach (var id in UiThemeRegistry.All)
            {
                var theme = UiThemes.For(id);
                foreach (UiElement element in Enum.GetValues(typeof(UiElement)))
                {
                    Assert.That(theme.TryGetStyle(element, out _), Is.True,
                        id + " has no definition for " + element);
                }
            }
        }

        [Test]
        public void EveryTheme_DefinesEveryTextRole_WithABundledFont()
        {
            foreach (var id in UiThemeRegistry.All)
            {
                var theme = UiThemes.For(id);
                foreach (UiTextRole role in Enum.GetValues(typeof(UiTextRole)))
                {
                    Assert.That(theme.TryGetText(role, out var text), Is.True, id + " has no text role " + role);
                    Assert.That(text.FontResource, Is.Not.Empty, id + " " + role);
                    Assert.That(UiFontResources.All, Does.Contain(text.FontResource),
                        id + " " + role + " names a font that is not in the bundled set");
                }
            }
        }

        // Invariant — A theme changes how a screen is painted, never how it is laid out.
        [Test]
        public void ElementStyle_CarriesPaintOnly_NoLayoutFields()
        {
            var expected = new[]
            {
                "Shape", "FillTop", "FillBottom", "RimColor", "RimWidthPx", "ShadowColor", "ShadowAlpha",
                "ShadowOffsetPx", "TextColor", "HasHighlight", "HasPaw", "Decoration", "IsGradient",
            };
            var actual = typeof(UiElementStyle).GetProperties().Select(p => p.Name).OrderBy(n => n).ToArray();
            Assert.That(actual, Is.EqualTo(expected.OrderBy(n => n).ToArray()),
                "a theme's element style is paint; a size, margin or anchor belongs on the screen, not the theme");
        }

        [Test]
        public void CollarAndTag_Buttons_AreBones_AndJellyButtons_ArePills()
        {
            foreach (var element in new[] { UiElement.ButtonPositive, UiElement.ButtonPrimary, UiElement.ButtonNeutral, UiElement.ButtonDisabled })
            {
                UiThemes.For(UiThemeId.CollarAndTag).TryGetStyle(element, out var collar);
                UiThemes.For(UiThemeId.JellyToybox).TryGetStyle(element, out var jelly);
                Assert.That(collar.Shape, Is.EqualTo(UiShape.Bone), element.ToString());
                Assert.That(jelly.Shape, Is.EqualTo(UiShape.Pill), element.ToString());
            }
        }

        [Test]
        public void CollarAndTag_RoleColours_MatchTheApprovedDesign()
        {
            var theme = UiThemes.For(UiThemeId.CollarAndTag);
            theme.TryGetStyle(UiElement.ButtonPositive, out var positive);
            theme.TryGetStyle(UiElement.ButtonPrimary, out var primary);
            theme.TryGetStyle(UiElement.ButtonNeutral, out var neutral);
            theme.TryGetStyle(UiElement.ButtonDisabled, out var disabled);
            theme.TryGetStyle(UiElement.Panel, out var panel);
            Assert.That(positive.FillTop.ToHex(), Is.EqualTo("#78AE34"));
            Assert.That(primary.FillTop.ToHex(), Is.EqualTo("#D64545"));
            Assert.That(neutral.FillTop.ToHex(), Is.EqualTo("#EFE0C2"));
            Assert.That(disabled.FillTop.ToHex(), Is.EqualTo("#DCD6CB"));
            Assert.That(panel.FillTop.ToHex(), Is.EqualTo("#FFF6E5"));
            Assert.That(panel.RimWidthPx, Is.EqualTo(0f), "Collar & Tag panels have no outline band");
            Assert.That(panel.Decoration, Is.EqualTo(UiDecoration.CollarBandWithStuds));
        }

        [Test]
        public void JellyToybox_Gradients_MatchTheApprovedDesign()
        {
            var theme = UiThemes.For(UiThemeId.JellyToybox);
            theme.TryGetStyle(UiElement.ButtonPositive, out var positive);
            theme.TryGetStyle(UiElement.ButtonPrimary, out var primary);
            theme.TryGetStyle(UiElement.ButtonNeutral, out var neutral);
            theme.TryGetStyle(UiElement.Panel, out var panel);
            theme.TryGetStyle(UiElement.NameTag, out var tag);
            Assert.That(positive.FillTop.ToHex(), Is.EqualTo("#A2EE62"));
            Assert.That(positive.FillBottom.ToHex(), Is.EqualTo("#3FAD27"));
            Assert.That(primary.FillTop.ToHex(), Is.EqualTo("#FFC861"));
            Assert.That(primary.FillBottom.ToHex(), Is.EqualTo("#FF7A1A"));
            Assert.That(neutral.FillTop.ToHex(), Is.EqualTo("#F6F8FC"));
            Assert.That(neutral.FillBottom.ToHex(), Is.EqualTo("#BCC8DB"));
            Assert.That(panel.FillTop.ToHex(), Is.EqualTo("#6CCBFF"));
            Assert.That(panel.FillBottom.ToHex(), Is.EqualTo("#2F87E6"));
            Assert.That(tag.FillTop.ToHex(), Is.EqualTo("#FF8CD9"));
            Assert.That(tag.FillBottom.ToHex(), Is.EqualTo("#D63AA8"));
            Assert.That(primary.RimColor.ToHex(), Is.EqualTo("#FFFFFF"), "a white rim on every jelly button");
            Assert.That(primary.HasHighlight, Is.True);
        }

        // Invariant — one dialog palette (#1025): every dialog-like surface takes
        // its fill, rim and text colours from the active theme's panel style.
        [Test]
        public void EveryDialogLikeSurface_SharesThePanelsColours_InEveryTheme()
        {
            foreach (var id in UiThemeRegistry.All)
            {
                var theme = UiThemes.For(id);
                theme.TryGetStyle(UiElement.Panel, out var panel);
                foreach (var element in new[] { UiElement.CoachCard, UiElement.Toast })
                {
                    theme.TryGetStyle(element, out var style);
                    var what = id + " " + element;
                    Assert.That(style.FillTop.ToHex(), Is.EqualTo(panel.FillTop.ToHex()), what + " fill top");
                    Assert.That(style.FillBottom.ToHex(), Is.EqualTo(panel.FillBottom.ToHex()), what + " fill bottom");
                    Assert.That(style.TextColor.ToHex(), Is.EqualTo(panel.TextColor.ToHex()), what + " text");
                    Assert.That(style.RimColor.ToHex(), Is.EqualTo(panel.RimColor.ToHex()), what + " rim colour");
                    Assert.That(style.RimWidthPx, Is.EqualTo(panel.RimWidthPx).Within(FloatTolerance), what + " rim width");
                    Assert.That(style.ShadowColor.ToHex(), Is.EqualTo(panel.ShadowColor.ToHex()), what + " shadow colour");
                    Assert.That(style.ShadowAlpha, Is.EqualTo(panel.ShadowAlpha).Within(FloatTolerance), what + " shadow alpha");
                    Assert.That(style.HasHighlight, Is.EqualTo(panel.HasHighlight), what + " highlight");
                }
            }
        }

        // #1025: the toast takes the panel's colours, not its shape — it stays a
        // pill with the small shadow offset and no Collar & Tag collar band.
        [Test]
        public void Toast_StaysASmallShadowPill_WithNoCollarBand_InEveryTheme()
        {
            foreach (var id in UiThemeRegistry.All)
            {
                var theme = UiThemes.For(id);
                theme.TryGetStyle(UiElement.Toast, out var toast);
                theme.TryGetStyle(UiElement.HudChip, out var hudChip);
                Assert.That(toast.Shape, Is.EqualTo(UiShape.Pill), id + " toast shape");
                Assert.That(toast.ShadowOffsetPx, Is.EqualTo(hudChip.ShadowOffsetPx).Within(FloatTolerance),
                    id + " toast keeps the small HUD shadow offset");
                Assert.That(toast.Decoration, Is.EqualTo(UiDecoration.None), id + " toast has no collar band");
                Assert.That(toast.HasPaw, Is.False, id + " toast has no paw");
            }
        }

        private const float FloatTolerance = 0.0001f;

        [Test]
        public void Fonts_FollowTheApprovedDesign()
        {
            UiThemes.For(UiThemeId.CollarAndTag).TryGetText(UiTextRole.Heading, out var collarHeading);
            UiThemes.For(UiThemeId.CollarAndTag).TryGetText(UiTextRole.Button, out var collarButton);
            UiThemes.For(UiThemeId.CollarAndTag).TryGetText(UiTextRole.Body, out var collarBody);
            UiThemes.For(UiThemeId.JellyToybox).TryGetText(UiTextRole.Body, out var jellyBody);
            UiThemes.For(UiThemeId.JellyToybox).TryGetText(UiTextRole.Heading, out var jellyHeading);
            Assert.That(collarHeading.FontResource, Is.EqualTo(UiFontResources.LilitaOne));
            Assert.That(collarButton.FontResource, Is.EqualTo(UiFontResources.LilitaOne));
            Assert.That(collarBody.FontResource, Is.EqualTo(UiFontResources.NunitoRegular));
            Assert.That(jellyBody.FontResource, Is.EqualTo(UiFontResources.Baloo2ExtraBold));
            Assert.That(jellyHeading.FontResource, Is.EqualTo(UiFontResources.Baloo2ExtraBold));
            Assert.That(collarHeading.Color.ToHex(), Is.EqualTo("#D64545"), "collar-red headings");
            Assert.That(collarBody.Color.ToHex(), Is.EqualTo("#22313F"), "navy body text");
        }
    }
}
