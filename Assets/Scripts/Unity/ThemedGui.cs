using System.Collections.Generic;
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
    ///
    /// <para>#957: an element the approved vector kit draws
    /// (<see cref="UiChromeKit"/>) is drawn from the active theme's kit sprite
    /// instead, 9-sliced by <see cref="UiNineSlice"/>: the fill sits where the
    /// procedural fill did (inside the theme's rim width) and the sprite's rim
    /// and shadow hang around it. When the sprite cannot load, the procedural
    /// shape is drawn as before.</para>
    ///
    /// <para>#958: the HUD's chip, toast card, gear button and coin token are
    /// kit elements too. The coin's export has no margin (its rim is in the
    /// art), so it fills the token's whole rect.</para>
    ///
    /// <para>#960: the onboarding coach bar is a kit element too, 9-sliced at
    /// the overlay's screen scale, with Collar &amp; Tag's studs placed on its
    /// baked collar band; the paw badge and the gesture arrow are catalog
    /// sprites drawn whole (<see cref="TryWhole"/>).</para>
    /// </summary>
    public static class ThemedGui
    {
        private const float MidTone = 0.5f;
        private const float HighlightAlpha = 0.38f;
        private const float HighlightHeightShare = 0.45f;
        private const float HighlightInsetShare = 0.12f;
        private const float HalfDivisor = 2f;
        private const float Whole = 1f;

        /// <summary>No screen scaling: the element is laid out at the 1920x1200
        /// reference, or the piece scales with its own height.</summary>
        public const float ReferenceScale = 1f;

        /// <summary>#957: a kit sprite ready to draw: its texture, the full
        /// artboard rect, and the slices that cover it. #960: plus the art's own
        /// (tap) rect and the scale it is drawn at.</summary>
        public readonly struct KitDraw
        {
            public KitDraw(Sprite sprite, Rect artboard, IReadOnlyList<UiNineSlicePatch> patches, Rect tap, float scale)
            {
                Sprite = sprite;
                Artboard = artboard;
                Patches = patches;
                Tap = tap;
                Scale = scale;
            }

            public Sprite Sprite { get; }

            public Texture2D Texture => Sprite.texture;

            public Rect Artboard { get; }

            public IReadOnlyList<UiNineSlicePatch> Patches { get; }

            /// <summary>Where the art's own rect (its tap rect) lands.</summary>
            public Rect Tap { get; }

            /// <summary>Screen px per 1x art px.</summary>
            public float Scale { get; }
        }

        /// <summary>#957: how <paramref name="element"/> would be drawn from the
        /// active theme's kit sprite in <paramref name="rect"/>; false when the
        /// kit does not draw it or the sprite cannot load (procedural, then).
        /// Pure, so it is testable outside OnGUI.</summary>
        public static bool TryKit(Rect rect, UiElement element, out KitDraw draw)
        {
            return TryKit(rect, element, ReferenceScale, out draw);
        }

        /// <summary>#960: as <see cref="TryKit(Rect, UiElement, out KitDraw)"/>
        /// for an overlay laid out at <paramref name="referenceScale"/> screen px
        /// per reference px. A piece that stretches both ways (the coach bar)
        /// keeps its corners, rim and shadow in reference px, so they scale with
        /// the screen like the rest of the overlay; a fixed-height piece already
        /// scales with its own height.</summary>
        public static bool TryKit(Rect rect, UiElement element, float referenceScale, out KitDraw draw)
        {
            draw = default;
            var style = UiTheme.Style(element);
            var rim = style.RimWidthPx * referenceScale;
            var fill = new UiRect(rect.xMin + rim, rect.yMin + rim, rect.xMax - rim, rect.yMax - rim);
            if (!UiChromeKit.TryGet(UiTheme.Active, element, fill.Height / referenceScale, out var info))
            {
                return false;
            }

            var sprite = ChromeKitSprites.Load(info);
            if (sprite == null)
            {
                return false;
            }

            // #958: a margin-less export (the coin) fills the whole rect.
            var tap = UiNineSlice.TapRect(new UiRect(rect.xMin, rect.yMin, rect.xMax, rect.yMax), rim, info);
            var scale = info.FixedHeight ? info.ScaleFor(tap.Height) : referenceScale;
            draw = Build(sprite, info, tap, scale);
            return true;
        }

        /// <summary>#960: how a catalog sprite that is not a themed element (the
        /// coach's paw badge, the gesture arrow) would be drawn whole with its
        /// own (tap) rect at <paramref name="tap"/>, scaled to that rect's
        /// height; false when it cannot load.</summary>
        public static bool TryWhole(Rect tap, UiKitSprite info, out KitDraw draw)
        {
            draw = default;
            var sprite = ChromeKitSprites.Load(info);
            if (sprite == null)
            {
                return false;
            }

            var target = new UiRect(tap.xMin, tap.yMin, tap.xMax, tap.yMax);
            draw = Build(sprite, info, target, info.ScaleFor(target.Height));
            return true;
        }

        /// <summary>#960: where the five Collar &amp; Tag studs go on a kit
        /// element whose paint has the collar band (the band is baked into the
        /// art, the studs are not, so 9-slicing cannot smear them); empty for
        /// any other element or theme.</summary>
        public static IReadOnlyList<Rect> CollarStudRects(KitDraw kit, UiElement element)
        {
            var studs = new List<Rect>();
            if (UiTheme.Style(element).Decoration != UiDecoration.CollarBandWithStuds
                || !UiChromeKit.TryGetCollarStud(UiTheme.Active, out _))
            {
                return studs;
            }

            var tap = new UiRect(kit.Tap.xMin, kit.Tap.yMin, kit.Tap.xMax, kit.Tap.yMax);
            foreach (var stud in UiChromeKit.CollarStudRects(tap, kit.Scale))
            {
                studs.Add(Rect.MinMaxRect(stud.Left, stud.Top, stud.Right, stud.Bottom));
            }

            return studs;
        }

        private static KitDraw Build(Sprite sprite, UiKitSprite info, UiRect tap, float scale)
        {
            var board = UiNineSlice.Artboard(tap, info, scale);
            return new KitDraw(
                sprite,
                Rect.MinMaxRect(board.Left, board.Top, board.Right, board.Bottom),
                UiNineSlice.Patches(board, info, scale),
                Rect.MinMaxRect(tap.Left, tap.Top, tap.Right, tap.Bottom),
                scale);
        }

        /// <summary>#957: a slice's source (the sprite's own 0..1 space, y down)
        /// as texture coordinates (0..1 of the whole texture, y up), for
        /// <see cref="GUI.DrawTextureWithTexCoords(Rect, Texture, Rect)"/>.</summary>
        public static Rect TexCoords(Rect textureRect, Vector2 textureSize, UiRect source)
        {
            return new Rect(
                (textureRect.x + source.Left * textureRect.width) / textureSize.x,
                (textureRect.y + (Whole - source.Bottom) * textureRect.height) / textureSize.y,
                source.Width * textureRect.width / textureSize.x,
                source.Height * textureRect.height / textureSize.y);
        }

        /// <summary>Draws shadow, rim and fill of <paramref name="element"/> in
        /// <paramref name="rect"/> and returns the rect inside the rim — where
        /// the caller puts its content.</summary>
        public static Rect Draw(Rect rect, UiElement element)
        {
            return Draw(rect, element, ReferenceScale);
        }

        /// <summary>#960: as <see cref="Draw(Rect, UiElement)"/> for an overlay
        /// laid out at <paramref name="referenceScale"/> (see
        /// <see cref="TryKit(Rect, UiElement, float, out KitDraw)"/>). A kit
        /// element with Collar &amp; Tag's collar band gets its five studs
        /// placed on the baked band.</summary>
        public static Rect Draw(Rect rect, UiElement element, float referenceScale)
        {
            var style = UiTheme.Style(element);

            if (TryKit(rect, element, referenceScale, out var kit))
            {
                DrawKit(kit);
                DrawCollarStuds(kit, element);
                var inset = style.RimWidthPx;
                return new Rect(rect.x + inset, rect.y + inset, rect.width - inset * HalfDivisor, rect.height - inset * HalfDivisor);
            }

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

        /// <summary>Draws <paramref name="kit"/>'s slices, each through the
        /// current GUI.color, so a caller's fade (or the gesture arrow's
        /// see-through) still applies to the kit art.</summary>
        public static void DrawKit(KitDraw kit)
        {
            var texture = kit.Texture;
            var size = new Vector2(texture.width, texture.height);
            var textureRect = kit.Sprite.textureRect;
            foreach (var patch in kit.Patches)
            {
                var dest = Rect.MinMaxRect(patch.Dest.Left, patch.Dest.Top, patch.Dest.Right, patch.Dest.Bottom);
                GUI.DrawTextureWithTexCoords(dest, texture, TexCoords(textureRect, size, patch.Source));
            }
        }

        // #960: the studs from the kit's stud sprite, or plain stud-coloured
        // discs if that one sprite cannot load.
        private static void DrawCollarStuds(KitDraw kit, UiElement element)
        {
            var studs = CollarStudRects(kit, element);
            if (studs.Count == 0)
            {
                return;
            }

            UiChromeKit.TryGetCollarStud(UiTheme.Active, out var studInfo);
            var studArt = ChromeKitSprites.Load(studInfo);
            foreach (var stud in studs)
            {
                if (studArt != null)
                {
                    var texture = studArt.texture;
                    var whole = new UiRect(0f, 0f, Whole, Whole);
                    GUI.DrawTextureWithTexCoords(stud, texture,
                        TexCoords(studArt.textureRect, new Vector2(texture.width, texture.height), whole));
                }
                else
                {
                    CandyChrome.DrawCircle(stud, UiTheme.ToColor(Doggiehood.Core.Art.ColorRgb.Parse(UiThemes.CollarStudHex)));
                }
            }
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
