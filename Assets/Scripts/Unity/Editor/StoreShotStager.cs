using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.Showcase;
using Doggiehood.Core.Ui;
using Doggiehood.Core.World;
using UnityEngine;

namespace Doggiehood.Unity.Editor
{
    /// <summary>A staged store shot (#868): everything the stager built for
    /// one <see cref="ShowcaseShotDefinition"/>, so the capture can render it and
    /// tests can inspect and tear it down.</summary>
    public sealed class StagedStoreShot : IDisposable
    {
        private readonly List<GameObject> created;

        internal StagedStoreShot(ShowcaseShotDefinition definition, GameState state, Camera camera,
            GameObject worldRoot, RenderTexture frame, Canvas canvas, HudOverlay hud, ToastView toast,
            ConversationPresenter conversation, WelcomePopup welcome, ConfirmationDialog dialog,
            List<GameObject> created)
        {
            Definition = definition;
            State = state;
            Camera = camera;
            WorldRoot = worldRoot;
            Frame = frame;
            Canvas = canvas;
            Hud = hud;
            Toast = toast;
            Conversation = conversation;
            Welcome = welcome;
            Dialog = dialog;
            this.created = created;
        }

        public ShowcaseShotDefinition Definition { get; }
        public GameState State { get; }
        public Camera Camera { get; }
        public GameObject WorldRoot { get; }

        /// <summary>The 2560×1440 target <see cref="Camera"/> renders into.</summary>
        public RenderTexture Frame { get; }

        /// <summary>The UGUI canvas, drawn by <see cref="Camera"/> (screen-space camera).</summary>
        public Canvas Canvas { get; }

        /// <summary>The IMGUI HUD; a camera render does not draw it, so the capture paints it.</summary>
        public HudOverlay Hud { get; }

        /// <summary>The IMGUI toast lane, or null when the shot shows no toast.</summary>
        public ToastView Toast { get; }

        public ConversationPresenter Conversation { get; }
        public WelcomePopup Welcome { get; }
        public ConfirmationDialog Dialog { get; }

        /// <summary>Every root object the stager created.</summary>
        public IReadOnlyList<GameObject> Roots => created;

        public void Dispose()
        {
            if (Camera != null)
            {
                Camera.targetTexture = null;
            }

            if (Frame != null)
            {
                UnityEngine.Object.DestroyImmediate(Frame);
            }

            foreach (var go in created)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            created.Clear();
        }
    }

    /// <summary>
    /// #868, STORE-SHOT-016: stages one store shot as a frozen scene, in edit
    /// mode, from the Core showcase save and staging table. Thin wiring only:
    /// what is in the scene, where each dog stands and which overlay is open
    /// all come from Core (<see cref="ShowcaseSave"/>, <see cref="ShowcaseShots"/>);
    /// this builds them with the game's own builders and views.
    ///
    /// <para>The simulation is paused by construction: none of the game's
    /// directors (quests, autosave, expansion, move-in, onboarding) is created,
    /// and every dog, truck and toast is disabled so it can never run its own
    /// update. Anything time-driven is advanced by fixed steps here, never by
    /// a clock.</para>
    /// </summary>
    public static class StoreShotStager
    {
        /// <summary>The fixed step the delivery truck is driven by while staging.</summary>
        public const float TruckStepSeconds = 0.05f;

        /// <summary>Most steps to wait for the truck to reach its stop.</summary>
        public const int TruckMaxSteps = 4000;

        /// <summary>How long the truck has stood at its stop when the frame is
        /// taken: its rear door open and the package landed (Core's drop-off
        /// timing), halfway through the pause before the door shuts again.</summary>
        public const float TruckDropOffSeconds = DeliveryDropOff.DoorOpenSeconds + DeliveryDropOff.HopSeconds
            + DeliveryDropOff.LandedSeconds / 2f;

        /// <summary>The toast is shown this long after it appears: past its
        /// slide-in, well inside its hold, so it is fully opaque and in place.</summary>
        public const float ToastSettleSeconds = 1f;

        /// <summary>The UGUI canvas sits this far in front of the camera.</summary>
        public const float CanvasPlaneDistance = 1f;

        /// <summary>Depth-buffer bits of the capture target.</summary>
        public const int FrameDepthBits = 24;

        private const string MainCameraTag = "MainCamera";
        private const string StagedCameraName = "StoreShotCamera";
        private const string CanvasName = "UiCanvas";
        private const string HudName = "StoreShotHud";

        public static StagedStoreShot Stage(ShowcaseShotDefinition shot, GameState state)
        {
            if (shot == null) throw new ArgumentNullException(nameof(shot));
            if (state == null) throw new ArgumentNullException(nameof(state));

            var created = new List<GameObject>();
            UnityEngine.Random.InitState(ShowcaseSave.Seed);
            DeliveryTruckView.ResetSpawnColorStateForTests();
            UiTheme.Set(state.Theme);
            LodGroups.UseLiteralSwitchHeights();

            var camera = ResolveCamera(created);
            var rig = camera.GetComponent<CameraRig>() ?? camera.gameObject.AddComponent<CameraRig>();
            CameraReach.SyncToLiveMap(state);

            // The camera takes its pose BEFORE anything is built: speech bubbles
            // and lock markers face the rig's yaw as they are created, so they
            // must see the shot's yaw, never a default or a previous shot's.
            PlaceCamera(rig, shot.Camera);

            var root = WorldBuilder.Build(state);
            created.Add(root);
            DogSpawner.SpawnDogs(state, root.transform);
            BuildExpansionLocks(root.transform, state);
            foreach (var decoration in state.Decorations)
            {
                // #967: on its patio, on the paver top, turned with its house —
                // the same spawn the game's QuestDirector does on load.
                DecorationView.Spawn(decoration, root.transform, state);
            }

            PoseDogs(root.transform, shot);

            rig.enabled = false;
            var frame = new RenderTexture(ShowcaseShots.WidthPx, ShowcaseShots.HeightPx, FrameDepthBits,
                RenderTextureFormat.ARGB32)
            {
                antiAliasing = Mathf.Max(1, QualitySettings.antiAliasing),
            };
            camera.targetTexture = frame;

            var canvas = BuildCanvas(camera, created);
            var conversation = AddUnder<ConversationPresenter>(canvas, "ConversationPresenter");
            conversation.State = state;
            conversation.Init();
            var dialog = AddUnder<ConfirmationDialog>(canvas, "ConfirmationDialog");
            dialog.Init();
            var welcome = AddUnder<WelcomePopup>(canvas, "WelcomePopup");
            welcome.Init();

            var hudObject = new GameObject(HudName);
            created.Add(hudObject);
            var hud = hudObject.AddComponent<HudOverlay>();
            hud.Init(state);
            hud.Clock = () => ShowcaseSave.FixedUtc;
            hud.enabled = false;

            ToastView toast = null;
            switch (shot.Overlay)
            {
                case ShowcaseShotOverlay.Conversation:
                    conversation.TryOpen(state.Dogs.Single(d => d.Name == ShowcaseSave.AskingDogName));
                    break;
                case ShowcaseShotOverlay.QuestCompleteToast:
                    StageDelivery(root.transform, state);
                    toast = StageToast(hudObject, ShowcaseSave.DeliveryPayout(state));
                    break;
                case ShowcaseShotOverlay.WelcomePopup:
                    welcome.Show(WelcomeMessage.ForHousehold(ShowcaseSave.NewestHousehold(state)), () => { });
                    break;
                case ShowcaseShotOverlay.UnlockDialog:
                    dialog.Open(ExpansionUnlockDirector.UnlockTitle, ExpansionUnlockDirector.UnlockBody, () => { },
                        cost: TileUnlock.Cost(state.Map.Tiles.Count));
                    break;
            }

            Canvas.ForceUpdateCanvases();
            return new StagedStoreShot(shot, state, camera, root, frame, canvas, hud, toast,
                conversation, welcome, dialog, created);
        }

        /// <summary>The scene's main camera (Main.unity's, in a capture), or a
        /// new one when the scene has none (EditMode tests).</summary>
        private static Camera ResolveCamera(List<GameObject> created)
        {
            var camera = Camera.main;
            if (camera != null)
            {
                return camera;
            }

            var cameraObject = new GameObject(StagedCameraName, typeof(Camera)) { tag = MainCameraTag };
            created.Add(cameraObject);
            return cameraObject.GetComponent<Camera>();
        }

        /// <summary>The game's own lock markers, one per unlockable frontier coordinate.</summary>
        private static void BuildExpansionLocks(Transform root, GameState state)
        {
            var views = new Dictionary<TileCoordinate, ExpansionIndicatorView>();
            WorldBuilder.SyncExpansionIndicators(root, state, views, view => view.enabled = false);
        }

        /// <summary>Freezes every dog; each featured dog takes its Core pose.</summary>
        private static void PoseDogs(Transform root, ShowcaseShotDefinition shot)
        {
            var poses = shot.FeaturedDogs.ToDictionary(p => p.DogName);
            foreach (var view in root.GetComponentsInChildren<DogView>(true))
            {
                if (poses.TryGetValue(view.Dog.Name, out var pose))
                {
                    view.transform.position = new Vector3(pose.Position.X, pose.Height, pose.Position.Z);
                    view.transform.rotation = Quaternion.Euler(0f, pose.FacingDegrees, 0f);
                    view.HoldPose(pose.Clip, pose.ClipSeconds);
                }
                else
                {
                    view.HoldPose(Doggiehood.Core.Dogs.DogClip.Idle, 0f);
                }

                view.RefreshBubble();
            }
        }

        /// <summary>Applies the shot's pose through the game's own camera
        /// controller, so the same bounds and projection hold as in play.</summary>
        private static void PlaceCamera(CameraRig rig, ShowcaseCameraPose pose)
        {
            var controller = rig.Controller;
            controller.FocusOn(pose.Focus);
            controller.ZoomBy(pose.Zoom - controller.Zoom);
            controller.Rotate(pose.YawDegrees - controller.Yaw);
            rig.ApplyConfiguration();
        }

        /// <summary>The game's UI canvas, drawn by the store camera rather than
        /// as a screen overlay, so a camera render includes it.</summary>
        private static Canvas BuildCanvas(Camera camera, List<GameObject> created)
        {
            var canvasObject = new GameObject(CanvasName, typeof(Canvas), typeof(UiCanvas));
            created.Add(canvasObject);
            canvasObject.GetComponent<UiCanvas>().Configure();
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + CanvasPlaneDistance;
            return canvas;
        }

        private static T AddUnder<T>(Canvas canvas, string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(canvas.transform, false);
            return go.AddComponent<T>();
        }

        /// <summary>STORE-SHOT-003: the delivery truck driven, by fixed steps,
        /// to the delivery dog's front walkway and held there with its rear
        /// door open and the package down.</summary>
        private static void StageDelivery(Transform root, GameState state)
        {
            var dog = state.Dogs.Single(d => d.Name == ShowcaseSave.DeliveryDogName);
            state.WalkNetwork.TryGetFrontWalkway(dog.HouseId, out var walkway);
            var door = new Vector3(walkway.B.X, WorldDimensions.SidewalkSurfaceHeight, walkway.B.Z);

            var truck = DeliveryTruckView.Spawn(root);
            truck.DeliverTo(door, state.Map, state.WalkNetwork, () => { });
            for (var step = 0; step < TruckMaxSteps && !truck.IsDroppingOff; step++)
            {
                truck.Tick(TruckStepSeconds);
            }

            for (var held = 0f; held < TruckDropOffSeconds && truck.IsDroppingOff; held += TruckStepSeconds)
            {
                truck.Tick(TruckStepSeconds);

                // The package runs its own hop on the drop-off's timing (#930),
                // so it is stepped alongside the truck.
                if (truck.DroppedPackage != null)
                {
                    truck.DroppedPackage.Tick(TruckStepSeconds);
                }
            }

            truck.enabled = false;
            if (truck.DroppedPackage != null)
            {
                truck.DroppedPackage.enabled = false;
            }
        }

        /// <summary>STORE-SHOT-003: the quest-complete toast with the delivery's
        /// real payout, settled in place and frozen there.</summary>
        private static ToastView StageToast(GameObject host, int payout)
        {
            var queue = new ToastQueue<ToastRequest>();
            var toast = host.AddComponent<ToastView>();
            toast.Init(queue);
            queue.Enqueue(new ToastRequest(ToastCopy.QuestComplete(payout)));
            toast.Tick(ToastSettleSeconds);
            toast.enabled = false;
            return toast;
        }
    }
}
