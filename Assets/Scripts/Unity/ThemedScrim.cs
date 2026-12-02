using Doggiehood.Core.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #957: paints a modal's scrim (the dim behind a centred panel) from the
    /// vector kit's shared scrim swatch. The scrim is not themed: one flat
    /// swatch baked at <see cref="UiChromeKit.ScrimAlpha"/>, faded for a screen
    /// that dims less. When the swatch cannot load, the scrim is the screen's
    /// own flat dim colour, exactly as before. Paint only: the scrim's rect and
    /// its tap-to-dismiss are the screen's.
    /// </summary>
    public static class ThemedScrim
    {
        /// <summary>Paints <paramref name="image"/> as the scrim at the dim of
        /// <paramref name="screenDim"/> (its alpha), which is also the flat
        /// fallback colour.</summary>
        public static void Apply(Image image, Color screenDim)
        {
            var swatch = ChromeKitSprites.Load(UiChromeKit.Scrim);
            if (swatch == null)
            {
                image.sprite = null;
                image.color = screenDim;
                return;
            }

            image.sprite = swatch;
            image.type = Image.Type.Simple;
            image.color = new Color(1f, 1f, 1f, Mathf.Clamp01(screenDim.a / UiChromeKit.ScrimAlpha));
        }
    }
}
