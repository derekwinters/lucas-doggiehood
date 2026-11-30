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
    /// </summary>
    public sealed class ThemedFrame : MonoBehaviour
    {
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
            ThemedRim.Apply(gameObject, CandyChromeUgui.FrameCornerRadiusPx, UiTheme.Style(element), -1f);
        }
    }
}
