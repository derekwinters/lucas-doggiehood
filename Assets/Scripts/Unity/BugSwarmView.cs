using System.Collections.Generic;
using Doggiehood.Core.Quests;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// The visible bug problem on a house (#53/#157/#331/#927): a swarm of the
    /// approved bug model (#334), wings flapping, flying a loose loop on top
    /// of a thin bright beacon post that rises clear of the affected house, so
    /// a first-time player can immediately tell which house needs spraying.
    /// It sits above the house's ACTUAL roofline (measured from the house's
    /// renderers) rather than a blind fixed height, so a tall roof can neither
    /// swallow it nor occlude it under the 45-degree ortho camera.
    ///
    /// Where each bug flies is Core's call (<see cref="BugSwarmFlight"/>,
    /// which keeps every bug on its house); this view only places the models.
    /// Purely feedback — the house itself is the tap target (its tap routes to
    /// Core's SprayHouse); nothing here carries a collider. When the house is
    /// sprayed, <see cref="Spray"/> hands the bugs to a
    /// <see cref="BugSprayEffect"/> and removes the marker.
    /// </summary>
    public sealed class BugSwarmView : MonoBehaviour
    {
        // The beacon post: from RoofClearance above the measured roof up to
        // the swarm, so part of the marker always pokes into open sky (#331).
        // #927 restyles it as a thin post so the bugs are the subject.
        private const float RoofClearance = 0.6f;
        private const float BeaconHeight = 2.6f;
        private const float BeaconThickness = 0.12f;

        // Only drawn if the bug model fails to load, so the marker never
        // silently disappears.
        private const float GrayboxBugSize = 0.6f;

        // Bright alert magenta — deliberately off the house/grass/sky palette
        // so it can't blend into the scene; guarded by the legibility test
        // in QuestDirectorTests.
        private static readonly Color PestAlertColor = new Color(1f, 0.25f, 0.7f);

        private readonly List<Transform> bugs = new List<Transform>();
        private BugWingFlap wings;
        private float flightSeconds;

        public int HouseId { get; private set; }

        /// <summary>The bugs, in Core's bug order.</summary>
        public IReadOnlyList<Transform> Bugs => bugs;

        public static BugSwarmView Spawn(int houseId, Transform houseTransform, Transform parent)
        {
            var root = new GameObject("BugSwarm - house " + houseId);
            root.transform.SetParent(parent);

            // Sit above the house's real roofline, not a blind fixed height, so
            // the marker is never sunk into or hidden by the roof mesh.
            var baseY = RoofTopOf(houseTransform) + RoofClearance;
            root.transform.position = new Vector3(
                houseTransform.position.x, baseY, houseTransform.position.z);

            var beacon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beacon.name = "Beacon";
            beacon.transform.SetParent(root.transform, false);
            beacon.transform.localScale = new Vector3(BeaconThickness, BeaconHeight, BeaconThickness);
            beacon.transform.localPosition = new Vector3(0f, BeaconHeight / 2f, 0f);
            FeedbackOnly.RemoveCollider(beacon);
            FeedbackOnly.Paint(beacon, PestAlertColor);

            var view = root.AddComponent<BugSwarmView>();
            view.HouseId = houseId;

            for (var i = 0; i < BugSwarmFlight.BugCount; i++)
            {
                var bug = new GameObject("Bug " + i);
                bug.transform.SetParent(root.transform, false);
                if (!BugWingFlap.TryAddModel(bug.transform))
                {
                    AddGrayboxBug(bug.transform);
                }

                view.bugs.Add(bug.transform);
            }

            view.wings = BugWingFlap.Create(view.bugs, root.name);
            view.Place();
            return view;
        }

        /// <summary>Advances the swarm's flight and wing beat by
        /// <paramref name="deltaTime"/> seconds.</summary>
        public void Tick(float deltaTime)
        {
            flightSeconds += deltaTime;
            Place();
            wings?.Tick(deltaTime);
        }

        /// <summary>#927: the house was sprayed. Plays the mist and scatter over
        /// it with this swarm's bugs, and removes the marker.</summary>
        public BugSprayEffect Spray()
        {
            var starts = new BugFlightPoint[bugs.Count];
            for (var i = 0; i < bugs.Count; i++)
            {
                starts[i] = BugSwarmFlight.Position(i, flightSeconds);
            }

            var effect = BugSprayEffect.Play(
                HouseId, transform.parent, transform.position, BeaconHeight, bugs, starts, wings);

            // The effect owns the bugs and their wing beat now.
            bugs.Clear();
            wings = null;

            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }

            return effect;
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

        private void Place()
        {
            for (var i = 0; i < bugs.Count; i++)
            {
                var p = BugSwarmFlight.Position(i, flightSeconds);
                bugs[i].localPosition = new Vector3(p.X, BeaconHeight + p.Y, p.Z);
                bugs[i].localRotation = Quaternion.Euler(0f, BugSwarmFlight.HeadingYawDegrees(i, flightSeconds), 0f);
            }
        }

        private static void AddGrayboxBug(Transform holder)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "GrayboxBug";
            cube.transform.SetParent(holder, false);
            cube.transform.localScale = Vector3.one * GrayboxBugSize;
            FeedbackOnly.RemoveCollider(cube);
            FeedbackOnly.Paint(cube, PestAlertColor);
        }

        /// <summary>The world-space top of the house's mesh (its roofline), so
        /// the marker can be placed clear of it. Falls back to the house's own
        /// Y if the house has no renderers yet.</summary>
        private static float RoofTopOf(Transform houseTransform)
        {
            var renderers = houseTransform.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return houseTransform.position.y;
            }

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds.max.y;
        }
    }

    /// <summary>Shared by the bug marker and its spray: primitives drawn as
    /// pure feedback, never a tap target.</summary>
    internal static class FeedbackOnly
    {
        public static void RemoveCollider(GameObject go)
        {
            var collider = go.GetComponent<Collider>();
            if (collider == null)
            {
                return;
            }

            // Immediate in both modes: a deferred Destroy would leave the
            // collider able to take a tap for the rest of this frame.
            Object.DestroyImmediate(collider);
        }

        public static void Paint(GameObject go, Color color)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = new Material(renderer.sharedMaterial) { color = color };
        }
    }
}
