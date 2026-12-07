using System.Collections.Generic;
using Doggiehood.Core.Art;
using Doggiehood.Core.Cameras;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Ui;
using Doggiehood.Core.World;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// Scene-side dog (#8, #9, #10): body rendered as the dog's own breed
    /// model in its saved coat, at the breed's game scale (#922, through
    /// <see cref="DogModelRig"/>), falling back to graybox capsule+sphere
    /// primitives tinted to the breed coat color when the model can't load.
    /// The breed model plays the clip Core's <see cref="DogClips"/> picks for
    /// the dog's state (Walk at the dog's own speed, SitDown then SitIdle,
    /// LieDown then LieIdle, Idle; Swim and Shake at its pool, #921), and shows its levels of detail
    /// by height on screen through the body's LODGroup (#975, Core's <see cref="LodSwitch"/>); the primitive
    /// fallback stays animation-free. Also owns the speech bubble bound to
    /// HasActiveQuest, wander movement driven by Core's
    /// WanderBehavior/MovementProfile, and pose application per DogState
    /// (#66). Tapping the body opens the dog profile (#165); tapping the
    /// speech bubble opens the conversation (#11) — the two affordances are
    /// split so the bubble stays the sole quest-discovery surface.
    /// </summary>
    public sealed class DogView : MonoBehaviour, IInteractable
    {
        public const string BubbleName = "SpeechBubble";

        /// <summary>#148 follow-up: world-unit gap between the top of the
        /// dog's tallest renderer and the bottom of the speech bubble, so
        /// the bubble reads clearly above the head for adults and puppies
        /// alike. Guarded by an EditMode test.</summary>
        public const float BubbleClearanceAboveHead = 1f;

        /// <summary>#148/#959: the bubble's world height, the same for the
        /// themed #844 sprite and the sphere fallback, so the hover clearance
        /// above the head holds either way.</summary>
        public const float BubbleWorldHeight = 2f;

        /// <summary>#148: bubble size fixed for all dogs (readability at
        /// DefaultZoom in the x7 kit-scale world — see the readable-tap-
        /// target EditMode test); only the hover height adapts, via the
        /// measured body bounds. The sphere fallback's scale; the themed
        /// sprite (#959) is scaled uniformly to <see cref="BubbleWorldHeight"/>,
        /// which keeps it inside this footprint.</summary>
        private static readonly Vector3 BubbleScale = new Vector3(2.4f, BubbleWorldHeight, 0.6f);

        /// <summary>#959: depth (sprite-local units, along the camera's view
        /// axis once billboarded) of the bubble sprite's tap box, so the
        /// raycast hits a solid box rather than a zero-thickness plane. It
        /// adds nothing to the tap zone's on-screen footprint.</summary>
        private const float BubbleColliderDepth = 0.5f;

        /// <summary>An axis-aligned bounding box has 8 corners; used when
        /// projecting the bubble's world bounds to screen space for
        /// TryHandleBubbleTap (#169).</summary>
        private const int BoundsCornerCount = 8;

        /// <summary>Minimum squared travel (world units) before the dog turns
        /// to face its direction of movement — below this the step is
        /// numerically zero and re-facing would jitter. Shared by the wander
        /// step and the #470 quest walk-home turn.</summary>
        private const float FacingThresholdSqr = 0.001f;

        /// <summary>#922: ground speed (m/s) above which a dog counts as
        /// walking even when no wander hop or rest approach moved it (the
        /// QuestDirector's scripted walk home).</summary>
        private const float MovingSpeedThreshold = 0.05f;

        /// <summary>Graybox fallback poses (#66): the capsule is authored
        /// standing on end, so idle pitches it flat; sitting pitches it
        /// less.</summary>
        private const float FallbackIdlePitchDegrees = 90f;
        private const float FallbackSitPitchDegrees = 45f;

        public Dog Dog { get; private set; }

        private WanderBehavior wander;
        private MovementProfile profile;
        // #398: resolves the LIVE walk network each wander step. DogSpawner
        // binds this to () => state.WalkNetwork so an already-spawned dog
        // wanders onto newly unlocked tiles the moment the map grows; a null
        // binding (e.g. a bare EditMode Init) falls back to the starting
        // intersection's static network.
        private System.Func<WalkNetwork> networkProvider;
        private GameObject bubble;

        // #959: the themed bubble sprite's renderer (null on the sphere
        // fallback) and the theme it was last painted in, so a theme switch
        // repaints a live bubble on its next refresh.
        private SpriteRenderer bubbleSpriteRenderer;
        private UiThemeId bubblePaintedTheme;
        private CameraRig cameraRig;
        private OnboardingOverlay onboardingOverlay;
        private Transform body;
        private Vector3 currentTarget;
        private DogState appliedState;
        private bool hasTarget;
        private bool usingImportedModel;

        // #546: the walk-network edge of the wander hop currently in flight, and
        // whether it crosses a road. A dog stepping onto a Crosswalk edge must
        // first claim it on the shared RoadCrossingGate; if a vehicle already
        // holds it the dog waits at its curb node until it releases, and once the
        // dog reaches the far curb it releases its own claim.
        private WalkEdge hopEdge;
        private bool hopIsCrosswalk;
        private bool holdingCrossingClaim;

        // #470: the last wander-reset token observed from Core. When the dog's
        // Dog.WanderResetToken advances (it bumps on every hand-back to the
        // street, e.g. after a quest delivery), the cached wander target is
        // dropped so the next step recomputes a fresh one from the dog's real
        // position instead of beelining to the stale pre-quest target.
        private int lastWanderToken;

        // #967: the dog's rest visit to its comfort item on the patio: the
        // back-yard trip, the step onto the item, the rest and the trip home.
        // Core owns every step and the Rest pose; this view mirrors position,
        // height and visibility. Null when not on a visit.
        private RestVisit restVisit;

        // #922: the breed model and its clips; null on the primitive fallback.
        private DogModelRig rig;

        // #922: where the dog stood last frame, to measure its real speed
        // (wander, rest approach and the scripted quest walk alike) for the
        // Walk clip's playback rate.
        private Vector3 lastPosition;

        // #937: the in-progress trip into the dog's own back yard and back.
        // Core owns every step (route, doors, fades, yard path); this view
        // mirrors the trip's Position and Visibility onto the transform each
        // frame and hands the dog back to the street when it ends. Null when
        // the dog is not on a trip.
        private BackYardTrip backYardTrip;

        // #937: the live game, bound by DogSpawner, so the debug hook can plan
        // a back-yard trip. Null in a bare EditMode Init.
        private GameState boundState;

        // #921: the in-progress visit to the dog's own pool — a back-yard trip
        // to the rim, the swim and shake, and the trip home. Core owns every
        // step; this view mirrors position, height, heading and visibility,
        // plays Swim and Shake, shows the wet coat and throws the water
        // effects. Null when the dog is not on a visit.
        private PoolVisit poolVisit;

        // #921: the swim phase seen last frame, to throw the splash as the dog
        // lands in the water and the droplets as it starts to shake.
        private PoolSwimPhase? lastSwimPhase;

        // #921: whether the coat is showing wet now.
        private bool showingWet;

        // #929: the in-progress visit to one of the house's delivered toys — a
        // back-yard trip to a spot beside it, the play, and the trip home.
        // Core owns every step; this view mirrors position, heading and
        // visibility and plays the play clips. Null when not on a visit.
        private ToyVisit toyVisit;

        /// <summary>#937: how long the debug hook leaves the dog in its back
        /// yard before it heads back in.</summary>
        public const float DebugYardDwellSeconds = 5f;

        /// <summary>#937: the dog's ground height while it is in its back yard
        /// — the lawn, which sits on the shared ground plane.</summary>
        private const float YardGroundHeight = WorldDimensions.RoadSurfaceHeight;

        /// <summary>#937: the smallest scale a fading dog shrinks to; at zero
        /// visibility its renderers are switched off instead, so the
        /// transform never collapses to a zero scale.</summary>
        private const float HiddenScale = 0.01f;

        /// <summary>#937: a dog's visibility, and scale, when fully seen.</summary>
        private const float FullyVisible = 1f;

        /// <summary>Name of the animation clip currently playing, or null
        /// when no animation is wired (primitive fallback, or the breed's
        /// clips weren't found). Exposed for EditMode tests, which can't run
        /// the Play-mode Update loop.</summary>
        public string CurrentAnimationClipName => rig != null ? rig.CurrentClipName : null;

        /// <summary>Local time of the playing clip, for asserting looping in
        /// EditMode tests. 0 when no animation is wired.</summary>
        public double CurrentAnimationTime => rig != null ? rig.CurrentTime : 0.0;

        /// <summary>#868: the clip the breed model is on, or null with no
        /// animated model (primitive fallback).</summary>
        public DogClip? CurrentAnimationClip => rig != null && rig.HasAnimation ? rig.CurrentClip : (DogClip?)null;

        /// <summary>#868, STORE-SHOT-016: freezes the dog for a staged store
        /// shot — it stops running its own update, and its model is sampled on
        /// <paramref name="clip"/> at <paramref name="clipSeconds"/>, the same
        /// way a frame of play samples it. A no-op on the animation without an
        /// animated model.</summary>
        public void HoldPose(DogClip clip, float clipSeconds)
        {
            enabled = false;
            if (rig == null || !rig.HasAnimation)
            {
                return;
            }

            rig.Play(clip);
            rig.Tick(clipSeconds, 1f);
        }

        public void Init(Dog dog, Transform windowAnchor, System.Func<WalkNetwork> networkProvider = null)
        {
            Dog = dog;
            lastWanderToken = dog.WanderResetToken;
            this.networkProvider = networkProvider ?? (() => NeighborhoodLayout.WalkNetwork);
            profile = MovementProfile.ForPersonality(dog.Personality);
            // #430: thread the dog's own house through so its wander may step
            // onto its OWN front walkway (and no other house's).
            wander = new WanderBehavior(StableSeed(dog.Name), profile, this.networkProvider, dog.HouseId);

            var scale = dog.IsPuppy ? DogSizes.PuppyScale : 1f;
            var coat = BreedCoats.ForDog(dog);

            rig = DogModelRig.TryCreate(dog.Breed, dog.Coat, dog.IsPuppy, transform, $"DogView.{dog.Name}");
            usingImportedModel = rig != null;
            if (usingImportedModel)
            {
                // #922: the breed's own model stands in for body+head
                // together, so there is no separate Head sibling in this path.
                body = rig.Root.transform;

                // #148: the imported model has no collider (the primitive
                // fallback rig gets them for free from CreatePrimitive), so
                // without this fitted box TapRouter's raycast passes straight
                // through the dog and taps never register. Added while the
                // root still has identity rotation — ApplyPose runs later.
                // #975: fitted to LOD0 alone, the one collider every level shares.
                TapColliders.AddFitted(gameObject, rig.Detail(0));
            }
            else
            {
                body = GameObject.CreatePrimitive(PrimitiveType.Capsule).transform;
                body.name = "Body";
                body.SetParent(transform);
                body.localRotation = Quaternion.Euler(90f, 0f, 0f);
                body.localScale = new Vector3(0.5f * scale, 0.7f * scale, 0.6f * scale);
                body.localPosition = new Vector3(0f, 0.5f * scale, 0f);
                Paint(body.gameObject, coat);

                var head = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
                head.name = "Head";
                head.SetParent(transform);
                head.localScale = Vector3.one * 0.45f * scale;
                head.localPosition = new Vector3(0f, 0.75f * scale, 0.6f * scale);
                Paint(head.gameObject, coat);
            }

            // #148 follow-up: hover height derived from the measured body
            // (bubble not created yet, so only body/head renderers count).
            // The root still has identity rotation and unit scale here, so
            // world bounds convert to local by subtracting the position.
            // includeInactive: the breed model's level-of-detail children
            // (#922, #975) are the same dog, so they count too.
            var dogTopLocalY = 0f;
            foreach (var bodyRenderer in GetComponentsInChildren<Renderer>(true))
            {
                dogTopLocalY = Mathf.Max(dogTopLocalY, bodyRenderer.bounds.max.y - transform.position.y);
            }

            // #959: the bubble is the active theme's #844 speech-bubble art
            // on a camera-facing quad; if that sprite can't load it falls
            // back to today's white sphere.
            var bubbleSprite = LoadBubbleSprite();
            if (bubbleSprite != null)
            {
                BuildSpriteBubble(bubbleSprite);
            }
            else
            {
                BuildSphereBubble();
            }

            // #148: sized for the x7 kit-scale world — at DefaultZoom the
            // camera shows 36 world units of height, so the bubble needs ~2
            // world units to project to a readable >=40 px tap target on a
            // 1080p-reference view (guarded by an EditMode test).
            bubble.transform.localPosition = new Vector3(
                0f, dogTopLocalY + BubbleClearanceAboveHead + BubbleWorldHeight / 2f, 0f);
            // #148: the bubble carries a collider — it is the sole
            // quest-discovery tap surface (conversation-system.md), and a hit
            // on it routes to this DogView via GetComponentInParent. Inactive
            // bubble (no quest) means inactive collider, so it never
            // intercepts taps meant for the dog underneath.

            ApplyPose(windowAnchor);
            RefreshBubble();
            FaceBubbleToCamera();
            lastPosition = transform.position;
        }

        /// <summary>#959: the active theme's speech-bubble sprite, or null
        /// when it cannot load (the EditMode test seam).</summary>
        private static Sprite LoadBubbleSprite()
        {
            return ChromeKitSprites.Load(UiChromeKit.Marker(UiTheme.Active, UiMarker.SpeechBubble));
        }

        /// <summary>#959: the themed bubble — a SpriteRenderer scaled
        /// uniformly to <see cref="BubbleWorldHeight"/>, drawn untinted, with
        /// a tap box sized to the art. Both themes share one artboard, so a
        /// theme switch only swaps the sprite.</summary>
        private void BuildSpriteBubble(Sprite sprite)
        {
            bubble = new GameObject(BubbleName);
            bubble.transform.SetParent(transform);
            bubble.transform.localScale = Vector3.one * (BubbleWorldHeight / sprite.bounds.size.y);
            bubbleSpriteRenderer = bubble.AddComponent<SpriteRenderer>();
            bubbleSpriteRenderer.sprite = sprite;
            bubblePaintedTheme = UiTheme.Active;

            var tapBox = bubble.AddComponent<BoxCollider>();
            tapBox.size = new Vector3(sprite.bounds.size.x, sprite.bounds.size.y, BubbleColliderDepth);
            tapBox.center = sprite.bounds.center;
        }

        /// <summary>#148: the fallback bubble — a white primitive sphere
        /// that keeps its own SphereCollider.</summary>
        private void BuildSphereBubble()
        {
            bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bubble.name = BubbleName;
            bubble.transform.SetParent(transform);
            bubble.transform.localScale = BubbleScale;
            Paint(bubble, Color.white);
        }

        /// <summary>#959: after a theme switch, swaps a live sprite bubble to
        /// the new theme's art. The sphere fallback has nothing to repaint.</summary>
        private void RepaintBubbleForTheme()
        {
            if (bubbleSpriteRenderer == null || bubblePaintedTheme == UiTheme.Active)
            {
                return;
            }

            bubblePaintedTheme = UiTheme.Active;
            var sprite = LoadBubbleSprite();
            if (sprite != null)
            {
                bubbleSpriteRenderer.sprite = sprite;
            }
        }

        /// <summary>#148 follow-up / #266: billboards the bubble at the
        /// Core-defined camera-facing orientation (<see cref="CameraFacing"/>),
        /// sourced from the live camera yaw so the bubble stays head-on at
        /// every rotation (#203) rather than pinned to the old fixed 45° yaw.
        /// The bubble inherits the dog's rotation as a child, so this
        /// world-space re-assert runs at Init and every frame. Purely
        /// rotational: the collider stays a sphere and the tap routing is
        /// unaffected.</summary>
        public void FaceBubbleToCamera()
        {
            WorldMarkerBillboard.Face(bubble.transform, ResolveCameraRig());
        }

        /// <summary>Lazily finds and caches the scene's <see cref="CameraRig"/>
        /// so the bubble can read live yaw (#266) without a per-frame scene
        /// scan. Re-searches while null, so a rig created after Init is still
        /// picked up; null (no rig) makes <see cref="WorldMarkerBillboard"/>
        /// fall back to the fixed default yaw.</summary>
        private CameraRig ResolveCameraRig()
        {
            if (cameraRig == null)
            {
                cameraRig = FindFirstObjectByType<CameraRig>();
            }

            return cameraRig;
        }

        /// <summary>Tapping a dog's body opens its profile (#165,
        /// docs/specs/ui/dog-profile.md). The conversation is reached instead
        /// by tapping the speech bubble — the sole quest-discovery surface
        /// (conversation-system.md, #11) — routed through
        /// <see cref="OpenConversation"/>.</summary>
        public void OnTapped()
        {
            Doggiehood.Core.Audio.AudioEventBus.Publish(Doggiehood.Core.Audio.SfxEvent.Bark);

            var overlay = FindFirstObjectByType<DogProfileOverlay>();
            if (overlay != null)
            {
                overlay.Open(Dog);
            }
        }

        /// <summary>Opens this dog's conversation (#11) — the speech bubble's
        /// action. Core decides whether anything opens; a dog with no active
        /// quest is a silent no-op. Separate from <see cref="OnTapped"/> so the
        /// bubble surfaces the quest while the body opens the profile (#165).</summary>
        public void OpenConversation()
        {
            Doggiehood.Core.Audio.AudioEventBus.Publish(Doggiehood.Core.Audio.SfxEvent.Bark);

            var presenter = FindFirstObjectByType<ConversationPresenter>();
            if (presenter != null)
            {
                presenter.TryOpen(Dog);
            }
        }

        /// <summary>#169: true when the bubble is currently shown (a quest
        /// is active) and the given screen-space tap falls within its
        /// projected bounds, padded per Core's BubbleTapZone. A mouse
        /// cursor is pixel-precise; a finger touch is not — the #148/#158
        /// SphereCollider-only raycast has zero forgiveness for a tap that
        /// visually reads as "on the bubble" but lands a little outside its
        /// exact rendered mesh, which this catches. Calls OnTapped and
        /// returns true on a hit; otherwise a no-op false (bubble inactive,
        /// no renderers yet, or the tap missed even the padded zone).
        /// TapRouter checks this ahead of its physics raycast.</summary>
        public bool TryHandleBubbleTap(Camera camera, Vector2 screenPosition)
        {
            if (!bubble.activeSelf)
            {
                return false;
            }

            var renderers = bubble.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return false;
            }

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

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

            if (!BubbleTapZone.Contains(minX, minY, maxX, maxY, screenPosition.x, screenPosition.y))
            {
                return false;
            }

            OpenConversation();
            return true;
        }

        /// <summary>Applies the pose for the dog's current state (#66). The
        /// breed model (#922) is posed by its clips (see
        /// <see cref="TickAnimation(float, bool)"/>), so its body always stays
        /// upright on its ground-level pivot. The graybox capsule fallback is
        /// authored standing on end (its idle is a 90° pitch to lay it flat)
        /// and shows each state as a distinct body rotation.</summary>
        public void ApplyPose(Transform windowAnchor)
        {
            appliedState = Dog.State;

            if (Dog.State == DogState.WindowWatch && windowAnchor != null)
            {
                transform.position = windowAnchor.position;
                transform.rotation = windowAnchor.rotation;
            }

            if (usingImportedModel)
            {
                body.localRotation = Quaternion.identity;
                return;
            }

            var idle = Quaternion.Euler(FallbackIdlePitchDegrees, 0f, 0f);

            switch (Dog.State)
            {
                case DogState.WindowWatch:
                    body.localRotation = idle;
                    break;
                case DogState.Rest:
                    body.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    break;
                case DogState.Sit:
                    body.localRotation = Quaternion.Euler(FallbackSitPitchDegrees, 0f, 0f);
                    break;
                default:
                    body.localRotation = idle;
                    break;
            }
        }

        public void RefreshBubble()
        {
            // #329: the bubble follows the dog's active quest, except that
            // during onboarding the target dog's bubble is gated to appear
            // only at the TapBubble step — so the player can't open the
            // conversation during Pan/Zoom and strand the tutorial.
            bubble.SetActive(Dog.HasActiveQuest && !SuppressedByOnboarding());
            RepaintBubbleForTheme();
        }

        /// <summary>#329: consults the live onboarding overlay (if one exists)
        /// for whether this dog's bubble is currently gated shut. Only ever
        /// true for the onboarding target dog before the TapBubble step; the
        /// short-circuit in <see cref="RefreshBubble"/> keeps the lookup off
        /// the path for dogs without a quest, and the resolved overlay is
        /// cached like the camera rig. No overlay (post-onboarding, or a save
        /// with onboarding already complete) means no suppression.</summary>
        private bool SuppressedByOnboarding()
        {
            if (onboardingOverlay == null)
            {
                onboardingOverlay = FindFirstObjectByType<OnboardingOverlay>();
            }

            return onboardingOverlay != null && onboardingOverlay.SuppressesBubbleFor(Dog);
        }

        private void Update()
        {
            RefreshBubble();

            if (appliedState != Dog.State)
            {
                ApplyPose(null);
            }

            var moving = false;
            if (poolVisit != null)
            {
                moving = TickPoolVisit(Time.deltaTime);
            }
            else if (toyVisit != null)
            {
                moving = TickToyVisit(Time.deltaTime);
            }
            else if (backYardTrip != null)
            {
                moving = TickBackYardTrip(Time.deltaTime);
            }
            else if (restVisit != null)
            {
                moving = TickRestVisit(Time.deltaTime);
            }
            else
            {
                moving = TickWander(Time.deltaTime);
            }

            // #922: measure the dog's real ground speed this frame, so the
            // scripted quest walk (moved by the QuestDirector) walks too and
            // every gait plays the Walk clip at a rate that matches its speed.
            var travelled = transform.position - lastPosition;
            travelled.y = 0f;
            lastPosition = transform.position;
            var speed = Time.deltaTime > 0f ? travelled.magnitude / Time.deltaTime : 0f;
            moving = moving || speed > MovingSpeedThreshold;

            TickAnimation(Time.deltaTime, moving, speed > MovingSpeedThreshold ? speed : profile.Speed);
            FaceBubbleToCamera();
        }

        /// <summary>#470: true when the dog is holding a cached wander target.
        /// Exposed for EditMode tests, which can't run the Play-mode Update
        /// loop.</summary>
        public bool HasWanderTarget => hasTarget;

        /// <summary>#470: the dog's current cached wander destination (only
        /// meaningful while <see cref="HasWanderTarget"/>). Exposed for
        /// EditMode tests.</summary>
        public Vector3 WanderTarget => currentTarget;

        /// <summary>Advances the free-roam wander one frame: picks a fresh
        /// target when needed (including right after a #470 delivery hand-back,
        /// signalled by Core's <see cref="Dog.WanderResetToken"/>), steps
        /// toward it, and turns to face the direction of travel. A no-op
        /// returning false when the dog isn't currently a wanderer (window
        /// dog, or mid-delivery — the QuestDirector owns the transform then).
        /// Returns whether the dog visibly moved this frame (drives the walk
        /// take). Public so EditMode tests can drive a wander step without the
        /// Play-mode Update loop, like <see cref="TickRestVisit"/>.</summary>
        public bool TickWander(float deltaTime)
        {
            if (!Dog.WantsToWander)
            {
                return false;
            }

            ConsumeWanderReset();

            if (!hasTarget)
            {
                var next = wander.NextTarget(new GridPoint(transform.position.x, transform.position.z));
                BeginWanderHop(next);
            }

            // #546: yield at the curb. A hop across a crosswalk may only proceed
            // once this dog claims that crosswalk on the shared gate; while a
            // vehicle holds it the dog stays put at its curb node (no advance) and
            // retries on later frames.
            if (hopIsCrosswalk && !holdingCrossingClaim)
            {
                if (!RoadCrossingGate.Shared.TryEnter(hopEdge, this))
                {
                    return false;
                }

                holdingCrossingClaim = true;
            }

            var step = profile.Speed * deltaTime;
            transform.position = Vector3.MoveTowards(transform.position, currentTarget, step);
            var toward = currentTarget - transform.position;
            if (toward.sqrMagnitude > FacingThresholdSqr)
            {
                transform.rotation = Quaternion.LookRotation(toward.normalized, Vector3.up);
                return true;
            }

            ArriveAtWanderTarget();
            return false;
        }

        /// <summary>
        /// #546: begins a wander hop toward network node <paramref name="toNode"/>
        /// from the dog's current node, resolving the connecting walk edge so a
        /// crosswalk hop can be gated at the curb. Production picks
        /// <paramref name="toNode"/> from <see cref="WanderBehavior"/>; exposed
        /// publicly so an EditMode test can drive a deterministic hop across a
        /// specific crosswalk (the random wander can't be steered onto one).
        /// </summary>
        public void BeginWanderHop(GridPoint toNode)
        {
            var network = networkProvider();
            var fromNode = network.NearestWalkableNode(
                new GridPoint(transform.position.x, transform.position.z));
            hopEdge = ResolveHopEdge(network, fromNode, toNode, out hopIsCrosswalk);
            var groundY = network.GroundHeight(fromNode, toNode);
            currentTarget = new Vector3(toNode.X, groundY, toNode.Z);
            hasTarget = true;
            holdingCrossingClaim = false;
        }

        /// <summary>#546: the dog reached its target node — drop the target and,
        /// if this hop crossed a road, release the crosswalk claim so the next
        /// waiting occupant may enter.</summary>
        private void ArriveAtWanderTarget()
        {
            hasTarget = false;
            AbandonCrossing();
        }

        /// <summary>#546: releases any crosswalk claim this dog holds and clears
        /// the in-flight crosswalk state, so a claim never leaks when the hop
        /// completes, when the scripted quest walk / rest approach takes over, or
        /// on a wander reset.</summary>
        private void AbandonCrossing()
        {
            if (holdingCrossingClaim)
            {
                RoadCrossingGate.Shared.Exit(hopEdge, this);
                holdingCrossingClaim = false;
            }

            hopIsCrosswalk = false;
        }

        /// <summary>#546: the walk edge joining <paramref name="fromNode"/> to
        /// <paramref name="toNode"/>, and whether it is a crosswalk. Returns a
        /// default edge (and false) when the two aren't directly joined — e.g. a
        /// stuck dog whose next node is itself — in which case no gating applies.</summary>
        private static WalkEdge ResolveHopEdge(
            WalkNetwork network, GridPoint fromNode, GridPoint toNode, out bool isCrosswalk)
        {
            foreach (var edge in network.EdgesFrom(fromNode))
            {
                if (edge.Other(fromNode).Equals(toNode))
                {
                    isCrosswalk = edge.Kind == WalkEdgeKind.Crosswalk;
                    return edge;
                }
            }

            isCrosswalk = false;
            return default;
        }

        /// <summary>#470: drops the cached wander target if Core has advanced
        /// the dog's reset token since we last looked — so a delivery
        /// hand-back forces a fresh target computed from the dog's real (home)
        /// position rather than resuming the stale pre-quest one.</summary>
        private void ConsumeWanderReset()
        {
            if (Dog.WanderResetToken != lastWanderToken)
            {
                hasTarget = false;
                AbandonCrossing();
                lastWanderToken = Dog.WanderResetToken;
            }
        }

        /// <summary>#470: the QuestDirector's scripted walk home is taking over
        /// this dog's transform — drop any cached wander target so the wander
        /// branch can't beeline to it, and so the resume after delivery starts
        /// fresh. Public so the director and EditMode tests can invoke the
        /// takeover directly.</summary>
        public void BeginQuestWalk()
        {
            hasTarget = false;
            currentTarget = Vector3.zero;
            AbandonCrossing();
        }

        /// <summary>#470: one scripted-walk step toward a route waypoint —
        /// turns to face the direction of travel BEFORE moving (fixing the
        /// moonwalk where WalkDogHome never wrote rotation), then advances by
        /// <paramref name="maxDistance"/>. Facing is flattened to the ground
        /// plane so the dog turns (yaw) rather than tipping toward the y=0
        /// route point. Public so the QuestDirector drives it and EditMode
        /// tests can assert facing.</summary>
        public void WalkTowardWaypoint(Vector3 target, float maxDistance)
        {
            var before = transform.position;
            var toward = new Vector3(target.x - before.x, 0f, target.z - before.z);
            if (toward.sqrMagnitude > FacingThresholdSqr)
            {
                transform.rotation = Quaternion.LookRotation(toward.normalized, Vector3.up);
            }

            transform.position = Vector3.MoveTowards(before, target, maxDistance);
        }

        /// <summary>
        /// Picks the next wander destination from the LIVE walk network
        /// (#398): snaps <paramref name="fromPosition"/> to the nearest
        /// walkable node, asks Core's <see cref="WanderBehavior"/> for the
        /// next node, and resolves the ground height for the hop (#151 — the
        /// paving sits above the road, so a fixed Y clips the legs into it). Because the network is resolved
        /// through the live provider on every call, an already-spawned dog
        /// automatically wanders onto tiles unlocked after it spawned. Public
        /// so EditMode tests can drive the wander step without the Play-mode
        /// Update loop, exactly like <see cref="TickAnimation"/>.
        /// </summary>
        public Vector3 SelectWanderTarget(Vector3 fromPosition)
        {
            var network = networkProvider();
            var current = new GridPoint(fromPosition.x, fromPosition.z);
            var currentNode = network.NearestWalkableNode(current);
            var next = wander.NextTarget(current);
            var groundY = network.GroundHeight(currentNode, next);
            return new Vector3(next.X, groundY, next.Z);
        }

        /// <summary>#967: true while the dog is on its way to, resting on, or back
        /// from its comfort item — QuestDirector checks this so it doesn't start a
        /// second visit for a dog already on one.</summary>
        public bool IsOnRestVisit => restVisit != null;

        /// <summary>#967: true while the dog lies on its comfort item.</summary>
        public bool IsRestingOnComfortItem => restVisit != null && restVisit.IsResting;

        /// <summary>
        /// #967: sends the dog to rest on its comfort item on the patio. Core plans
        /// the whole visit (<see cref="RestVisit.TryPlan"/>): through its house into
        /// its back yard, onto the item, a fixed rest, and home the same way. False
        /// when the dog may not rest, is busy, or can't get there.
        /// </summary>
        public bool TryBeginRestVisit(GameState state)
        {
            if (IsBusy)
            {
                return false;
            }

            var position = new GridPoint(transform.position.x, transform.position.z);
            if (!RestVisit.TryPlan(state, Dog, position, out var visit))
            {
                return false;
            }

            restVisit = visit;
            Dog.BeginRestVisit();
            hasTarget = false;
            AbandonCrossing();
            return true;
        }

        /// <summary>
        /// #967: one step of the rest visit — mirrors Core's position, height and
        /// visibility onto the dog (Core enters and leaves the Rest pose), and on
        /// the visit's end hands the dog back to the street at its front door.
        /// Returns whether the dog walked. Called by Update, and directly by
        /// EditMode tests.
        /// </summary>
        public bool TickRestVisit(float deltaTime)
        {
            if (restVisit == null)
            {
                return false;
            }

            var before = transform.position;
            restVisit.Advance(deltaTime, profile.Speed);

            var groundY = restVisit.IsInBackYard ? YardGroundHeight : before.y;
            var height = restVisit.Height;
            transform.position = new Vector3(
                restVisit.Position.X,
                height.HasValue ? YardGroundHeight + height.Value : groundY,
                restVisit.Position.Z);

            var toward = transform.position - before;
            toward.y = 0f;
            var walked = toward.sqrMagnitude > FacingThresholdSqr;
            if (walked)
            {
                transform.rotation = Quaternion.LookRotation(toward.normalized, Vector3.up);
            }

            ApplyVisibility(restVisit.Visibility);

            if (restVisit.IsFinished)
            {
                restVisit = null;
                ApplyVisibility(FullyVisible);
                Dog.PlaceOnStreet();
            }

            return walked;
        }

        /// <summary>#937: binds the live game so the dog can plan a back-yard
        /// trip from its debug hook. Called by DogSpawner.</summary>
        public void BindState(GameState state)
        {
            boundState = state;
        }

        /// <summary>#937: true while the dog is on its back-yard trip.</summary>
        public bool IsOnBackYardTrip => backYardTrip != null;

        /// <summary>#937: the trip's current phase; Finished when there is no trip.</summary>
        public BackYardTripPhase BackYardTripPhase =>
            backYardTrip != null ? backYardTrip.Phase : BackYardTripPhase.Finished;

        /// <summary>
        /// #937: sends the dog through its own house into its own back yard,
        /// to <paramref name="target"/>. Core plans the whole trip
        /// (<see cref="BackYardTrip.TryPlan"/>); false when the dog has no
        /// walk route to its front door, or is already busy (on a trip, walking
        /// over to rest, or mid-delivery).
        /// </summary>
        public bool TrySendToBackYard(GameState state, GridPoint target, float? dwellSeconds = null)
        {
            if (IsBusy)
            {
                return false;
            }

            var position = new GridPoint(transform.position.x, transform.position.z);
            if (!BackYardTrip.TryPlan(state, Dog, position, target, out var trip, dwellSeconds))
            {
                return false;
            }

            backYardTrip = trip;
            Dog.BeginBackYardTrip();
            hasTarget = false;
            AbandonCrossing();
            return true;
        }

        /// <summary>
        /// #937: one step of the back-yard trip — mirrors Core's position and
        /// visibility onto the dog, and on the trip's end hands the dog back
        /// to the street at its front door. Returns whether the dog walked.
        /// Called by Update, and directly by EditMode tests.
        /// </summary>
        public bool TickBackYardTrip(float deltaTime)
        {
            if (backYardTrip == null)
            {
                return false;
            }

            var before = transform.position;
            backYardTrip.Advance(deltaTime, profile.Speed);

            var groundY = backYardTrip.IsInBackYard ? YardGroundHeight : before.y;
            transform.position = new Vector3(backYardTrip.Position.X, groundY, backYardTrip.Position.Z);

            var toward = transform.position - before;
            toward.y = 0f;
            var moving = toward.sqrMagnitude > FacingThresholdSqr;
            if (moving)
            {
                transform.rotation = Quaternion.LookRotation(toward.normalized, Vector3.up);
            }

            ApplyVisibility(backYardTrip.Visibility);

            if (backYardTrip.IsFinished)
            {
                backYardTrip = null;
                ApplyVisibility(FullyVisible);
                Dog.PlaceOnStreet();
            }

            return moving;
        }

        /// <summary>Already moved by something other than wander: a back-yard
        /// trip, a pool visit, a toy visit, a rest visit, or a delivery.</summary>
        private bool IsBusy => backYardTrip != null || poolVisit != null || toyVisit != null || restVisit != null
            || !Dog.WantsToWander;

        /// <summary>#929: true while the dog is on its way to, at, or back from a toy.</summary>
        public bool IsOnToyVisit => toyVisit != null;

        /// <summary>#929: true while the dog is playing beside the toy.</summary>
        public bool IsPlayingWithToy => toyVisit != null && toyVisit.IsPlaying;

        /// <summary>
        /// #929: sends the dog to play with one of <paramref name="toys"/> (its
        /// house's showing toys). Core plans the whole visit
        /// (<see cref="ToyVisit.TryPlan"/>); false when the dog may not play,
        /// is busy, or can't get there.
        /// </summary>
        public bool TryBeginToyVisit(GameState state, IReadOnlyList<DeliveredToy> toys, System.Random rng)
        {
            if (IsBusy)
            {
                return false;
            }

            var position = new GridPoint(transform.position.x, transform.position.z);
            if (!ToyVisit.TryPlan(state, Dog, position, toys, rng, out var visit))
            {
                return false;
            }

            toyVisit = visit;
            Dog.BeginBackYardTrip();
            hasTarget = false;
            AbandonCrossing();
            return true;
        }

        /// <summary>
        /// #929: one step of the toy visit — mirrors Core's position, heading
        /// and visibility onto the dog, and on the visit's end hands the dog
        /// back to the street at its front door. Returns whether the dog
        /// walked. Called by Update, and directly by EditMode tests.
        /// </summary>
        public bool TickToyVisit(float deltaTime)
        {
            if (toyVisit == null)
            {
                return false;
            }

            var before = transform.position;
            toyVisit.Advance(deltaTime, profile.Speed);

            var groundY = toyVisit.IsInBackYard ? YardGroundHeight : before.y;
            transform.position = new Vector3(toyVisit.Position.X, groundY, toyVisit.Position.Z);

            var heading = toyVisit.Heading;
            var walked = false;
            if (heading.HasValue)
            {
                transform.rotation = Quaternion.LookRotation(new Vector3(heading.Value.X, 0f, heading.Value.Z), Vector3.up);
            }
            else
            {
                var toward = transform.position - before;
                toward.y = 0f;
                walked = toward.sqrMagnitude > FacingThresholdSqr;
                if (walked)
                {
                    transform.rotation = Quaternion.LookRotation(toward.normalized, Vector3.up);
                }
            }

            ApplyVisibility(toyVisit.Visibility);

            if (toyVisit.IsFinished)
            {
                toyVisit = null;
                ApplyVisibility(FullyVisible);
                Dog.PlaceOnStreet();
            }

            return walked;
        }

        /// <summary>#921: true while the dog is on its way to, in, or back from its pool.</summary>
        public bool IsOnPoolVisit => poolVisit != null;

        /// <summary>#921: the swim's phase while the dog is at its pool; null otherwise.</summary>
        public PoolSwimPhase? PoolSwimPhase => poolVisit != null ? poolVisit.SwimPhase : null;

        /// <summary>#921: true from the hop out of the pool until the shake ends.</summary>
        public bool IsWet => poolVisit != null && poolVisit.IsWet;

        /// <summary>
        /// #921: sends the dog to swim in its own pool. Core plans the whole
        /// visit (<see cref="PoolVisit.TryPlan"/>); false when the dog may not
        /// swim (no pool of its own, a puppy, busy) or can't get there.
        /// </summary>
        public bool TryBeginPoolVisit(GameState state)
        {
            if (IsBusy)
            {
                return false;
            }

            var position = new GridPoint(transform.position.x, transform.position.z);
            if (!PoolVisit.TryPlan(state, Dog, position, out var visit))
            {
                return false;
            }

            poolVisit = visit;
            lastSwimPhase = null;
            Dog.BeginBackYardTrip();
            hasTarget = false;
            AbandonCrossing();
            return true;
        }

        /// <summary>
        /// #921: one step of the pool visit — mirrors Core's position, height,
        /// heading and visibility onto the dog, shows the wet coat, throws the
        /// splash and the droplets, and on the visit's end hands the dog back
        /// to the street at its front door. Returns whether the dog walked.
        /// Called by Update, and directly by EditMode tests.
        /// </summary>
        public bool TickPoolVisit(float deltaTime)
        {
            if (poolVisit == null)
            {
                return false;
            }

            var before = transform.position;
            poolVisit.Advance(deltaTime, profile.Speed);

            var groundY = poolVisit.IsInBackYard ? YardGroundHeight : before.y;
            var height = poolVisit.Height;
            transform.position = new Vector3(
                poolVisit.Position.X,
                height.HasValue ? YardGroundHeight + height.Value : groundY,
                poolVisit.Position.Z);

            var heading = poolVisit.Heading;
            var walked = false;
            if (heading.HasValue)
            {
                transform.rotation = Quaternion.LookRotation(new Vector3(heading.Value.X, 0f, heading.Value.Z), Vector3.up);
            }
            else
            {
                var toward = transform.position - before;
                toward.y = 0f;
                walked = toward.sqrMagnitude > FacingThresholdSqr;
                if (walked)
                {
                    transform.rotation = Quaternion.LookRotation(toward.normalized, Vector3.up);
                }
            }

            ApplyVisibility(poolVisit.Visibility);
            ShowWet(poolVisit.IsWet);
            ThrowWaterEffects(poolVisit.SwimPhase, poolVisit.Water);

            if (poolVisit.IsFinished)
            {
                poolVisit = null;
                lastSwimPhase = null;
                ApplyVisibility(FullyVisible);
                ShowWet(false);
                Dog.PlaceOnStreet();
            }

            return walked;
        }

        private void ShowWet(bool wet)
        {
            if (wet == showingWet)
            {
                return;
            }

            showingWet = wet;
            WetCoatView.Apply(body.gameObject, wet);
        }

        /// <summary>#921: a splash as the dog lands in the water, droplets as
        /// it starts to shake.</summary>
        private void ThrowWaterEffects(PoolSwimPhase? phase, PoolWater water)
        {
            if (phase == lastSwimPhase)
            {
                return;
            }

            if (phase == Doggiehood.Core.Dogs.PoolSwimPhase.Swimming)
            {
                var surface = new Vector3(transform.position.x, YardGroundHeight + water.SurfaceHeight, transform.position.z);
                WaterBurst.Splash(surface, transform.parent);
            }
            else if (phase == Doggiehood.Core.Dogs.PoolSwimPhase.Shaking)
            {
                // From the dog's back, where the shake throws the water off.
                WaterBurst.Droplets(transform.position + Vector3.up * DogSizes.AdultBackHeight(Dog.Breed), transform);
            }

            lastSwimPhase = phase;
        }

        /// <summary>#937: shows the trip's fade on the dog. The breed models'
        /// glTF materials have no fade mode wired up in the built-in pipeline,
        /// so the dog fades by shrinking away where it stands, and its
        /// renderers switch off while it is unseen inside the house.</summary>
        private void ApplyVisibility(float visibility)
        {
            transform.localScale = Vector3.one * Mathf.Max(visibility, HiddenScale);

            var shown = visibility > 0f;
            foreach (var bodyRenderer in GetComponentsInChildren<Renderer>(true))
            {
                bodyRenderer.enabled = shown;
            }
        }

        /// <summary>#937: debug-only hook (from the component's context menu
        /// in the Editor) to send this dog into its back yard, since nothing in
        /// the game triggers a trip yet. It aims at the middle of the back
        /// yard; if that spot can't be reached the dog comes back out of its
        /// front door, which is the trip's own fallback.</summary>
        [ContextMenu("Debug: send into back yard")]
        private void DebugSendIntoBackYard()
        {
            if (boundState == null)
            {
                Debug.LogWarning($"DogView.{Dog.Name}: no game bound, so no back-yard trip can be planned.");
                return;
            }

            // #1111: the back yard the dog walks is its house site's.
            var target = HouseSite.For(boundState.GetHouseLot(Dog.HouseId), boundState).BackYard.Center;
            if (!TrySendToBackYard(boundState, target, DebugYardDwellSeconds))
            {
                Debug.LogWarning($"DogView.{Dog.Name}: could not set off for its back yard.");
            }
        }

        /// <summary>Advances the breed model's animation by one frame at the
        /// dog's movement-profile speed. See
        /// <see cref="TickAnimation(float, bool, float)"/>.</summary>
        public void TickAnimation(float deltaTime, bool isMoving)
        {
            TickAnimation(deltaTime, isMoving, profile.Speed);
        }

        /// <summary>Advances the breed model's animation by one frame (#922):
        /// Core's <see cref="DogClips.Select"/> picks the clip for the dog's
        /// state (Walk while moving, Idle standing, SitDown then SitIdle,
        /// LieDown then LieIdle), and Walk plays at the rate that matches
        /// <paramref name="moveSpeed"/> (m/s) to the breed's stride at its
        /// rendered size, so every mood's gait keeps its feet planted. Public
        /// so EditMode tests can drive frames deterministically — they can't
        /// run the Play-mode Update loop. A silent no-op when no animation is
        /// wired (primitive fallback, or the breed's clips weren't found).</summary>
        public void TickAnimation(float deltaTime, bool isMoving, float moveSpeed)
        {
            if (rig == null || !rig.HasAnimation)
            {
                return;
            }

            // #921: at its pool the swim picks the clip (Swim, Shake, or Idle
            // through the hops); otherwise the dog's state does.
            // #929: beside a toy the play picks it (PlayBow then TailWag, or
            // sitting by the chew bone).
            var swimPhase = PoolSwimPhase;
            DogClip desired;
            if (swimPhase.HasValue)
            {
                desired = DogClips.ForPoolSwim(swimPhase.Value);
            }
            else if (IsPlayingWithToy)
            {
                desired = DogClips.ForToyPlay(toyVisit.Toy.ItemName, rig.CurrentClip, rig.CurrentClipFinished);
            }
            else
            {
                desired = DogClips.Select(Dog.State, isMoving, rig.CurrentClip, rig.CurrentClipFinished);
            }
            if (desired != rig.CurrentClip)
            {
                rig.Play(desired);
            }

            var rate = desired == DogClip.Walk
                ? DogClips.WalkPlaybackRate(Dog.Breed, Dog.IsPuppy, moveSpeed)
                : 1f;
            rig.Tick(deltaTime, rate);
        }

        private void OnDestroy()
        {
            // #546: never leave a crosswalk claimed when the dog is torn down.
            AbandonCrossing();

            // Leaked PlayableGraphs spam errors on domain reload/exit.
            if (rig != null)
            {
                rig.Dispose();
            }
        }

        private static int StableSeed(string name)
        {
            var seed = 17;
            foreach (var c in name)
            {
                seed = seed * 31 + c;
            }

            return seed;
        }

        private static void Paint(GameObject target, Color color)
        {
            var material = new Material(Shader.Find("Standard"));
            material.color = color;
            target.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
