using System;
using Doggiehood.Core.Art;
using Doggiehood.Core.Audio;
using Doggiehood.Core.World;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// Scene-side tap target for a delivered gift package (#471). Same
    /// pass-through stub shape as <see cref="HouseView"/>/<see cref="EmptyLotView"/>:
    /// tap handling is a stub until a package interaction is designed. Before
    /// this existed the delivered package carried no <see cref="IInteractable"/>,
    /// so <see cref="TapRouter"/>'s <c>GetComponentInParent&lt;IInteractable&gt;()</c>
    /// lookup returned null and the tap was silently swallowed; TapCount/Tapped
    /// let tests observe that the package now routes.
    ///
    /// #930: the package is the approved Blender parcel (#410), and it HOPS:
    /// the truck hands it over at its stop (<see cref="Drop"/>), it waits for
    /// the rear door to open, travels in an arc from the back of the truck to
    /// the doorstep, and lands. Landing is what completes the quest — the
    /// delivered callback runs then, exactly once. The package owns its own
    /// hop (on the same Core <see cref="DeliveryDropOff"/> timing the truck
    /// uses for its door), so a truck torn down mid-stop can't strand the
    /// delivery; and if the hop itself can't run, the package lands straight
    /// away so the gift still arrives and the quest still completes (#677).
    ///
    /// #703: the package is also TRANSIENT — once it has landed it shows for a
    /// short beat and then removes itself, collider and all. The beat is owned
    /// HERE, on the package, so neither the truck's teardown (the package is
    /// parented to the world root so it can outlive the truck) nor quest
    /// completion can strand it. The durations and the "has it elapsed"
    /// decisions live in Core (<see cref="DeliveredPackageLifetime"/>,
    /// <see cref="DeliveryDropOff"/>); this layer only feeds them frame deltas,
    /// places the package, and performs the destruction.
    /// </summary>
    public sealed class PackageView : MonoBehaviour, IInteractable
    {
        // The graybox fallback (only drawn if the model can't load): the
        // pre-#930 0.6 m cube, resting on the ground with its centre at half
        // its size.
        private const float GrayboxSize = 0.6f;
        private const float GrayboxCentreHeight = GrayboxSize / 2f;

        // The tap box's centre sits this fraction of the parcel's height up,
        // so the box rests on the ground like the model it covers.
        private const float ColliderCentreHeightFraction = 0.5f;

        /// <summary>
        /// Test seam mirroring <see cref="DeliveryTruckView.ForcePrimitiveFallback"/>:
        /// forces the graybox cube, the branch a null <c>Resources.Load</c>
        /// takes. Left <c>false</c> in normal play.
        /// </summary>
        public static bool ForcePrimitiveFallback { get; set; }

        /// <summary>
        /// #677 test seam: makes the hop throw, so a test can prove a hop that
        /// can't run still lands the package and completes the quest. Left
        /// <c>false</c> in normal play.
        /// </summary>
        public static bool FailHopForTests { get; set; }

        private readonly DeliveredPackageLifetime lifetime = new DeliveredPackageLifetime();
        private DeliveryDropOff dropOff;
        private Vector3 hopFrom;
        private Vector3 hopTo;
        private Action onLanded;
        private Collider tapCollider;
        private GameObject visual;

        public int TapCount { get; private set; }

        /// <summary>Raised on tap so future package wiring can react.</summary>
        public event Action Tapped;

        /// <summary>#703: seconds this package has been sitting at the door.</summary>
        public float ElapsedSeconds => lifetime.ElapsedSeconds;

        /// <summary>#930: true once the package has landed at the door — the
        /// moment the delivery completes.</summary>
        public bool HasLanded => dropOff == null || dropOff.HasLanded;

        /// <summary>
        /// #930: the truck hands a package over at its stop. It is parented to
        /// <paramref name="parent"/> (the world root, never the truck), starts
        /// inside the back of the truck at <paramref name="from"/> (hidden until
        /// the door is open), hops to <paramref name="door"/> on the ground,
        /// and runs <paramref name="delivered"/> when it lands there.
        /// </summary>
        public static PackageView Drop(Transform parent, Vector3 from, Vector3 door, Action delivered)
        {
            var package = new GameObject("Package");
            package.transform.SetParent(parent);
            package.transform.position = from;

            var view = package.AddComponent<PackageView>();
            view.hopFrom = from;
            view.hopTo = door;
            view.onLanded = delivered;
            view.dropOff = new DeliveryDropOff();
            view.visual = AddVisual(package.transform);

            // The tap target is the whole parcel (#471), sized to the model.
            var box = package.AddComponent<BoxCollider>();
            box.size = new Vector3(DeliveryPackageModel.SizeX, DeliveryPackageModel.SizeY, DeliveryPackageModel.SizeZ);
            box.center = new Vector3(0f, DeliveryPackageModel.SizeY * ColliderCentreHeightFraction, 0f);
            view.tapCollider = box;

            // Until the door is open the parcel is inside the truck: not drawn,
            // and not something a tap could land on.
            view.ShowInFlight(false);
            return view;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Advances this package one frame: its hop until it lands,
        /// then its #703 beat, after which it removes itself outright — the
        /// whole GameObject, collider included, never just its renderer (a
        /// hidden box with a live collider would still swallow every tap on the
        /// door). Public and deterministic so EditMode tests can drive it
        /// without the Play-mode Update loop.</summary>
        public void Tick(float deltaTime)
        {
            if (!HasLanded)
            {
                TickHop(deltaTime);
                return;
            }

            lifetime.Advance(deltaTime);
            if (!lifetime.HasElapsed)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }
        }

        public void OnTapped()
        {
            TapCount++;
            Tapped?.Invoke();
        }

        private void TickHop(float deltaTime)
        {
            bool landedNow;
            try
            {
                if (FailHopForTests)
                {
                    throw new InvalidOperationException("the package's hop failed (test seam)");
                }

                landedNow = dropOff.Advance(deltaTime);
                if (!landedNow)
                {
                    var progress = dropOff.HopProgress;
                    var along = Vector3.Lerp(hopFrom, hopTo, progress);
                    transform.position = along + Vector3.up * DeliveryDropOff.HopLift(progress);
                    ShowInFlight(dropOff.Step != DropOffStep.DoorOpening);
                }
            }
            catch (Exception failure)
            {
                // #677: a hop that can't run never strands the delivery — the
                // gift lands now and the quest completes.
                Debug.LogException(failure);
                landedNow = dropOff.LandNow();
            }

            if (landedNow)
            {
                Land();
            }
        }

        /// <summary>The package is at the door: put it there, make it a tap
        /// target, and complete the delivery — once.</summary>
        private void Land()
        {
            transform.position = hopTo;
            ShowInFlight(true);

            AudioEventBus.Publish(SfxEvent.ItemDelivered);
            var callback = onLanded;
            onLanded = null;
            callback?.Invoke();
        }

        private void ShowInFlight(bool shown)
        {
            if (visual != null)
            {
                foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
                {
                    renderer.enabled = shown;
                }
            }

            if (tapCollider != null)
            {
                tapCollider.enabled = shown;
            }
        }

        /// <summary>The Blender parcel, its pivot on the ground; or, if it
        /// can't load, the graybox cube resting on the ground.</summary>
        private static GameObject AddVisual(Transform package)
        {
            var model = ForcePrimitiveFallback ? null : Resources.Load<GameObject>(DeliveryPackageModel.ResourcePath);
            if (model != null)
            {
                var instance = Instantiate(model, package);
                instance.name = "Model";
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                RemoveColliders(instance);

                // #975: the package is exempt (no levels) and may hide: LOD0 → hidden below 12 px.
                LodGroups.Wire(package.gameObject, instance, LodFamily.Package,
                    level => ModelLod.LevelResourcePath(LodFamily.Package, DeliveryPackageModel.ResourcePath, level),
                    nestUnderLod0: false);
                return instance;
            }

            var graybox = GameObject.CreatePrimitive(PrimitiveType.Cube);
            graybox.name = "Graybox";
            graybox.transform.SetParent(package, false);
            graybox.transform.localScale = Vector3.one * GrayboxSize;
            graybox.transform.localPosition = new Vector3(0f, GrayboxCentreHeight, 0f);
            RemoveColliders(graybox);
            return graybox;
        }

        // The package's one tap collider is the box on its root; nothing else
        // in its hierarchy may take a tap.
        private static void RemoveColliders(GameObject go)
        {
            foreach (var collider in go.GetComponentsInChildren<Collider>())
            {
                DestroyImmediate(collider);
            }
        }
    }
}
