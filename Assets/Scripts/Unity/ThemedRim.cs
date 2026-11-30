using Doggiehood.Core.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #966: paints the rim of a themed fill — the constant-width contour band
    /// (#616) in the theme's rim colour, plus the outer step of a two-step steel
    /// ring where the theme asks for one. Shared by <see cref="ThemedElement"/>
    /// (Image fills) and <see cref="ThemedFrame"/> (RawImage snapshot frames), so
    /// both get the same geometry guarantee. Paint only: the bands are siblings
    /// behind the fill that follow its rect and never move it.
    /// </summary>
    public static class ThemedRim
    {
        public const string RingSuffix = " Ring";

        private const float RingWidthMultiplier = 2f;
        private const float SmallestOverridePx = 0f;

        /// <summary>Applies <paramref name="style"/>'s rim to
        /// <paramref name="fill"/>. A non-negative <paramref name="rimOverridePx"/>
        /// replaces the theme's width where the theme paints a rim at all (a
        /// portrait's own thicker ring).</summary>
        public static void Apply(GameObject fill, float cornerRadiusPx, UiElementStyle style, float rimOverridePx)
        {
            var rimWidth = rimOverridePx >= SmallestOverridePx && style.RimWidthPx > 0f ? rimOverridePx : style.RimWidthPx;
            var twoStep = style.Decoration == UiDecoration.TwoStepRing && rimWidth > 0f;
            CandyChromeUgui.AddOutline(fill, cornerRadiusPx, rimWidth, UiTheme.ToColor(style.RimColor));
            ApplyRing(fill, cornerRadiusPx, rimWidth, twoStep, UiTheme.ToColor(style.FillTop));
        }

        // The second, outer step of a two-step ring: a wider band directly
        // behind the rim band.
        private static void ApplyRing(GameObject fill, float radius, float rimWidth, bool on, Color color)
        {
            var band = CandyChromeUgui.OutlineInk(fill);
            if (band == null)
            {
                return;
            }

            var ringName = fill.name + RingSuffix;
            var parent = band.rectTransform.parent;
            var bandIndex = band.rectTransform.GetSiblingIndex();
            Image ring = null;
            if (bandIndex > 0)
            {
                var previous = parent.GetChild(bandIndex - 1);
                if (previous.name == ringName)
                {
                    ring = previous.GetComponent<Image>();
                }
            }

            if (ring == null)
            {
                if (!on)
                {
                    return;
                }

                var ringGo = new GameObject(ringName, typeof(RectTransform));
                ring = ringGo.AddComponent<Image>();
                ring.rectTransform.SetParent(parent, false);
                ring.rectTransform.SetSiblingIndex(bandIndex);
                ring.raycastTarget = false;
                ringGo.AddComponent<OutlineBandFollower>();
            }

            var width = on ? rimWidth * RingWidthMultiplier : 0f;
            ring.sprite = CandyChromeUgui.RoundedSprite(radius + width);
            ring.type = Image.Type.Sliced;
            ring.color = on ? color : Color.clear;
            ring.GetComponent<OutlineBandFollower>().Bind(fill.GetComponent<RectTransform>(), width);
        }
    }
}
