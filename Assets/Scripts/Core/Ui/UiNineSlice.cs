using System;
using System.Collections.Generic;

namespace Doggiehood.Core.Ui
{
    /// <summary>#957: one piece of a 9-sliced draw: where it goes and which
    /// part of the sprite fills it. <see cref="Source"/> is in the sprite's
    /// own 0..1 space, origin top-left (y down), like <see cref="Dest"/>.</summary>
    public readonly struct UiNineSlicePatch
    {
        public UiNineSlicePatch(UiRect dest, UiRect source)
        {
            Dest = dest;
            Source = source;
        }

        public UiRect Dest { get; }

        public UiRect Source { get; }
    }

    /// <summary>#957: engine-free 9-slice maths for drawing a kit sprite
    /// (<see cref="UiKitSprite"/>) where the engine does not slice for us
    /// (the IMGUI overlays). Corners keep their border size times the scale,
    /// edges stretch one way, the middle stretches both; a rect smaller than
    /// its borders shrinks them in proportion, as UGUI does.</summary>
    public static class UiNineSlice
    {
        private const int SliceCount = 3;
        private const float Whole = 1f;
        private const float None = 0f;

        /// <summary>#958: where <paramref name="sprite"/>'s tap rect lands for an
        /// IMGUI element laid out in <paramref name="element"/>, whose
        /// procedural paint draws a rim of <paramref name="rimPx"/> inside that
        /// rect: inside the rim (where the procedural fill was), so the art's
        /// own rim hangs in its margin; or the whole rect for a margin-less
        /// export, whose rim is inside the art.</summary>
        public static UiRect TapRect(UiRect element, float rimPx, UiKitSprite sprite)
        {
            if (!sprite.HasMargin)
            {
                return element;
            }

            return new UiRect(element.Left + rimPx, element.Top + rimPx, element.Right - rimPx, element.Bottom - rimPx);
        }

        /// <summary>The sprite's whole artboard around an element whose own
        /// (tap) rect is <paramref name="tap"/>, at <paramref name="scale"/>.</summary>
        public static UiRect Artboard(UiRect tap, UiKitSprite sprite, float scale)
        {
            return new UiRect(
                tap.Left - sprite.MarginLeft * scale,
                tap.Top - sprite.MarginTop * scale,
                tap.Right + sprite.MarginRight * scale,
                tap.Bottom + sprite.MarginBottom * scale);
        }

        /// <summary>The non-empty patches that draw <paramref name="sprite"/>
        /// over <paramref name="dest"/> (its artboard), row by row from the
        /// top-left.</summary>
        public static IReadOnlyList<UiNineSlicePatch> Patches(UiRect dest, UiKitSprite sprite, float scale)
        {
            var xs = Cuts(dest.Left, dest.Right, sprite.BorderLeft * scale, sprite.BorderRight * scale);
            var ys = Cuts(dest.Top, dest.Bottom, sprite.BorderTop * scale, sprite.BorderBottom * scale);
            var us = new[]
            {
                None, (float)sprite.BorderLeft / sprite.ArtboardWidth,
                Whole - (float)sprite.BorderRight / sprite.ArtboardWidth, Whole,
            };
            var vs = new[]
            {
                None, (float)sprite.BorderTop / sprite.ArtboardHeight,
                Whole - (float)sprite.BorderBottom / sprite.ArtboardHeight, Whole,
            };

            var patches = new List<UiNineSlicePatch>();
            for (var row = 0; row < SliceCount; row++)
            {
                for (var column = 0; column < SliceCount; column++)
                {
                    var target = new UiRect(xs[column], ys[row], xs[column + 1], ys[row + 1]);
                    // #960: only an empty destination is skipped. A sprite whose
                    // borders span its whole artboard (the coach bar) has a
                    // zero-size middle source; drawn larger, that seam line is
                    // stretched across the gap, as UGUI's sliced image does.
                    // Clamped so float rounding never inverts it.
                    var source = new UiRect(us[column], vs[row],
                        Math.Max(us[column], us[column + 1]), Math.Max(vs[row], vs[row + 1]));
                    if (target.Width <= None || target.Height <= None)
                    {
                        continue;
                    }

                    patches.Add(new UiNineSlicePatch(target, source));
                }
            }

            return patches;
        }

        // The four cut positions along one axis, borders shrunk in proportion
        // when they do not fit.
        private static float[] Cuts(float start, float end, float first, float last)
        {
            var span = end - start;
            var borders = first + last;
            if (borders > span && borders > None)
            {
                var shrink = span / borders;
                first *= shrink;
                last *= shrink;
            }

            return new[] { start, start + first, end - last, end };
        }
    }
}
