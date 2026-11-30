using System.Collections.Generic;

namespace Doggiehood.Core.Ui
{
    /// <summary>#966: one theme's paint for every <see cref="UiElement"/> and
    /// every <see cref="UiTextRole"/>. Built by <see cref="UiThemes"/>.</summary>
    public sealed class UiThemeDefinition
    {
        private readonly Dictionary<UiElement, UiElementStyle> elements;
        private readonly Dictionary<UiTextRole, UiTextStyle> texts;

        public UiThemeDefinition(
            UiThemeId id,
            Dictionary<UiElement, UiElementStyle> elements,
            Dictionary<UiTextRole, UiTextStyle> texts)
        {
            Id = id;
            this.elements = elements;
            this.texts = texts;
        }

        public UiThemeId Id { get; }

        public bool TryGetStyle(UiElement element, out UiElementStyle style)
        {
            return elements.TryGetValue(element, out style);
        }

        public bool TryGetText(UiTextRole role, out UiTextStyle style)
        {
            return texts.TryGetValue(role, out style);
        }

        /// <summary>The style of an element; every element is defined in every
        /// theme (a test enforces it), so this throws only on a broken
        /// theme.</summary>
        public UiElementStyle Style(UiElement element)
        {
            return elements[element];
        }

        public UiTextStyle Text(UiTextRole role)
        {
            return texts[role];
        }
    }
}
