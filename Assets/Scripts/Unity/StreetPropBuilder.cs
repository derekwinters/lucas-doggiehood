using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.World;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #812: draws the street props. Core decides every one: which, where and which way it faces
    /// (<see cref="StreetPropLayout"/>). This only puts the in-use model there
    /// (<see cref="StreetPropModels"/>), or a graybox block of its plan size when the model can't
    /// load, under one "StreetProps" container at the world root. The lantern's glass is drawn
    /// with its emission off (docs/specs/world/world-art.md#street-props).
    /// </summary>
    public static class StreetPropBuilder
    {
        public const string ContainerName = "StreetProps";
        public const string PropNamePrefix = "StreetProp - ";
        public const string ModelChildName = "Model";
        public const string BlockChildName = "Block";

        /// <summary>The emission switches of the materials glTFast imports with: the built-in
        /// shaders' keyword and colour, and the shader graphs' factor.</summary>
        public const string EmissionKeyword = "_EMISSION";
        public const string EmissionColorProperty = "_EmissionColor";
        public const string EmissiveFactorProperty = "emissiveFactor";

        /// <summary>
        /// Redraws every prop of <paramref name="state"/> in the "StreetProps" container under
        /// <paramref name="root"/>, creating the container the first time and keeping it after,
        /// so a redraw never replaces anything else in the world.
        /// </summary>
        public static Transform Rebuild(Transform root, GameState state, bool forceFallback)
        {
            var container = root.Find(ContainerName);
            if (container == null)
            {
                container = new GameObject(ContainerName).transform;
                container.SetParent(root, false);
            }

            foreach (var child in container.Cast<Transform>().ToList())
            {
                Destroy(child.gameObject);
            }

            var models = forceFallback ? new Dictionary<StreetPropKind, GameObject>() : LoadModels();
            Material unlitGlass = null;
            var props = StreetPropLayout.For(state);
            for (var i = 0; i < props.Count; i++)
            {
                var prop = props[i];
                var view = new GameObject(PropNamePrefix + prop.Kind + " " + i).transform;
                view.SetParent(container, false);
                view.position = new Vector3((float)prop.Position.X, 0f, (float)prop.Position.Z);
                view.rotation = Quaternion.Euler(0f, (float)prop.YawDegrees, 0f);
                if (models.TryGetValue(prop.Kind, out var model))
                {
                    var instance = Object.Instantiate(model, view, false);
                    instance.name = ModelChildName;

                    // #975: the prop's levels beside its model, as its Core family gives them.
                    var family = ModelLod.ForStreetProp(prop.Kind);
                    var lod0Path = StreetPropModels.ResourcePath(prop.Kind);
                    LodGroups.Wire(view.gameObject, instance, family,
                        level => ModelLod.LevelResourcePath(family, lod0Path, level), nestUnderLod0: false);
                    if (prop.Kind == StreetPropKind.LampPost)
                    {
                        unlitGlass = TurnOffGlass(view.gameObject, unlitGlass);
                    }
                }
                else
                {
                    BuildBlock(view, prop.Kind);
                }
            }

            return container;
        }

        /// <summary>Whether <paramref name="material"/> glows: its emission keyword is on, or its
        /// emission colour or factor is not black.</summary>
        public static bool IsEmissive(Material material)
        {
            if (material.IsKeywordEnabled(EmissionKeyword))
            {
                return true;
            }

            return new[] { EmissionColorProperty, EmissiveFactorProperty }
                .Any(p => material.HasProperty(p) && material.GetColor(p).maxColorComponent > 0f);
        }

        private static Dictionary<StreetPropKind, GameObject> LoadModels()
        {
            var models = new Dictionary<StreetPropKind, GameObject>();
            foreach (var kind in StreetPropModels.All)
            {
                var model = Resources.Load<GameObject>(StreetPropModels.ResourcePath(kind));
                if (model != null)
                {
                    models[kind] = model;
                }
            }

            return models;
        }

        /// <summary>Swaps the lantern's glass for <paramref name="unlit"/>, a copy with its
        /// emission off (made from the first lantern drawn and shared by the rest).</summary>
        private static Material TurnOffGlass(GameObject lamp, Material unlit)
        {
            foreach (var renderer in lamp.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                var changed = false;
                for (var k = 0; k < materials.Length; k++)
                {
                    if (materials[k] == null || !materials[k].name.StartsWith(StreetPropModels.LampGlassMaterialName))
                    {
                        continue;
                    }

                    if (unlit == null)
                    {
                        unlit = new Material(materials[k]) { name = materials[k].name };
                        unlit.DisableKeyword(EmissionKeyword);
                        unlit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                        foreach (var property in new[] { EmissionColorProperty, EmissiveFactorProperty })
                        {
                            if (unlit.HasProperty(property))
                            {
                                unlit.SetColor(property, Color.black);
                            }
                        }
                    }

                    materials[k] = unlit;
                    changed = true;
                }

                if (changed)
                {
                    renderer.sharedMaterials = materials;
                }
            }

            return unlit;
        }

        /// <summary>The graybox stand-in: a block of the prop's plan size and height, standing on
        /// the ground, with no collider so it never catches a tap.</summary>
        private static void BuildBlock(Transform view, StreetPropKind kind)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = BlockChildName;
            Destroy(block.GetComponent<Collider>());
            var height = (float)StreetPropModels.Height(kind);
            block.transform.SetParent(view, false);
            block.transform.localPosition = new Vector3(0f, height / 2f, 0f);
            block.transform.localScale = new Vector3(
                (float)StreetPropModels.Width(kind), height, (float)StreetPropModels.Depth(kind));
            var renderer = block.GetComponent<Renderer>();
            renderer.sharedMaterial = new Material(Shader.Find("Standard"))
            {
                color = CoreColors.FromHex(Palette.StreetHex),
            };
        }

        private static void Destroy(Object target)
        {
            if (Application.isPlaying)
            {
                Object.Destroy(target);
            }
            else
            {
                Object.DestroyImmediate(target);
            }
        }
    }
}
