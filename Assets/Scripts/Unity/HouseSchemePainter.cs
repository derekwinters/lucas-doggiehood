using System.Collections.Generic;
using Doggiehood.Core.Art;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// Repaints a built Blender house (its base and pieces) from the colour
    /// scheme Core resolved for it (#906). Which materials take which colour
    /// is Core's (<see cref="HouseColourScheme.TryGetMaterialHex"/>); this only
    /// swaps in a tinted copy of each matching material. The roof's neutral
    /// mask is tinted the same way, since the colour multiplies the base map.
    /// The view never chooses a colour on its own.
    /// </summary>
    public static class HouseSchemePainter
    {
        /// <summary>Resources key of the copied colour-schemes.json.</summary>
        public const string SchemesResource = "colour-schemes";

        /// <summary>The base-colour properties a house material may carry:
        /// glTFast's own shaders, URP Lit, and the built-in Standard shader.
        /// Every one present is set.</summary>
        public static readonly string[] ColourProperties = { "baseColorFactor", "_BaseColor", "_Color" };

        private static HouseColourSchemes schemes;

        // One tinted copy per (imported material, scheme), shared by every house
        // in that scheme; and each copy's imported original, so a repaint starts
        // from the original rather than from another scheme's copy.
        private static readonly Dictionary<(Material, int), Material> Painted = new Dictionary<(Material, int), Material>();
        private static readonly Dictionary<Material, Material> OriginalOf = new Dictionary<Material, Material>();

        public static HouseColourSchemes Schemes
        {
            get
            {
                if (schemes == null)
                {
                    var asset = Resources.Load<TextAsset>(SchemesResource);
                    schemes = HouseColourSchemes.Parse(asset.text);
                }

                return schemes;
            }
        }

        /// <summary>Paints every scheme-slot material under <paramref name="root"/>
        /// from <paramref name="schemeId"/>; an unknown id paints the default scheme.</summary>
        public static void Paint(GameObject root, int schemeId)
        {
            var scheme = Schemes.Get(schemeId);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                var changed = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    var current = materials[i];
                    if (current == null || !scheme.TryGetMaterialHex(current.name, out var hex)) continue;
                    var original = OriginalOf.TryGetValue(current, out var o) ? o : current;
                    materials[i] = PaintedCopy(original, scheme.Id, hex);
                    changed = true;
                }

                if (changed) renderer.sharedMaterials = materials;
            }
        }

        private static Material PaintedCopy(Material original, int schemeId, string hex)
        {
            if (Painted.TryGetValue((original, schemeId), out var copy) && copy != null) return copy;
            copy = new Material(original) { name = original.name };
            var colour = CoreColors.FromHex(hex);
            foreach (var property in ColourProperties)
                if (copy.HasProperty(property)) copy.SetColor(property, colour);
            Painted[(original, schemeId)] = copy;
            OriginalOf[copy] = original;
            return copy;
        }
    }
}
