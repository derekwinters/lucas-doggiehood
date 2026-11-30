using Doggiehood.Core.Ui;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #966: the IMGUI counterpart of <see cref="ThemedElement"/> for the
    /// overlays still drawn in OnGUI (HUD, toast, onboarding coach). It paints
    /// one themed element into a rect the caller already laid out, from the
    /// active theme, every frame, so a theme switch shows on the next frame with
    /// no rebuild. Paint only: the rect is the caller's and is never changed.
    ///
    /// <para>IMGUI has no gradient, so a two-tone fill is drawn as a flat
    /// mid-tone with the same glossy highlight a UGUI element gets; a bone is a
    /// bar plus four knobs from <see cref="BoneGeometry"/>.</para>
    /// </summary>
    public static class ThemedGui
    {
        private const float MidTone = 0.5f;
        private const float HighlightAlpha = 0.38f;
        private const float HighlightHeightShare = 0.45f;
        private const float HighlightInsetShare = 0.12f;
        private const float HalfDivisor = 2f;

        /// <summary>Draws shadow, rim and fill of <paramref name="element"/> in
        /// <paramref name="rect"/> and returns the rect inside the rim — where
        /// the caller puts its content.</summary>
        public static Rect Draw(Rect rect, UiElement element)
        {
            var style = UiTheme.Style(element);

            if (style.ShadowOffsetPx > 0f)
            {
                var shadowColor = UiTheme.ToColor(style.ShadowColor);
                shadowColor.a = style.ShadowAlpha;
                Shape(new Rect(rect.x, rect.y + style.ShadowOffsetPx, rect.width, rect.height), style.Shape, shadowColor);
            }

            var rim = style.RimWidthPx;
            if (rim > 0f)
            {
                Shape(rect, style.Shape, UiTheme.ToColor(style.RimColor));
            }

            var inner = new Rect(rect.x + rim, rect.y + rim, rect.width - rim * HalfDivisor, rect.height - rim * HalfDivisor);
            var fill = Color.Lerp(UiTheme.ToColor(style.FillTop), UiTheme.ToColor(style.FillBottom), MidTone);
            Shape(inner, style.Shape, fill);

            if (style.HasHighlight)
            {
                var gloss = new Rect(
                    inner.x + inner.width * HighlightInsetShare,
                    inner.y + inner.height * HighlightInsetShare / HalfDivisor,
                    inner.width * (1f - HighlightInsetShare * HalfDivisor),
                    inner.height * HighlightHeightShare);
                Shape(gloss, UiShape.Pill, new Color(1f, 1f, 1f, HighlightAlpha));
            }

            return inner;
        }

        /// <summary>Gives <paramref name="style"/> the font of
        /// <paramref name="role"/> from the active theme and, when given, the
        /// text colour of <paramref name="element"/>.</summary>
        public static GUIStyle ApplyText(GUIStyle style, UiTextRole role, UiElement? element = null)
        {
            style.font = UiTheme.FontFor(role);
            var color = element.HasValue
                ? UiTheme.Style(element.Value).TextColor
                : UiTheme.Definition.Text(role).Color;
            style.normal.textColor = UiTheme.ToColor(color);
            return style;
        }

        private static void Shape(Rect rect, UiShape shape, Color color)
        {
            switch (shape)
            {
                case UiShape.Disc:
                    CandyChrome.DrawCircle(rect, color);
                    break;
                case UiShape.Bone:
                    DrawBone(rect, color);
                    break;
                default:
                    CandyChrome.DrawStadium(rect, color);
                    break;
            }
        }

        /// <summary>A dog bone in <paramref name="rect"/>: the thin bar, then a
        /// knob above and below it at each end.</summary>
        public static void DrawBone(Rect rect, Color color)
        {
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return;
            }

            var layout = BoneGeometry.Layout(rect.width, rect.height);
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(
                new Rect(rect.x + layout.Bar.Left, rect.y + layout.Bar.Top, layout.Bar.Width, layout.Bar.Height),
                Texture2D.whiteTexture);
            GUI.color = previous;

            foreach (var knob in layout.Knobs)
            {
                CandyChrome.DrawCircle(new Rect(rect.x + knob.Left, rect.y + knob.Top, knob.Width, knob.Height), color);
            }
        }
    }
}
