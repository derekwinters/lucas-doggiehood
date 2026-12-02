using System.Linq;
using Doggiehood.Core.Ui;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Ui
{
    /// <summary>#957: the engine-free 9-slice the IMGUI chrome path draws a kit
    /// sprite with (UGUI slices natively). The element's rect is the tap rect;
    /// the sprite's artboard hangs around it (rim, shadow), and the corners keep
    /// their size while the middle stretches.</summary>
    public class UiNineSliceTests
    {
        private const float Tolerance = 1e-4f;

        private static UiKitSprite Button56()
        {
            UiChromeKit.TryGet(UiThemeId.CollarAndTag, UiElement.ButtonPositive, 56f, out var sprite);
            return sprite;
        }

        [Test]
        public void Artboard_HangsTheSpritesMarginsAroundTheTapRect()
        {
            var tap = new UiRect(100f, 50f, 100f + 192f, 50f + 56f);

            var board = UiNineSlice.Artboard(tap, Button56(), 1f);

            Assert.That(board.Left, Is.EqualTo(94f).Within(Tolerance));
            Assert.That(board.Top, Is.EqualTo(44f).Within(Tolerance));
            Assert.That(board.Width, Is.EqualTo(204f).Within(Tolerance));
            Assert.That(board.Height, Is.EqualTo(76f).Within(Tolerance));
        }

        [Test]
        public void TapRect_IsInsideTheThemesRim_ForAnExportWhoseRimHangsInItsMargin()
        {
            // #958: the IMGUI painters draw a procedural rim inside the rect, so
            // a kit piece's tap rect lands where the procedural fill was.
            UiChromeKit.TryGet(UiThemeId.JellyToybox, UiElement.HudChip, 88f, out var chip);
            var element = new UiRect(10f, 20f, 210f, 108f);

            var tap = UiNineSlice.TapRect(element, 6f, chip);

            Assert.That((tap.Left, tap.Top, tap.Right, tap.Bottom), Is.EqualTo((16f, 26f, 204f, 102f)));
        }

        [Test]
        public void TapRect_IsTheWholeRect_ForAMarginlessExport_WhoseRimIsInsideTheArt()
        {
            // #958: the coin token is exactly its size, rim and all, so it fills
            // the token's rect whatever rim the theme's procedural coin has.
            UiChromeKit.TryGet(UiThemeId.JellyToybox, UiElement.Coin, 60f, out var coin);
            var element = new UiRect(10f, 20f, 70f, 80f);

            var tap = UiNineSlice.TapRect(element, 6f, coin);

            Assert.That((tap.Left, tap.Top, tap.Right, tap.Bottom), Is.EqualTo((10f, 20f, 70f, 80f)));
        }

        [Test]
        public void Artboard_ScalesItsMargins_WithTheElement()
        {
            var tap = new UiRect(0f, 0f, 384f, 112f);

            var board = UiNineSlice.Artboard(tap, Button56(), 2f);

            Assert.That(board.Left, Is.EqualTo(-12f).Within(Tolerance));
            Assert.That(board.Top, Is.EqualTo(-12f).Within(Tolerance));
            Assert.That(board.Right, Is.EqualTo(396f).Within(Tolerance));
            Assert.That(board.Bottom, Is.EqualTo(112f + 28f).Within(Tolerance), "bottom margin 14 at 2x");
        }

        [Test]
        public void Patches_KeepTheCornersAtTheirBorderSize_AndStretchTheMiddle()
        {
            var sprite = Button56();
            var dest = new UiRect(0f, 0f, 400f, 76f);

            var patches = UiNineSlice.Patches(dest, sprite, 1f);

            Assert.That(patches.Count, Is.EqualTo(6), "the borders span the full height: no middle row");
            var topLeft = patches[0];
            Assert.That(topLeft.Dest.Width, Is.EqualTo(34f).Within(Tolerance));
            Assert.That(topLeft.Dest.Height, Is.EqualTo(34f).Within(Tolerance));
            Assert.That(topLeft.Source.Left, Is.EqualTo(0f));
            Assert.That(topLeft.Source.Right, Is.EqualTo(34f / 204f).Within(Tolerance));
            Assert.That(topLeft.Source.Bottom, Is.EqualTo(34f / 76f).Within(Tolerance));

            var topMiddle = patches[1];
            Assert.That(topMiddle.Dest.Width, Is.EqualTo(400f - 68f).Within(Tolerance));
            Assert.That(topMiddle.Source.Left, Is.EqualTo(34f / 204f).Within(Tolerance));
            Assert.That(topMiddle.Source.Right, Is.EqualTo(1f - 34f / 204f).Within(Tolerance));

            var bottomRight = patches.Last();
            Assert.That(bottomRight.Dest.Right, Is.EqualTo(400f).Within(Tolerance));
            Assert.That(bottomRight.Dest.Bottom, Is.EqualTo(76f).Within(Tolerance));
            Assert.That(bottomRight.Dest.Height, Is.EqualTo(42f).Within(Tolerance));
            Assert.That(bottomRight.Source.Bottom, Is.EqualTo(1f));
        }

        [Test]
        public void Patches_TileTheWholeDestination_WithNoGapOrOverlap()
        {
            UiChromeKit.TryGet(UiThemeId.JellyToybox, UiElement.Panel, 0f, out var panel);
            var dest = new UiRect(10f, 20f, 910f, 520f);

            var patches = UiNineSlice.Patches(dest, panel, 1f);

            Assert.That(patches.Count, Is.EqualTo(9));
            var area = patches.Sum(p => p.Dest.Width * p.Dest.Height);
            Assert.That(area, Is.EqualTo(dest.Width * dest.Height).Within(0.01f));
        }

        [Test]
        public void ASpriteWhoseBordersSpanItsHeight_StretchesItsSeamRow_WhenDrawnTaller()
        {
            // #960: the coach bar's top and bottom borders (50 + 58) are its
            // whole 108 px artboard, yet the bar grows to 152 px and more with
            // the phase-title tab. The middle row then stretches the seam line
            // between the borders (as UGUI's sliced image does) rather than
            // leaving a gap through the bar.
            UiChromeKit.TryGet(UiThemeId.CollarAndTag, UiElement.CoachCard, 152f, out var bar);
            var dest = new UiRect(0f, 0f, 912f, 172f);

            var patches = UiNineSlice.Patches(dest, bar, 1f);

            Assert.That(patches.Count, Is.EqualTo(9));
            var area = patches.Sum(p => p.Dest.Width * p.Dest.Height);
            Assert.That(area, Is.EqualTo(dest.Width * dest.Height).Within(0.01f), "no gap through the middle");
            var middle = patches[4];
            Assert.That(middle.Dest.Height, Is.EqualTo(172f - 108f).Within(Tolerance));
            Assert.That(middle.Source.Top, Is.EqualTo(50f / 108f).Within(Tolerance), "the seam between the borders");
            Assert.That(middle.Source.Height, Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void AnExactlyZeroHeightSeam_IsStillDrawn_WhenItsDestinationHasHeight()
        {
            // Whether 50/108 and 1 - 58/108 round to the same float depends on
            // the runtime's float precision (Unity's Mono drops the coach bar's
            // middle row, .NET keeps it), so the rule must not depend on the
            // source having size: here the seam is exactly zero high.
            var sprite = new UiKitSprite("test/seam", 10, 50, 10, 50, 100, 100, 0, 0, 100, 100, fixedHeight: false);
            var dest = new UiRect(0f, 0f, 100f, 160f);

            var patches = UiNineSlice.Patches(dest, sprite, 1f);

            Assert.That(patches.Count, Is.EqualTo(9));
            Assert.That(patches.Sum(p => p.Dest.Width * p.Dest.Height), Is.EqualTo(100f * 160f).Within(0.01f));
        }

        [Test]
        public void ARectSmallerThanItsBorders_ShrinksTheBordersInProportion()
        {
            var sprite = Button56();
            var dest = new UiRect(0f, 0f, 34f, 38f);

            var patches = UiNineSlice.Patches(dest, sprite, 1f);

            Assert.That(patches.All(p => p.Dest.Width >= 0f && p.Dest.Height >= 0f), Is.True);
            Assert.That(patches[0].Dest.Width, Is.EqualTo(17f).Within(Tolerance), "left and right share the width");
            Assert.That(patches[0].Dest.Height, Is.EqualTo(38f * 34f / 76f).Within(Tolerance));
        }

        [Test]
        public void AScaledSprite_ScalesItsBorders()
        {
            var patches = UiNineSlice.Patches(new UiRect(0f, 0f, 400f, 152f), Button56(), 2f);

            Assert.That(patches[0].Dest.Width, Is.EqualTo(68f).Within(Tolerance));
        }

        [Test]
        public void ASpriteWithNoBorder_IsOnePatchStretchedOverEverything()
        {
            var patches = UiNineSlice.Patches(new UiRect(0f, 0f, 1920f, 1200f), UiChromeKit.Scrim, 1f);

            Assert.That(patches.Count, Is.EqualTo(1));
            Assert.That(patches[0].Dest.Width, Is.EqualTo(1920f));
            Assert.That((patches[0].Source.Left, patches[0].Source.Top, patches[0].Source.Right, patches[0].Source.Bottom),
                Is.EqualTo((0f, 0f, 1f, 1f)));
        }
    }
}
