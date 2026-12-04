using System;
using System.Collections.Generic;
using Doggiehood.Core.Art;
using Doggiehood.Core.Quests;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #927: builds one bug from the approved model (#334) and plays the
    /// swarm's looping WingFlap clip. Like <see cref="DogModelRig"/>, the
    /// Animator sits on the parent of the export's root node, because the
    /// clip's curve paths start there — but unlike a dog's mesh-only model
    /// file, the bug's file imports its clip, so glTFast keeps a wrapper above
    /// the root node and that wrapper is the parent. The clip plays through a manually evaluated PlayableGraph (one
    /// clip playable per bug, each started at its own point in the loop so the
    /// swarm's wings do not beat together). Time is advanced by
    /// <see cref="Tick"/>, identically in Play mode and in EditMode tests.
    /// </summary>
    public sealed class BugWingFlap : IDisposable
    {
        private const string PreviewClipPrefix = "__preview__";

        private readonly List<AnimationClipPlayable> playables = new List<AnimationClipPlayable>();
        private readonly List<double> startOffsets = new List<double>();
        private readonly AnimationClip clip;
        private PlayableGraph graph;
        private double time;

        private BugWingFlap(AnimationClip clip, string graphName)
        {
            this.clip = clip;
            graph = PlayableGraph.Create(graphName);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        }

        /// <summary>Puts the approved bug model under <paramref name="holder"/>
        /// and returns true, or builds nothing and returns false when the model
        /// cannot load (the caller then draws its graybox stand-in).</summary>
        public static bool TryAddModel(Transform holder)
        {
            var model = Resources.Load<GameObject>(PestModelCatalog.BugResourcePath);
            if (model == null)
            {
                return false;
            }

            var instance = Object.Instantiate(model, holder);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one * BugSwarmFlight.BugModelScale;
            Rig(instance);

            // #975: LOD1 and LOD2 (#1032) beside it, each keeping both wing nodes at LOD0's
            // pivots and carrying its own Animator, so WingFlap beats on every level. The bug is
            // always drawn; if a level can't load it keeps LOD0 at every zoom.
            var levels = new List<GameObject> { instance };
            for (var level = 1; level < ModelLod.MeshLevelCount(LodFamily.PestBug); level++)
            {
                var levelModel = Resources.Load<GameObject>(
                    ModelLod.LevelResourcePath(LodFamily.PestBug, PestModelCatalog.BugResourcePath, level));
                if (levelModel == null)
                {
                    for (var i = 1; i < levels.Count; i++)
                    {
                        Object.DestroyImmediate(levels[i]);
                    }

                    return true;
                }

                var wrapper = new GameObject(LodGroups.LevelName(level));
                wrapper.transform.SetParent(holder, false);
                wrapper.transform.localScale = instance.transform.localScale;
                var levelInstance = Object.Instantiate(levelModel, wrapper.transform);
                levelInstance.transform.localPosition = Vector3.zero;
                levelInstance.transform.localRotation = Quaternion.identity;
                Rig(levelInstance);
                levels.Add(wrapper);
            }

            LodGroups.Build(holder.gameObject, LodFamily.PestBug, LodGroups.RenderersOf(levels));
            return true;
        }

        /// <summary>Readies one imported bug model for WingFlap: no import Animator, Animation
        /// or collider, and one Animator on its root node's parent.</summary>
        private static void Rig(GameObject instance)
        {
            // Replace whatever Animator the import put on the instance with
            // the one placed below; two would only compete.
            foreach (var nested in instance.GetComponentsInChildren<Animator>(true))
            {
                Object.DestroyImmediate(nested);
            }

            foreach (var legacy in instance.GetComponentsInChildren<Animation>(true))
            {
                Object.DestroyImmediate(legacy);
            }

            // Feedback only: never a tap target.
            foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(collider);
            }

            // The clip's curve paths start at the export's root node, so the
            // Animator goes on that node's parent. glTFast imports an animated
            // model with a wrapper above the root node as the prefab root (the
            // clips are relative to it); a model without animation is the root
            // node itself, so its holder is the parent.
            var rootNode = FindRootNode(instance.transform);
            var animator = rootNode.parent.gameObject.AddComponent<Animator>();
            animator.Rebind();
        }

        private static Transform FindRootNode(Transform instance)
        {
            foreach (Transform child in instance)
            {
                if (child.name == PestModelCatalog.BugRootNodeName
                    && child.Find(PestModelCatalog.BugBodyNodeName) != null)
                {
                    return child;
                }
            }

            instance.name = PestModelCatalog.BugRootNodeName;
            return instance;
        }

        /// <summary>Plays WingFlap on every holder that carries an Animator, or
        /// returns null when the clip did not load.</summary>
        public static BugWingFlap Create(IReadOnlyList<Transform> holders, string graphName)
        {
            var clip = LoadWingFlap();
            if (clip == null)
            {
                return null;
            }

            var flap = new BugWingFlap(clip, graphName);
            for (var i = 0; i < holders.Count; i++)
            {
                // #975: one Animator per level of detail, all on the bug's own beat.
                foreach (var animator in holders[i].GetComponentsInChildren<Animator>(true))
                {
                    var output = AnimationPlayableOutput.Create(flap.graph, holders[i].name, animator);
                    var playable = AnimationClipPlayable.Create(flap.graph, clip);
                    output.SetSourcePlayable(playable);
                    flap.playables.Add(playable);
                    flap.startOffsets.Add(BugSwarmFlight.WingFlapStartFraction(i) * (double)clip.length);
                }
            }

            flap.graph.Play();
            flap.Apply();
            return flap;
        }

        private static AnimationClip LoadWingFlap()
        {
            foreach (var candidate in Resources.LoadAll<AnimationClip>(PestModelCatalog.BugResourcePath))
            {
                if (candidate != null
                    && !candidate.name.StartsWith(PreviewClipPrefix, StringComparison.Ordinal)
                    && candidate.name == PestModelCatalog.WingFlapClipName)
                {
                    return candidate;
                }
            }

            return null;
        }

        /// <summary>Advances every bug's wing beat by <paramref name="deltaTime"/>
        /// seconds, looping.</summary>
        public void Tick(float deltaTime)
        {
            if (!graph.IsValid())
            {
                return;
            }

            time += deltaTime;
            Apply();
        }

        private void Apply()
        {
            var length = (double)clip.length;
            for (var i = 0; i < playables.Count; i++)
            {
                var t = time + startOffsets[i];
                playables[i].SetTime(length > 0.0 ? t % length : 0.0);
            }

            graph.Evaluate(0f);
        }

        public void Dispose()
        {
            if (graph.IsValid())
            {
                graph.Destroy();
            }
        }
    }
}
