using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Doggiehood.Core.Ui;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Ui
{
    /// <summary>#957: the chrome sprite catalog. Every chrome element the
    /// approved vector kit (#842) draws resolves to a sprite and a 9-slice
    /// border in both themes, and the borders, artboards and tap rects are the
    /// ones <c>art-source/ui/README.md</c> wrote down for each export.</summary>
    public class UiChromeKitTests
    {
        private static readonly UiElement[] Buttons =
        {
            UiElement.ButtonPositive, UiElement.ButtonPrimary, UiElement.ButtonNeutral, UiElement.ButtonDisabled,
        };

        private static readonly float[] ButtonHeights = { 96f, 72f, 56f };

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        // "| `collar-and-tag/button-positive-96` | 54 | 54 | 54 | 62 | 332×116 | 320×96 at (6, 6) |"
        private static readonly Regex BorderRow = new Regex(
            @"^\| `(?<name>[a-z0-9/-]+)` \| (?<l>\d+) \| (?<t>\d+) \| (?<r>\d+) \| (?<b>\d+) \| (?<w>\d+)×(?<h>\d+) \| (?<tap>[^|]+)\|",
            RegexOptions.Multiline);

        private static Dictionary<string, Match> ReadmeBorders()
        {
            var text = File.ReadAllText(Path.Combine(RepoRoot(), "art-source", "ui", "README.md"));
            return BorderRow.Matches(text).Cast<Match>().ToDictionary(m => m.Groups["name"].Value);
        }

        [Test]
        public void EveryButtonRoleAndSize_ResolvesInBothThemes_ToThatSizesExport()
        {
            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var element in Buttons)
                {
                    foreach (var height in ButtonHeights)
                    {
                        Assert.That(UiChromeKit.TryGet(theme, element, height, out var sprite), Is.True,
                            theme + "/" + element + "@" + height);
                        Assert.That(sprite.TapHeight, Is.EqualTo((int)height), theme + "/" + element + "@" + height);
                        Assert.That(sprite.ResourcePath, Does.StartWith(
                            UiChromeKit.ResourceFolder + "/" + UiThemeRegistry.SaveKey(theme) + "/button-"));
                    }
                }
            }
        }

        [Test]
        public void ChipNameTagPanelAndContentCards_ResolveInBothThemes()
        {
            var pieces = new[]
            {
                (UiElement.Chip, "chip-56"), (UiElement.NameTag, "name-tag-56"), (UiElement.Panel, "panel"),
                (UiElement.Pane, "pane"), (UiElement.Row, "row"), (UiElement.StatTile, "stat-tile"),
            };

            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var (element, file) in pieces)
                {
                    Assert.That(UiChromeKit.TryGet(theme, element, 56f, out var sprite), Is.True, theme + "/" + element);
                    Assert.That(sprite.ResourcePath,
                        Is.EqualTo(UiChromeKit.ResourceFolder + "/" + UiThemeRegistry.SaveKey(theme) + "/" + file));
                }
            }
        }

        [Test]
        public void TheTwoThemes_ResolveToDifferentSprites_ForTheSameElement()
        {
            UiChromeKit.TryGet(UiThemeId.CollarAndTag, UiElement.ButtonPrimary, 96f, out var collar);
            UiChromeKit.TryGet(UiThemeId.JellyToybox, UiElement.ButtonPrimary, 96f, out var jelly);

            Assert.That(jelly.ResourcePath, Is.Not.EqualTo(collar.ResourcePath));
        }

        [Test]
        public void AButtonHeightBetweenExports_PicksTheNearestExport()
        {
            UiChromeKit.TryGet(UiThemeId.CollarAndTag, UiElement.ButtonPositive, 90f, out var near96);
            UiChromeKit.TryGet(UiThemeId.CollarAndTag, UiElement.ButtonPositive, 60f, out var near56);
            UiChromeKit.TryGet(UiThemeId.CollarAndTag, UiElement.ButtonPositive, 64f, out var tie);

            Assert.That(near96.TapHeight, Is.EqualTo(96));
            Assert.That(near56.TapHeight, Is.EqualTo(56));
            Assert.That(tie.TapHeight, Is.EqualTo(72), "a tie goes to the larger export");
        }

        [Test]
        public void TheHudPieces_ResolveInBothThemes_ToTheirHudExports()
        {
            var pieces = new[]
            {
                (UiElement.HudChip, "hud-chip"), (UiElement.Toast, "toast"),
                (UiElement.GearButton, "gear-button"), (UiElement.Coin, "coin-60"),
            };

            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var (element, file) in pieces)
                {
                    Assert.That(UiChromeKit.TryGet(theme, element, 88f, out var sprite), Is.True, theme + "/" + element);
                    Assert.That(sprite.ResourcePath, Is.EqualTo(
                        UiChromeKit.ResourceFolder + "/hud/" + UiThemeRegistry.SaveKey(theme) + "/" + file));
                }
            }
        }

        [Test]
        public void TheHudChipAndToast_StretchSideways_AtTheirFixedHeight()
        {
            foreach (var element in new[] { UiElement.HudChip, UiElement.Toast })
            {
                UiChromeKit.TryGet(UiThemeId.CollarAndTag, element, 88f, out var sprite);

                Assert.That(sprite.FixedHeight, Is.True, element.ToString());
                Assert.That(sprite.TapHeight, Is.EqualTo(88), element.ToString());
                Assert.That(sprite.ScaleFor(64f), Is.EqualTo(64f / 88f).Within(1e-5f),
                    element + ": the smaller next-quest pill scales the whole piece");
            }
        }

        [Test]
        public void TheGearButton_IsNotStretched_ItsArtboardHangsAroundIts88PxTapRect()
        {
            // README: "gear-button is a 100×105 artboard with its 88×88 tap rect at (6, 6)".
            foreach (var theme in UiThemeRegistry.All)
            {
                UiChromeKit.TryGet(theme, UiElement.GearButton, 88f, out var gear);

                Assert.That((gear.ArtboardWidth, gear.ArtboardHeight), Is.EqualTo((100, 105)), theme.ToString());
                Assert.That((gear.TapX, gear.TapY, gear.TapWidth, gear.TapHeight), Is.EqualTo((6, 6, 88, 88)), theme.ToString());
                Assert.That((gear.BorderLeft, gear.BorderTop, gear.BorderRight, gear.BorderBottom), Is.EqualTo((0, 0, 0, 0)));
                Assert.That(gear.FixedHeight, Is.True, "scaled as a whole, never stretched out of round");
            }
        }

        [Test]
        public void TheCoinToken_IsExactlyItsSize_WithNoMargin_AndStretchesToTheTokenRect()
        {
            // README: "coin-60, coin-56 and coin-40 are exactly their size, with no margin".
            foreach (var theme in UiThemeRegistry.All)
            {
                UiChromeKit.TryGet(theme, UiElement.Coin, 40f, out var coin);

                Assert.That((coin.ArtboardWidth, coin.ArtboardHeight), Is.EqualTo((60, 60)), theme.ToString());
                Assert.That((coin.TapX, coin.TapY, coin.TapWidth, coin.TapHeight), Is.EqualTo((0, 0, 60, 60)), theme.ToString());
                Assert.That((coin.BorderLeft, coin.BorderTop, coin.BorderRight, coin.BorderBottom), Is.EqualTo((0, 0, 0, 0)));
                Assert.That(coin.HasMargin, Is.False, "its rim is inside the art");
            }
        }

        [Test]
        public void ElementsTheKitDoesNotDraw_HaveNoSprite_SoTheyKeepTheirProceduralPaint()
        {
            // #963: the Settings tabs and toggle knob are kit art now
            // (UiChromeKitSettingsTests); the generic emblem and the speech
            // bubble's UGUI element still keep their procedural paint.
            foreach (var element in new[] { UiElement.Emblem, UiElement.SpeechBubble })
            {
                Assert.That(UiChromeKit.TryGet(UiThemeId.CollarAndTag, element, 56f, out _), Is.False, element.ToString());
            }
        }

        [Test]
        public void TheScrimIsOneSharedSprite_NotThemed()
        {
            Assert.That(UiChromeKit.Scrim.ResourcePath, Is.EqualTo(UiChromeKit.ResourceFolder + "/shared/scrim"));
            Assert.That(UiChromeKit.ScrimAlpha, Is.EqualTo(0.46f));
            Assert.That(UiChromeKit.ScrimHex, Is.EqualTo("#2E2A26"));
        }

        [Test]
        public void OnlyCollarAndTag_HasACollarStud()
        {
            Assert.That(UiChromeKit.TryGetCollarStud(UiThemeId.CollarAndTag, out var stud), Is.True);
            Assert.That(stud.ResourcePath, Is.EqualTo(UiChromeKit.ResourceFolder + "/collar-and-tag/collar-stud"));
            Assert.That(UiChromeKit.TryGetCollarStud(UiThemeId.JellyToybox, out _), Is.False);
        }

        [Test]
        public void EveryCatalogSprite_HasTheBorderArtboardAndTapRectTheReadmeGives()
        {
            var readme = ReadmeBorders();
            Assert.That(UiChromeKit.All.Count, Is.GreaterThan(0));

            // The collar stud, gear button and coin are not stretched, so the
            // README gives their sizes in prose (checked above), not the table.
            // #959: so are the world markers (UiChromeKitMarkerTests), and
            // #960: the coach's paw badge and gesture arrow (UiChromeKitOnboardingTests).
            // #961: the close button and round portrait rings (UiChromeKitPopupTests).
            // #962: the level pips (UiChromeKitProfileTests). The square
            // portrait frame is 9-sliced, so it has a row; its tap rect is the
            // hollow "opening".
            // #963: the Settings toggle knob (UiChromeKitSettingsTests).
            var notStretched = new[]
            {
                "/collar-stud", "/gear-button", "/coin-60", "/speech-bubble", "/lock-gold", "/lock-grey",
                "/paw-badge", "/gesture-arrow", "/close-button", "/portrait-ring-176", "/portrait-ring-72",
                "/pip-filled", "/pip-empty", "/toggle-knob",
            };
            foreach (var sprite in UiChromeKit.All.Where(s => !notStretched.Any(s.ResourcePath.EndsWith)))
            {
                var name = sprite.ResourcePath.Substring(UiChromeKit.ResourceFolder.Length + 1);
                Assert.That(readme.ContainsKey(name), Is.True, name + " has no row in art-source/ui/README.md");
                var row = readme[name];
                Assert.That(sprite.BorderLeft, Is.EqualTo(int.Parse(row.Groups["l"].Value)), name + " left");
                Assert.That(sprite.BorderTop, Is.EqualTo(int.Parse(row.Groups["t"].Value)), name + " top");
                Assert.That(sprite.BorderRight, Is.EqualTo(int.Parse(row.Groups["r"].Value)), name + " right");
                Assert.That(sprite.BorderBottom, Is.EqualTo(int.Parse(row.Groups["b"].Value)), name + " bottom");
                Assert.That(sprite.ArtboardWidth, Is.EqualTo(int.Parse(row.Groups["w"].Value)), name + " artboard width");
                Assert.That(sprite.ArtboardHeight, Is.EqualTo(int.Parse(row.Groups["h"].Value)), name + " artboard height");

                var tap = Regex.Match(row.Groups["tap"].Value, @"(\d+)×(\d+)(?: opening)? at \((\d+), (\d+)\)");
                if (tap.Success)
                {
                    Assert.That(sprite.TapWidth, Is.EqualTo(int.Parse(tap.Groups[1].Value)), name + " tap width");
                    Assert.That(sprite.TapHeight, Is.EqualTo(int.Parse(tap.Groups[2].Value)), name + " tap height");
                    Assert.That(sprite.TapX, Is.EqualTo(int.Parse(tap.Groups[3].Value)), name + " tap x");
                    Assert.That(sprite.TapY, Is.EqualTo(int.Parse(tap.Groups[4].Value)), name + " tap y");
                }
                else
                {
                    // The scrim has no tap rect: it is the whole artboard.
                    Assert.That((sprite.TapX, sprite.TapY, sprite.TapWidth, sprite.TapHeight),
                        Is.EqualTo((0, 0, sprite.ArtboardWidth, sprite.ArtboardHeight)), name);
                }
            }
        }

        [Test]
        public void Margins_AreTheArtboardAroundTheTapRect()
        {
            UiChromeKit.TryGet(UiThemeId.JellyToybox, UiElement.ButtonPositive, 96f, out var button);

            Assert.That(button.MarginLeft, Is.EqualTo(6));
            Assert.That(button.MarginTop, Is.EqualTo(6));
            Assert.That(button.MarginRight, Is.EqualTo(6));
            Assert.That(button.MarginBottom, Is.EqualTo(14), "the shadow hangs below the tap rect");
        }

        [Test]
        public void FixedHeightPieces_ScaleWithTheElementHeight_StretchPiecesDoNot()
        {
            UiChromeKit.TryGet(UiThemeId.CollarAndTag, UiElement.NameTag, 48f, out var tag);
            UiChromeKit.TryGet(UiThemeId.CollarAndTag, UiElement.Panel, 80f, out var panel);

            Assert.That(tag.ScaleFor(48f), Is.EqualTo(48f / 56f).Within(1e-5f));
            Assert.That(tag.ScaleFor(56f), Is.EqualTo(1f));
            Assert.That(panel.ScaleFor(80f), Is.EqualTo(1f), "a panel stretches both ways at its own size");
        }

        [Test]
        public void AssetPath_IsUnderAResourcesFolder_AtTheResourcePath()
        {
            UiChromeKit.TryGet(UiThemeId.CollarAndTag, UiElement.Chip, 56f, out var chip);

            Assert.That(UiChromeKit.AssetPath(chip),
                Is.EqualTo("Assets/Art/UI/Chrome/Resources/UiChrome/collar-and-tag/chip-56.png"));
        }
    }
}
