using System.Collections.Generic;
using Doggiehood.Core.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #966: marks a UGUI <see cref="Text"/> as one text role (heading, button,
    /// name tag, body) and sets its font and colour from the active theme,
    /// repainting live on a switch. The font size and the rect are the
    /// screen's own and never change. When it sits on a button it can take its
    /// colour from that button's <see cref="ThemedElement"/>, so a label on a
    /// red bone is white and on a cream bone is navy, whatever the theme.
    /// </summary>
    public sealed class ThemedText : MonoBehaviour
    {
        private static readonly HashSet<ThemedText> Live = new HashSet<ThemedText>();

        [SerializeField] private UiTextRole role;
        [SerializeField] private ThemedElement colorSource;
        [SerializeField] private bool pinned;
        [SerializeField] private UiThemeId pinnedTheme;

        public UiTextRole Role => role;

        public static ThemedText Apply(Text text, UiTextRole role, ThemedElement colorSource = null)
        {
            var themed = text.GetComponent<ThemedText>();
            if (themed == null)
            {
                themed = text.gameObject.AddComponent<ThemedText>();
            }

            themed.role = role;
            themed.colorSource = colorSource;
            Live.Add(themed);
            themed.Repaint();
            return themed;
        }

        /// <summary>Paints this label in <paramref name="theme"/> whatever the
        /// active theme is (a Settings theme-card preview).</summary>
        public ThemedText PinTheme(UiThemeId theme)
        {
            pinned = true;
            pinnedTheme = theme;
            Repaint();
            return this;
        }

        public static void RepaintAll()
        {
            var snapshot = new List<ThemedText>(Live);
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

        /// <summary>Repaints just the labels whose colour follows
        /// <paramref name="source"/> (after it changed role).</summary>
        public static void RepaintFollowing(ThemedElement source)
        {
            foreach (var themed in new List<ThemedText>(Live))
            {
                if (themed != null && themed.colorSource == source)
                {
                    themed.Repaint();
                }
            }
        }

        public void Repaint()
        {
            var text = GetComponent<Text>();
            if (text == null)
            {
                return;
            }

            var definition = pinned ? UiThemes.For(pinnedTheme) : UiTheme.Definition;
            var style = definition.Text(role);
            text.font = UiTheme.LoadFont(style.FontResource);
            text.color = colorSource != null
                ? UiTheme.ToColor(colorSource.CurrentStyle.TextColor)
                : UiTheme.ToColor(style.Color);
        }
    }
}
