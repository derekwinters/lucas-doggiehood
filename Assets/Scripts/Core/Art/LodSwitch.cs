namespace Doggiehood.Core.Art
{
    /// <summary>
    /// #975 (spec #970, docs/specs/world/art-style.md#level-of-detail-on-zoom-out): which level of
    /// detail a model shows, from its height on screen. The camera is orthographic, so only the
    /// zoom changes how big a model looks: at the 1,200-px reference screen height a metre is
    /// <c>600 / zoom</c> px (<c>zoom</c> is the orthographic half-height). A model shows LOD1 below
    /// 35 px and LOD2 below 12 px. The engine's switch heights are these switch points as fractions
    /// of the screen height (<see cref="Lod1ScreenFraction"/>, <see cref="Lod2ScreenFraction"/>);
    /// they are never tuned per model.
    /// </summary>
    public static class LodSwitch
    {
        /// <summary>The reference screen height the switch points are given at, px.</summary>
        public const float ReferenceScreenHeightPx = 1200f;

        /// <summary>Below this on-screen height a model shows LOD1, px.</summary>
        public const float Lod1BelowPx = 35f;

        /// <summary>Below this on-screen height a model shows LOD2 (or is hidden, if it may be), px.</summary>
        public const float Lod2BelowPx = 12f;

        /// <summary>The LOD0 → LOD1 switch as a fraction of the screen height (35 / 1,200).</summary>
        public const float Lod1ScreenFraction = Lod1BelowPx / ReferenceScreenHeightPx;

        /// <summary>The LOD1 → LOD2 switch as a fraction of the screen height (12 / 1,200).</summary>
        public const float Lod2ScreenFraction = Lod2BelowPx / ReferenceScreenHeightPx;

        /// <summary>An orthographic view shows twice its zoom (the half-height) top to bottom.</summary>
        private const float ViewHeightsPerZoom = 2f;

        /// <summary>Pixels per world metre at the reference height: <c>600 / zoom</c>.</summary>
        public static float PixelsPerMetre(float zoom) => ReferenceScreenHeightPx / (ViewHeightsPerZoom * zoom);

        /// <summary>How tall a model <paramref name="worldHeight"/> metres tall is on screen, px.</summary>
        public static float OnScreenHeightPx(float worldHeight, float zoom) => worldHeight * PixelsPerMetre(zoom);

        /// <summary>The level (0, 1 or 2) a model <paramref name="onScreenPx"/> tall shows.</summary>
        public static int LevelFor(float onScreenPx) =>
            onScreenPx < Lod2BelowPx ? 2 : onScreenPx < Lod1BelowPx ? 1 : 0;
    }
}
