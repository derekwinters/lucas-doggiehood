using System;

namespace Doggiehood.Core.Ui
{
    /// <summary>Which screen corner the debug performance readout pins to (#910).</summary>
    public enum PerfReadoutAnchor
    {
        BottomRight = 0,
    }

    /// <summary>An engine-free screen rectangle in reference pixels, origin top-left,
    /// y growing downward (#910) — enough to assert two overlays never overlap.</summary>
    public readonly struct PerfRect
    {
        public PerfRect(float left, float top, float width, float height)
        {
            Left = left;
            Top = top;
            Width = width;
            Height = height;
        }

        public float Left { get; }

        public float Top { get; }

        public float Width { get; }

        public float Height { get; }

        public float Right => Left + Width;

        public float Bottom => Top + Height;

        /// <summary>True when the two rectangles share any area; rectangles that
        /// merely touch along an edge do not intersect.</summary>
        public bool Intersects(PerfRect other)
        {
            return Left < other.Right && other.Left < Right
                && Top < other.Bottom && other.Top < Bottom;
        }
    }

    /// <summary>
    /// #910: the debug performance readout's approved geometry, authored at the
    /// 1920x1200 reference (docs/specs/ui/debug-performance-readout.md). Every
    /// size, margin and anchor is a named constant (#161); the height is derived,
    /// never typed. Engine-free, so the layout rules — including the invariant
    /// that the readout never covers an interactive HUD element — are plain NUnit.
    /// </summary>
    public static class PerfReadoutLayout
    {
        public const PerfReadoutAnchor Anchor = PerfReadoutAnchor.BottomRight;

        /// <summary>Right inset — the HUD's safe-area edge inset.</summary>
        public const float MarginRightPx = 36f;

        /// <summary>Bottom inset — the HUD's top-row inset, mirrored.</summary>
        public const float MarginBottomPx = 32f;

        /// <summary>Panel width, capped so the left edge clears the conversation
        /// panel's span.</summary>
        public const float WidthPx = 380f;

        public const float PaddingPx = 20f;
        public const int RowCount = 4;
        public const float RowHeightPx = 44f;
        public const float RowGapPx = 4f;

        /// <summary>Gap between a row's label and its value (the amount a row's
        /// text may not squeeze below).</summary>
        public const float RowInnerGapPx = 8f;

        public const float RadiusPx = 16f;
        public const float OutlinePx = 2f;
        public const float BackgroundAlpha = 0.78f;
        public const int LabelFontPx = 24;
        public const int ValueFontPx = 24;

        /// <summary>Sub-tabs on the Debug pane once Perf is added (was 3).</summary>
        public const int SubTabCount = 4;

        /// <summary>An average glyph advance, in ems, for the bundled UI font over
        /// the readout's text (digits, letters and spaces). Used only to guard that
        /// a row's text fits; the real width comes from the font.</summary>
        public const float AverageGlyphAdvanceEm = 0.5f;

        /// <summary>Panel height — derived: rows, the gaps between them, and the
        /// padding above and below.</summary>
        public static float HeightPx =>
            RowCount * RowHeightPx + (RowCount - 1) * RowGapPx + 2f * PaddingPx;

        /// <summary>The width a row's label and value share.</summary>
        public static float RowContentWidthPx => WidthPx - 2f * PaddingPx;

        /// <summary>A row's top edge, measured down from the panel's top.</summary>
        public static float RowTopPx(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= RowCount)
            {
                throw new ArgumentOutOfRangeException(nameof(rowIndex));
            }

            return PaddingPx + rowIndex * (RowHeightPx + RowGapPx);
        }

        /// <summary>The panel's rectangle on a canvas of the given size, pinned to
        /// <see cref="Anchor"/>.</summary>
        public static PerfRect RectAt(float canvasWidthPx, float canvasHeightPx)
        {
            return new PerfRect(
                canvasWidthPx - MarginRightPx - WidthPx,
                canvasHeightPx - MarginBottomPx - HeightPx,
                WidthPx,
                HeightPx);
        }

        /// <summary>Roughly how wide a row's label and value are together, so a
        /// test can assert the widest expected line fits one row without wrapping.</summary>
        public static float EstimatedRowTextWidthPx(string label, string value, int labelFontPx, int valueFontPx)
        {
            var text = (label.Length * labelFontPx + value.Length * valueFontPx) * AverageGlyphAdvanceEm;
            return text + 2f * RowInnerGapPx;
        }
    }
}
