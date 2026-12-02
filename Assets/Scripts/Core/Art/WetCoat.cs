using System;

namespace Doggiehood.Core.Art
{
    /// <summary>
    /// #921: how a wet dog's coat looks — slightly darker and glossier, from
    /// leaving its pool until its shake ends. A change to the coat material's
    /// own colour and smoothness, not a new texture set, so it works on every
    /// coat of every breed. First-pass figures: the exact look is a taste call
    /// for Derek and Lucas.
    /// </summary>
    public static class WetCoat
    {
        /// <summary>A wet coat's colour is the dry colour times this.</summary>
        public const float Darkening = 0.7f;

        /// <summary>How far a wet coat's smoothness moves from dry toward
        /// fully glossy (1).</summary>
        public const float GlossGain = 0.5f;

        private const float FullyGlossy = 1f;

        /// <summary>The wet colour of a dry colour's red, green and blue.</summary>
        public static (float R, float G, float B) Darken(float r, float g, float b) =>
            (r * Darkening, g * Darkening, b * Darkening);

        /// <summary>The wet smoothness (0 matte .. 1 glossy) of a dry one.</summary>
        public static float Glossier(float smoothness)
        {
            var dry = Math.Min(FullyGlossy, Math.Max(0f, smoothness));
            return dry + (FullyGlossy - dry) * GlossGain;
        }
    }
}
