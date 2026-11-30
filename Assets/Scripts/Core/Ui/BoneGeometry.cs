namespace Doggiehood.Core.Ui
{
    /// <summary>#966: an axis-aligned rectangle in a button's own pixel space,
    /// origin top-left.</summary>
    public readonly struct UiRect
    {
        public UiRect(float left, float top, float right, float bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }

        public float Left { get; }

        public float Top { get; }

        public float Right { get; }

        public float Bottom { get; }

        public float Width => Right - Left;

        public float Height => Bottom - Top;
    }

    /// <summary>#966: the pieces of a Collar &amp; Tag dog-bone button.</summary>
    public readonly struct BoneLayout
    {
        public BoneLayout(UiRect bar, UiRect[] knobs)
        {
            Bar = bar;
            Knobs = knobs;
        }

        /// <summary>The thin middle bar.</summary>
        public UiRect Bar { get; }

        /// <summary>The four round knobs, in order top-left, bottom-left,
        /// top-right, bottom-right (each rect is square, so a circle).</summary>
        public UiRect[] Knobs { get; }
    }

    /// <summary>#966: the proportions of the Collar &amp; Tag dog-bone button: a
    /// thin middle bar about half the button's height with two round knobs on
    /// each end that stick out above and below the bar. Small buttons scale the
    /// same way. The tap target is the whole button rect, never just the bar.
    /// </summary>
    public static class BoneGeometry
    {
        /// <summary>The bar is 56 px on a 96 px button at the 1920x1200
        /// reference (28 on 48 at the half-scale mockup).</summary>
        public const float BarToButtonRatio = 56f / 96f;

        public static float BarHeight(float buttonHeight)
        {
            return buttonHeight * BarToButtonRatio;
        }

        /// <summary>Diameter of each knob: what is left of the height after the
        /// bar, so each knob is centred on a bar edge and touches the button's
        /// top or bottom.</summary>
        public static float KnobDiameter(float buttonHeight)
        {
            return buttonHeight - BarHeight(buttonHeight);
        }

        public static BoneLayout Layout(float width, float height)
        {
            var diameter = KnobDiameter(height);
            var barTop = diameter / 2f;
            var bar = new UiRect(diameter / 2f, barTop, width - diameter / 2f, barTop + BarHeight(height));
            var knobs = new[]
            {
                new UiRect(0f, 0f, diameter, diameter),
                new UiRect(0f, height - diameter, diameter, height),
                new UiRect(width - diameter, 0f, width, diameter),
                new UiRect(width - diameter, height - diameter, width, height),
            };
            return new BoneLayout(bar, knobs);
        }

        /// <summary>What a tap hits: the full button rect, so the knobs and the
        /// notches beside the bar are as tappable as the bar.</summary>
        public static UiRect TapRect(float width, float height)
        {
            return new UiRect(0f, 0f, width, height);
        }
    }
}
