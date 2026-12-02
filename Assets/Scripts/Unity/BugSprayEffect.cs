using System.Collections.Generic;
using Doggiehood.Core.Quests;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #927: what the player sees when they spray a house with a bug problem —
    /// a short mist puffs over the roof and the swarm's bugs scatter up and
    /// away (Core's <see cref="BugSwarmFlight.ScatterPosition"/>), wings still
    /// beating; when the spray has played it removes itself. It is feedback
    /// only: the quest already completed on the tap, and nothing here carries
    /// a collider, so it can never take a tap (#670: one house tap does
    /// exactly one thing). Time is advanced by <see cref="Tick"/>, identically
    /// in Play mode and in EditMode tests.
    /// </summary>
    public sealed class BugSprayEffect : MonoBehaviour
    {
        // The mist: a ring of puffs around the swarm that swell and fade back
        // to nothing over the spray, drifting up a little.
        private const int MistPuffCount = 8;
        private const float MistRingRadius = 0.7f;
        private const float MistPuffMaxSize = 1.1f;
        private const float MistRise = 0.8f;

        // A pale spray-white, clearly not the alert magenta of the marker.
        private static readonly Color MistColor = new Color(0.9f, 0.97f, 1f);

        private readonly List<Transform> bugs = new List<Transform>();
        private readonly List<Transform> mistPuffs = new List<Transform>();
        private BugFlightPoint[] starts;
        private BugWingFlap wings;
        private float swarmHeight;
        private float elapsed;

        public int HouseId { get; private set; }

        /// <summary>The scattering bugs, in Core's bug order.</summary>
        public IReadOnlyList<Transform> Bugs => bugs;

        public IReadOnlyList<Transform> MistPuffs => mistPuffs;

        /// <summary>Starts the spray at <paramref name="position"/> (the
        /// marker's base above the roof), taking over the swarm's
        /// <paramref name="swarmBugs"/> from where they were
        /// (<paramref name="startPoints"/>, relative to the swarm's centre
        /// <paramref name="height"/> above the base) and their wing beat.</summary>
        public static BugSprayEffect Play(int houseId, Transform parent, Vector3 position, float height,
            IReadOnlyList<Transform> swarmBugs, BugFlightPoint[] startPoints, BugWingFlap wingFlap)
        {
            var root = new GameObject("BugSpray - house " + houseId);
            root.transform.SetParent(parent);
            root.transform.position = position;

            var effect = root.AddComponent<BugSprayEffect>();
            effect.HouseId = houseId;
            effect.swarmHeight = height;
            effect.starts = startPoints;
            effect.wings = wingFlap;

            foreach (var bug in swarmBugs)
            {
                bug.SetParent(root.transform, true);
                effect.bugs.Add(bug);
            }

            for (var i = 0; i < MistPuffCount; i++)
            {
                var angle = 2f * Mathf.PI * i / MistPuffCount;
                var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                puff.name = "SprayMist " + i;
                puff.transform.SetParent(root.transform, false);
                puff.transform.localPosition = new Vector3(
                    Mathf.Cos(angle) * MistRingRadius, height, Mathf.Sin(angle) * MistRingRadius);
                FeedbackOnly.RemoveCollider(puff);
                FeedbackOnly.Paint(puff, MistColor);
                effect.mistPuffs.Add(puff.transform);
            }

            effect.Apply();
            return effect;
        }

        /// <summary>Advances the spray by <paramref name="deltaTime"/> seconds,
        /// removing it once it has played.</summary>
        public void Tick(float deltaTime)
        {
            elapsed += deltaTime;
            wings?.Tick(deltaTime);
            if (BugSwarmFlight.IsSprayFinished(elapsed))
            {
                wings?.Dispose();
                wings = null;
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                }
                else
                {
                    DestroyImmediate(gameObject);
                }

                return;
            }

            Apply();
        }

        private void Update()
        {
            if (Application.isPlaying)
            {
                Tick(Time.deltaTime);
            }
        }

        private void OnDestroy()
        {
            wings?.Dispose();
        }

        private void Apply()
        {
            var progress = BugSwarmFlight.ScatterProgress(elapsed);
            for (var i = 0; i < bugs.Count; i++)
            {
                var p = BugSwarmFlight.ScatterPosition(starts[i], progress);
                bugs[i].localPosition = new Vector3(p.X, swarmHeight + p.Y, p.Z);
            }

            // Swell then fade: zero at the start and the end of the spray.
            var size = MistPuffMaxSize * Mathf.Sin(Mathf.PI * progress);
            foreach (var puff in mistPuffs)
            {
                puff.localScale = Vector3.one * size;
                var local = puff.localPosition;
                local.y = swarmHeight + MistRise * progress;
                puff.localPosition = local;
            }
        }
    }
}
