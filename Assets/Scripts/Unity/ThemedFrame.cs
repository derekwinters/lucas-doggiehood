using System.Collections.Generic;
using Doggiehood.Core.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #966: frames a <see cref="RawImage"/> (a render-texture snapshot, which has
    /// no rounded fill of its own) with the active theme's rim for one element,
    /// repainting live on a theme switch. The snapshot itself and the rect are
    /// untouched.
    ///
    /// <para>#962: where the approved art (#847) has a square frame for the
    /// element (<see cref="UiChromeKit.TryGetFrame"/>: the profile portrait,
    /// the house thumbnail, the resident avatars), the theme's frame sprite is
    /// drawn instead, as a sliced child hanging around the box: the frame is
    /// hollow, so the live render shows through its opening. The procedural
    /// rim stays underneath, invisible, as the fallback: when the sprite cannot
    /// load it is painted exactly as before.</para>
    /// </summary>
    public sealed class ThemedFrame : MonoBehaviour
    {
        private const float NoRimOverride = -1f;
        private const float UnitScale = 1f;

        private static readonly HashSet<ThemedFrame> Live = new HashSet<ThemedFrame>();

        [SerializeField] private UiElement element;

        public UiElement Element => element;

        public static ThemedFrame Apply(RawImage target, UiElement element)
        {
            var frame = target.GetComponent<ThemedFrame>();
            if (frame == null)
            {
                frame = target.gameObject.AddComponent<ThemedFrame>();
            }

            frame.element = element;
            Live.Add(frame);
            frame.Repaint();
            return frame;
        }

        public static void RepaintAll()
        {
            foreach (var frame in new List<ThemedFrame>(Live))
            {
                if (frame == null)
                {
                    Live.Remove(frame);
                    continue;
                }

                frame.Repaint();
            }
        }

        public void Repaint()
        {
            ThemedRim.Apply(gameObject, CandyChromeUgui.FrameCornerRadiusPx, UiTheme.Style(element), NoRimOverride);

            Sprite art = null;
            if (UiChromeKit.TryGetFrame(UiTheme.Active, element, out var info))
            {
                art = ChromeKitSprites.Load(info);
            }

            if (art != null)
            {
                // Both bands (and Collar & Tag's outer step) are in the art.
                ThemedRim.Hide(gameObject);
            }

            ApplyKit(art, info);
        }

        // The frame art: a sliced child stretched to the box plus the frame's
        // margins (the bands), drawn over the render, which shows through the
        // hollow opening. Created on first need and kept, hidden, when the
        // sprite is missing so a switch never churns objects.
        private void ApplyKit(Sprite sprite, UiKitSprite info)
        {
            var child = transform.Find(ThemedElement.KitSpriteName);
            if (child == null)
            {
                if (sprite == null)
                {
                    return;
                }

                var go = new GameObject(ThemedElement.KitSpriteName, typeof(RectTransform));
                go.transform.SetParent(transform, false);
                child = go.transform;
                child.gameObject.AddComponent<Image>();
            }

            var art = child.GetComponent<Image>();
            art.gameObject.SetActive(sprite != null);
            if (sprite == null)
            {
                return;
            }

            var rect = art.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-info.MarginLeft, -info.MarginBottom);
            rect.offsetMax = new Vector2(info.MarginRight, info.MarginTop);
            art.sprite = sprite;
            art.type = Image.Type.Sliced;
            art.pixelsPerUnitMultiplier = UnitScale;
            art.color = Color.white;
            art.raycastTarget = false;
        }
    }
}
