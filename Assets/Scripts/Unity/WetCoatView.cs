using Doggiehood.Core.Art;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #921: shows a wet dog's coat — slightly darker and glossier, by Core's
    /// <see cref="WetCoat"/> — on the coat (fur) materials of its model, both
    /// detail levels. It is a per-renderer material property override, not a
    /// material swap or a new texture, so it works on every coat of every
    /// breed and drying off simply clears it.
    /// </summary>
    public static class WetCoatView
    {
        /// <summary>The kit names every coat material DH_Dog_Fur_*; the eyes,
        /// nose and other trim stay as they are.</summary>
        public const string CoatMaterialMarker = "Fur";

        /// <summary>The base-colour properties a coat material may carry:
        /// glTFast's own shaders, URP Lit, and the built-in Standard shader.</summary>
        private static readonly string[] ColourProperties = { "baseColorFactor", "_BaseColor", "_Color" };

        /// <summary>glTFast's roughness (1 − smoothness).</summary>
        private const string RoughnessProperty = "roughnessFactor";

        /// <summary>Smoothness on the built-in Standard shader and on URP Lit.</summary>
        private static readonly string[] SmoothnessProperties = { "_Glossiness", "_Smoothness" };

        private const float FullyRough = 1f;

        /// <summary>Shows <paramref name="dog"/>'s coat wet or dry.</summary>
        public static void Apply(GameObject dog, bool wet)
        {
            foreach (var renderer in dog.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (!IsCoat(materials[i]))
                    {
                        continue;
                    }

                    var block = new MaterialPropertyBlock();
                    if (wet)
                    {
                        Wet(materials[i], block);
                    }

                    // An empty block clears the override: the dry coat as imported.
                    renderer.SetPropertyBlock(block, i);
                }
            }
        }

        /// <summary>Whether any coat material under <paramref name="dog"/> is
        /// showing the wet look. For tests.</summary>
        public static bool IsShowingWet(GameObject dog)
        {
            foreach (var renderer in dog.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (IsCoat(materials[i]) && renderer.HasPropertyBlock())
                    {
                        var block = new MaterialPropertyBlock();
                        renderer.GetPropertyBlock(block, i);
                        if (!block.isEmpty)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static bool IsCoat(Material material) =>
            material != null && material.name.Contains(CoatMaterialMarker);

        private static void Wet(Material material, MaterialPropertyBlock block)
        {
            foreach (var property in ColourProperties)
            {
                if (material.HasProperty(property))
                {
                    var dry = material.GetColor(property);
                    var (r, g, b) = WetCoat.Darken(dry.r, dry.g, dry.b);
                    block.SetColor(property, new Color(r, g, b, dry.a));
                }
            }

            if (material.HasProperty(RoughnessProperty))
            {
                var drySmoothness = FullyRough - material.GetFloat(RoughnessProperty);
                block.SetFloat(RoughnessProperty, FullyRough - WetCoat.Glossier(drySmoothness));
            }

            foreach (var property in SmoothnessProperties)
            {
                if (material.HasProperty(property))
                {
                    block.SetFloat(property, WetCoat.Glossier(material.GetFloat(property)));
                }
            }
        }
    }
}
