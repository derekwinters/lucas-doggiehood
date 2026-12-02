using System.Linq;
using Doggiehood.Core.Cameras;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.Onboarding;
using Doggiehood.Core.Ui;
using Doggiehood.Core.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #959: the world markers draw the active theme's approved #844 art. A
    /// dog's speech bubble is the themed bubble sprite on a camera-facing quad
    /// with a collider-sized tap zone that opens the conversation; an
    /// expansion lock is the theme's drawn gold or grey sprite at its 4 m world
    /// size. A theme switch repaints live markers. With the marker art
    /// missing, the bubble falls back to the white sphere and the lock to the
    /// "no locks render" no-op.
    /// </summary>
    public class WorldMarkerArtTests
    {
        private const float Tolerance = 0.001f;
        private const float AngleToleranceDegrees = 0.1f;
        private const float RotatedYawDegrees = 75f;
        private const float IsolatedX = 400f;
        private const float IsolatedZ = -400f;
        private const float TapCameraSize = 3f;
        private const float TapCameraDistance = 8f;
        private const int TapTextureWidth = 1920;
        private const int TapTextureHeight = 1080;
        private const string BundledFontPath = "Assets/UI/Fonts/Resources/DejaVuSans.ttf";

        private GameObject worldRoot;
        private GameState state;

        [SetUp]
        public void ImportTheArt()
        {
            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var marker in new[] { UiMarker.SpeechBubble, UiMarker.LockGold, UiMarker.LockGrey })
                {
                    AssetDatabase.ImportAsset(UiChromeKit.AssetPath(UiChromeKit.Marker(theme, marker)),
                        ImportAssetOptions.ForceSynchronousImport);
                }
            }

            TapRouter.IsModalOpen = TapRouter.DefaultIsModalOpen;
            ModalInputGate.Shared.Clear();
            RoadCrossingGate.Shared.Clear();
            ChromeKitSprites.ResetLoader();
            UiTheme.ResetToDefault();
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var presenter in Object.FindObjectsByType<ConversationPresenter>(FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(presenter.gameObject);
            }

            if (worldRoot != null)
            {
                Object.DestroyImmediate(worldRoot);
            }

            ChromeKitSprites.ResetLoader();
            UiTheme.ResetToDefault();
        }

        private static Sprite Expected(UiThemeId theme, UiMarker marker)
        {
            var sprite = ChromeKitSprites.Load(UiChromeKit.Marker(theme, marker));
            Assert.That(sprite, Is.Not.Null, theme + "/" + marker + " does not load");
            return sprite;
        }

        private static DogView NewDog(out GameObject host)
        {
            var dog = new Dog("Marker", Breed.Beagle, Personality.Brave, 1, false);
            host = new GameObject("marker-dog");
            var view = host.AddComponent<DogView>();
            view.Init(dog, null);
            return view;
        }

        // --- Speech bubble ---

        [Test]
        public void ADogsSpeechBubble_RendersTheActiveThemesBubbleSprite_Untinted()
        {
            var view = NewDog(out var host);
            try
            {
                var bubble = view.transform.Find(DogView.BubbleName);
                var renderer = bubble.GetComponent<SpriteRenderer>();
                Assert.That(renderer, Is.Not.Null, "the bubble is a sprite, not the sphere");
                Assert.That(renderer.sprite, Is.SameAs(Expected(UiThemeId.CollarAndTag, UiMarker.SpeechBubble)));
                Assert.That(renderer.color, Is.EqualTo(Color.white), "the drawn art is shown as drawn");
                Assert.That(bubble.GetComponent<MeshRenderer>(), Is.Null, "no sphere under the art");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void TheBubbleSprite_KeepsTodaysBubbleHeight_AndATapColliderSizedToTheArt()
        {
            var view = NewDog(out var host);
            try
            {
                var bubble = view.transform.Find(DogView.BubbleName);
                var sprite = bubble.GetComponent<SpriteRenderer>().sprite;
                Assert.That(sprite.bounds.size.y * bubble.lossyScale.y,
                    Is.EqualTo(DogView.BubbleWorldHeight).Within(Tolerance), "the art is today's bubble height");
                Assert.That(bubble.lossyScale.x, Is.EqualTo(bubble.lossyScale.y).Within(Tolerance), "never squashed");

                var collider = bubble.GetComponent<BoxCollider>();
                Assert.That(collider, Is.Not.Null, "the bubble keeps a tap collider");
                Assert.That(collider.size.x, Is.EqualTo(sprite.bounds.size.x).Within(Tolerance));
                Assert.That(collider.size.y, Is.EqualTo(sprite.bounds.size.y).Within(Tolerance));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void TheBubbleSprite_FacesTheLiveCamera_UnderFreeRotation()
        {
            // A scene another fixture left open (SceneContractTests opens
            // Main.unity) carries its own CameraRig at the default yaw. The
            // game only ever has one rig, so hide any other for this test and
            // the bubble resolves the rig under test, as it would in play.
            var otherRigs = Object.FindObjectsByType<CameraRig>(FindObjectsSortMode.None)
                .Select(r => r.gameObject).ToList();
            foreach (var other in otherRigs)
            {
                other.SetActive(false);
            }

            var rigObject = new GameObject("yaw-rig", typeof(Camera), typeof(CameraRig));
            var view = NewDog(out var host);
            try
            {
                var rig = rigObject.GetComponent<CameraRig>();
                rig.Controller.Rotate(RotatedYawDegrees);
                view.transform.rotation = Quaternion.Euler(0f, RotatedYawDegrees, 0f);
                view.FaceBubbleToCamera();

                var live = CameraFacing.Resolve(rig.Controller.Yaw);
                var expected = Quaternion.Euler(live.PitchDegrees, live.YawDegrees, live.RollDegrees);
                var bubble = view.transform.Find(DogView.BubbleName);
                Assert.That(bubble.GetComponent<SpriteRenderer>(), Is.Not.Null);
                Assert.That(Quaternion.Angle(bubble.rotation, expected), Is.LessThan(AngleToleranceDegrees));
            }
            finally
            {
                Object.DestroyImmediate(rigObject);
                Object.DestroyImmediate(host);
                foreach (var other in otherRigs)
                {
                    other.SetActive(true);
                }
            }
        }

        [Test]
        public void TappingTheBubbleSprite_OpensTheDogsConversation()
        {
            state = GameState.CreateNew();
            worldRoot = WorldBuilder.Build(state);
            DogSpawner.SpawnDogs(state, worldRoot.transform);
            AssetDatabase.ImportAsset(BundledFontPath, ImportAssetOptions.ForceSynchronousImport);

            var presenterHost = new GameObject("presenter", typeof(ConversationPresenter));
            var presenter = presenterHost.GetComponent<ConversationPresenter>();
            var view = worldRoot.GetComponentsInChildren<DogView>().First();
            view.Dog.GiveQuest();
            view.RefreshBubble();
            view.transform.position = new Vector3(IsolatedX, 0f, IsolatedZ);

            var camGo = new GameObject("tap-cam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = TapCameraSize;
            var texture = new RenderTexture(TapTextureWidth, TapTextureHeight, 0);
            cam.targetTexture = texture;
            try
            {
                var bubble = view.transform.Find(DogView.BubbleName);
                Assert.That(bubble.GetComponent<SpriteRenderer>(), Is.Not.Null, "precondition: the sprite bubble");
                var target = bubble.GetComponent<Renderer>().bounds.center;
                cam.transform.rotation = bubble.rotation;
                cam.transform.position = target - bubble.forward * TapCameraDistance;
                Physics.SyncTransforms();

                Assert.That(TapRouter.RouteTap(cam, cam.WorldToScreenPoint(target)), Is.True,
                    "a tap on the bubble art routes to the dog");
                Assert.That(presenter.IsOpen, Is.True, "tapping the speech bubble opens the conversation");
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void SwitchingTheme_RepaintsALiveBubble()
        {
            var view = NewDog(out var host);
            try
            {
                UiTheme.Set(UiThemeId.JellyToybox);
                view.RefreshBubble();

                var renderer = view.transform.Find(DogView.BubbleName).GetComponent<SpriteRenderer>();
                Assert.That(renderer.sprite, Is.SameAs(Expected(UiThemeId.JellyToybox, UiMarker.SpeechBubble)));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void WithTheBubbleArtMissing_TheBubbleFallsBackToTheWhiteSphere()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);
            var view = NewDog(out var host);
            try
            {
                var bubble = view.transform.Find(DogView.BubbleName);
                Assert.That(bubble.GetComponent<SpriteRenderer>(), Is.Null);
                Assert.That(bubble.GetComponent<MeshRenderer>(), Is.Not.Null, "today's sphere");
                Assert.That(bubble.GetComponent<SphereCollider>(), Is.Not.Null, "with its own tap collider");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        // --- Expansion lock ---

        [Test]
        public void ALock_DrawsTheThemesGreyThenGoldArt_AtItsFourMetreWorldSize()
        {
            state = FrontierEditModeWorld.WithTargetMap();
            worldRoot = new GameObject("lock-root");
            var view = WorldBuilder.BuildExpansionIndicator(worldRoot.transform, state, FrontierEditModeWorld.FirstTile);
            var renderer = view.GetComponent<SpriteRenderer>();

            Assert.That(renderer.sprite, Is.SameAs(Expected(UiThemeId.CollarAndTag, UiMarker.LockGrey)));
            Assert.That(renderer.sprite.bounds.size.x * view.transform.lossyScale.x,
                Is.EqualTo(WorldBuilder.ExpansionIndicatorWorldSize).Within(Tolerance), "still 4 m across");

            state.Wallet.Deposit(TileUnlock.Cost(state.Map.Tiles.Count));
            view.Refresh();
            Assert.That(renderer.sprite, Is.SameAs(Expected(UiThemeId.CollarAndTag, UiMarker.LockGold)));
            Assert.That(renderer.sprite.bounds.size.x * view.transform.lossyScale.x,
                Is.EqualTo(WorldBuilder.ExpansionIndicatorWorldSize).Within(Tolerance), "a gold/grey swap never resizes");

            UiTheme.Set(UiThemeId.JellyToybox);
            view.Refresh();
            Assert.That(renderer.sprite, Is.SameAs(Expected(UiThemeId.JellyToybox, UiMarker.LockGold)));
        }

        [Test]
        public void WithTheLockArtMissing_NoLocksRender()
        {
            ChromeKitSprites.OverrideLoaderForTests(_ => null);
            Assert.That(WorldBuilder.ExpansionLockArtLoads(), Is.False);

            state = FrontierEditModeWorld.WithTargetMap();
            state.RestoreRewardChainStep(OnboardingRewardStep.Done);
            worldRoot = new GameObject("lock-root");
            var director = new GameObject("unlock-director").AddComponent<ExpansionUnlockDirector>();
            try
            {
                director.Init(state, worldRoot.transform, null, null);
                Assert.That(worldRoot.GetComponentsInChildren<ExpansionIndicatorView>(), Is.Empty,
                    "today's defensive no-op: no lock renders without its art");
            }
            finally
            {
                Object.DestroyImmediate(director.gameObject);
            }
        }

        [Test]
        public void WithTheLockArt_ItLoads_InBothThemes()
        {
            foreach (var theme in UiThemeRegistry.All)
            {
                UiTheme.Set(theme);
                Assert.That(WorldBuilder.ExpansionLockArtLoads(), Is.True, theme.ToString());
            }
        }
    }
}
