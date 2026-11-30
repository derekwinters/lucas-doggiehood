using System;
using Doggiehood.Core.Art;
using Doggiehood.Core.Ui;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #966: the active UI theme, and the boundary between Core's engine-free
    /// theme paint (<see cref="UiThemes"/>) and Unity colours and fonts.
    /// Switching it repaints every themed element and label that exists, live,
    /// with no rebuild; it changes paint only, never layout or game state
    /// (docs/specs/world/art-style.md invariants).
    /// </summary>
    public static class UiTheme
    {
        private static UiThemeId active = UiThemeRegistry.Default;

        /// <summary>Raised after a switch has repainted everything.</summary>
        public static event Action Changed;

        public static UiThemeId Active => active;

        public static UiThemeDefinition Definition => UiThemes.For(active);

        /// <summary>Makes <paramref name="id"/> the active theme and repaints
        /// every themed element and label in place. A no-op when it is
        /// already active.</summary>
        public static void Set(UiThemeId id)
        {
            if (id == active)
            {
                return;
            }

            active = id;
            ThemedElement.RepaintAll();
            ThemedFrame.RepaintAll();
            ThemedText.RepaintAll();
            Changed?.Invoke();
        }

        /// <summary>Back to the default theme, silently. For boot and for test
        /// teardown, so one test's theme never leaks into the next.</summary>
        public static void ResetToDefault()
        {
            active = UiThemeRegistry.Default;
        }

        public static UiElementStyle Style(UiElement element)
        {
            return Definition.Style(element);
        }

        public static Color ToColor(ColorRgb color)
        {
            return new Color(color.R, color.G, color.B, 1f);
        }

        /// <summary>The font the active theme gives a text role, falling back
        /// to the always-bundled face if a themed font is missing so a text
        /// never renders blank.</summary>
        public static Font FontFor(UiTextRole role)
        {
            return LoadFont(Definition.Text(role).FontResource);
        }

        public static Font LoadFont(string resourceName)
        {
            var font = Resources.Load<Font>(resourceName);
            return font != null ? font : Resources.Load<Font>(UiFontResources.Fallback);
        }
    }
}
