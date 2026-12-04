using Doggiehood.Core.Art;
using Doggiehood.Core.Cameras;
using Doggiehood.Core.Quests;
using Doggiehood.Core.World;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// The hidden lost item for a LostItem quest (#31): a small object at
    /// the quest's hidden world position. Tapping it forwards to Core,
    /// which decides whether the quest completes. No hints, no radar.
    ///
    /// #335 / #922: a lost "puppy" is a puppy of the quest dog's own breed
    /// and coat (the same <see cref="DogModelRig"/> every roster dog renders
    /// through, see <see cref="DogView"/>), at puppy scale, staying in place
    /// with a slow look-around yaw while its Idle clip plays. #928: a lost
    /// toy or ball is the quest dog's own toy design (#332) or ball colour
    /// (#333), picked per dog by Core's <see cref="PlayItemModels"/>. Any
    /// other subject, or a model that can't load, renders the graybox sphere
    /// fallback.
    ///
    /// #311: also offers a screen-space padded tap fallback
    /// (<see cref="TryHandleLostItemTap"/>), checked by TapRouter ahead of
    /// its physics raycast — mirroring the dog speech bubble precedent
    /// (#169, DogView.TryHandleBubbleTap). The ball's SphereCollider (radius
    /// 0.3) projects to a tiny on-screen target under the fixed 45-degree
    /// rig, and the full-map ground Plane collider underlies the whole spawn
    /// area, so a bare Physics.Raycast has effectively zero forgiveness for
    /// touch imprecision — without the padded fallback, the intended
    /// QuestManager.LostItemTapRadius tolerance never actually gets
    /// exercised at runtime, since a hit always arrives with the item's own
    /// exact position (distance 0).
    /// </summary>
    public sealed class LostItemView : MonoBehaviour, IInteractable
    {
        /// <summary>An axis-aligned bounding box has 8 corners; used when
        /// projecting the item's world bounds to screen space for
        /// <see cref="TryHandleLostItemTap"/> (#311).</summary>
        private const int BoundsCornerCount = 8;

        /// <summary>#335: a lost "puppy" renders its quest dog's breed model
        /// rather than the graybox sphere.</summary>
        private const string PuppyItemName = "puppy";

        // #922: the puppy's breed model and Idle clip; null for the sphere.
        private DogModelRig rig;

        /// <summary>#335 (optional "consider"): a slow in-place yaw so the
        /// puppy appears to look around while staying put. Rotation only —
        /// never any translation.</summary>
        private const float LookAroundDegreesPerSecond = 30f;

        /// <summary>Graybox sphere fallback geometry for a subject with no
        /// model. Named per rule #161.</summary>
        public const float SphereScale = 0.6f;
        private const float SphereGroundHeight = 0.3f;

        /// <summary>#521/#535: child object names for the finder-glow parts, so
        /// EditMode tests and any wiring can find them by name. The revised
        /// glow (#535) is the ground ring only.</summary>
        private const string GlowRootName = "FinderGlow";
        private const string GroundRingName = "GroundRing";

        /// <summary>Translucency of the graybox glow material — the ground ring
        /// reads as a soft pool of light on the surface rather than a solid red
        /// disc. Named per #161.</summary>
        private const float GlowAlpha = 0.55f;

        /// <summary>Unity Standard-shader keyword/constants for switching a
        /// cloned material to additive-ish transparent rendering so the glow
        /// blends over the surface instead of occluding it.</summary>
        private const string ShaderModeProperty = "_Mode";
        private const float ShaderTransparentMode = 3f;

        private GameState state;
        private bool looksAround;

        /// <summary>#704: the quest this item belongs to, so the director can
        /// tell which accepted quests already have their item in the world when
        /// it re-syncs after a relaunch (mirrors
        /// <see cref="DecorationView.Decoration"/>).</summary>
        public Quest Quest { get; private set; }

        private Transform glowRoot;

        /// <summary>#928: the child holding a lost toy's or ball's model.</summary>
        public const string ModelChildName = "Model";

        public static LostItemView Spawn(GameState state, Quest quest, Transform parent)
        {
            if (quest.ItemName == PuppyItemName)
            {
                return SpawnPuppy(state, quest, parent);
            }

            return SpawnPlayItem(state, quest, parent) ?? SpawnSphere(state, quest, parent);
        }

        /// <summary>#928: a lost toy or ball is the quest dog's own toy design
        /// or ball colour (Core's <see cref="PlayItemModels"/>), at scale 1
        /// with its pivot resting on the surface it is hidden on, and a fitted
        /// tap collider (the imported model ships none). Null when the subject
        /// has no model or it can't load, so the caller falls back to the
        /// sphere.</summary>
        private static LostItemView SpawnPlayItem(GameState state, Quest quest, Transform parent)
        {
            var variant = PlayItemModels.ModelFor(quest.ItemName, quest.DogName);
            if (variant == null)
            {
                return null;
            }

            var prefab = Resources.Load<GameObject>(variant.ResourcePath);
            if (prefab == null)
            {
                return null;
            }

            var spot = quest.HiddenItemPosition.Value;
            var go = new GameObject("LostItem - " + quest.ItemName);
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(spot.X, state.WalkNetwork.SurfaceHeightAt(spot), spot.Z);

            var model = Instantiate(prefab, go.transform);
            model.name = ModelChildName;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;

            TapColliders.AddFitted(go, model);

            // #975: LOD0 → LOD1 → hidden, as a toy's or ball's Core family gives it; the tap
            // collider above stays on the root, fitted to LOD0.
            var family = ModelLod.ForItem(variant.ItemName);
            LodGroups.Wire(go, model, family,
                level => ModelLod.LevelResourcePath(family, variant.ResourcePath, level), nestUnderLod0: false);
            return Attach(go, state, quest, looksAround: false);
        }

        private static LostItemView SpawnSphere(GameState state, Quest quest, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "LostItem - " + quest.ItemName;
            go.transform.SetParent(parent);
            go.transform.localScale = Vector3.one * SphereScale;
            go.transform.position = new Vector3(
                quest.HiddenItemPosition.Value.X, SphereGroundHeight, quest.HiddenItemPosition.Value.Z);

            return Attach(go, state, quest, looksAround: false);
        }

        /// <summary>#335 / #922: a lost "puppy" is a puppy of the quest dog's
        /// own breed and coat (mirroring <see cref="DogView"/>'s model path):
        /// an empty interactable root with the breed model at puppy scale as
        /// its "Body" child, a fitted tap collider on the root so TapRouter's
        /// raycast can hit it, and a slow in-place look-around. If the quest
        /// dog or its model can't be found (a test seam / missing asset) it
        /// degrades to the sphere fallback so the item is still findable.</summary>
        private static LostItemView SpawnPuppy(GameState state, Quest quest, Transform parent)
        {
            var questDog = FindDog(state, quest.DogName);
            if (questDog == null)
            {
                return SpawnSphere(state, quest, parent);
            }

            var go = new GameObject("LostItem - " + quest.ItemName);
            go.transform.SetParent(parent);
            // Ground-level pivot, like DogView's model path — the puppy
            // stands on the ground rather than floating like the sphere.
            go.transform.position = new Vector3(
                quest.HiddenItemPosition.Value.X, 0f, quest.HiddenItemPosition.Value.Z);

            var rig = DogModelRig.TryCreate(
                questDog.Breed, questDog.Coat, isPuppy: true, go.transform, "LostPuppy." + quest.Id);
            if (rig == null)
            {
                Object.DestroyImmediate(go);
                return SpawnSphere(state, quest, parent);
            }

            // The imported model has no collider, so add a fitted box while
            // the root still has identity rotation and unit scale (#148).
            TapColliders.AddFitted(go, rig.Root);

            var view = Attach(go, state, quest, looksAround: true);
            view.rig = rig;
            return view;
        }

        private static Doggiehood.Core.Dogs.Dog FindDog(GameState state, string name)
        {
            if (state == null)
            {
                return null;
            }

            foreach (var dog in state.Dogs)
            {
                if (dog.Name == name)
                {
                    return dog;
                }
            }

            return null;
        }

        private static LostItemView Attach(GameObject go, GameState state, Quest quest, bool looksAround)
        {
            var view = go.AddComponent<LostItemView>();
            view.state = state;
            view.Quest = quest;
            view.looksAround = looksAround;
            if (LostItemGlow.ShouldShow(quest))
            {
                view.AttachFinderGlow();
            }

            return view;
        }

        /// <summary>#521/#535: builds the red finder glow as a child of the
        /// item — a single flat ground contact ring on the surface beneath the
        /// item, so the item is easy to spot without changing the item itself.
        /// The item keeps its own mesh, size and colour; the earlier engulfing
        /// halo, size pulse and orbiting sparkle (#521) are gone — in playtest
        /// they read as the item, and the lost puppy, ballooning into a big red
        /// ball (#535). Pure decoration: the ring is collider-free and
        /// non-interactable, so TapRouter's raycast passes through to the item
        /// beneath and tap-to-collect (<see cref="LostItemTapZone"/>) is
        /// untouched. #602: the ring is a hollow RING OUTLINE (a generated
        /// annulus mesh via <see cref="GroundRingMesh"/>), not a filled disc, so
        /// it frames the item and leaves the ground inside it uncovered. A
        /// graybox first pass; all sizes are the named
        /// <see cref="LostItemGlow"/> constants (#161) and the colour is the
        /// named <c>Palette.LostItemGlowHex</c>.
        /// </summary>
        private void AttachFinderGlow()
        {
            var glowColor = CoreColors.FromHex(Palette.LostItemGlowHex);

            var glow = new GameObject(GlowRootName);
            glowRoot = glow.transform;
            glowRoot.SetParent(transform, worldPositionStays: false);
            // Neutralise the item root's own scale (e.g. the sphere fallback
            // sits at SphereScale) so the ring dimensions are absolute world
            // units, consistent across every item model.
            var rootScale = transform.localScale;
            glowRoot.localScale = new Vector3(
                Invert(rootScale.x), Invert(rootScale.y), Invert(rootScale.z));
            // #580: drop the glow container to the surface the item ACTUALLY
            // rests on — the same tile-aware height dogs get — not a flat
            // world Y = 0. On grass that surface IS RoadSurfaceHeight (0), so
            // this reduces to the prior ground-plane drag (on-grass unchanged,
            // #549); on the kit's raised curb+sidewalk band (which reads
            // in-game as "the road") it lifts to SidewalkSurfaceHeight so the
            // contact ring floats on top of that band's mesh instead of being
            // occluded beneath it. Positioning-only: the ring's scale/colour
            // are untouched (#535/#549).
            var surfaceHeight = state.WalkNetwork.SurfaceHeightAt(Quest.HiddenItemPosition.Value);
            glowRoot.localPosition = new Vector3(
                0f, (surfaceHeight - transform.position.y) * Invert(rootScale.y), 0f);

            BuildGlowRing(
                glowRoot, GroundRingName, glowColor,
                new Vector3(0f, LostItemGlow.GroundRingHeight, 0f),
                new Vector3(LostItemGlow.GroundRingScale, LostItemGlow.GroundRingThickness, LostItemGlow.GroundRingScale));
        }

        /// <summary>#602: builds the ground ring as a flat HOLLOW annulus mesh
        /// (via the shared <see cref="GroundRingMesh"/>) rather than a solid
        /// <c>Cylinder</c> primitive, so the highlight reads as a red ring
        /// OUTLINE framing the item instead of a filled disc painted over it —
        /// the item and the ground inside the ring stay uncovered. The unit-ring
        /// mesh keeps the same diameter-valued <paramref name="localScale"/>
        /// semantics the disc used (outer edge = <c>GroundRingScale</c>), so
        /// placement and footprint are unchanged; only the middle opens up. A
        /// bare mesh object never gets an auto collider the way
        /// <c>CreatePrimitive</c> does, so the ring is collider-free by
        /// construction; the strip below stays a no-op safety net preserving the
        /// non-interactive guarantee. Painted with a translucent clone of the
        /// glow colour so it blends over the surface.</summary>
        private static GameObject BuildGlowRing(
            Transform parent, string name, Color color,
            Vector3 localPosition, Vector3 localScale)
        {
            var part = new GameObject(name);
            part.AddComponent<MeshFilter>().sharedMesh = GroundRingMesh.BuildAnnulus();
            part.AddComponent<MeshRenderer>();

            // Safety net: a MeshFilter object carries no collider, but strip any
            // mode-aware (#157) so the glow can never intercept a tap.
            var collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(collider);
                }
                else
                {
                    DestroyImmediate(collider);
                }
            }

            part.transform.SetParent(parent, worldPositionStays: false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            PaintGlow(part, color);
            return part;
        }

        /// <summary>Paints a glow primitive with a translucent clone of the
        /// standard material so the ring blends over the surface rather than
        /// occluding it — a translucent clone of the item's material for the glow's
        /// see-through look.</summary>
        private static void PaintGlow(GameObject part, Color color)
        {
            var renderer = part.GetComponent<Renderer>();
            var material = renderer.sharedMaterial != null
                ? new Material(renderer.sharedMaterial)
                : new Material(Shader.Find("Standard"));
            var translucent = new Color(color.r, color.g, color.b, GlowAlpha);
            material.color = translucent;
            if (material.HasProperty(ShaderModeProperty))
            {
                material.SetFloat(ShaderModeProperty, ShaderTransparentMode);
            }

            renderer.sharedMaterial = material;
        }

        private static float Invert(float value)
        {
            return Mathf.Approximately(value, 0f) ? 1f : 1f / value;
        }

        /// <summary>True when a renderer belongs to the finder-glow subtree, so
        /// the tap-bounds computation can skip it (the glow is non-interactive
        /// decoration, not part of the item's tap footprint).</summary>
        private bool IsGlowRenderer(Renderer renderer)
        {
            return glowRoot != null && renderer.transform.IsChildOf(glowRoot);
        }

        private void Update()
        {
            TickLookAround(Time.deltaTime);
            if (rig != null)
            {
                rig.Tick(Time.deltaTime, 1f);
            }
        }

        private void OnDestroy()
        {
            // Leaked PlayableGraphs spam errors on domain reload/exit.
            if (rig != null)
            {
                rig.Dispose();
            }
        }

        /// <summary>#335 (optional): advances the puppy's slow in-place yaw by
        /// one frame so it appears to look around while staying rooted to the
        /// hidden spot. Rotation only — never translation. Public and
        /// deterministic so EditMode tests can drive it without the Play-mode
        /// Update loop (mirroring <see cref="DogView.TickAnimation"/>). A
        /// silent no-op for the sphere fallback.</summary>
        public void TickLookAround(float deltaTime)
        {
            if (!looksAround)
            {
                return;
            }

            transform.Rotate(Vector3.up, LookAroundDegreesPerSecond * deltaTime, Space.World);
        }

        public void OnTapped()
        {
            Collect();
        }

        /// <summary>#311: true when the given screen-space tap falls within
        /// the item's projected bounds, padded per Core's LostItemTapZone —
        /// mirrors DogView.TryHandleBubbleTap (#169). A mouse cursor is
        /// pixel-precise; a finger touch is not, and the tiny SphereCollider
        /// sitting atop the full-map ground Plane has zero forgiveness for
        /// that imprecision — a tap that visually reads as "on the ball" but
        /// lands a little outside its rendered mesh would otherwise land on
        /// the ground and do nothing. Once this padded zone registers a hit,
        /// proximity is already established, so it completes the quest the
        /// same way OnTapped does (forwarding the item's own position keeps
        /// QuestManager.LostItemTapRadius as the single source of truth for
        /// the game-logic tolerance). Returns true on a hit; otherwise a
        /// no-op false (no renderers yet, or the tap missed even the padded
        /// zone). TapRouter checks this ahead of its physics raycast.</summary>
        public bool TryHandleLostItemTap(Camera camera, Vector2 screenPosition)
        {
            var renderers = GetComponentsInChildren<Renderer>();
            // #521: the finder glow adds a child renderer, but it's decoration —
            // exclude its subtree so the padded tap zone stays sized to the item
            // itself, not inflated by the ground ring.
            var hasBounds = false;
            var bounds = default(Bounds);
            foreach (var renderer in renderers)
            {
                if (IsGlowRenderer(renderer))
                {
                    continue;
                }

                if (!hasBounds)
                {
                    bounds = renderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            if (!hasBounds)
            {
                return false;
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

            if (!LostItemTapZone.Contains(minX, minY, maxX, maxY, screenPosition.x, screenPosition.y))
            {
                return false;
            }

            Collect();
            return true;
        }

        private void Collect()
        {
            if (state.Quests.TapWorldPosition(Quest.HiddenItemPosition.Value))
            {
                // #704: finding the item completes the quest and pays out, so
                // it is a discrete state change and has to reach the save — it
                // was the one completion path with no write behind it.
                SaveStore.Save(state);

                // Match the mode-aware teardown RefreshBugSwarms uses (#157):
                // Destroy is deferred in edit mode, so EditMode tests (and any
                // edit-time caller) need DestroyImmediate to see it removed.
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                }
                else
                {
                    DestroyImmediate(gameObject);
                }
            }
        }
    }
}
