using System;
using System.Collections.Generic;

namespace Doggiehood.Core.Ui
{
    /// <summary>#966: the list of UI themes the player can pick between, which
    /// is the default, and how a theme is named on screen and in the save.
    /// docs/specs/world/art-style.md.</summary>
    public static class UiThemeRegistry
    {
        private const string CollarAndTagSaveKey = "collar-and-tag";
        private const string JellyToyboxSaveKey = "jelly-toybox";
        private const string CollarAndTagName = "Collar & Tag";
        private const string JellyToyboxName = "Jelly Toybox";

        private static readonly UiThemeId[] Themes = { UiThemeId.CollarAndTag, UiThemeId.JellyToybox };

        /// <summary>Every selectable theme, in the order Settings lists them.</summary>
        public static IReadOnlyList<UiThemeId> All => Themes;

        /// <summary>The theme a new game, or a save with no theme line, uses.</summary>
        public static UiThemeId Default => UiThemeId.CollarAndTag;

        public static string DisplayName(UiThemeId id)
        {
            switch (id)
            {
                case UiThemeId.JellyToybox:
                    return JellyToyboxName;
                default:
                    return CollarAndTagName;
            }
        }

        /// <summary>The stable key written to the save (never the display name).</summary>
        public static string SaveKey(UiThemeId id)
        {
            switch (id)
            {
                case UiThemeId.JellyToybox:
                    return JellyToyboxSaveKey;
                default:
                    return CollarAndTagSaveKey;
            }
        }

        /// <summary>Reads a save key; false for an empty, null or unknown key.</summary>
        public static bool TryParseSaveKey(string key, out UiThemeId id)
        {
            foreach (var theme in Themes)
            {
                if (string.Equals(SaveKey(theme), key, StringComparison.Ordinal))
                {
                    id = theme;
                    return true;
                }
            }

            id = Default;
            return false;
        }
    }
}
