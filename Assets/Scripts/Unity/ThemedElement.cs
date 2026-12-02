using System.Collections.Generic;
using Doggiehood.Core.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #966: marks a UGUI <see cref="Image"/> as one themed element and paints it
    /// from the active theme (<see cref="UiTheme"/>). The screen decides the
    /// element and the geometry once; this paints it, and repaints it in place
    /// when the player switches theme. Paint only: it never moves, resizes or
    /// re-anchors the rect (a theme changes how a screen is painted, never how
    /// it is laid out), so the layout is identical under every theme.
    ///
    /// <para>Paint = the sprite shape (rounded rect, pill, disc, or the
    /// Collar &amp; Tag dog bone), the fill (flat or a vertical gradient), the
    /// rim band, the drop shadow, a glossy highlight, an embossed paw, and the
    /// collar band with studs, all procedural and rendered through the default
    /// UI material (device-safe, #291). The tap target is the Image's full rect
    /// under every theme, including a bone's knob notches.</para>
    ///
    /// <para>#957: where the approved vector kit (#842) draws the element
    /// (<see cref="UiChromeKit"/>: buttons, chip, name tag, panel shell, content
    /// cards), the theme's kit sprite is drawn instead, as a sliced child Image
    /// whose artboard hangs around the rect (rim on every side, shadow below).
    /// The procedural paint stays underneath, fully transparent, as the
    /// fallback: when the sprite cannot load it is painted exactly as
    /// before.</para>
    ///
    /// <para>#961: the close button and the welcome pop-up's round portrait
    /// rings are kit pieces too. A ring is hollow
    /// (<see cref="UiKitSprite.Hollow"/>), so its fill, the portrait, stays
    /// visible in the opening; only the procedural rim and Collar &amp; Tag's
    /// outer step are hidden under the art.</para>
    /// </summary>
    public sealed class ThemedElement : MonoBehaviour
    {
        // --- Paint constants (paint thicknesses and fractions, not layout) ---
        public const string HighlightName = "Themed Highlight";
        public const string PawName = "Themed Paw";
        public const string CollarBandName = "Themed Collar Band";
        public const string KitSpriteName = "Themed Kit Sprite";

        private const float HiddenAlpha = 0f;
        private const float UnitScale = 1f;

        private const float HighlightAlpha = 0.38f;
        private const float HighlightInsetPx = 8f;
        private const float HighlightTopInsetPx = 6f;
        private const float HighlightBottomShare = 0.5f;
        private const float HighlightRadiusShare = 0.3f;
        private const float DiscRadiusDivisor = 2f;
        private const float NoRimOverride = -1f;

        private const float PawSpriteRadiusPx = 16f;
        private const float PawAlpha = 0.6f;

        private const float CollarBandTopInsetPx = 12f;
        private const float CollarBandHeightPx = 16f;
        private const float CollarBandSideInsetPx = 18f;
        private const float CollarBandRadiusPx = 8f;
        private const int StudCount = 5;
        private const float StudDiameterPx = 8f;
        private const float StudPitchDivisorOffset = 1f;

        // Toe/pad boxes of the paw, as fractions of the tag (min x, min y, max x, max y).
        private static readonly Vector4[] PawBoxes =
        {
            new Vector4(0.28f, 0.16f, 0.72f, 0.52f),
            new Vector4(0.12f, 0.50f, 0.30f, 0.72f),
            new Vector4(0.30f, 0.62f, 0.48f, 0.86f),
            new Vector4(0.52f, 0.62f, 0.70f, 0.86f),
            new Vector4(0.70f, 0.50f, 0.88f, 0.72f),
        };

        private static readonly HashSet<ThemedElement> Live = new HashSet<ThemedElement>();

        [SerializeField] private UiElement element;
        [SerializeField] private float heightPx;
        [SerializeField] private float radiusPx;
        [SerializeField] private float rimOverridePx = NoRimOverride;
        [SerializeField] private bool pinned;
        [SerializeField] private UiThemeId pinnedTheme;

        private Image image;
        private UiVerticalGradient gradient;

        public UiElement Element => element;

        /// <summary>The style this element is painted with right now: the active
        /// theme's, or, for a pinned preview, its own theme's.</summary>
        public UiElementStyle CurrentStyle => UiThemes.For(CurrentTheme).Style(element);

        /// <summary>The theme this element is painted in right now.</summary>
        public UiThemeId CurrentTheme => pinned ? pinnedTheme : UiTheme.Active;

        /// <summary>Paints this element in <paramref name="theme"/> whatever the
        /// active theme is, so Settings can preview a theme it is not using. A
        /// pinned element never repaints on a switch.</summary>
        public ThemedElement PinTheme(UiThemeId theme)
        {
            pinned = true;
            pinnedTheme = theme;
            Repaint();
            return this;
        }

        /// <summary>A placement that wants its own rim thickness (a portrait's
        /// thicker ring) sets it here; the theme still picks the colour and the
        /// shape. Negative means the theme's own width.</summary>
        public ThemedElement WithRimWidth(float widthPx)
        {
            rimOverridePx = widthPx;
            Repaint();
            return this;
        }

        public Image Image => image != null ? image : (image = GetComponent<Image>());

        /// <summary>Paints <paramref name="target"/> as <paramref name="element"/>.
        /// <paramref name="heightPx"/> sizes pills, discs and bones;
        /// <paramref name="radiusPx"/> rounds a rounded rect. Idempotent: calling
        /// it again on the same Image re-binds and repaints.</summary>
        public static ThemedElement Apply(Image target, UiElement element, float heightPx, float radiusPx)
        {
            var themed = target.GetComponent<ThemedElement>();
            if (themed == null)
            {
                themed = target.gameObject.AddComponent<ThemedElement>();
            }

            themed.image = target;
            themed.element = element;
            themed.heightPx = heightPx;
            themed.radiusPx = radiusPx;
            Live.Add(themed);
            themed.Repaint();
            return themed;
        }

        /// <summary>A pill, disc or bone of <paramref name="heightPx"/>: whichever
        /// shape the active theme gives this element.</summary>
        public static ThemedElement ApplyShaped(Image target, UiElement element, float heightPx)
        {
            return Apply(target, element, heightPx, heightPx / DiscRadiusDivisor);
        }

        /// <summary>A rounded rect of corner radius <paramref name="radiusPx"/>.</summary>
        public static ThemedElement ApplyRounded(Image target, UiElement element, float radiusPx)
        {
            return Apply(target, element, radiusPx * DiscRadiusDivisor, radiusPx);
        }

        /// <summary>Repaints every live themed element in place.</summary>
        public static void RepaintAll()
        {
            var snapshot = new List<ThemedElement>(Live);
            foreach (var themed in snapshot)
            {
                if (themed == null)
                {
                    Live.Remove(themed);
                    continue;
                }

                themed.Repaint();
            }
        }

        /// <summary>Re-points this element at another role (a button going
        /// grey when it cannot be afforded) and repaints it and the labels that
        /// take their colour from it.</summary>
        public void SetElement(UiElement newElement)
        {
            element = newElement;
            Repaint();
            ThemedText.RepaintFollowing(this);
        }

        public void Repaint()
        {
            var target = Image;
            if (target == null)
            {
                return;
            }

            var style = CurrentStyle;
            var kit = KitSprite(out var kitInfo);
            var fromKit = kit != null;
            var shape = style.Shape;
            var radius = shape == UiShape.RoundedRect && radiusPx > 0f ? radiusPx : heightPx / DiscRadiusDivisor;

            if (shape == UiShape.Bone)
            {
                target.sprite = CandyChromeUgui.BoneSprite(heightPx);
            }
            else
            {
                target.sprite = CandyChromeUgui.RoundedSprite(radius);
            }

            target.type = Image.Type.Sliced;

            // Gradient first, shadow second: a mesh effect after the gradient
            // copies its colours into the shadow's mesh, which then overrides
            // them with the shadow colour.
            if (gradient == null)
            {
                gradient = GetComponent<UiVerticalGradient>();
                if (gradient == null)
                {
                    gradient = gameObject.AddComponent<UiVerticalGradient>();
                }
            }

            var top = UiTheme.ToColor(style.FillTop);
            var bottom = UiTheme.ToColor(style.FillBottom);
            // Drawn from the kit, the procedural fill stays as the (invisible)
            // tap target; its shadow and gradient take the fill's alpha.
            // #961: a hollow frame (a portrait ring) keeps its fill visible,
            // since that fill is the portrait the ring's opening shows.
            target.color = fromKit && !kitInfo.Hollow ? Hidden(top) : top;
            gradient.Set(top, bottom);
            gradient.enabled = style.IsGradient;

            var shadowColor = UiTheme.ToColor(style.ShadowColor);
            shadowColor.a = style.ShadowAlpha;
            CandyChromeUgui.AddShadow(gameObject, shadowColor, style.ShadowOffsetPx);

            var rimRadius = shape == UiShape.Bone ? heightPx / DiscRadiusDivisor : radius;
            ThemedRim.Apply(gameObject, rimRadius, style, rimOverridePx);
            if (fromKit)
            {
                // The rim (and #961: a two-step ring's outer step) is in the
                // kit art; the bands keep their geometry.
                ThemedRim.Hide(gameObject);
            }

            ApplyHighlight(style.HasHighlight && !fromKit, radius);
            // #958: the kit's Bone Coin has no paw; the paw is fallback paint only.
            ApplyPaw(style.HasPaw && !fromKit, UiTheme.ToColor(Doggiehood.Core.Art.ColorRgb.Parse(UiThemes.PawHex)));
            ApplyCollarBand(style.Decoration == UiDecoration.CollarBandWithStuds, fromKit);
            ApplyKit(kit, kitInfo);
        }

        // The active (or pinned) theme's kit sprite for this element, or null
        // when the kit does not draw it or the sprite cannot load.
        private Sprite KitSprite(out UiKitSprite info)
        {
            if (!UiChromeKit.TryGet(CurrentTheme, element, heightPx, out info))
            {
                return null;
            }

            return ChromeKitSprites.Load(info);
        }

        // The kit art: a sliced child stretched to the rect plus the sprite's
        // artboard margins (scaled with a fixed-height piece), always first so
        // labels, studs and icons draw over it. Created on first need and kept,
        // hidden, when the sprite is missing so a switch never churns objects.
        private void ApplyKit(Sprite sprite, UiKitSprite info)
        {
            var art = ChildImage(KitSpriteName, sprite != null);
            if (art == null)
            {
                return;
            }

            art.gameObject.SetActive(sprite != null);
            if (sprite == null)
            {
                return;
            }

            var scale = info.ScaleFor(heightPx);
            var rect = art.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-info.MarginLeft * scale, -info.MarginBottom * scale);
            rect.offsetMax = new Vector2(info.MarginRight * scale, info.MarginTop * scale);
            art.sprite = sprite;
            art.type = Image.Type.Sliced;
            art.pixelsPerUnitMultiplier = UnitScale / scale;
            art.color = Color.white;
            art.raycastTarget = false;
            rect.SetAsFirstSibling();
        }

        private static Color Hidden(Color color)
        {
            color.a = HiddenAlpha;
            return color;
        }

        private void ApplyHighlight(bool on, float radius)
        {
            var highlight = ChildImage(HighlightName, on);
            if (highlight == null)
            {
                return;
            }

            highlight.gameObject.SetActive(on);
            if (!on)
            {
                return;
            }

            var rect = highlight.rectTransform;
            rect.anchorMin = new Vector2(0f, HighlightBottomShare);
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(HighlightInsetPx, 0f);
            rect.offsetMax = new Vector2(-HighlightInsetPx, -HighlightTopInsetPx);
            highlight.sprite = CandyChromeUgui.RoundedSprite(Mathf.Max(1f, Mathf.Min(radius, heightPx * HighlightRadiusShare)));
            highlight.type = Image.Type.Sliced;
            highlight.color = new Color(1f, 1f, 1f, HighlightAlpha);
        }

        private void ApplyPaw(bool on, Color color)
        {
            var paw = ChildRect(PawName, on);
            if (paw == null)
            {
                return;
            }

            paw.gameObject.SetActive(on);
            if (!on)
            {
                return;
            }

            Stretch(paw);
            color.a = PawAlpha;
            for (var i = 0; i < PawBoxes.Length; i++)
            {
                var name = "Paw " + i;
                var child = paw.Find(name);
                Image toe;
                if (child == null)
                {
                    var go = new GameObject(name, typeof(RectTransform));
                    go.transform.SetParent(paw, false);
                    toe = go.AddComponent<Image>();
                    toe.raycastTarget = false;
                }
                else
                {
                    toe = child.GetComponent<Image>();
                }

                var box = PawBoxes[i];
                toe.rectTransform.anchorMin = new Vector2(box.x, box.y);
                toe.rectTransform.anchorMax = new Vector2(box.z, box.w);
                toe.rectTransform.offsetMin = Vector2.zero;
                toe.rectTransform.offsetMax = Vector2.zero;
                toe.sprite = CandyChromeUgui.RoundedSprite(PawSpriteRadiusPx);
                toe.type = Image.Type.Sliced;
                toe.color = color;
            }
        }

        // #957: drawn from the kit, the band is baked into the panel art (so it
        // is hidden here) but the studs are not, so they are placed on it from
        // the kit's stud sprite, centred at sixths of the band like before.
        private void ApplyCollarBand(bool on, bool fromKit)
        {
            var band = ChildImage(CollarBandName, on);
            if (band == null)
            {
                return;
            }

            band.gameObject.SetActive(on);
            if (!on)
            {
                return;
            }

            var rect = band.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(CollarBandSideInsetPx, -(CollarBandTopInsetPx + CollarBandHeightPx));
            rect.offsetMax = new Vector2(-CollarBandSideInsetPx, -CollarBandTopInsetPx);
            band.sprite = CandyChromeUgui.RoundedSprite(CollarBandRadiusPx);
            band.type = Image.Type.Sliced;
            var bandColor = UiTheme.ToColor(Doggiehood.Core.Art.ColorRgb.Parse(UiThemes.CollarBandHex));
            band.color = fromKit ? Hidden(bandColor) : bandColor;

            Sprite studArt = null;
            if (fromKit && UiChromeKit.TryGetCollarStud(CurrentTheme, out var studInfo))
            {
                studArt = ChromeKitSprites.Load(studInfo);
            }

            var studColor = studArt != null
                ? Color.white
                : UiTheme.ToColor(Doggiehood.Core.Art.ColorRgb.Parse(UiThemes.CollarStudHex));
            for (var i = 0; i < StudCount; i++)
            {
                var name = "Stud " + i;
                var child = rect.Find(name);
                Image stud;
                if (child == null)
                {
                    var go = new GameObject(name, typeof(RectTransform));
                    go.transform.SetParent(rect, false);
                    stud = go.AddComponent<Image>();
                    stud.raycastTarget = false;
                }
                else
                {
                    stud = child.GetComponent<Image>();
                }

                var share = (i + StudPitchDivisorOffset) / (StudCount + StudPitchDivisorOffset);
                stud.rectTransform.anchorMin = new Vector2(share, 0.5f);
                stud.rectTransform.anchorMax = new Vector2(share, 0.5f);
                stud.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                stud.rectTransform.sizeDelta = new Vector2(StudDiameterPx, StudDiameterPx);
                stud.rectTransform.anchoredPosition = Vector2.zero;
                stud.sprite = studArt != null ? studArt : CandyChromeUgui.RoundedSprite(StudDiameterPx / DiscRadiusDivisor);
                stud.type = studArt != null ? Image.Type.Simple : Image.Type.Sliced;
                stud.color = studColor;
            }
        }

        // A decor child, created on first need and kept (hidden) afterwards so a
        // theme switch never churns objects.
        private Image ChildImage(string name, bool create)
        {
            var child = transform.Find(name);
            if (child == null)
            {
                if (!create)
                {
                    return null;
                }

                var go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(transform, false);
                go.transform.SetAsFirstSibling();
                var created = go.AddComponent<Image>();
                created.raycastTarget = false;
                return created;
            }

            return child.GetComponent<Image>();
        }

        private RectTransform ChildRect(string name, bool create)
        {
            var child = transform.Find(name);
            if (child == null)
            {
                if (!create)
                {
                    return null;
                }

                var go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(transform, false);
                go.transform.SetAsFirstSibling();
                return (RectTransform)go.transform;
            }

            return (RectTransform)child;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
