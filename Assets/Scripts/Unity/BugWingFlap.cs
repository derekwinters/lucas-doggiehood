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
    /// swarm's looping WingFlap clip. Mirrors <see cref="DogModelRig"/>: each
    /// bug is a holder with an Animator and the model instance under it,
    /// named after the export's root node because the clip's curve paths start
    /// there; the clip plays through a manually evaluated PlayableGraph (one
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

            var animator = holder.gameObject.AddComponent<Animator>();
            var instance = Object.Instantiate(model, holder);
            instance.name = PestModelCatalog.BugRootNodeName;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one * BugSwarmFlight.BugModelScale;

            // The holder's Animator is the one that plays the clip; anything
            // the import put on the instance would only compete with it.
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

            animator.Rebind();
            return true;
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
                var animator = holders[i].GetComponent<Animator>();
                if (animator == null)
                {
                    continue;
                }

                var output = AnimationPlayableOutput.Create(flap.graph, holders[i].name, animator);
                var playable = AnimationClipPlayable.Create(flap.graph, clip);
                output.SetSourcePlayable(playable);
                flap.playables.Add(playable);
                flap.startOffsets.Add(BugSwarmFlight.WingFlapStartFraction(i) * (double)clip.length);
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
