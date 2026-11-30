using Doggiehood.Core.Ui;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #966: shared assertions for themed chrome. A screen picks an element and
    /// the active theme paints it, so these read the expected paint from the
    /// theme itself (<see cref="ThemedElement.CurrentStyle"/>) instead of
    /// hard-coding one theme's hex; the theme definitions' own values are pinned
    /// by the Core tests.
    /// </summary>
    internal static class ThemeAssert
    {
        /// <summary>The Image is painted as <paramref name="element"/>: it carries
        /// the themed marker for that role and its fill is the theme's.</summary>
        public static void Role(Image image, UiElement element, string what)
        {
            var themed = image.GetComponent<ThemedElement>();
            Assert.That(themed, Is.Not.Null, what + " is not a themed element");
            Assert.That(themed.Element, Is.EqualTo(element), what + " has the wrong role");
            var fill = (Color32)UiTheme.ToColor(themed.CurrentStyle.FillTop);
            var actual = (Color32)image.color;
            Assert.That((actual.r, actual.g, actual.b), Is.EqualTo((fill.r, fill.g, fill.b)), what + " fill");
        }

        /// <summary>The rim width the theme gives this element (0 = none).</summary>
        public static float RimWidthOf(GameObject go)
        {
            var themed = go.GetComponent<ThemedElement>();
            return themed != null ? themed.CurrentStyle.RimWidthPx : 0f;
        }

        /// <summary>The rim band exists behind the fill, is not tappable, uses the
        /// default UI material, and is the theme's width and colour around the
        /// whole rect (zero width = the band is present but draws nothing).</summary>
        public static void RimBand(GameObject go, float expectedWidth)
        {
            // #663: bands track their fills from a per-frame follower; EditMode
            // runs no frame loop, so drive that sync here.
            OutlineBandFollower.SyncAll(go.transform.root.gameObject);

            Assert.That(go.GetComponent<Outline>(), Is.Null,
                go.name + " still uses the offset-copy Outline mesh effect (#616)");

            var band = CandyChromeUgui.OutlineInk(go);
            Assert.That(band, Is.Not.Null, go.name + " has no rim band");
            Assert.That(band.raycastTarget, Is.False, go.name + " rim band must not intercept taps");
            Assert.That(band.material, Is.EqualTo(band.defaultMaterial),
                go.name + " rim band must render through the default UI material (device-safe)");

            var fillRt = go.GetComponent<RectTransform>();
            var bandRt = band.rectTransform;
            Assert.That(bandRt.GetSiblingIndex(), Is.LessThan(fillRt.GetSiblingIndex()),
                go.name + " rim band must render behind the fill");
            Assert.That(fillRt.offsetMin.x - bandRt.offsetMin.x, Is.EqualTo(expectedWidth).Within(0.01f), go.name + " band left");
            Assert.That(fillRt.offsetMin.y - bandRt.offsetMin.y, Is.EqualTo(expectedWidth).Within(0.01f), go.name + " band bottom");
            Assert.That(bandRt.offsetMax.x - fillRt.offsetMax.x, Is.EqualTo(expectedWidth).Within(0.01f), go.name + " band right");
            Assert.That(bandRt.offsetMax.y - fillRt.offsetMax.y, Is.EqualTo(expectedWidth).Within(0.01f), go.name + " band top");

            if (expectedWidth > 0f)
            {
                var themed = go.GetComponent<ThemedElement>();
                if (themed != null)
                {
                    var rim = (Color32)UiTheme.ToColor(themed.CurrentStyle.RimColor);
                    var actual = (Color32)band.color;
                    Assert.That((actual.r, actual.g, actual.b), Is.EqualTo((rim.r, rim.g, rim.b)), go.name + " rim colour");
                }
            }
        }

        /// <summary>The rim band is the element's own theme width.</summary>
        public static void RimBand(GameObject go)
        {
            RimBand(go, RimWidthOf(go));
        }

        /// <summary>The drop shadow is the theme's: a single straight-down offset
        /// (no blur), on when the theme gives a shadow and off when it gives none.</summary>
        public static void Shadow(GameObject go)
        {
            var themed = go.GetComponent<ThemedElement>();
            var style = themed.CurrentStyle;
            Shadow shadow = null;
            foreach (var candidate in go.GetComponents<Shadow>())
            {
                if (candidate.GetType() == typeof(Shadow))
                {
                    shadow = candidate;
                    break;
                }
            }

            Assert.That(shadow, Is.Not.Null, go.name + " has no shadow component");
            Assert.That(shadow.enabled, Is.EqualTo(style.ShadowOffsetPx > 0f), go.name + " shadow on/off");
            if (style.ShadowOffsetPx > 0f)
            {
                Assert.That(shadow.effectDistance, Is.EqualTo(new Vector2(0f, -style.ShadowOffsetPx)),
                    go.name + " shadow is not a single straight-down offset (no blur)");
            }
        }
    }
}
