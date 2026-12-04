using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Cameras;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.Onboarding;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    public class DogLayerTests
    {
        /// <summary>An axis-aligned bounding box has 8 corners; used by
        /// ProjectedScreenBounds (#169).</summary>
        private const int BoundsCornerCount = 8;

        /// <summary>#975: longer than any SitDown clip, so the dog has moved on to SitIdle.</summary>
        private const float PastTheSitDownSeconds = 2f;

        private GameObject worldRoot;
        private GameState state;

        [SetUp]
        public void BuildWorldWithDogs()
        {
            // #544: RouteTap short-circuits while any modal is registered on the
            // process-global gate. Restore the production modal seam and clear
            // the shared gate so a profile a prior test opened can't leave the
            // gate blocking and swallow this fixture's world taps.
            TapRouter.IsModalOpen = TapRouter.DefaultIsModalOpen;
            ModalInputGate.Shared.Clear();
            // #546: dogs claim crosswalks on a process-global gate; clear it so a
            // claim a prior test left can't block this fixture's wander steps.
            RoadCrossingGate.Shared.Clear();

            state = GameState.CreateNew();
            worldRoot = WorldBuilder.Build(state);
            DogSpawner.SpawnDogs(state, worldRoot.transform);
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var presenter in Object.FindObjectsByType<ConversationPresenter>(FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(presenter.gameObject);
            }

            Object.DestroyImmediate(worldRoot);
        }

        [Test]
        public void SpawnsAllEightRosterDogs_OnSidewalks_NeverOnARoad()
        {
            // #8/#63/#106: every roster dog is in the world, standing on a
            // sidewalk (outside both roads' pavement + grass verge band),
            // never on the road itself.
            var views = worldRoot.GetComponentsInChildren<DogView>();

            Assert.That(views.Length, Is.EqualTo(8));
            Assert.That(views.Select(v => v.Dog.Name),
                Is.EquivalentTo(new[] { "Zeus", "Nala", "Bailey", "Sunny", "Pepper", "Duke", "Scout", "Waffles" }));

            var roadAndVergeHalfWidth = NeighborhoodLayout.StreetWidth / 2f + WorldDimensions.GrassVergeWidth;
            foreach (var view in views)
            {
                var p = view.transform.position;
                Assert.That(Mathf.Abs(p.x) > roadAndVergeHalfWidth && Mathf.Abs(p.z) > roadAndVergeHalfWidth, Is.True,
                    $"{view.Dog.Name} spawned on the road or its verge at {p}");
            }
        }

        [Test]
        public void SpeechBubble_ShowsExactlyWhenTheDogHasAnActiveQuest()
        {
            // #10: bubble bound to HasActiveQuest.
            var view = worldRoot.GetComponentsInChildren<DogView>()[0];
            var bubble = view.transform.Find(DogView.BubbleName).gameObject;

            Assert.That(bubble.activeSelf, Is.False, "no quest -> no bubble");

            view.Dog.GiveQuest();
            view.RefreshBubble();
            Assert.That(bubble.activeSelf, Is.True, "quest -> bubble");

            view.Dog.ClearQuest();
            view.RefreshBubble();
            Assert.That(bubble.activeSelf, Is.False, "resolved -> bubble gone");
        }

        [Test]
        public void TargetDogsBubble_IsGatedUntilTheTapBubbleStep_DuringOnboarding()
        {
            // #329: while onboarding runs, the target dog's speech bubble is
            // gated to appear only at the TapBubble step, so it can't be
            // tapped during Pan/Zoom and strand the tutorial. Once the flow
            // reaches TapBubble the bubble shows and is tappable.
            state.Quests.BeginInitialQuests(new System.Random(3));
            var targetDog = state.Dogs.Single(d => d.HasActiveQuest);
            var view = worldRoot.GetComponentsInChildren<DogView>().First(v => v.Dog == targetDog);
            var bubble = view.transform.Find(DogView.BubbleName).gameObject;

            var presenterHost = new GameObject("presenter");
            var presenter = presenterHost.AddComponent<ConversationPresenter>();
            presenter.State = state;
            var overlayHost = new GameObject("onboarding-overlay");
            var overlay = overlayHost.AddComponent<OnboardingOverlay>();
            overlay.Init(state, null, presenter);

            view.RefreshBubble();
            Assert.That(bubble.activeSelf, Is.False, "Pan: the target dog's bubble is gated shut");

            // A null-rig poll satisfies the pan/zoom steps, advancing to
            // TapBubble; the real Available quest means it does not self-heal.
            overlay.Poll();
            Assert.That(overlay.CurrentStep, Is.EqualTo(OnboardingStep.TapBubble));

            view.RefreshBubble();
            Assert.That(bubble.activeSelf, Is.True, "TapBubble: the bubble is now shown and tappable");

            Object.DestroyImmediate(overlayHost);
            Object.DestroyImmediate(presenterHost);
        }

        [Test]
        public void TappingADogsSpeechBubble_OpensItsConversation()
        {
            // #11: the speech bubble is the conversation surface (#165 moved
            // the body tap to the profile). OpenConversation is the bubble's
            // action; Core still gates it on an active quest.
            var presenterHost = new GameObject("presenter", typeof(ConversationPresenter));
            var presenter = presenterHost.GetComponent<ConversationPresenter>();
            var view = worldRoot.GetComponentsInChildren<DogView>()
                .Single(v => v.Dog.Name == "Pepper");

            view.OpenConversation();
            Assert.That(presenter.IsOpen, Is.False, "no quest -> bubble tap is a no-op");

            view.Dog.GiveQuest();
            view.OpenConversation();

            Assert.That(presenter.IsOpen, Is.True);
            Assert.That(presenter.Current.Lines.Any(l => l.Contains("Pepper")), Is.True,
                "conversation is scoped to the tapped dog");

            Object.DestroyImmediate(presenterHost);
        }

        [Test]
        public void TappingADogsBody_OpensItsProfile()
        {
            // #165 / docs/specs/ui/dog-profile.md: the body tap opens the
            // dog's profile view, scoped to that dog.
            var canvasHost = new GameObject("ui-canvas", typeof(Canvas));
            canvasHost.AddComponent<UiCanvas>().Configure();
            var overlayHost = new GameObject("dog-profile-overlay");
            overlayHost.transform.SetParent(canvasHost.transform, false);
            var overlay = overlayHost.AddComponent<DogProfileOverlay>();
            overlay.Init();

            var view = worldRoot.GetComponentsInChildren<DogView>()
                .Single(v => v.Dog.Name == "Pepper");

            view.OnTapped();

            Assert.That(overlay.IsOpen, Is.True, "tapping the dog's body opens its profile");
            Assert.That(overlay.CurrentDog, Is.SameAs(view.Dog), "the profile is scoped to the tapped dog");

            Object.DestroyImmediate(canvasHost);
        }

        [Test]
        public void WindowDog_RendersAtItsHouseWindowAnchor()
        {
            // #9: InsideAtWindow renders at the window anchor, WindowWatch pose.
            var dog = new Dog("Windowy", Breed.Beagle, Personality.Shy, 2, false);
            dog.PlaceInsideAtWindow();

            var house = Object.FindObjectsByType<HouseView>(FindObjectsSortMode.None)
                .Single(h => h.HouseId == 2);
            var go = new GameObject("window-dog");
            go.transform.SetParent(worldRoot.transform);

            var view = go.AddComponent<DogView>();
            view.Init(dog, house.WindowAnchor);

            Assert.That(dog.State, Is.EqualTo(DogState.WindowWatch));
            Assert.That(Vector3.Distance(go.transform.position, house.WindowAnchor.position), Is.LessThan(0.001f));
        }

        [Test]
        public void SpawnedDog_WandersOntoTilesUnlockedAfterItSpawned()
        {
            // #398: a spawned dog is bound to the LIVE map-derived walk
            // network (() => state.WalkNetwork), not the starting
            // intersection's static singleton. Before any unlock its wander
            // is penned to the starting tile; once a zone is unlocked the
            // same dog wanders onto the new tiles — no re-spawn.
            var dog = new Dog("Rover", Breed.Beagle, Personality.Brave, 1, false);
            dog.PlaceOnStreet();
            var go = new GameObject("wander-dog");
            go.transform.SetParent(worldRoot.transform);
            var view = go.AddComponent<DogView>();
            view.Init(dog, null, () => state.WalkNetwork);

            var northEdge = WorldDimensions.TileSize / 2f;
            var position = new Vector3(NeighborhoodLayout.Intersection.X, 0f, NeighborhoodLayout.Intersection.Z);

            for (var step = 0; step < 200; step++)
            {
                position = view.SelectWanderTarget(position);
                Assert.That(position.z, Is.LessThanOrEqualTo(northEdge + 0.001f),
                    "dog left the starting tile before the zone was unlocked");
            }

            state.Wallet.Deposit(TileUnlock.Cost(state.Map.Tiles.Count));  // the live unlock price
            state.SetTargetMap(FrontierEditModeWorld.LoadTargetMap());
            Assert.That(state.TryUnlockTile(FrontierEditModeWorld.FirstTile), Is.True);

            var reachedZone = false;
            for (var step = 0; step < 1000 && !reachedZone; step++)
            {
                position = view.SelectWanderTarget(position);
                if (position.z > northEdge + 0.001f)
                {
                    reachedZone = true;
                }
            }

            Assert.That(reachedZone, Is.True,
                "dog never wandered onto the unlocked cul-de-sac after the live network grew");
        }

        [Test]
        public void EachPoseState_PlaysItsOwnClip()
        {
            // #66 / #922: the states are told apart by the breed's motion
            // clips, not by tipping the body: idle stands, Rest lies down
            // (#933), Sit sits down. The body itself stays upright.
            var dog = new Dog("Posey", Breed.Beagle, Personality.Brave, 1, false);
            var go = new GameObject("pose-dog");
            go.transform.SetParent(worldRoot.transform);
            var view = go.AddComponent<DogView>();
            view.Init(dog, null);
            var body = go.transform.Find("Body");

            Assert.That(view.CurrentAnimationClipName, Is.EqualTo(DogClips.Name(DogClip.Idle)));

            dog.TryRest(comfortDecorationSelected: true);
            view.ApplyPose(null);
            view.TickAnimation(0f, isMoving: false);
            Assert.That(view.CurrentAnimationClipName, Is.EqualTo(DogClips.Name(DogClip.LieDown)));

            dog.PlaceOnStreet();
            dog.TrySit(buyQuestAccepted: true, isAtHome: true);
            view.ApplyPose(null);
            view.TickAnimation(0f, isMoving: false);
            Assert.That(view.CurrentAnimationClipName, Is.EqualTo(DogClips.Name(DogClip.SitDown)));

            Assert.That(Quaternion.Angle(body.localRotation, Quaternion.identity), Is.LessThan(1f),
                "the clips pose the dog; the body is never tipped");
            // WindowWatch is distinguished by rendering at the window anchor
            // (covered above).
        }

        [Test]
        public void WaitingForADelivery_SitsDownThenHoldsTheSit()
        {
            var view = InitModelDog(out _);
            view.Dog.TrySit(buyQuestAccepted: true, isAtHome: true);
            view.TickAnimation(0f, isMoving: false);
            Assert.That(view.CurrentAnimationClipName, Is.EqualTo(DogClips.Name(DogClip.SitDown)));

            // Long enough for SitDown (54 frames at 30 fps) to finish.
            view.TickAnimation(2f, isMoving: false);
            view.TickAnimation(0f, isMoving: false);
            Assert.That(view.CurrentAnimationClipName, Is.EqualTo(DogClips.Name(DogClip.SitIdle)));
        }

        [Test]
        public void EachDog_RendersItsOwnBreedsModelAtTheBreedsScale()
        {
            // #922: the breed's own Blender model replaces the shared Cube
            // Pets placeholder, at the breed's compressed game scale; a puppy
            // is 0.55 of its own breed's adult.
            foreach (var isPuppy in new[] { false, true })
            {
                var dog = new Dog("Modely", Breed.Chihuahua, Personality.Brave, 1, isPuppy, CoatColor.Black);
                var go = new GameObject("model-dog");
                go.transform.SetParent(worldRoot.transform);
                var view = go.AddComponent<DogView>();
                view.Init(dog, null);

                var body = go.transform.Find("Body");
                Assert.That(body, Is.Not.Null, "DogView must still expose a child named 'Body'");
                Assert.That(go.transform.Find("Head"), Is.Null, "the breed model already includes a head");
                Assert.That(body.GetComponentsInChildren<SkinnedMeshRenderer>(true), Is.Not.Empty,
                    "Body should contain the breed's skinned model, not a primitive capsule");
                Assert.That(body.GetComponentsInChildren<Transform>(true).Select(t => t.name),
                    Does.Contain(DogModelCatalog.ArmatureName(Breed.Chihuahua)));
                Assert.That(body.localScale.x, Is.EqualTo(DogSizes.Scale(Breed.Chihuahua, isPuppy)).Within(1e-4f));

                var materials = body.GetComponentsInChildren<Renderer>()
                    .SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name).ToList();
                Assert.That(materials, Has.Some.StartsWith("DH_Dog_Fur_Black"),
                    "the dog's saved coat picks the breed's coat model");

                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ADalmatian_RendersItsOwnModelAndClips_AdultAndPuppy_WithItsLevelsOfDetail()
        {
            // #936: the ninth breed goes through the same per-breed path as
            // the other eight (#922): its own model, its own clips, its own
            // game scale, and its levels of detail (#975).
            foreach (var isPuppy in new[] { false, true })
            {
                var dog = new Dog("Domino", Breed.Dalmatian, Personality.Athletic, 1, isPuppy);
                var go = new GameObject("dalmatian-dog");
                go.transform.SetParent(worldRoot.transform);
                var view = go.AddComponent<DogView>();
                view.Init(dog, null);

                var body = go.transform.Find("Body");
                Assert.That(body.GetComponentsInChildren<SkinnedMeshRenderer>(true), Is.Not.Empty);
                Assert.That(body.GetComponentsInChildren<Transform>(true).Select(t => t.name),
                    Does.Contain(DogModelCatalog.ArmatureName(Breed.Dalmatian)));
                Assert.That(body.localScale.x, Is.EqualTo(DogSizes.Scale(Breed.Dalmatian, isPuppy)).Within(1e-4f));
                Assert.That(view.CurrentAnimationClipName, Is.EqualTo(DogClips.Name(DogClip.Idle)),
                    "the Dalmatian plays its own imported Idle clip");

                LodAssert.MatchesCore(body.GetComponent<LODGroup>(), LodFamily.Dog, "the Dalmatian");

                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void EveryBreed_AdultAndPuppy_CarriesItsCoreLevelsOfDetail_OnTheBody()
        {
            // #975: LOD0 → LOD1 → LOD2 at Core's 35/1200 and 12/1200 switch heights, a dog never
            // hidden (its last level reaches 0), each level lighter than the one before.
            foreach (Breed breed in System.Enum.GetValues(typeof(Breed)))
            {
                foreach (var isPuppy in new[] { false, true })
                {
                    var go = new GameObject("lod-dog");
                    go.transform.SetParent(worldRoot.transform);
                    var view = go.AddComponent<DogView>();
                    view.Init(new Dog("Lodsy", breed, Personality.Athletic, 1, isPuppy), null);

                    var body = go.transform.Find("Body");
                    var group = body.GetComponent<LODGroup>();
                    LodAssert.MatchesCore(group, LodFamily.Dog, breed + (isPuppy ? " puppy" : " adult"));
                    Assert.That(group.GetLODs()[0].renderers,
                        Is.EquivalentTo(body.Find(DogModelRig.FullDetailName).GetComponentsInChildren<Renderer>(true)));
                    Assert.That(group.GetLODs()[2].renderers,
                        Is.EquivalentTo(body.Find(DogModelRig.Lod2DetailName).GetComponentsInChildren<Renderer>(true)));

                    Object.DestroyImmediate(go);
                }
            }
        }

        [Test]
        public void ATapOnADog_HitsTheDogsOneRootCollider_AtEveryLevel()
        {
            // #975 invariant: what a tap hits never changes between levels.
            var view = InitModelDog(out var go);
            var colliders = go.GetComponents<Collider>();
            Assert.That(colliders.Length, Is.EqualTo(1), "one tap collider on the dog's root");
            LodAssert.TapHitsTheSameObjectAtEveryLevel(go.transform.Find("Body").GetComponent<LODGroup>(), colliders[0], "a dog");
            Assert.That(view, Is.Not.Null);
        }

        [Test]
        public void EveryDogAnimator_CullsWhenOffScreen()
        {
            // #975 (Derek, 2026-11-30): far-away dogs use Unity's standard off-screen Animator
            // culling only; on screen they animate at full rate.
            InitModelDog(out var go);
            var animators = go.GetComponentsInChildren<Animator>(true);
            Assert.That(animators.Length, Is.EqualTo(3), "one Animator per level");
            foreach (var animator in animators)
            {
                Assert.That(animator.cullingMode, Is.EqualTo(AnimatorCullingMode.CullCompletely), animator.name);
            }
        }

        [Test]
        public void NothingDependsOnAnOffScreenDogsAnimation_ItsClipStillFinishesOnTime()
        {
            // #975: the dog's clip time is kept by its rig, not read back from a (possibly
            // culled) Animator, so a dog off screen still sits down and moves on to SitIdle on
            // time. The camera-free EditMode world has every renderer off screen.
            var view = InitModelDog(out _);
            view.Dog.TrySit(buyQuestAccepted: true, isAtHome: true);
            view.TickAnimation(0f, isMoving: false);
            Assert.That(view.CurrentAnimationClipName, Is.EqualTo(DogClips.Name(DogClip.SitDown)));

            view.TickAnimation(PastTheSitDownSeconds, isMoving: false);
            view.TickAnimation(0f, isMoving: false);
            Assert.That(view.CurrentAnimationClipName, Is.EqualTo(DogClips.Name(DogClip.SitIdle)));
        }

        [Test]
        public void ImportedModel_CarriesAnimatorAndStartsOnIdleClip()
        {
            // #922: with the breed model present, Init puts an Animator on the
            // model's detail roots and starts the breed's Idle clip through a
            // PlayableGraph.
            var view = InitModelDog(out var go);

            var full = go.transform.Find("Body/" + DogModelRig.FullDetailName);
            Assert.That(full.GetComponent<Animator>(), Is.Not.Null,
                "the breed model must carry an Animator for the PlayableGraph output");

            Assert.That(view.CurrentAnimationClipName, Is.Not.Null,
                "with the breed's clips importable, an animation clip should be playing");
            Assert.That(view.CurrentAnimationClipName.ToLowerInvariant(), Does.EndWith("idle"),
                "a standing dog plays the idle take");
        }

        [Test]
        public void TickAnimation_SwitchesBetweenWalkAndIdleWithMovement()
        {
            // While actively moving toward a wander target the walk take
            // plays; when the dog stops it returns to idle. TickAnimation is
            // the Update-driven hook, exposed so EditMode tests can drive
            // frames deterministically (no Play-mode loop here).
            var view = InitModelDog(out _);

            view.TickAnimation(0.1f, isMoving: true);
            Assert.That(view.CurrentAnimationClipName.ToLowerInvariant(), Does.EndWith("walk"),
                "moving -> walk take");

            view.TickAnimation(0.1f, isMoving: false);
            Assert.That(view.CurrentAnimationClipName.ToLowerInvariant(), Does.EndWith("idle"),
                "stopped -> back to idle take");
        }

        [Test]
        public void TickAnimation_LoopsClipTimeInsteadOfClampingAtTheEnd()
        {
            // DogView keeps the clip's time itself: after every tick a looping
            // clip's local time must stay inside [0, clip.length).
            var view = InitModelDog(out _);
            view.TickAnimation(0f, isMoving: true);

            var clips = Resources.LoadAll<AnimationClip>(DogModelCatalog.AnimationResourcePath(Breed.Beagle));
            var walk = clips.Single(c => c.name == DogClips.Name(DogClip.Walk));
            Assert.That(walk.length, Is.GreaterThan(0f), "sanity: walk take has duration");

            var bigStep = walk.length * 0.75f;
            for (var i = 0; i < 4; i++)
            {
                view.TickAnimation(bigStep, isMoving: true);
                Assert.That(view.CurrentAnimationTime, Is.GreaterThanOrEqualTo(0.0));
                Assert.That(view.CurrentAnimationTime, Is.LessThan((double)walk.length),
                    "a looping clip's time must wrap, not clamp at the end");
            }
        }

        private DogView InitModelDog(out GameObject go)
        {
            var dog = new Dog("Animator", Breed.Beagle, Personality.Brave, 1, false);
            go = new GameObject("anim-dog");
            go.transform.SetParent(worldRoot.transform);
            var view = go.AddComponent<DogView>();
            view.Init(dog, null);
            return view;
        }

        [Test]
        public void TapRaycast_OnADogsBody_OpensItsProfile()
        {
            // #148 regression: an imported dog model carries no
            // collider (unlike the primitive fallback rig, whose capsule and
            // sphere brought their own), so TapRouter's Physics.Raycast
            // sailed straight through every dog and taps were dead in the
            // editor. A DogView must be physically hittable end-to-end:
            // camera ray at the body -> collider -> OnTapped -> profile (#165
            // moved the body tap from the conversation to the dog profile).
            var canvasHost = new GameObject("ui-canvas", typeof(Canvas));
            canvasHost.AddComponent<UiCanvas>().Configure();
            var overlayHost = new GameObject("dog-profile-overlay");
            overlayHost.transform.SetParent(canvasHost.transform, false);
            var overlay = overlayHost.AddComponent<DogProfileOverlay>();
            overlay.Init();

            var view = worldRoot.GetComponentsInChildren<DogView>()
                .Single(v => v.Dog.Name == "Pepper");

            // Isolate the dog so no house/fence can intercept the ray.
            view.transform.position = new Vector3(400f, 0f, 400f);

            var camGo = new GameObject("tap-cam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 3f;
            var texture = new RenderTexture(1920, 1080, 0);
            cam.targetTexture = texture;
            try
            {
                var target = CombinedRendererBounds(view.transform.Find("Body")).center;
                cam.transform.position = target + new Vector3(0f, 6f, -6f);
                cam.transform.LookAt(target);
                Physics.SyncTransforms();

                var routed = TapRouter.RouteTap(cam, cam.WorldToScreenPoint(target));

                Assert.That(routed, Is.True,
                    "a raycast tap at the dog's body must hit a collider that routes to its DogView");
                Assert.That(overlay.IsOpen, Is.True,
                    "tapping a dog's body opens its profile");
                Assert.That(overlay.CurrentDog, Is.SameAs(view.Dog));
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(canvasHost);
            }
        }

        [Test]
        public void TapRaycast_OnTheSpeechBubbleItself_RoutesToTheDog()
        {
            // #148 regression: DogView.Init used to destroy the bubble's
            // collider, so the speech bubble — the sole quest-discovery
            // surface (conversation-system.md) — was never clickable. A ray
            // at the bubble alone (horizontal, above the body) must route to
            // the owning dog via GetComponentInParent.
            var presenterHost = new GameObject("presenter", typeof(ConversationPresenter));
            var presenter = presenterHost.GetComponent<ConversationPresenter>();
            var view = worldRoot.GetComponentsInChildren<DogView>()
                .Single(v => v.Dog.Name == "Duke");
            view.Dog.GiveQuest();
            view.RefreshBubble();

            view.transform.position = new Vector3(400f, 0f, -400f);

            var camGo = new GameObject("tap-cam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 3f;
            var texture = new RenderTexture(1920, 1080, 0);
            cam.targetTexture = texture;
            try
            {
                var bubble = view.transform.Find(DogView.BubbleName);
                var target = CombinedRendererBounds(bubble).center;
                cam.transform.position = target + new Vector3(0f, 0f, -8f);
                cam.transform.LookAt(target);
                Physics.SyncTransforms();

                var routed = TapRouter.RouteTap(cam, cam.WorldToScreenPoint(target));

                Assert.That(routed, Is.True,
                    "a raycast tap at the speech bubble must hit a collider that routes to the dog");
                Assert.That(presenter.IsOpen, Is.True,
                    "tapping the speech bubble opens the dog's conversation");
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void TapJustBeyondTheBubblesCollider_ButWithinTheTouchPaddingMargin_StillOpensItsConversation()
        {
            // #169: on mobile, only the dog's body reliably opened its
            // conversation — tapping the speech bubble itself "did
            // nothing". A mouse cursor (the #148/#158 verification path) is
            // pixel-precise; a finger touch is not. Physics.Raycast against
            // the bubble's SphereCollider alone has zero forgiveness for
            // that imprecision: a tap that visually reads as "on the
            // bubble" but lands a little outside its exact rendered mesh
            // misses outright. TapRouter must still route such a tap via
            // the padded screen-space check (Core's BubbleTapZone).
            //
            // Uses the real rig's pitch/yaw/DefaultZoom (unlike the #148
            // regression tests above, which use an artificial close-up cam)
            // so the screen-pixel geometry matches actual gameplay.
            var presenterHost = new GameObject("presenter", typeof(ConversationPresenter));
            var presenter = presenterHost.GetComponent<ConversationPresenter>();
            var view = worldRoot.GetComponentsInChildren<DogView>()
                .Single(v => v.Dog.Name == "Sunny");
            view.Dog.GiveQuest();
            view.RefreshBubble();

            // Isolate the dog so no house/fence/other dog can intercept the
            // ray or sit inside the padded screen zone.
            view.transform.position = new Vector3(-400f, 0f, -400f);

            var camGo = new GameObject("tap-cam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Doggiehood.Core.Cameras.CameraController.DefaultZoom;
            cam.transform.rotation = Quaternion.Euler(
                Doggiehood.Core.Cameras.CameraRigConfig.PitchDegrees,
                Doggiehood.Core.Cameras.CameraController.DefaultYaw, 0f);
            var texture = new RenderTexture(1920, 1080, 0);
            cam.targetTexture = texture;
            try
            {
                var bubble = view.transform.Find(DogView.BubbleName);
                var target = CombinedRendererBounds(bubble).center;
                cam.transform.position =
                    target - cam.transform.forward * Doggiehood.Core.Cameras.CameraRigConfig.RigDistance;
                Physics.SyncTransforms();

                var screenBounds = ProjectedScreenBounds(cam, bubble);

                // Just beyond the bubble's own rendered/collider bounds
                // (halfway into the #169 padding margin), directly above
                // its screen-space top edge.
                var probeScreen = new Vector3(
                    (screenBounds.minX + screenBounds.maxX) / 2f,
                    screenBounds.maxY + BubbleTapZone.PaddingPixels / 2f,
                    0f);

                var rawRaycastHitTheDog =
                    Physics.Raycast(cam.ScreenPointToRay(probeScreen), out var rawHit, Mathf.Infinity)
                    && rawHit.collider.GetComponentInParent<DogView>() == view;
                Assert.That(rawRaycastHitTheDog, Is.False,
                    "test setup sanity: the probe point must sit outside the bubble's raw collider, " +
                    "so this test exercises the #169 padding rather than redundantly re-testing dead center");

                var routed = TapRouter.RouteTap(cam, probeScreen);

                Assert.That(routed, Is.True,
                    "a tap just beyond the bubble's rendered bounds, but within the #169 padding " +
                    "margin, must still route to the dog");
                Assert.That(presenter.IsOpen, Is.True,
                    "tapping near (not just exactly on) the speech bubble opens the dog's conversation");
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(camGo);
            }
        }

        private static (float minX, float minY, float maxX, float maxY) ProjectedScreenBounds(
            Camera camera, Transform root)
        {
            var bounds = CombinedRendererBounds(root);
            var minX = float.MaxValue;
            var maxX = float.MinValue;
            var minY = float.MaxValue;
            var maxY = float.MinValue;
            for (var i = 0; i < BoundsCornerCount; i++)
            {
                var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                    (i & 1) == 0 ? -1f : 1f,
                    (i & 2) == 0 ? -1f : 1f,
                    (i & 4) == 0 ? -1f : 1f));
                var screen = camera.WorldToScreenPoint(corner);
                minX = Mathf.Min(minX, screen.x);
                maxX = Mathf.Max(maxX, screen.x);
                minY = Mathf.Min(minY, screen.y);
                maxY = Mathf.Max(maxY, screen.y);
            }

            return (minX, minY, maxX, maxY);
        }

        [Test]
        public void SpeechBubble_ProjectsToAReadableTapTargetAtDefaultZoom()
        {
            // #148: Derek's editor check found bubbles rendering tiny — the
            // 0.5-unit graybox bubble was ~1% of screen height once the
            // world moved to the x7 kit scale (#150) with the camera showing
            // 2*DefaultZoom = 36 world units vertically. The bubble is the
            // sole quest-discovery surface, so through the real rig at
            // DefaultZoom on a 1080p-reference view it must project to at
            // least 40 px in both screen axes (minimum-tap-target
            // territory).
            var view = worldRoot.GetComponentsInChildren<DogView>()[0];
            view.Dog.GiveQuest();
            view.RefreshBubble();

            var rigObject = new GameObject("rig-under-test", typeof(Camera));
            var cam = rigObject.GetComponent<Camera>();
            var rig = rigObject.AddComponent<CameraRig>();
            rig.ApplyConfiguration();
            Assert.That(rig.Controller.Zoom,
                Is.EqualTo(Doggiehood.Core.Cameras.CameraController.DefaultZoom),
                "sanity: the rig starts at the default zoom");

            var texture = new RenderTexture(1920, 1080, 0);
            cam.targetTexture = texture;
            try
            {
                var bounds = CombinedRendererBounds(view.transform.Find(DogView.BubbleName));
                var minX = float.MaxValue;
                var maxX = float.MinValue;
                var minY = float.MaxValue;
                var maxY = float.MinValue;
                for (var i = 0; i < 8; i++)
                {
                    var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                        (i & 1) == 0 ? -1f : 1f,
                        (i & 2) == 0 ? -1f : 1f,
                        (i & 4) == 0 ? -1f : 1f));
                    var screen = cam.WorldToScreenPoint(corner);
                    minX = Mathf.Min(minX, screen.x);
                    maxX = Mathf.Max(maxX, screen.x);
                    minY = Mathf.Min(minY, screen.y);
                    maxY = Mathf.Max(maxY, screen.y);
                }

                Assert.That(maxX - minX, Is.GreaterThanOrEqualTo(40f),
                    "speech bubble is too narrow on screen at default zoom to read or tap");
                Assert.That(maxY - minY, Is.GreaterThanOrEqualTo(40f),
                    "speech bubble is too short on screen at default zoom to read or tap");
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(rigObject);
            }
        }

        private static Bounds CombinedRendererBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }

        [Test]
        public void SpeechBubble_HoversAFixedClearanceAboveTheDogsHead_ForAdultsAndPuppies()
        {
            // #148 follow-up: Derek wants the bubble clearly above the
            // dog's head. The hover height is derived from the dog's
            // measured renderer bounds — the bubble's bottom sits
            // BubbleClearanceAboveHead above the tallest body renderer for
            // adults and puppies alike (the old fixed 2.5*scale center
            // ignored the body entirely and left puppy bubbles overlapping
            // the dog). Measured via localPosition minus the bubble's own
            // half height so the assertion is independent of the billboard
            // rotation. #959: that height is DogView.BubbleWorldHeight
            // whether the bubble is the themed sprite or the sphere fallback.
            foreach (var isPuppy in new[] { false, true })
            {
                var dog = new Dog(isPuppy ? "Pup" : "Grown", Breed.Beagle, Personality.Brave, 1, isPuppy);
                var go = new GameObject("hover-dog");
                go.transform.SetParent(worldRoot.transform);
                var view = go.AddComponent<DogView>();
                view.Init(dog, null);

                var bubble = go.transform.Find(DogView.BubbleName);
                var dogTop = float.MinValue;
                foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.transform.IsChildOf(bubble))
                    {
                        continue;
                    }

                    dogTop = Mathf.Max(dogTop, renderer.bounds.max.y);
                }

                var bubbleBottom = bubble.position.y - DogView.BubbleWorldHeight / 2f;
                Assert.That(bubbleBottom - dogTop,
                    Is.EqualTo(DogView.BubbleClearanceAboveHead).Within(0.05f),
                    $"{(isPuppy ? "puppy" : "adult")} bubble must hover the fixed clearance above the head");

                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SpeechBubble_AlwaysFacesTheCamera_RegardlessOfDogFacing()
        {
            // #148 follow-up: the bubble is a billboard. As a child of the
            // dog root it inherits the dog's rotation (wander steering,
            // window anchors), so DogView must re-assert the Core-defined
            // camera-facing orientation — at Init and every frame. With no
            // CameraRig in this fixture, the facing falls back to the fixed
            // default yaw (#266 regression guard: on-launch appearance
            // unchanged).
            var view = worldRoot.GetComponentsInChildren<DogView>()[0];
            var bubble = view.transform.Find(DogView.BubbleName);
            var facing = CameraFacing.Resolve(CameraController.DefaultYaw);
            var expected = Quaternion.Euler(
                facing.PitchDegrees, facing.YawDegrees, facing.RollDegrees);

            Assert.That(Quaternion.Angle(bubble.rotation, expected), Is.LessThan(0.1f),
                "bubble must face the camera straight out of Init");

            // The dog turns while wandering; the bubble must not turn with it.
            view.transform.rotation = Quaternion.Euler(0f, 123f, 0f);
            view.FaceBubbleToCamera();

            Assert.That(Quaternion.Angle(bubble.rotation, expected), Is.LessThan(0.1f),
                "bubble world rotation must stay camera-facing whatever the dog's facing");
        }

        [Test]
        public void SpeechBubble_FollowsTheLiveCameraYaw_AsTheCameraRotates()
        {
            // #266: after #203 added free continuous yaw rotation, the bubble
            // must track the live CameraController.Yaw rather than the fixed
            // 45° starting yaw it was pinned to. Rotate the rig off the
            // default and the bubble's world facing must follow.
            var view = worldRoot.GetComponentsInChildren<DogView>()[0];
            var bubble = view.transform.Find(DogView.BubbleName);

            var rigObject = new GameObject("yaw-rig", typeof(Camera), typeof(CameraRig));
            var rig = rigObject.GetComponent<CameraRig>();
            try
            {
                rig.Controller.Rotate(75f); // 45 default + 75 => 120
                Assert.That(rig.Controller.Yaw, Is.EqualTo(120f).Within(0.001f),
                    "sanity: the rig yaw is rotated off the default");

                view.FaceBubbleToCamera();

                var live = CameraFacing.Resolve(rig.Controller.Yaw);
                var expected = Quaternion.Euler(
                    live.PitchDegrees, live.YawDegrees, live.RollDegrees);
                Assert.That(Quaternion.Angle(bubble.rotation, expected), Is.LessThan(0.1f),
                    "bubble must face the live camera yaw, not the fixed default");

                var fixedFacing = CameraFacing.Resolve(CameraController.DefaultYaw);
                var fixedRotation = Quaternion.Euler(
                    fixedFacing.PitchDegrees, fixedFacing.YawDegrees, fixedFacing.RollDegrees);
                Assert.That(Quaternion.Angle(bubble.rotation, fixedRotation), Is.GreaterThan(1f),
                    "a rotated camera must move the bubble off the old fixed 45° facing");
            }
            finally
            {
                Object.DestroyImmediate(rigObject);
            }
        }

        [Test]
        public void OnlyDogsHousesAndTheExpansionLock_AreInteractable()
        {
            // #37: no other interactable CHARACTER exists in the world — dogs
            // are the only interactable characters. The rest are tappable
            // scenery/affordances (#20): houses, and since #343 the
            // map-expansion lock indicator (Option A — tapping the gold lock
            // raises the unlock confirmation; the tap itself is gated to an
            // affordable/visible lock in ExpansionIndicatorView, this guard
            // only pins the allowed interactable KINDS). Any other interactable
            // kind slipping into the built world is still a failure.
            var interactables = worldRoot.GetComponentsInChildren<MonoBehaviour>(true)
                .OfType<IInteractable>()
                .ToList();

            Assert.That(interactables, Is.Not.Empty);
            Assert.That(
                interactables.All(i => i is DogView || i is HouseView || i is ExpansionIndicatorView),
                Is.True,
                "unexpected interactable kind found");
        }
    }
}
