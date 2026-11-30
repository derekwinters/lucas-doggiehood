using Doggiehood.Core.Art;

namespace Doggiehood.Core.Ui
{
    /// <summary>#966: how one element is painted by one theme. Paint only: a
    /// theme changes how a screen is painted, never how it is laid out, so
    /// there is deliberately no size, margin or anchor here (enforced by a
    /// test). The rim and shadow widths are paint thicknesses, not layout.</summary>
    public readonly struct UiElementStyle
    {
        public UiElementStyle(
            UiShape shape,
            string fillTop,
            string fillBottom,
            string textColor,
            string rimColor = "#FFFFFF",
            float rimWidthPx = 0f,
            string shadowColor = "#000000",
            float shadowAlpha = 0f,
            float shadowOffsetPx = 0f,
            bool hasHighlight = false,
            bool hasPaw = false,
            UiDecoration decoration = UiDecoration.None)
        {
            Shape = shape;
            FillTop = ColorRgb.Parse(fillTop);
            FillBottom = ColorRgb.Parse(fillBottom);
            TextColor = ColorRgb.Parse(textColor);
            RimColor = ColorRgb.Parse(rimColor);
            RimWidthPx = rimWidthPx;
            ShadowColor = ColorRgb.Parse(shadowColor);
            ShadowAlpha = shadowAlpha;
            ShadowOffsetPx = shadowOffsetPx;
            HasHighlight = hasHighlight;
            HasPaw = hasPaw;
            Decoration = decoration;
        }

        public UiShape Shape { get; }

        /// <summary>Top of the vertical gradient (the whole fill when flat).</summary>
        public ColorRgb FillTop { get; }

        public ColorRgb FillBottom { get; }

        public ColorRgb RimColor { get; }

        /// <summary>Thickness of the band around the fill; 0 means no rim.</summary>
        public float RimWidthPx { get; }

        public ColorRgb ShadowColor { get; }

        public float ShadowAlpha { get; }

        /// <summary>How far straight down the drop shadow sits; 0 means none.</summary>
        public float ShadowOffsetPx { get; }

        public ColorRgb TextColor { get; }

        /// <summary>A glossy top highlight over the fill.</summary>
        public bool HasHighlight { get; }

        /// <summary>An embossed paw on a brass tag.</summary>
        public bool HasPaw { get; }

        public UiDecoration Decoration { get; }

        public bool IsGradient => FillTop.ToHex() != FillBottom.ToHex();
    }
}
