namespace Doggiehood.Core.Ui
{
    /// <summary>#957: one export of the approved vector chrome kit (#842), as
    /// the game draws it: where it loads from, its 9-slice border, and where the
    /// element's own rect (the tap rect) sits on its artboard. All values are
    /// px at the 1920x1200 reference (1x), exactly as
    /// <c>art-source/ui/README.md</c> lists them; the imported PNG is the 2x
    /// export (<see cref="UiChromeKit.ExportScale"/>).</summary>
    public readonly struct UiKitSprite
    {
        public UiKitSprite(
            string resourcePath,
            int borderLeft,
            int borderTop,
            int borderRight,
            int borderBottom,
            int artboardWidth,
            int artboardHeight,
            int tapX,
            int tapY,
            int tapWidth,
            int tapHeight,
            bool fixedHeight,
            bool hollow = false)
        {
            ResourcePath = resourcePath;
            BorderLeft = borderLeft;
            BorderTop = borderTop;
            BorderRight = borderRight;
            BorderBottom = borderBottom;
            ArtboardWidth = artboardWidth;
            ArtboardHeight = artboardHeight;
            TapX = tapX;
            TapY = tapY;
            TapWidth = tapWidth;
            TapHeight = tapHeight;
            FixedHeight = fixedHeight;
            Hollow = hollow;
        }

        /// <summary>The path <c>Resources.Load</c> takes (no extension).</summary>
        public string ResourcePath { get; }

        public int BorderLeft { get; }

        public int BorderTop { get; }

        public int BorderRight { get; }

        public int BorderBottom { get; }

        public int ArtboardWidth { get; }

        public int ArtboardHeight { get; }

        /// <summary>Left edge of the tap rect on the artboard.</summary>
        public int TapX { get; }

        /// <summary>Top edge of the tap rect on the artboard (y down).</summary>
        public int TapY { get; }

        public int TapWidth { get; }

        public int TapHeight { get; }

        /// <summary>A button, chip or name tag: drawn at one height and
        /// stretched sideways only, so a shorter or taller element scales the
        /// whole piece. Panels, cards and the scrim stretch both ways.</summary>
        public bool FixedHeight { get; }

        /// <summary>#961: a frame whose tap rect is a see-through opening (the
        /// welcome medal and member-chip rings): the element's own fill, the
        /// portrait, still draws inside it, so a painter keeps that fill visible
        /// instead of hiding it under the art.</summary>
        public bool Hollow { get; }

        /// <summary>Artboard beyond the tap rect on each side: room for the rim
        /// and, below, the drop shadow.</summary>
        public int MarginLeft => TapX;

        public int MarginTop => TapY;

        public int MarginRight => ArtboardWidth - TapX - TapWidth;

        public int MarginBottom => ArtboardHeight - TapY - TapHeight;

        /// <summary>#958: whether the artboard has room around the tap rect.
        /// A margin-less export (the coin token) is exactly its size, so any
        /// rim it has is drawn inside the art rather than hanging outside.</summary>
        public bool HasMargin => MarginLeft > 0 || MarginTop > 0 || MarginRight > 0 || MarginBottom > 0;

        /// <summary>How much this piece is scaled to fit an element of
        /// <paramref name="elementHeightPx"/>: the height ratio for a
        /// fixed-height piece, 1 for one that stretches both ways.</summary>
        public float ScaleFor(float elementHeightPx)
        {
            if (!FixedHeight || elementHeightPx <= 0f || TapHeight <= 0)
            {
                return 1f;
            }

            return elementHeightPx / TapHeight;
        }
    }
}
