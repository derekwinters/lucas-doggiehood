using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #975: builds a model's LODGroup from Core's decision. Which levels a model has, and the
    /// screen height each one stops at, come from <see cref="ModelLod"/> (derived from
    /// <see cref="LodSwitch"/>'s 35 px and 12 px switch points); nothing here is tuned per model.
    /// The group's size is LOD0's world height, so the engine's screen-relative height is that
    /// height over the view height, exactly as the spec reads (Derek, 2026-12-04). A level
    /// instance never carries a collider: the one tap collider stays on the interactable root,
    /// fitted to LOD0, so what a tap hits never changes between levels. Cross-fade is used only
    /// where every level's shader has the LOD cross-fade keyword; otherwise the switch is instant.
    /// </summary>
    public static class LodGroups
    {
        /// <summary>A level instance's name prefix: "LodLevel1", "LodLevel2".</summary>
        public const string LevelNamePrefix = "LodLevel";

        /// <summary>The built-in shader keyword that marks LOD cross-fade support.</summary>
        public const string CrossFadeKeyword = "LOD_FADE_CROSSFADE";

        /// <summary>The quality LOD bias under which the engine switches exactly at Core's heights.</summary>
        public const float LiteralLodBias = 1f;

        public static string LevelName(int level) => LevelNamePrefix + level;

        /// <summary>Sets the quality LOD bias to <see cref="LiteralLodBias"/>, so a model switches
        /// at Core's on-screen heights whatever quality level the device picked.</summary>
        public static void UseLiteralSwitchHeights()
        {
            QualitySettings.lodBias = LiteralLodBias;
        }

        /// <summary>Whether <paramref name="transform"/> is, or sits under, a LOD1/LOD2 instance.</summary>
        public static bool IsAboveLod0(Transform transform)
        {
            for (var t = transform; t != null; t = t.parent)
            {
                if (t.name.StartsWith(LevelNamePrefix, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Loads and places levels 1.. of a model whose LOD0 instance is <paramref name="lod0"/>, as
        /// many as Core gives <paramref name="family"/>. With <paramref name="nestUnderLod0"/> each
        /// level goes under LOD0 itself at its origin (LOD0 is its own host, in a shared container);
        /// otherwise beside LOD0 with LOD0's local pose. Returns [LOD0, LOD1, ...], or null (having
        /// placed nothing) when a level can't load.
        /// </summary>
        public static List<GameObject> AddLevels(GameObject lod0, LodFamily family, Func<int, string> levelResourcePath,
            bool nestUnderLod0)
        {
            var levels = new List<GameObject> { lod0 };
            for (var level = 1; level < ModelLod.MeshLevelCount(family); level++)
            {
                var model = Resources.Load<GameObject>(levelResourcePath(level));
                if (model == null)
                {
                    foreach (var placed in levels.Skip(1))
                    {
                        DestroyObject(placed);
                    }

                    return null;
                }

                levels.Add(Place(lod0, model, level, nestUnderLod0));
            }

            return levels;
        }

        /// <summary>Instantiates one level of a model, named <see cref="LevelName"/>, at LOD0's pose.</summary>
        public static GameObject Place(GameObject lod0, GameObject levelModel, int level, bool nestUnderLod0)
        {
            var parent = nestUnderLod0 ? lod0.transform : lod0.transform.parent;
            var instance = Object.Instantiate(levelModel, parent, false);
            instance.name = LevelName(level);
            if (nestUnderLod0)
            {
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
            }
            else
            {
                instance.transform.localPosition = lod0.transform.localPosition;
                instance.transform.localRotation = lod0.transform.localRotation;
                instance.transform.localScale = lod0.transform.localScale;
            }

            RemoveColliders(instance);
            return instance;
        }

        /// <summary>The renderers of each level: LOD0's own (not those of a level nested under it),
        /// then each level's.</summary>
        public static List<IReadOnlyList<Renderer>> RenderersOf(IReadOnlyList<GameObject> levels)
        {
            var result = new List<IReadOnlyList<Renderer>>();
            for (var i = 0; i < levels.Count; i++)
            {
                var renderers = levels[i].GetComponentsInChildren<Renderer>(true);
                result.Add(i == 0 ? renderers.Where(r => !IsAboveLod0(r.transform)).ToArray() : renderers);
            }

            return result;
        }

        /// <summary>
        /// Adds levels to <paramref name="lod0"/> (<see cref="AddLevels"/>) and builds the LODGroup on
        /// <paramref name="host"/>. Returns null, adding nothing, for a family Core gives no LODGroup
        /// or when a level can't load (the model then shows LOD0 at every zoom).
        /// </summary>
        public static LODGroup Wire(GameObject host, GameObject lod0, LodFamily family, Func<int, string> levelResourcePath,
            bool nestUnderLod0)
        {
            if (!ModelLod.HasLodGroup(family))
            {
                return null;
            }

            var levels = AddLevels(lod0, family, levelResourcePath, nestUnderLod0);
            return levels == null ? null : Build(host, family, RenderersOf(levels));
        }

        /// <summary>
        /// Builds <paramref name="host"/>'s LODGroup from each level's renderers (LOD0 first), at the
        /// screen heights Core gives <paramref name="family"/>. Returns null, adding nothing, for a
        /// family with no LODGroup, or when the levels given are not the levels Core expects.
        /// </summary>
        public static LODGroup Build(GameObject host, LodFamily family, IReadOnlyList<IReadOnlyList<Renderer>> levels)
        {
            var transitions = ModelLod.ScreenTransitions(family);
            if (transitions.Count == 0 || levels.Count != transitions.Count || levels[0].Count == 0)
            {
                return null;
            }

            var lods = new LOD[levels.Count];
            for (var i = 0; i < levels.Count; i++)
            {
                lods[i] = new LOD(transitions[i], levels[i].ToArray());
            }

            var group = host.GetComponent<LODGroup>();
            if (group == null)
            {
                group = host.AddComponent<LODGroup>();
            }

            group.SetLODs(lods);
            var bounds = WorldBounds(levels[0]);
            group.localReferencePoint = host.transform.InverseTransformPoint(bounds.center);
            group.size = bounds.size.y / LargestScale(host.transform);
            var crossFade = levels.All(level => level.All(SupportsCrossFade));
            group.fadeMode = crossFade ? LODFadeMode.CrossFade : LODFadeMode.None;
            group.animateCrossFading = crossFade;
            return group;
        }

        /// <summary>Whether every material on <paramref name="renderer"/> has a shader with the LOD
        /// cross-fade keyword.</summary>
        public static bool SupportsCrossFade(Renderer renderer)
        {
            var materials = renderer.sharedMaterials;
            return materials.Length > 0 && materials.All(m =>
                m != null && m.shader != null && m.shader.keywordSpace.FindKeyword(CrossFadeKeyword).isValid);
        }

        private static Bounds WorldBounds(IReadOnlyList<Renderer> renderers)
        {
            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Count; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }

        private static float LargestScale(Transform transform)
        {
            var scale = transform.lossyScale;
            return Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        }

        private static void RemoveColliders(GameObject go)
        {
            foreach (var collider in go.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying)
                {
                    Object.Destroy(collider);
                }
                else
                {
                    Object.DestroyImmediate(collider);
                }
            }
        }

        private static void DestroyObject(GameObject target)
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
