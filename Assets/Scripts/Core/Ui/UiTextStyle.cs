using Doggiehood.Core.Art;

namespace Doggiehood.Core.Ui
{
    /// <summary>#966: the font (a <see cref="UiFontResources"/> name) and colour
    /// a theme gives a text role.</summary>
    public readonly struct UiTextStyle
    {
        public UiTextStyle(string fontResource, string color)
        {
            FontResource = fontResource;
            Color = ColorRgb.Parse(color);
        }

        public string FontResource { get; }

        public ColorRgb Color { get; }
    }
}
