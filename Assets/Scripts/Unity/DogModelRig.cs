using System;
using System.Collections.Generic;
using Doggiehood.Core.Art;
using Doggiehood.Core.Dogs;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace Doggiehood.Unity
{
    /// <summary>
    /// A dog's own breed model (#922), shared by <see cref="DogView"/>, the
    /// lost puppy (<see cref="LostItemView"/>) and the profile portrait
    /// (<see cref="PortraitSubjects"/>). The Core <see cref="DogModelCatalog"/>
    /// names what to load and <see cref="DogSizes"/> how big to draw it; this
    /// only does it with Unity APIs.
    ///
    /// Layout: a "Body" root scaled to the breed's game scale, holding a
    /// full-detail and a low-detail child. Each child carries an Animator with
    /// the model instance under it, renamed to the breed's armature name: the
    /// motion file's clips are generic (Mecanim) clips whose curve paths start
    /// at that node, so the same clips drive both models. Clips play through a
    /// manually evaluated PlayableGraph (one clip playable per Animator, kept on
    /// the same time), because glTFast's import makes no AnimatorController.
    /// Time is kept here: a looping clip wraps, a one-shot clip holds its last
    /// frame and reports <see cref="CurrentClipFinished"/>.
    /// </summary>
    public sealed class DogModelRig : IDisposable
    {
        public const string BodyName = "Body";
        public const string FullDetailName = "FullDetail";
        public const string LowDetailName = "LowDetail";

        private const string PreviewClipPrefix = "__preview__";

        /// <summary>How far before its end a finished one-shot clip is held
        /// (seconds): well under one 30 fps frame.</summary>
        private const double OneShotHoldSeconds = 1e-3;

        private readonly GameObject fullDetail;
        private readonly GameObject lowDetail;
        private readonly Dictionary<DogClip, AnimationClip> clips = new Dictionary<DogClip, AnimationClip>();
        private readonly List<Animator> animators = new List<Animator>();
        private readonly List<AnimationPlayableOutput> outputs = new List<AnimationPlayableOutput>();
        private readonly List<AnimationClipPlayable> playables = new List<AnimationClipPlayable>();
        private PlayableGraph graph;
        private AnimationClip currentClip;

        /// <summary>The "Body" root, scaled to the breed's game scale.</summary>
        public GameObject Root { get; }

        /// <summary>The model instance currently shown (full or low detail).</summary>
        public GameObject ActiveModel => (IsLowDetail && lowDetail != null ? lowDetail : fullDetail).transform.GetChild(0).gameObject;

        public bool IsLowDetail { get; private set; }

        /// <summary>True when the breed's motion clips loaded.</summary>
        public bool HasAnimation => graph.IsValid();

        public DogClip CurrentClip { get; private set; }

        public double CurrentTime { get; private set; }

        public float CurrentClipLength => currentClip != null ? currentClip.length : 0f;

        /// <summary>True once a one-shot clip has reached its end (it then
        /// holds its last frame). A looping clip never finishes.</summary>
        public bool CurrentClipFinished =>
            currentClip != null && !DogClips.Loops(CurrentClip) && CurrentTime >= currentClip.length;

        /// <summary>The name of the clip playing, or null with no animation.</summary>
        public string CurrentClipName => currentClip != null ? currentClip.name : null;

        private DogModelRig(GameObject root, GameObject fullDetail, GameObject lowDetail)
        {
            Root = root;
            this.fullDetail = fullDetail;
            this.lowDetail = lowDetail;
        }

        /// <summary>Builds the breed's model under <paramref name="parent"/>, or
        /// returns null (and builds nothing) when its model can't load, so the
        /// caller can fall back to its graybox.</summary>
        public static DogModelRig TryCreate(Breed breed, CoatColor coat, bool isPuppy, Transform parent, string graphName)
        {
            var model = Resources.Load<GameObject>(DogModelCatalog.ModelResourcePath(breed, coat));
            if (model == null)
            {
                return null;
            }

            var root = new GameObject(BodyName);
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * DogSizes.Scale(breed, isPuppy);

            var full = AddDetail(root.transform, FullDetailName, model, DogModelCatalog.ArmatureName(breed));

            GameObject low = null;
            var lodModel = Resources.Load<GameObject>(DogModelCatalog.LodResourcePath(breed));
            if (lodModel != null)
            {
                low = AddDetail(root.transform, LowDetailName, lodModel, DogModelCatalog.ArmatureName(breed));
                WearLowDetailCoat(low, breed, coat);
                low.SetActive(false);
            }

            var rig = new DogModelRig(root, full, low);
            rig.SetupAnimation(breed, graphName);
            return rig;
        }

        private static GameObject AddDetail(Transform root, string name, GameObject model, string armatureName)
        {
            var detail = new GameObject(name);
            detail.transform.SetParent(root, false);
            var animator = detail.AddComponent<Animator>();
            var instance = Object.Instantiate(model, detail.transform);
            instance.name = armatureName;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            // The model arrived after the Animator: bind its curves to it now.
            animator.Rebind();
            return detail;
        }

        /// <summary>The LOD file is exported in the default coat only; another
        /// coat swaps in its own low-detail colour texture on cloned materials.</summary>
        private static void WearLowDetailCoat(GameObject low, Breed breed, CoatColor coat)
        {
            if (DogModelCatalog.ModelCoat(breed, coat) == CoatColor.Default)
            {
                return;
            }

            var texture = Resources.Load<Texture2D>(DogModelCatalog.LodColorTextureResourcePath(breed, coat));
            if (texture == null)
            {
                return;
            }

            var defaultName = DogModelCatalog.LodColorTextureName(breed, CoatColor.Default);
            foreach (var renderer in low.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                var changed = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null)
                    {
                        continue;
                    }

                    foreach (var property in materials[i].GetTexturePropertyNames())
                    {
                        var current = materials[i].GetTexture(property);
                        if (current != null && current.name == defaultName)
                        {
                            if (!changed)
                            {
                                materials = (Material[])materials.Clone();
                                changed = true;
                            }

                            materials[i] = new Material(materials[i]);
                            materials[i].SetTexture(property, texture);
                        }
                    }
                }

                if (changed)
                {
                    renderer.sharedMaterials = materials;
                }
            }
        }

        private void SetupAnimation(Breed breed, string graphName)
        {
            foreach (var clip in Resources.LoadAll<AnimationClip>(DogModelCatalog.AnimationResourcePath(breed)))
            {
                if (clip == null || clip.name.StartsWith(PreviewClipPrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (DogClip known in Enum.GetValues(typeof(DogClip)))
                {
                    if (clip.name == DogClips.Name(known))
                    {
                        clips[known] = clip;
                    }
                }
            }

            if (!clips.ContainsKey(DogClip.Idle))
            {
                return;
            }

            animators.Add(fullDetail.GetComponent<Animator>());
            if (lowDetail != null)
            {
                animators.Add(lowDetail.GetComponent<Animator>());
            }

            graph = PlayableGraph.Create(graphName);
            // Manual: the owner advances time through Tick, identically in
            // Play mode and in EditMode tests.
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            foreach (var animator in animators)
            {
                outputs.Add(AnimationPlayableOutput.Create(graph, animator.gameObject.name, animator));
            }

            Play(DogClip.Idle);
            graph.Play();
            graph.Evaluate(0f);
        }

        /// <summary>Starts <paramref name="clip"/> from its first frame. A clip
        /// the breed lacks is ignored (the current one keeps playing).</summary>
        public void Play(DogClip clip)
        {
            if (!graph.IsValid() || !clips.TryGetValue(clip, out var animationClip))
            {
                return;
            }

            foreach (var playable in playables)
            {
                playable.Destroy();
            }

            playables.Clear();
            for (var i = 0; i < outputs.Count; i++)
            {
                var playable = AnimationClipPlayable.Create(graph, animationClip);
                outputs[i].SetSourcePlayable(playable);
                playables.Add(playable);
            }

            currentClip = animationClip;
            CurrentClip = clip;
            CurrentTime = 0.0;
            Apply();
        }

        /// <summary>Advances the clip by <paramref name="deltaTime"/> seconds at
        /// <paramref name="rate"/> × speed, wrapping a loop and holding a
        /// one-shot on its last frame.</summary>
        public void Tick(float deltaTime, float rate)
        {
            if (!graph.IsValid() || currentClip == null)
            {
                return;
            }

            var length = (double)currentClip.length;
            var time = CurrentTime + deltaTime * rate;
            if (length > 0.0)
            {
                time = DogClips.Loops(CurrentClip) ? time % length : Math.Min(time, length);
            }

            CurrentTime = time;
            Apply();
        }

        private void Apply()
        {
            // glTFast's Mecanim import marks every clip loopTime, so sampling
            // a finished one-shot exactly at its length would wrap it to its
            // first frame: hold it just short of the end instead.
            var sampleTime = DogClips.Loops(CurrentClip)
                ? CurrentTime
                : Math.Min(CurrentTime, Math.Max(0.0, CurrentClipLength - OneShotHoldSeconds));
            foreach (var playable in playables)
            {
                playable.SetTime(sampleTime);
            }

            graph.Evaluate(0f);
        }

        /// <summary>Shows the low-detail model instead of the full one (and
        /// back). Both stay on the same clip and time.</summary>
        public void SetLowDetail(bool low)
        {
            if (lowDetail == null || low == IsLowDetail)
            {
                return;
            }

            IsLowDetail = low;
            fullDetail.SetActive(!low);
            lowDetail.SetActive(low);
            if (graph.IsValid())
            {
                Apply();
            }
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
