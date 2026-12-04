using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Cameras;
using Doggiehood.Core.Debugging;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.Ui;
using Doggiehood.Core.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Doggiehood.Unity
{
    /// <summary>
    /// Builds the starting neighborhood from Core data (#7, #38, #39, #64,
    /// #106): ground, roads, crosswalks, four houses, and the fixed daytime
    /// sun. Roads render as the Blender road kit (#809) and houses as
    /// City Kit Suburban models when importable (#122, toward #6),
    /// falling back to the original graybox primitives otherwise — the same
    /// pattern DogView uses for the breed models (#922). All positions,
    /// counts, styles, and lighting values come from Core either way, so
    /// the art swap changes no logic: WalkNetwork, Sidewalk geometry, and
    /// dog spawn positions are untouched.
    /// </summary>
    public static class WorldBuilder
    {
        public const string RootName = "Neighborhood";
        public const string HouseNamePrefix = "House ";
        public const string RoadNamePrefix = "Road - ";
        public const string VergeNamePrefix = "Verge - ";
        public const string SidewalkNamePrefix = "Sidewalk - ";
        public const string CrosswalkNamePrefix = "Crosswalk - ";
        public const string RoadTileNamePrefix = "RoadTile - ";
        public const string IntersectionTileName = RoadTileNamePrefix + "Intersection";
        public const string WalkwayNamePrefix = "Walkway - ";
        public const string FenceNamePrefix = "Fence - ";
        public const string EmptyLotNamePrefix = "EmptyLot - ";
        public const string ExpansionIndicatorName = "ExpansionIndicator";
        public const string SunName = "Sun";

        /// <summary>Container name prefix for the road surfaces of an unlocked
        /// zone tile (#373): one per placed zone tile, holding the graybox/kit
        /// road segments derived from the tile catalog geometry
        /// (<see cref="TileRoadGeometry"/>). Suffixed with the tile's grid
        /// coordinate so each tile's roads stay a distinct scene object.</summary>
        public const string ZoneRoadNamePrefix = "ZoneRoad - ";

        /// <summary>Container name prefix for a placed tile's open-space trees
        /// (#385): the dropped bulb-side quadrants of a cul-de-sac render as
        /// open space with trees. One container per tile that has any, holding
        /// one tree per <see cref="TileGeometry.TreeWorldPositionsFor"/>
        /// placement — a small cluster per open-space quadrant since #700.
        /// Suffixed with the tile's grid coordinate so each tile's
        /// trees stay a distinct scene object, matching the ZoneRoad pattern.</summary>
        public const string OpenSpaceTreeNamePrefix = "OpenSpaceTree - ";

        public const string GroundName = "Ground";

        /// <summary>#808: name of one tile's lawn plane under the <see cref="GroundName"/>
        /// container, followed by the tile's "col,row".</summary>
        public const string LawnNamePrefix = "Lawn - ";

        /// <summary>Half-extent (meters) of the fixed starting grass pad this
        /// once was — kept because <see cref="DeliveryTruckView"/> still enters
        /// the scene from this distance. The ground itself is no longer
        /// this fixed size: since #373 it grows to cover the live map extent
        /// (<see cref="MapExtent"/>) so an unlocked zone has grass under it.</summary>
        public const float GroundExtent = 30f;

        /// <summary>Vertical thickness (meters) of a graybox zone road surface
        /// slab (#373), matching the primitive starting-road fallback so an
        /// unlocked tile's road reads at the same height.</summary>
        private const float ZoneRoadThickness = 0.1f;

        /// <summary>Thickness of the empty-lot "foundation" slab (#300 (B),
        /// Derek): the marker is a low RAISED graybox slab that reads as "a
        /// house goes here", not the old thin flat tap-pad (0.2m). Low
        /// enough to still read as a foundation footing rather than a solid
        /// block. Public so the EditMode slab test can assert the reshaped
        /// height against a named constant.</summary>
        public const float EmptyLotFoundationSlabHeight = 0.6f;

        /// <summary>World footprint (meters) of the expansion indicator
        /// marker (#178): the #844 lock art (#959) is the 200 px 2x export at
        /// 200 pixels per unit, so a default, unscaled sprite is 1 m wide —
        /// this scales it up to a size that reads clearly next to the
        /// house-sized empty-lot foundation markers.</summary>
        public const float ExpansionIndicatorWorldSize = 4f;

        /// <summary>Ground footprint (local X/Z) of the graybox fallback
        /// house's single "Walls" box (#64) — only ever built when the
        /// kit model itself fails to load.</summary>
        private const float HouseFallbackWallsFootprint = 4f;

        /// <summary>Height of the graybox fallback house's "Walls" box.</summary>
        private const float HouseFallbackWallsHeight = 2.5f;

        /// <summary>Name of the graybox fallback house's single box, so a
        /// move-in redraw (#609) can find and replace it.</summary>
        private const string HouseFallbackWallsName = "Walls";

        /// <summary>#810: name of a placed tile's concrete sidewalk mesh, followed
        /// by "col,row". Not "Sidewalk - ": that names the graybox fallback strips.</summary>
        public const string PavingNamePrefix = "Paving - ";

        /// <summary>#810: name of a garaged house's concrete driveway mesh, followed
        /// by its house id.</summary>
        public const string DrivewayNamePrefix = "Driveway - ";

        /// <summary>The graybox fallback walkway's single box (#128), drawn only when
        /// the P1 concrete can't load.</summary>
        public const string WalkwayStripName = "Strip";

        /// <summary>#810: the concrete walkway mesh inside a "Walkway - N" container.</summary>
        private const string WalkwaySlabsName = "Slabs";

        /// <summary>#813: child-name prefix of each drawn fence piece, followed by
        /// its kind and its index in Core's lay-out.</summary>
        public const string FencePieceNamePrefix = "Fence ";

        /// <summary>#813: child-name prefix of a graybox fallback rail, one per run.</summary>
        public const string FenceRailNamePrefix = "Rail ";

        /// <summary>Thickness of a graybox fallback fence rail.</summary>
        private const float FenceRailThickness = 0.3f;

        /// <summary>#813: the Blender fence pieces are in metres, so their height
        /// and thickness are drawn at scale 1 (only a panel's length compresses).</summary>
        public const float FenceModelScale = 1f;

        /// <summary>#811: the textured tree models are in metres, so each tree is
        /// drawn at scale 1 × its #458 size (<see cref="YardTreePlacement.Scale"/>).</summary>
        public const float TreeModelScale = 1f;

        /// <summary>Container name prefix for a lot's procedural yard
        /// landscaping (#170) — one per lot, holding its selected front and
        /// back yard trees.</summary>
        public const string YardLandscapingNamePrefix = "Yard - ";

        /// <summary>#702: what <see cref="RenderYardPicks"/> logs when a lot's
        /// yard comes back with no picks at all. Every lot is meant to carry
        /// trees in every session, so a bare yard is a defect, not a valid
        /// outcome — but the selectors cap at
        /// <c>Math.Min(desired, candidates.Count)</c>, so a yard whose candidate
        /// generation is fully clipped used to render zero trees and return
        /// without a word. That silence is why the reported bug survived all the
        /// way to a playtest. Formatted with the lot's house id.</summary>
        public const string BareYardWarningFormat =
            "Yard landscaping: lot {0} selected no trees, so its yard renders bare. "
            + "Every lot is meant to carry yard trees in every session (#702).";

        /// <summary>Graybox-fallback yard prop height (#170) — only ever
        /// built when a tree's model can't load. Sized off Core's own collision radius (four
        /// radii tall) so it reads as a small rounded tree/bush rather
        /// than a flat disc, without inventing an unrelated tuning
        /// number.</summary>
        private const float YardLandscapingFallbackHeight = YardLandscaping.TreeFootprintRadius * 4f;

        /// <summary>
        /// Seam (#146) that builds every lot's backyard fence even though
        /// HouseLot.HasFence defaults false (fences are hidden until a future
        /// quest purchases them, #147). Since #219 this is driven at runtime
        /// by the Settings ▸ Debug tab's "Show backyard fences" toggle: the
        /// toggle sets this flag and calls <see cref="RebuildFences"/> so the
        /// enclosures show/hide on a live build — used to check #152 on-device
        /// without the Unity Editor. Not part of normal gameplay state.
        /// #907: it follows the garage rule — only houses with a garage
        /// (level 2+) show a fence, so a fenced house always has a garage.
        /// </summary>
        public static bool ForceFencesVisible { get; set; }

        /// <summary>
        /// Diagnostic seam (#611) driven by the Settings ▸ Debug tab's "Show
        /// debug element colors" toggle. When true, every lawn plane of the ground is
        /// painted the loud <see cref="DebugElementColors.GroundDebugHex"/> and
        /// the camera void backstop clears to
        /// <see cref="DebugElementColors.BackstopDebugHex"/> (read in
        /// <see cref="CameraRig.ApplyConfiguration"/>) instead of the lawn (#808) and the
        /// matched <see cref="Palette.GrassHex"/> — so a playtester can tell which element
        /// the bottom-of-screen "border" actually is. Off (default) restores
        /// the lawn and the grass backstop. The colour decision itself lives
        /// in Core (<see cref="DebugElementColors"/>); this is only the runtime
        /// on/off flag. Not part of normal gameplay state and resets each session.
        /// </summary>
        public static bool ShowDebugElementColors { get; set; }

        /// <summary>Grid coordinate of the starting FourWay intersection (#508):
        /// the origin's crosswalks derive from the same per-tile catalog geometry
        /// as every unlocked intersection, keyed off this coordinate. Matches
        /// GameState's starting intersection at grid (0,0).</summary>
        private static readonly TileCoordinate OriginTileCoordinate = new TileCoordinate(0, 0);

        /// <summary>#1111: the name of a house root's drawn-model child.</summary>
        public const string HouseModelChildName = "Model";

        /// <summary>#783: the name of a house root's child that holds its installed
        /// upgrade pieces, in the base model's yawed and mirrored frame.</summary>
        public const string HousePiecesChildName = "Pieces";

        /// <summary>#1111: a Blender house is drawn at 1 : 1 — the base models are
        /// exported in metres (house-design.md, House scale).</summary>
        public const float BlenderHouseModelScale = 1f;

        /// <summary>#1111: the model-local X scale of a house its layout mirrors:
        /// the base drawn flipped left to right.</summary>
        public const float MirroredHouseModelScaleX = -BlenderHouseModelScale;

        private static readonly Vector3 HouseModelScale = Vector3.one * BlenderHouseModelScale;

        private static readonly Vector3 MirroredHouseModelScale =
            new Vector3(MirroredHouseModelScaleX, BlenderHouseModelScale, BlenderHouseModelScale);

        /// <summary>#981: the local scale of a house's base frame (its model, its
        /// pieces' frame, its profile thumbnail): flipped on X when it is mirrored.
        /// A negative scale makes Unity reverse the winding, so no face turns inside out.</summary>
        internal static Vector3 HouseModelScaleFor(bool mirrored) =>
            mirrored ? MirroredHouseModelScale : HouseModelScale;

        /// <summary>
        /// EditMode test seam: forces the graybox primitive path even when
        /// the art assets are importable, by routing through the
        /// same branch a null Resources.Load takes. A project that has the
        /// assets staged can't otherwise exercise the fallback. Never set
        /// in production code.
        /// </summary>
        public static bool ForcePrimitiveFallback { get; set; }

        public static GameObject Build(GameState state)
        {
            var root = new GameObject(RootName);

            BuildGround(root.transform, state);

            // #809: the starting intersection draws its Blender road-kit FourWay;
            // the graybox corridor is the fallback when the model can't load.
            var originKit = LoadRoadKitModel(TileType.FourWay, out var originPiece);
            if (originKit != null)
            {
                var origin = PlaceRoadKitTile(root.transform, originKit, originPiece, NeighborhoodLayout.Intersection);
                origin.name = IntersectionTileName;
            }
            else
            {
                foreach (var road in NeighborhoodLayout.Roads)
                {
                    BuildRoad(root.transform, road);
                }

                // #508: the origin 4-way's crosswalks now derive from the same
                // per-tile catalog geometry as every unlocked intersection, so
                // the fallback paints them one way for the origin and Tees alike.
                BuildTileCrosswalks(root.transform, OriginTileCoordinate, TileType.FourWay);
            }

            foreach (var house in state.Houses)
            {
                BuildHouse(root.transform, house, state.GetHouseLot(house.Id), state);
            }

            BuildWalkways(root.transform, state);
            BuildDriveways(root.transform, state);
            // #810: the origin's concrete sidewalk; unlocked tiles draw theirs below.
            BuildTilePaving(root.transform, state, OriginTileCoordinate);
            BuildFences(root.transform, state);
            BuildYardLandscaping(root.transform, state);
            BuildPools(root.transform, state);
            BuildToys(root.transform, state);
            BuildEmptyLots(root.transform, state);
            BuildUnlockedTileRoads(root.transform, state);
            BuildOpenSpaceTrees(root.transform, state);
            // #812: every placed road tile's street props, from Core's layout.
            StreetPropBuilder.Rebuild(root.transform, state, ForcePrimitiveFallback);
            // #453: the expansion lock indicators are built and maintained per
            // frontier coordinate by ExpansionUnlockDirector (one lock per open
            // connection point), not a single fixed marker at world-build time.

            BuildSun(root.transform);
            ApplyAmbientLighting();

            return root;
        }

        /// <summary>The Blender road-kit model for <paramref name="type"/> (#809),
        /// or null to take the graybox primitive road path (the model isn't
        /// staged, or the #171 fallback is forced). Which model and its yaw are
        /// Core's (<see cref="RoadTileArt"/>).</summary>
        private static GameObject LoadRoadKitModel(TileType type, out RoadTilePiece piece)
        {
            if (ForcePrimitiveFallback || !RoadTileArt.TryGetPiece(type, out piece))
            {
                piece = default;
                return null;
            }

            return Resources.Load<GameObject>(piece.ResourceKey);
        }

        /// <summary>One whole-tile road-kit model at a tile centre (#809): real
        /// metres (no scale), on the road surface, at the piece's yaw — which
        /// turns the imported model back onto Core's ground frame. The kit
        /// paints its own crosswalks and stop lines, so nothing else is placed.</summary>
        private static GameObject PlaceRoadKitTile(Transform parent, GameObject model, RoadTilePiece piece,
            GridPoint center)
        {
            var tile = Object.Instantiate(model, parent);
            tile.transform.position = new Vector3(center.X, WorldDimensions.RoadSurfaceHeight, center.Z);
            tile.transform.rotation = Quaternion.Euler(0f, piece.YawDegrees, 0f);
            tile.transform.localScale = Vector3.one;
            return tile;
        }

        /// <summary>The ground (#373, #808): a "Ground" container holding one
        /// textured lawn plane per tile ("Lawn - col,row"). It covers the live map
        /// extent plus the #558 margin (<see cref="CameraController.GroundExtentForMap"/>,
        /// cut on the tile grid by Core's <see cref="LawnGround"/>), so every placed
        /// tile, including an unlocked zone's, and the open space around them sit
        /// on the same lawn.</summary>
        private static void BuildGround(Transform parent, GameState state)
        {
            var ground = new GameObject(GroundName);
            ground.transform.SetParent(parent);
            ground.transform.position = Vector3.zero;
            LawnBuilder.Rebuild(ground.transform, state, LawnNamePrefix, ForcePrimitiveFallback, ShowDebugElementColors);
        }

        /// <summary>#808: the lawn material every lawn plane draws with (the lawn
        /// shader, the staged lawn atlas and the macro tint), or null when it can't
        /// load or the #171 fallback is forced, so the lawns are painted flat grass.</summary>
        public static Material LoadLawnMaterial()
        {
            return LawnBuilder.LoadMaterial(ForcePrimitiveFallback);
        }

        /// <summary>
        /// Repaints the already-built lawns for the current
        /// <see cref="ShowDebugElementColors"/> flag (#611) — the live, on-device
        /// analogue of <see cref="RebuildFences"/>: flipping the Debug-tab toggle
        /// swaps every lawn to the loud debug ground colour and back to the lawn
        /// without a full world reload. A defensive no-op if no
        /// <see cref="GroundName"/> container is present.
        /// </summary>
        public static void RepaintGround(Transform root)
        {
            var ground = root.Find(GroundName);
            if (ground == null)
            {
                return;
            }

            LawnBuilder.Repaint(ground, ForcePrimitiveFallback, ShowDebugElementColors);
        }

        /// <summary>
        /// Rebuilds the lawns to cover the current map extent (#373, #808) —
        /// called after a zone unlock adds tiles, so the new tile gets its own
        /// lawn and the margin moves out with the map. A defensive no-op if no
        /// <see cref="GroundName"/> container is present.
        /// </summary>
        public static void ResizeGroundToMap(Transform root, GameState state)
        {
            var ground = root.Find(GroundName);
            if (ground == null)
            {
                return;
            }

            LawnBuilder.Rebuild(ground, state, LawnNamePrefix, ForcePrimitiveFallback, ShowDebugElementColors);
        }

        /// <summary>Road surface plus a sidewalk on both sides (#106), all
        /// sized from Road/Sidewalk — which are in turn built purely from
        /// the locked #105 WorldDimensions constants. Verge strips are only
        /// built when GrassVergeWidth is non-zero (a 0-width cube would be
        /// degenerate geometry) — at today's 0.75m (Derek's 2026-07-13
        /// midpoint request) the grass strip legitimately renders in this
        /// fallback path.</summary>
        private static void BuildRoad(Transform parent, Road road)
        {
            var isNorthSouth = road.Orientation == StreetOrientation.NorthSouth;
            var length = road.HalfLength * 2f;

            var surface = GameObject.CreatePrimitive(PrimitiveType.Cube);
            surface.name = RoadNamePrefix + road.Orientation;
            surface.transform.SetParent(parent);
            surface.transform.localScale = isNorthSouth
                ? new Vector3(road.Width, 0.1f, length)
                : new Vector3(length, 0.1f, road.Width);
            surface.transform.position = new Vector3(road.Center.X, 0.05f, road.Center.Z);
            Paint(surface, Palette.StreetHex);

            foreach (var sidewalk in road.Sidewalks)
            {
                if (sidewalk.VergeWidth > 0.001f)
                {
                    var vergeOffset = Mathf.Sign(sidewalk.CenterOffset) * (road.Width / 2f + sidewalk.VergeWidth / 2f);
                    BuildStripArms(parent, road, vergeOffset, sidewalk.VergeWidth, isNorthSouth,
                        VergeNamePrefix + road.Orientation + " " + sidewalk.Side, Palette.GrassVergeHex, 0.06f);
                }

                BuildStripArms(parent, road, sidewalk.CenterOffset, sidewalk.Width, isNorthSouth,
                    SidewalkNamePrefix + road.Orientation + " " + sidewalk.Side, Palette.SidewalkHex, 0.07f);
            }
        }

        /// <summary>
        /// A verge/sidewalk strip on one side of a road, split into its two
        /// arm segments so it stops at the crossing road's own half-width
        /// from the intersection center instead of running through it as
        /// one continuous piece. Without this, the strip painted over the
        /// crossing road's own pavement (visible in-game as a stray grass
        /// ring around the crosswalk box). NeighborhoodLayout only ever
        /// has today's one origin-centered crossing (#109's multi-tile
        /// grid stays deferred), so the gap is computed directly from
        /// WorldDimensions.RoadWidth rather than via general multi-crossing
        /// detection (that generality already lives in WalkNetwork).
        /// </summary>
        private static void BuildStripArms(Transform parent, Road road, float perpendicularOffset, float stripWidth,
            bool isNorthSouth, string namePrefix, string colorHex, float height)
        {
            var gapHalfWidth = WorldDimensions.RoadWidth / 2f;
            var armLength = road.HalfLength - gapHalfWidth;
            if (armLength <= 0f)
            {
                return;
            }

            BuildStripArm(parent, road, perpendicularOffset, stripWidth, isNorthSouth,
                namePrefix, colorHex, height, -road.HalfLength, -gapHalfWidth, armLength, positiveAlong: false);
            BuildStripArm(parent, road, perpendicularOffset, stripWidth, isNorthSouth,
                namePrefix, colorHex, height, gapHalfWidth, road.HalfLength, armLength, positiveAlong: true);
        }

        private static void BuildStripArm(Transform parent, Road road, float perpendicularOffset, float stripWidth,
            bool isNorthSouth, string namePrefix, string colorHex, float height, float from, float to,
            float armLength, bool positiveAlong)
        {
            var armLabel = isNorthSouth
                ? (positiveAlong ? "North" : "South")
                : (positiveAlong ? "East" : "West");
            var center = road.PointAt((from + to) / 2f, perpendicularOffset);

            var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arm.name = namePrefix + " " + armLabel;
            arm.transform.SetParent(parent);
            arm.transform.localScale = isNorthSouth
                ? new Vector3(stripWidth, 0.1f, armLength)
                : new Vector3(armLength, 0.1f, stripWidth);
            arm.transform.position = new Vector3(center.X, height, center.Z);
            Paint(arm, colorHex);
        }

        /// <summary>
        /// The front walkways (#128, #810): one "Walkway - N" container per
        /// house. With the P1 concrete staged it holds one mesh of the lot's
        /// walkway slabs (Core's <see cref="LotPaving"/>: the bottom step's
        /// width, from the step to the sidewalk); when the material can't load
        /// it falls back to one flat graybox strip along the Core WalkNetwork's
        /// FrontWalkway edge, so the walkway always exists visually. All
        /// geometry comes from Core either way — nothing here decides where a
        /// walkway goes.
        /// </summary>
        private static void BuildWalkways(Transform parent, GameState state)
        {
            // #430: render a front walkway for EVERY built house against the
            // live map-spanning network (mirroring #424's BuildFences), so a
            // zone house's walkway is rendered on world (re)build too — not only
            // when it is first built mid-game via ExpansionDirector. A lot with
            // no front-walkway edge in the network renders nothing.
            foreach (var house in state.Houses)
            {
                BuildWalkway(parent, state.GetHouseLot(house.Id), state);
            }
        }

        /// <summary>
        /// Renders just one starting lot's front walkway (#405) from the
        /// starting layout alone (its starter base, no garage): the single-lot
        /// form of <see cref="BuildWalkways"/>. Renders identical geometry to the
        /// full-build loop for a starting lot. A lot with no front-walkway edge
        /// in <see cref="NeighborhoodLayout.WalkNetwork"/> renders nothing — same
        /// skip the loop makes.
        /// </summary>
        public static void BuildWalkway(Transform parent, HouseLot lot)
        {
            if (!NeighborhoodLayout.WalkNetwork.TryGetFrontWalkway(lot.HouseId, out var walkway))
            {
                return;
            }

            DrawWalkway(parent, lot, walkway, () => LotPaving.For(HouseSite.For(lot), false).WalkwaySlabs);
        }

        /// <summary>
        /// #430/#810: renders one built house's front walkway in
        /// <paramref name="state"/>: its concrete slabs from the house's own base
        /// (<see cref="LotPaving.For(GameState, int)"/>), or the fallback strip
        /// along its edge in the live map-spanning <see cref="GameState.WalkNetwork"/>.
        /// ExpansionDirector and HouseUpgradeDirector call it for a house built or
        /// upgraded mid-game. A lot with no front-walkway edge renders nothing —
        /// the same skip the full-build loop makes.
        /// </summary>
        public static void BuildWalkway(Transform parent, HouseLot lot, GameState state)
        {
            if (!state.WalkNetwork.TryGetFrontWalkway(lot.HouseId, out var walkway))
            {
                return;
            }

            DrawWalkway(parent, lot, walkway, () => LotPaving.For(state, lot.HouseId).WalkwaySlabs);
        }

        private static void DrawWalkway(Transform parent, HouseLot lot, WalkEdge walkway,
            System.Func<IReadOnlyList<PavingSlab>> slabs)
        {
            var container = new GameObject(WalkwayNamePrefix + lot.HouseId);
            container.transform.SetParent(parent);
            container.transform.position = Vector3.zero;

            var material = LoadPavingMaterial();
            if (material != null)
            {
                BuildPavingMesh(container.transform, WalkwaySlabsName, slabs(), material);
            }
            else
            {
                BuildPrimitiveWalkway(container.transform, walkway);
            }
        }

        /// <summary>
        /// The garaged houses' driveways (#810): one "Driveway - N" concrete mesh
        /// per house with its garage installed — Core's <see cref="LotPaving"/>
        /// driveway and its apron across the verge. A house without a garage, and
        /// the graybox fallback, draw none. Visual only: it adds no walk edge.
        /// </summary>
        private static void BuildDriveways(Transform parent, GameState state)
        {
            foreach (var house in state.Houses)
            {
                RebuildDriveway(parent, state, house.Id);
            }
        }

        /// <summary>#810: (re)draws house <paramref name="houseId"/>'s driveway from
        /// <paramref name="state"/>, replacing any drawn before — so a garage
        /// installed mid-session (HouseUpgradeDirector) gains its driveway.</summary>
        public static void RebuildDriveway(Transform root, GameState state, int houseId)
        {
            var existing = root.Find(DrivewayNamePrefix + houseId);
            if (existing != null)
            {
                DestroyObject(existing.gameObject);
            }

            var material = LoadPavingMaterial();
            var slabs = LotPaving.For(state, houseId).DrivewaySlabs;
            if (material == null || slabs.Count == 0)
            {
                return;
            }

            BuildPavingMesh(root, DrivewayNamePrefix + houseId, slabs, material);
        }

        /// <summary>
        /// #810: the P1 concrete material every paving mesh draws with — the one
        /// material of the staged paving export (<see cref="PavingArt"/>), as
        /// glTFast imported it (colour atlas, normal atlas, vertex-colour tone).
        /// Null when the export can't load or the #171 fallback is forced, so the
        /// world takes the graybox path.
        /// </summary>
        public static Material LoadPavingMaterial()
        {
            if (ForcePrimitiveFallback)
            {
                return null;
            }

            var model = Resources.Load<GameObject>(PavingArt.MaterialModelResource);
            if (model == null)
            {
                return null;
            }

            return model.GetComponentsInChildren<MeshRenderer>()
                .SelectMany(r => r.sharedMaterials)
                .FirstOrDefault(m => m != null && m.name.StartsWith(PavingArt.MaterialName));
        }

        /// <summary>
        /// #810: one placed road tile's concrete sidewalk, a "Paving - col,row"
        /// mesh at the world root drawn from Core's slab layout for the tile in
        /// <paramref name="state"/> (<see cref="TilePaving.SidewalkFor"/>) — its
        /// joints at every built lot's walkway and driveway edges. The road kit
        /// draws no sidewalk of its own. A roadless tile and the graybox fallback
        /// draw none (the fallback keeps its "Sidewalk - " strips).
        /// </summary>
        private static void BuildTilePaving(Transform root, GameState state, TileCoordinate coordinate)
        {
            if (TileCatalog.Get(state.Map.GetTileAt(coordinate)).RoadEdges.Count == 0)
            {
                return;
            }

            BuildSidewalkPaving(root, coordinate, TilePaving.SidewalkFor(state, coordinate));
        }

        /// <summary>#810: draws <paramref name="layout"/> as tile
        /// <paramref name="coordinate"/>'s "Paving - col,row" sidewalk mesh under
        /// <paramref name="parent"/>, or nothing (null) when the P1 material can't
        /// load.</summary>
        public static GameObject BuildSidewalkPaving(Transform parent, TileCoordinate coordinate,
            SidewalkSlabLayout layout)
        {
            var material = LoadPavingMaterial();
            if (material == null)
            {
                return null;
            }

            return BuildPavingMesh(parent, PavingName(coordinate), layout.Slabs, material);
        }

        /// <summary>
        /// #810: redraws every placed tile's sidewalk from <paramref name="state"/>,
        /// in place on the same "Paving - col,row" objects — so a garage installed
        /// mid-session moves its tile's joints to the new driveway edges without
        /// rebuilding anything else. A tile with no drawn sidewalk is skipped.
        /// #812: the street props are redrawn too, in their same container, so a
        /// newly built house gets its mailbox.
        /// </summary>
        public static void RefreshTilePaving(Transform root, GameState state)
        {
            foreach (var coordinate in new[] { OriginTileCoordinate }.Concat(state.UnlockedTiles))
            {
                var existing = root.Find(PavingName(coordinate));
                if (existing == null)
                {
                    continue;
                }

                var filter = existing.GetComponent<MeshFilter>();
                var stale = filter.sharedMesh;
                filter.sharedMesh = PavingMesh(TilePaving.SidewalkFor(state, coordinate).Slabs, out var centre);
                existing.position = centre;
                if (stale == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Object.Destroy(stale);
                }
                else
                {
                    Object.DestroyImmediate(stale);
                }
            }

            // #812: a house built or upgraded adds its mailbox; the props are redrawn in place.
            StreetPropBuilder.Rebuild(root, state, ForcePrimitiveFallback);
        }

        private static string PavingName(TileCoordinate coordinate)
        {
            return PavingNamePrefix + coordinate.Col + "," + coordinate.Row;
        }

        /// <summary>One paving mesh object named <paramref name="name"/> under
        /// <paramref name="parent"/>: Core's slabs (<see cref="PavingMeshData"/>)
        /// on the ground at the concrete height, with the P1 material.</summary>
        private static GameObject BuildPavingMesh(Transform parent, string name, IReadOnlyList<PavingSlab> slabs,
            Material material)
        {
            var paving = new GameObject(name);
            paving.transform.SetParent(parent);
            paving.AddComponent<MeshFilter>().sharedMesh = PavingMesh(slabs, out var centre);
            paving.transform.position = centre;
            var renderer = paving.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return paving;
        }

        /// <summary>The Unity mesh of Core's <paramref name="slabs"/>: vertices
        /// relative to <paramref name="centre"/> (their mean on the ground, at the
        /// concrete height), Core's upward triangles, atlas UVs, and each slab's
        /// tone in the vertex colour.</summary>
        private static Mesh PavingMesh(IReadOnlyList<PavingSlab> slabs, out Vector3 centre)
        {
            var data = PavingMeshData.For(slabs);
            var count = data.Positions.Count;
            var meanX = count == 0 ? 0.0 : data.Positions.Average(p => p.X);
            var meanZ = count == 0 ? 0.0 : data.Positions.Average(p => p.Z);
            centre = new Vector3((float)meanX, PavingNumbers.SurfaceHeight, (float)meanZ);

            var vertices = new Vector3[count];
            var uvs = new Vector2[count];
            var colors = new Color[count];
            for (var i = 0; i < count; i++)
            {
                vertices[i] = new Vector3((float)(data.Positions[i].X - meanX), 0f, (float)(data.Positions[i].Z - meanZ));
                uvs[i] = new Vector2((float)data.Uvs[i].U, (float)data.Uvs[i].V);
                var tone = (float)data.Tones[i];
                colors[i] = new Color(tone, tone, tone, 1f);
            }

            var mesh = new Mesh { name = "Paving" };
            if (count > ushort.MaxValue)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = data.Triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void BuildPrimitiveWalkway(Transform container, WalkEdge walkway)
        {
            var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = WalkwayStripName;
            strip.transform.SetParent(container);
            strip.transform.position = new Vector3(
                (walkway.A.X + walkway.B.X) / 2f, 0.07f, (walkway.A.Z + walkway.B.Z) / 2f);

            // The walkway is axis-aligned (perpendicular to its street).
            var alongX = Mathf.Abs(walkway.A.Z - walkway.B.Z) < 0.01f;
            strip.transform.localScale = alongX
                ? new Vector3(walkway.Length, 0.1f, walkway.Width)
                : new Vector3(walkway.Width, 0.1f, walkway.Length);
            Paint(strip, Palette.SidewalkHex);
        }

        /// <summary>
        /// The backyard fences (#129, reshaped by #146): one "Fence - N"
        /// container per fenced lot, rendering Core's LotFence runs —
        /// anchored at the house's side-wall midpoints and wrapping the
        /// back yard only, no gate gap (the front stays open for the #128
        /// walkway). Lots are UNFENCED by default (HouseLot.HasFence off
        /// until a future quest purchases fences, #147), so the default
        /// world renders no fences; ForceFencesVisible is the
        /// Editor-check/test seam that builds them anyway. Since #813 it's
        /// the lot's style (Core's FenceStyles) drawn from the Blender fence
        /// pieces at the exact positions/yaws/scales Core's FenceTiling.LayOut
        /// computes; when a piece can't be loaded it falls back to one thin
        /// graybox rail per run at the style's height (same pattern as the
        /// walkways). All geometry comes from Core either way — nothing here
        /// decides where a fence goes or which style it is.
        /// </summary>
        /// <summary>
        /// Rebuilds only the backyard fences on an already-built world
        /// (#219): destroys the existing "Fence - N" containers and rebuilds
        /// them from the current <see cref="ForceFencesVisible"/> state. The
        /// Settings ▸ Debug fence toggle calls this so fences show/hide live
        /// without a full scene reload, leaving houses, dogs, and quests
        /// untouched. All geometry still comes from Core (LotFence/FenceTiling).
        /// </summary>
        public static void RebuildFences(Transform root, GameState state)
        {
            var existing = root.Cast<Transform>()
                .Where(child => child.name.StartsWith(FenceNamePrefix))
                .ToList();
            foreach (var container in existing)
            {
                Object.DestroyImmediate(container.gameObject);
            }

            BuildFences(root, state);
        }

        /// <summary>
        /// Builds a backyard fence for EVERY built house (#424), not just the
        /// starting four: iterates <see cref="GameState.Houses"/> and resolves
        /// each lot via <see cref="GameState.GetHouseLot"/> — the same
        /// resolution the build/upgrade paths use — so a house on an unlocked
        /// zone gets its fence too. Each lot is still unfenced by default
        /// (<see cref="LotFence.RunsFor"/> empty until <see cref="HouseLot.HasFence"/>
        /// or <see cref="ForceFencesVisible"/>), so this changes only WHICH
        /// houses are covered, not the hidden-by-default state.
        /// </summary>
        private static void BuildFences(Transform parent, GameState state)
        {
            foreach (var house in state.Houses)
            {
                BuildFence(parent, state.GetHouseLot(house.Id), state);
            }
        }

        /// <summary>
        /// #740: one backyard pool for every built house that has received one,
        /// iterating <see cref="GameState.Houses"/> and resolving each lot via
        /// <see cref="GameState.GetHouseLot"/> — the same shape
        /// <see cref="BuildFences"/> takes, so a house on an unlocked zone gets
        /// its pool too. A yard that never received a pool renders nothing.
        /// </summary>
        private static void BuildPools(Transform parent, GameState state)
        {
            foreach (var house in state.Houses)
            {
                BuildPool(parent, state.GetHouseLot(house.Id), state);
            }
        }

        /// <summary>
        /// #740: renders just one lot's delivered pool — the single-lot form of
        /// <see cref="BuildPools"/>, shared with
        /// <see cref="QuestDirector.RefreshPools"/> so a pool that lands
        /// mid-session and one restored from the save are built identically.
        ///
        /// Visibility derives from the persisted
        /// <see cref="Doggiehood.Core.World.PlacedItem"/>
        /// (<see cref="PoolPlacement.HasPool"/>), the same mechanism the
        /// purchased fence uses — so a delivered pool survives save/load with
        /// no new save state. WHERE it goes is Core's call
        /// (<see cref="PoolPlacement.TryPoseFor"/>, #926); when no legal spot
        /// fits in that back yard, Core reports no placement and this renders
        /// NOTHING rather than a pool overlapping the house, a tree or the
        /// fence line.
        /// </summary>
        public static void BuildPool(Transform parent, HouseLot lot, GameState state)
        {
            if (!PoolPlacement.HasPool(lot.HouseId, state))
            {
                return;
            }

            if (!PoolPlacement.TryPoseFor(lot, state, out var pose))
            {
                return;
            }

            PoolView.Spawn(lot.HouseId, pose, parent);
        }

        /// <summary>#929: every built house's delivered toys, from the saved
        /// placed items (the same shape <see cref="BuildPools"/> takes).</summary>
        private static void BuildToys(Transform parent, GameState state)
        {
            foreach (var house in state.Houses)
            {
                BuildToys(parent, state.GetHouseLot(house.Id), state);
            }
        }

        /// <summary>#929: one lot's delivered toys, each in its kind's toy slot
        /// (Core: <see cref="ToyPlacement.ToysFor"/>), shared with
        /// <see cref="QuestDirector.RefreshToys"/>. A toy still waiting out its
        /// parcel's beat (<paramref name="arrivals"/>) is left for later.</summary>
        public static void BuildToys(Transform parent, HouseLot lot, GameState state, ToyArrivals arrivals = null)
        {
            foreach (var toy in ToyPlacement.ToysFor(lot, state, arrivals))
            {
                ToyView.Spawn(toy, parent);
            }
        }

        /// <summary>
        /// Renders just one lot's backyard fence (#405): the single-lot form of
        /// <see cref="BuildFences"/>, so a mid-game zone-lot build
        /// (<see cref="ExpansionDirector"/>) gets the same "Fence - N"
        /// treatment. Its run geometry ends at the lot's drawn house
        /// (<see cref="HouseSite"/>, #1111), which is zone-safe. Unfenced lots (the default) render nothing,
        /// same as the loop; <see cref="ForceFencesVisible"/> forces them on for
        /// every house with a garage (#907).
        /// </summary>
        public static void BuildFence(Transform parent, HouseLot lot, GameState state)
        {
            // #318: a lot also counts as fenced when a purchased "fence"
            // PlacedItem sits in state for its house (LotFence.IsFenced), so a
            // completed fence-purchase quest shows on the next world/decoration
            // refresh with no delivery animation.
            // #460: both paths resolve the connector footprint from the house's
            // CURRENT level (LotFence.GeometryFor(lot, state) / RunsFor(lot, state)),
            // so a forced-visible or purchased fence tracks the upgraded mesh too.
            // #907: a house without a garage shows no fence, forced or not.
            var runs = LotFence.VisibleRunsFor(lot, state, ForceFencesVisible);
            if (runs.Count == 0)
            {
                return;
            }

            // #813: the lot's style comes from its seed (#831), so it is the same
            // every session and after every upgrade.
            var style = FenceStyles.ForHouse(lot.HouseId);
            var pieces = ForcePrimitiveFallback ? null : LoadFencePieces(style);

            var container = new GameObject(FenceNamePrefix + lot.HouseId);
            container.transform.SetParent(parent);
            container.transform.position = Vector3.zero;

            if (pieces != null)
            {
                BuildBlenderFence(container.transform, runs, pieces, style);
            }
            else
            {
                BuildPrimitiveFence(container.transform, runs, FenceStyles.Height(style));
            }
        }

        /// <summary>#813: the style's four in-use pieces, or null when any of
        /// them can't load (the whole fence then falls back to graybox rails).</summary>
        private static Dictionary<FencePieceKind, GameObject> LoadFencePieces(FenceStyle style)
        {
            var pieces = new Dictionary<FencePieceKind, GameObject>();
            foreach (var kind in new[]
                     {
                         FencePieceKind.Panel, FencePieceKind.LinePost, FencePieceKind.CornerPost,
                         FencePieceKind.EndPost,
                     })
            {
                var model = Resources.Load<GameObject>(FenceStyles.ResourcePath(style, kind));
                if (model == null)
                {
                    return null;
                }

                pieces[kind] = model;
            }

            return pieces;
        }

        /// <summary>#813: every piece Core lays out (<see cref="FenceTiling.LayOut"/>),
        /// at its position and yaw, at scale 1 but for a panel's compressed length. A piece
        /// whose Core family has levels (the privacy and picket panels, #1033) carries its
        /// LOD1 and LOD2 under it, at the same length (#975).</summary>
        private static void BuildBlenderFence(Transform container, IReadOnlyList<FenceRun> runs,
            IReadOnlyDictionary<FencePieceKind, GameObject> models, FenceStyle style)
        {
            var layOut = FenceTiling.LayOut(runs);
            for (var i = 0; i < layOut.Count; i++)
            {
                var placement = layOut[i];
                var piece = Object.Instantiate(models[placement.Kind], container);
                piece.name = FencePieceNamePrefix + placement.Kind + " " + i;
                piece.transform.position = new Vector3(placement.Position.X, 0f, placement.Position.Z);
                piece.transform.rotation = Quaternion.Euler(0f, placement.YawDegrees, 0f);
                piece.transform.localScale = new Vector3(placement.LengthScale, FenceModelScale, FenceModelScale);

                var family = ModelLod.ForFencePiece(style, placement.Kind);
                var lod0Path = FenceStyles.ResourcePath(style, placement.Kind);
                LodGroups.Wire(piece, piece, family, level => ModelLod.LevelResourcePath(family, lod0Path, level),
                    nestUnderLod0: true);
            }
        }

        private static void BuildPrimitiveFence(Transform container, IReadOnlyList<FenceRun> runs, float height)
        {
            var thickness = FenceRailThickness;

            for (var i = 0; i < runs.Count; i++)
            {
                var run = runs[i];
                var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.name = FenceRailNamePrefix + i;
                rail.transform.SetParent(container);
                rail.transform.position = new Vector3(
                    (run.A.X + run.B.X) / 2f, height / 2f, (run.A.Z + run.B.Z) / 2f);

                // Fence runs are axis-aligned (houses face a cardinal
                // street direction, and the runs follow the house axes).
                var alongX = Mathf.Abs(run.A.Z - run.B.Z) < 0.01f;
                rail.transform.localScale = alongX
                    ? new Vector3(run.Length, height, thickness)
                    : new Vector3(thickness, height, run.Length);
                Paint(rail, Palette.SidewalkHex);
            }
        }

        /// <summary>
        /// Procedural yard landscaping (#170): one "Yard - N" container per
        /// lot, holding its selected front and back yard trees — Core's
        /// YardLandscaping.FrontTreesFor/BackTreesFor decides which
        /// positions and tree models, seeded deterministically per lot;
        /// nothing here decides where a tree goes. In the art path each
        /// pick instantiates its species' model at its size (#811); when
        /// a piece can't be loaded it falls back to one simple primitive
        /// marker per pick (same pattern as the walkways/fences).
        ///
        /// #702: this loop covers the four STARTING lots and only those, which is
        /// correct rather than the gap it can look like. The origin FourWay's lots
        /// are seeded from <see cref="NeighborhoodLayout"/> and are deliberately
        /// NOT emitted by <see cref="GameState.LotsForUnlockedTile"/> (#607),
        /// while every frontier lot is emitted there and never appears in
        /// <see cref="NeighborhoodLayout.HouseLots"/> — so this loop and
        /// <see cref="BuildEmptyLots"/> partition the world's lots exactly: none
        /// rendered twice, none left out (pinned in <c>YardTreeCoverageTests</c>).
        /// The four starting lots always carry houses, so this loop never had a
        /// buildable-state gate to remove.
        /// </summary>
        private static void BuildYardLandscaping(Transform parent, GameState state)
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                BuildYardLandscaping(parent, lot, state);
            }
        }

        /// <summary>
        /// #1111: renders one lot's yard trees as <paramref name="state"/> lays the
        /// lot out — the layout trees of its stored base (a built house's, else its
        /// lot's assigned design) on its real lot and facing, so they never stand
        /// on the drawn house. Every in-game render site uses it.
        /// </summary>
        public static void BuildYardLandscaping(Transform parent, HouseLot lot, GameState state)
        {
            RenderYardPicks(parent, lot, YardLandscaping.TreesFor(lot, state));
        }

        /// <summary>
        /// Renders just one lot's front/back yard trees (#405): the single-lot
        /// form of <see cref="BuildYardLandscaping(Transform, GameState)"/>, so a mid-game
        /// zone-lot build (<see cref="ExpansionDirector"/>) gets its "Yard - N"
        /// trees like a starting house. The tree positions come from Core's
        /// <see cref="YardLandscaping"/>, laid out around the lot's drawn house
        /// (<see cref="HouseSite"/>, #1111), so a zone lot never throws here. A lot
        /// whose yard selects no trees renders nothing, same as the loop.
        /// </summary>
        public static void BuildYardLandscaping(Transform parent, HouseLot lot)
        {
            RenderYardPicks(parent, lot, YardLandscaping.TreesFor(lot));
        }

        /// <summary>
        /// Renders one lot's yard trees clipped against its own tile's road
        /// (#455): the tile-aware form used for zone lots, whose local
        /// cul-de-sac/straight road is otherwise invisible to the yard road
        /// clip (it is a <see cref="Doggiehood.Core.World.TileRoadSegment"/>,
        /// never a <c>Road</c>) so trees landed in the paved strip. The starting
        /// FourWay lots keep using <see cref="BuildYardLandscaping(Transform, HouseLot)"/>
        /// — its picks are byte-identical, since a FourWay tile's arms are
        /// coincident with <c>NeighborhoodLayout.Roads</c>.
        /// </summary>
        public static void BuildYardLandscaping(Transform parent, HouseLot lot, TileType tileType)
        {
            RenderYardPicks(parent, lot,
                YardLandscaping.FrontTreesFor(lot, tileType)
                    .Concat(YardLandscaping.BackTreesFor(lot, tileType)).ToList());
        }

        /// <summary>
        /// Renders one zone lot's yard trees oriented to the house's REAL
        /// street-ward facing (#461), resolved from the live map-spanning
        /// <paramref name="network"/> (<see cref="GameState.WalkNetwork"/>) instead
        /// of the starting-tile singleton. A zone lot's trees are pre-baked at
        /// unlock — before its house (and its front-walkway edge) exists — so
        /// <see cref="YardLandscaping.FrontTreesFor(HouseLot, TileType, WalkNetwork)"/>
        /// projects the lot centre onto its nearest sidewalk to derive the same
        /// facing the eventual house build will use, rather than the pre-rotation
        /// Z-sign fallback the tile-only overload fell back to. Deterministic per
        /// lot, so the unlock-time pre-bake and any rebuild agree with the built
        /// house's orientation (#434's no-regenerate assumption holds).
        /// </summary>
        public static void BuildYardLandscaping(Transform parent, HouseLot lot, TileType tileType,
            WalkNetwork network)
        {
            RenderYardPicks(parent, lot, YardLandscaping.TreesFor(lot, tileType, network));
        }

        /// <summary>
        /// The single seam every yard render goes through: one
        /// "<see cref="YardLandscapingNamePrefix"/>N" container per lot holding
        /// its already-selected picks. Which trees a lot gets is Core's call
        /// (<see cref="YardLandscaping.TreesFor(HouseLot)"/>); all this does is
        /// put them in the scene.
        ///
        /// #702: an empty pick list is a DEFECT, not a quiet no-op. It used to
        /// return in silence, so a lot that rendered zero trees looked exactly
        /// like a lot that had not been asked to render — which is how bare
        /// yards reached a playtest instead of a test run. It still renders
        /// nothing (inventing a tree would put one somewhere illegal), but it
        /// now says so. The regression guard proper is Core-side
        /// (<c>YardTreeCoverageTests</c> sweeps every lotted tile type, built and
        /// unbuilt), so CI fails long before this warning could fire; this is the
        /// runtime backstop for a case that sweep can't reach.
        ///
        /// Public so an EditMode test can drive the bare-yard branch directly —
        /// no real lot's geometry can be starved on demand — the same
        /// test-reachability reason <see cref="BuildEmptyLot(Transform, HouseLot)"/>
        /// is public.
        /// </summary>
        public static void RenderYardPicks(Transform parent, HouseLot lot, IReadOnlyList<YardTreePlacement> picks)
        {
            if (picks.Count == 0)
            {
                Debug.LogWarning(string.Format(
                    CultureInfo.InvariantCulture, BareYardWarningFormat, lot.HouseId));
                return;
            }

            var container = new GameObject(YardLandscapingNamePrefix + lot.HouseId);
            container.transform.SetParent(parent);
            container.transform.position = Vector3.zero;

            for (var i = 0; i < picks.Count; i++)
            {
                BuildYardTree(container.transform, picks[i], i);
            }
        }

        /// <summary>#811: one tree draws Core's chosen textured model (its species at
        /// its large/young size, <see cref="TreeModels.ResourceKey"/>) at scale 1 × its
        /// #458 size, ground-pivoted with no yaw, with its levels of detail (#975).</summary>
        private static void BuildYardTree(Transform container, YardTreePlacement placement, int index)
        {
            var key = TreeModels.ResourceKey(placement.Species, placement.Kind);
            var piece = ForcePrimitiveFallback ? null : Resources.Load<GameObject>(key);

            if (piece != null)
            {
                var tree = Object.Instantiate(piece, container);
                tree.name = TreeModels.ModelName(placement.Species, placement.Kind) + " " + index;
                tree.transform.position = new Vector3(placement.Position.X, 0f, placement.Position.Z);
                tree.transform.rotation = Quaternion.identity;
                tree.transform.localScale = Vector3.one * TreeModelScale * placement.Scale;

                // #975: its LOD1 and LOD2 (#973) under it, so the container keeps one child per tree.
                LodGroups.Wire(tree, tree, LodFamily.Tree,
                    level => ModelLod.LevelResourcePath(LodFamily.Tree, key, level), nestUnderLod0: true);
            }
            else
            {
                BuildPrimitiveYardTree(container, placement, index);
            }
        }

        private static void BuildPrimitiveYardTree(Transform container, YardTreePlacement placement, int index)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            marker.name = placement.Kind + " " + index;
            marker.transform.SetParent(container);

            // Unity's primitive Cylinder is 1 unit in diameter and 2 units
            // tall at scale 1 — scale.x/z land the diameter on Core's
            // TreeFootprintRadius, scale.y halves the target height to
            // compensate for the model's own 2-unit height.
            var diameter = YardLandscaping.TreeFootprintRadius * 2f;
            marker.transform.localScale = new Vector3(diameter, YardLandscapingFallbackHeight / 2f, diameter);
            marker.transform.position = new Vector3(
                placement.Position.X, YardLandscapingFallbackHeight / 2f, placement.Position.Z);
            Paint(marker, Palette.YardLandscapingFallbackHex);
        }

        /// <summary>
        /// One graybox marker (#57) per lot on every unlocked frontier tile
        /// (#453) that has no house on it yet (GameState.IsLotBuildable) — the
        /// "empty lot" tap targets ExpansionDirector wires up to
        /// GameState.TryBuildHouse — PLUS every such lot's predetermined yard
        /// trees, built or not (#434/#700). Locked tiles get nothing. Iterates
        /// the unlocked frontier coordinates (superseding the retired per-zone
        /// loop).
        /// </summary>
        private static void BuildEmptyLots(Transform parent, GameState state)
        {
            foreach (var coordinate in state.UnlockedTiles)
            {
                foreach (var lot in state.LotsForUnlockedTile(coordinate))
                {
                    if (state.IsLotBuildable(lot.HouseId))
                    {
                        // #569/#1111: the slab is the outline of the house the
                        // state will build there, on its real lot and facing.
                        BuildEmptyLot(parent, lot, state);
                    }

                    // #434: an unlocked lot renders the predetermined house's
                    // yard trees, so the plot reads as a real home-to-be. The
                    // trees are deterministic per lot (YardLandscaping), so
                    // rendering them here and NOT re-rendering them when the
                    // house is built (see ExpansionDirector.ConfirmBuild) leaves
                    // no duplicates.
                    // #700 (Derek's design standard): they render whether or not
                    // the house is up — "trees should be on the lot before a
                    // house, and should be there after a house is built". Under
                    // the earlier unbuilt-only branch a built frontier house lost
                    // its yard trees on the next full world build (a relaunch or
                    // save load), which read as bare lots in playtesting.
                    // #461/#1111: the trees are the layout trees of the house the
                    // state draws (or will draw) there, on its real lot and facing.
                    BuildYardLandscaping(parent, lot, state);
                }
            }
        }

        /// <summary>
        /// Builds one graybox marker for an empty, buildable lot: a low
        /// raised "foundation" slab (#300 (B)) with an EmptyLotView tap target,
        /// its base flush on the ground plane. Public so ExpansionDirector's
        /// EditMode tests can build a single marker directly, same pattern as
        /// BuildHouse.
        ///
        /// #434 (reversing the #300 option-3 fixed-marker decision): the slab is
        /// sized and centred on the PREDETERMINED house's drawn outline — since
        /// #1111 its Blender base at its placement on the lot
        /// (<see cref="HouseSite.DrawnOutline"/>) — so the empty lot reads as the
        /// plot of the house that will stand on it rather than a fixed 3m box.
        /// </summary>
        public static GameObject BuildEmptyLot(Transform parent, HouseLot lot)
        {
            // The starting-layout path: kept for the pinned EditMode call sites that
            // build a marker in isolation. The live render sites use the state-aware
            // overload below so a zone lot's slab sits where its house will (#569).
            return BuildEmptyLotMarker(parent, lot, HouseSite.For(lot).DrawnOutline);
        }

        /// <summary>
        /// #569/#1111: <see cref="BuildEmptyLot(Transform, HouseLot)"/> for a lot as
        /// <paramref name="state"/> frames it — its own tile's roads and fences,
        /// its real street-ward facing (which can be along X) and the base its lot
        /// was assigned — so the foundation slab is exactly the outline of the house
        /// that will be built there. The live render sites
        /// (<see cref="BuildEmptyLots"/>, <see cref="RenderUnlockedTile"/>) use it.
        /// </summary>
        public static GameObject BuildEmptyLot(Transform parent, HouseLot lot, GameState state)
        {
            return BuildEmptyLotMarker(parent, lot, HouseSite.For(lot, state).DrawnOutline);
        }

        /// <summary>
        /// Shared marker construction for both <see cref="BuildEmptyLot"/>
        /// overloads: a low raised graybox "foundation" cube (#300 (B)) sized and
        /// centred on the already-resolved <paramref name="footprint"/>, its base
        /// flush on the ground plane, carrying the EmptyLotView tap target. The
        /// only difference between the overloads is which network resolved the
        /// footprint (#569), so the primitive/scale/paint/wiring lives here once.
        /// </summary>
        private static GameObject BuildEmptyLotMarker(Transform parent, HouseLot lot, LotRect footprint)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = EmptyLotNamePrefix + lot.HouseId;
            marker.transform.SetParent(parent);
            marker.transform.localScale = new Vector3(footprint.Width, EmptyLotFoundationSlabHeight, footprint.Depth);
            marker.transform.position = new Vector3(
                footprint.Center.X, EmptyLotFoundationSlabHeight / 2f, footprint.Center.Z);
            Paint(marker, Palette.EmptyLotMarkerHex);

            var view = marker.AddComponent<EmptyLotView>();
            view.Init(lot.HouseId);
            return marker;
        }

        /// <summary>
        /// Renders road surfaces for every currently unlocked frontier tile
        /// (#373/#453), derived from <see cref="TileRoadGeometry"/> — the tile
        /// catalog geometry, not the hardcoded <see cref="NeighborhoodLayout"/>.
        /// Runs at initial build so a loaded game whose save already unlocked a
        /// tile (its <c>tile=</c> lines) renders that tile's roads, not just its
        /// empty-lot markers. Iterates the unlocked frontier coordinates.
        /// </summary>
        private static void BuildUnlockedTileRoads(Transform parent, GameState state)
        {
            foreach (var coordinate in state.UnlockedTiles)
            {
                BuildTileRoads(parent, coordinate, state.Map.GetTileAt(coordinate));
                BuildTilePaving(parent, state, coordinate);
            }
        }

        /// <summary>
        /// Renders a freshly unlocked frontier tile into the live world
        /// (#373/#453): regrows the lawns (#808) to cover the newly extended
        /// map extent, renders the tile's road surfaces from the tile catalog
        /// geometry, drops its buildable empty-lot markers, pre-bakes every one of
        /// its lots' yard trees, and renders its open-space trees. The single entry point
        /// <see cref="ExpansionUnlockDirector"/> calls on a confirmed unlock, so
        /// the new tile appears as real neighborhood — grass under it and roads
        /// along it — instead of markers floating over void. The coordinate-keyed
        /// replacement for the retired per-zone <c>RenderUnlockedZone</c>.
        /// </summary>
        public static void RenderUnlockedTile(Transform root, GameState state, TileCoordinate coordinate)
        {
            ResizeGroundToMap(root, state);

            var tileType = state.Map.GetTileAt(coordinate);
            BuildTileRoads(root, coordinate, tileType);
            BuildTilePaving(root, state, coordinate);

            foreach (var lot in state.LotsForUnlockedTile(coordinate))
            {
                if (state.IsLotBuildable(lot.HouseId))
                {
                    // #569/#1111: the slab is the outline of the house the state
                    // will build there, matching the yard trees below.
                    BuildEmptyLot(root, lot, state);
                }

                // #434: pre-place the lot's yard trees at unlock, so a freshly
                // unlocked tile's empty lots show trees + foundation.
                // #461: orient them to the real street-ward facing via the live
                // network, not the Z-sign fallback.
                // #702: keyed on the LOT, not on whether a house stands on it —
                // the same shape BuildEmptyLots takes. A freshly unlocked tile
                // has no houses on it yet, so today this renders exactly what the
                // buildable-gated version did; the point is that the never-bare
                // rule now holds at this site by construction rather than by an
                // argument about when the method happens to be called. The
                // foundation slab keeps its gate — a built lot has a real house
                // mesh and wants no marker under it.
                BuildYardLandscaping(root, lot, state);
            }

            BuildTileOpenSpaceTrees(root, coordinate, tileType);

            // #812: the new tile's props, and the lamps its edges now share with its neighbours.
            StreetPropBuilder.Rebuild(root, state, ForcePrimitiveFallback);
        }

        /// <summary>
        /// Renders each unlocked frontier tile's open-space trees (#385/#453/#614):
        /// every quadrant with no kept house lot becomes open space with trees —
        /// a cul-de-sac's two bulb-side quadrants, a bend's cupped corner and its
        /// diagonal opposite, and all four of a twin bend's quadrants — reusing
        /// the #170 tree kit art. Runs at initial build so a loaded game whose
        /// save already unlocked a tile renders those trees, mirroring
        /// <see cref="BuildUnlockedTileRoads"/>. Which quadrants (and their
        /// positions) is Core's decision
        /// (<see cref="TileGeometry.TreeWorldPositionsFor"/>); nothing here
        /// decides where a tree goes.
        /// </summary>
        private static void BuildOpenSpaceTrees(Transform parent, GameState state)
        {
            foreach (var coordinate in state.UnlockedTiles)
            {
                BuildTileOpenSpaceTrees(parent, coordinate, state.Map.GetTileAt(coordinate));
            }
        }

        /// <summary>Renders one placed tile's open-space trees into a single
        /// "OpenSpaceTree - col,row" container - one tree per Core placement,
        /// i.e. a whole cluster per open-space quadrant since #700. A tile type
        /// with no tree quadrants (full-lot FourWay/Straight*/Tee* and the
        /// GreenSpace park) renders nothing, same as the loop. Reuses the shared
        /// tree renderer (<see cref="BuildYardTree"/>) so open-space trees and
        /// yard trees stay one art path — including each pick's kind and #458
        /// size variance, which Core now decides for open-space trees too.</summary>
        private static void BuildTileOpenSpaceTrees(Transform parent, TileCoordinate coordinate, TileType type)
        {
            var placements = TileGeometry.TreeWorldPositionsFor(type, coordinate);
            if (placements.Count == 0)
            {
                return;
            }

            var container = new GameObject(OpenSpaceTreeNamePrefix + coordinate.Col + "," + coordinate.Row);
            container.transform.SetParent(parent);
            container.transform.position = Vector3.zero;

            for (var i = 0; i < placements.Count; i++)
            {
                BuildYardTree(container.transform, placements[i], i);
            }
        }

        /// <summary>
        /// Road surfaces for one placed tile (#373, #809): a "ZoneRoad - col,row"
        /// container holding the tile type's whole-tile Blender road-kit model
        /// at the tile centre — crosswalks and stop lines painted in, so a tile
        /// unlocked later draws exactly as the starting intersection does. When
        /// the model can't load, graybox road slabs (one per road arm,
        /// <see cref="TileRoadGeometry.SegmentsFor"/>) and crosswalk patches
        /// stand in, the same split the starting intersection uses. A roadless
        /// GreenSpace builds no container.
        /// </summary>
        private static void BuildTileRoads(Transform parent, TileCoordinate coordinate, TileType type)
        {
            if (TileCatalog.Get(type).RoadEdges.Count == 0)
            {
                return;
            }

            var container = new GameObject(ZoneRoadNamePrefix + coordinate.Col + "," + coordinate.Row);
            container.transform.SetParent(parent);
            container.transform.position = Vector3.zero;

            var model = LoadRoadKitModel(type, out var piece);
            if (model != null)
            {
                var tile = PlaceRoadKitTile(container.transform, model, piece, TileGeometry.CenterOf(coordinate));
                tile.name = RoadTileNamePrefix + type;
                return;
            }

            var segments = TileRoadGeometry.SegmentsFor(coordinate, type);
            for (var i = 0; i < segments.Count; i++)
            {
                BuildPrimitiveTileRoadArm(container.transform, segments[i], i);
            }

            // #508: the graybox fallback paints crosswalk patches per
            // intersection, derived from the tile catalog geometry the same way
            // the arms are — so an unlocked Tee gets crosswalks too.
            BuildTileCrosswalks(parent, coordinate, type);
        }

        /// <summary>Vertical placement (world Y) of a graybox crosswalk patch
        /// (#508), above the road surface so it reads over the pavement — the
        /// value the retired origin-only BuildCrosswalks used.</summary>
        private const float CrosswalkSurfaceHeight = 0.08f;

        /// <summary>Slab thickness (world Y) of a graybox crosswalk patch cube
        /// (#508).</summary>
        private const float CrosswalkSlabThickness = 0.1f;

        /// <summary>
        /// The graybox-fallback crosswalk patches for one intersection tile
        /// (#508): one flat quad per road arm, derived from the tile catalog
        /// geometry (<see cref="TileCrosswalkGeometry"/>) rather than the
        /// hardcoded origin <see cref="NeighborhoodLayout.WalkNetwork"/> — so
        /// every unlocked intersection (a Tee's three arms as well as the origin
        /// 4-way's four) paints correct crosswalks. Non-intersection tiles
        /// (straights, turns, cul-de-sacs) yield no
        /// patches. Each patch is clipped across the road so it never covers
        /// sidewalk pavement. Parented to the world root (not the tile's road
        /// container) so it lives alongside the origin's crosswalks.
        /// </summary>
        private static void BuildTileCrosswalks(Transform parent, TileCoordinate coordinate, TileType type)
        {
            var rects = TileCrosswalkGeometry.RectanglesFor(coordinate, type);
            for (var i = 0; i < rects.Count; i++)
            {
                var rect = rects[i];
                var crosswalk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crosswalk.name = CrosswalkNamePrefix + coordinate.Col + "," + coordinate.Row + " " + i;
                crosswalk.transform.SetParent(parent);
                crosswalk.transform.position = new Vector3(rect.Center.X, CrosswalkSurfaceHeight, rect.Center.Z);
                crosswalk.transform.localScale = new Vector3(rect.SpanX, CrosswalkSlabThickness, rect.SpanZ);
                Paint(crosswalk, Palette.CrosswalkHex);
            }
        }

        /// <summary>One road arm as a graybox slab (#373), the primitive
        /// fallback matching <see cref="BuildRoad"/>'s surface.</summary>
        private static void BuildPrimitiveTileRoadArm(Transform container, TileRoadSegment segment, int armIndex)
        {
            var isNorthSouth = segment.Orientation == StreetOrientation.NorthSouth;
            var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arm.name = RoadNamePrefix + armIndex;
            arm.transform.SetParent(container);
            arm.transform.localScale = isNorthSouth
                ? new Vector3(segment.Width, ZoneRoadThickness, segment.Length)
                : new Vector3(segment.Length, ZoneRoadThickness, segment.Width);
            arm.transform.position = new Vector3(
                segment.Center.X, WorldDimensions.RoadSurfaceHeight + ZoneRoadThickness / 2f, segment.Center.Z);
            Paint(arm, Palette.StreetHex);
        }

        /// <summary>
        /// #453: reconciles the live set of map-expansion lock indicators against
        /// Core's <see cref="ExpansionIndicator.ResolveAll"/> — ONE
        /// <see cref="ExpansionIndicatorView"/> per currently-unlockable frontier
        /// coordinate (one lock per open connection point), the multi-lock
        /// replacement for the retired single fixed marker. Spawns a view for a
        /// newly-unlockable coordinate (wiring it via <paramref name="onSpawned"/>
        /// so the director can hook its tap), destroys the view of a coordinate
        /// that has left the frontier (placed, or gated back out by onboarding),
        /// and refreshes the rest — the same "read live" cadence the single view
        /// used. <paramref name="views"/> is the caller-owned map the director
        /// keeps across frames; the initial build passes an empty one.
        /// </summary>
        public static void SyncExpansionIndicators(
            Transform parent, GameState state,
            IDictionary<TileCoordinate, ExpansionIndicatorView> views,
            System.Action<ExpansionIndicatorView> onSpawned)
        {
            var wanted = new HashSet<TileCoordinate>();
            foreach (var entry in ExpansionIndicator.ResolveAll(state))
            {
                wanted.Add(entry.Coordinate);
            }

            // Destroy views whose coordinate is no longer unlockable (placed, or
            // gated back out) so a stale lock never lingers.
            var stale = views.Keys.Where(coordinate => !wanted.Contains(coordinate)).ToList();
            foreach (var coordinate in stale)
            {
                DestroyObject(views[coordinate].gameObject);
                views.Remove(coordinate);
            }

            // Spawn a view for every newly-unlockable coordinate.
            foreach (var coordinate in wanted)
            {
                if (views.ContainsKey(coordinate))
                {
                    continue;
                }

                var view = BuildExpansionIndicator(parent, state, coordinate);
                views[coordinate] = view;
                onSpawned?.Invoke(view);
            }

            foreach (var view in views.Values)
            {
                view.Refresh();
            }
        }

        /// <summary>
        /// Builds one map-expansion lock indicator marker (#178/#453) for the
        /// frontier <paramref name="coordinate"/>: a SpriteRenderer showing the
        /// active theme's #844 lock art (#959), positioned and swapped between
        /// its gold and grey drawings for that coordinate by
        /// <see cref="ExpansionIndicatorView"/> off Core's live state. Public so
        /// the EditMode tests can build a single marker directly.
        /// </summary>
        public static ExpansionIndicatorView BuildExpansionIndicator(
            Transform parent, GameState state, TileCoordinate coordinate)
        {
            var marker = new GameObject(ExpansionIndicatorName);
            marker.transform.SetParent(parent);
            marker.transform.localScale = Vector3.one * ExpansionIndicatorWorldSize;
            marker.AddComponent<SpriteRenderer>();

            var view = marker.AddComponent<ExpansionIndicatorView>();
            view.Init(state, coordinate);
            return view;
        }

        /// <summary>
        /// #178/#453/#959: whether the active theme's gold and grey lock
        /// drawings both load. False means the art is missing — there's no
        /// designed graybox stand-in for it, so a missing lock is a defensive
        /// no-op (no locks render) rather than a real fallback. Never tints a
        /// stand-in: the can't-afford look is always the drawn grey lock.
        /// </summary>
        public static bool ExpansionLockArtLoads()
        {
            var theme = UiTheme.Active;
            return ChromeKitSprites.Load(UiChromeKit.Marker(theme, UiMarker.LockGold)) != null
                && ChromeKitSprites.Load(UiChromeKit.Marker(theme, UiMarker.LockGrey)) != null;
        }

        /// <summary>Destroys a scene object, using the play-mode-safe call in
        /// play mode and the immediate one in edit mode / tests.</summary>
        private static void DestroyObject(GameObject target)
        {
            if (Application.isPlaying)
            {
                Object.Destroy(target);
            }
            else
            {
                Object.DestroyImmediate(target);
            }
        }

        /// <summary>
        /// Builds one house's full visual (view + model, #38): public so
        /// it can be called for a single house directly — both the #58
        /// vacancy EditMode tests (a house not part of a full GameState)
        /// and #57's "build one new house mid-game" action (ExpansionDirector),
        /// which needs exactly this without rebuilding the whole scene.
        /// Resolves the lot from NeighborhoodLayout (the starting layout) —
        /// use the <see cref="BuildHouse(Transform, House, HouseLot)"/>
        /// overload for a house built on a zone lot, which
        /// NeighborhoodLayout doesn't know about. Returns the house's root
        /// GameObject.
        /// </summary>
        public static GameObject BuildHouse(Transform parent, House house)
        {
            return BuildHouse(parent, house, NeighborhoodLayout.GetHouseLot(house.Id));
        }

        /// <summary>
        /// Same as <see cref="BuildHouse(Transform, House)"/> but takes the
        /// lot directly (#57) — needed for a house built on a zone lot,
        /// which NeighborhoodLayout (the starting layout only) doesn't
        /// know about. ExpansionDirector resolves the lot via
        /// GameState.GetHouseLot and calls this overload when swapping a
        /// tapped empty-lot marker for the real house.
        /// </summary>
        public static GameObject BuildHouse(Transform parent, House house, HouseLot lot)
        {
            // #1111: no game state, so the lot is framed by the starting layout.
            return BuildHouse(parent, house, HouseSite.ForHouse(house, lot));
        }

        /// <summary>
        /// #1111: builds <paramref name="house"/> on <paramref name="lot"/> as
        /// <paramref name="state"/> frames it — its own tile's roads and fences
        /// and its street-ward facing in the live walk network (#430) — the form
        /// every in-game build (world, expansion, upgrade, debug fill) uses.
        /// </summary>
        public static GameObject BuildHouse(Transform parent, House house, HouseLot lot, GameState state)
        {
            return BuildHouse(parent, house, HouseSite.ForHouse(house, lot, state));
        }

        /// <summary>
        /// #1111: builds a house at its <paramref name="site"/>: its stored base's
        /// Blender model — the framing (<c>base-NN-framing</c>) while vacant, the
        /// finished model (<c>base-NN-level1</c>) once occupied (#609) — at the
        /// site's position, 1 : 1 scale and Blender yaw, drawn mirrored when its
        /// layout is, painted in its scheme. Where the house
        /// stands and which way it faces are Core's (<see cref="HouseSite"/>); an
        /// upgrade moves nothing.
        /// </summary>
        public static GameObject BuildHouse(Transform parent, House house, HouseSite site)
        {
            var lot = site.Lot;
            var houseRoot = new GameObject(HouseNamePrefix + house.Id);
            houseRoot.transform.SetParent(parent);
            houseRoot.transform.position = new Vector3(site.Position.X, 0f, site.Position.Z);
            var view = houseRoot.AddComponent<HouseView>();
            view.Init(house.Id, house.BaseId);

            // Window anchor on the intersection-facing side (#9). The
            // anchor's local pose is identical in both art paths — dogs'
            // window-watching depends on it — and it intentionally keeps
            // this diagonal facing even though the kit model itself now
            // faces its walkway's road squarely (HouseFrontFacing);
            // fine-tuning the anchor to each kit model's actual wall is a
            // follow-up.
            var anchor = new GameObject("WindowAnchor").transform;
            anchor.SetParent(houseRoot.transform);
            var facing = new Vector3(-Mathf.Sign(lot.Position.X), 0f, -Mathf.Sign(lot.Position.Z)).normalized;
            anchor.localPosition = new Vector3(facing.x * 2.1f, 1.5f, facing.z * 2.1f);
            anchor.localRotation = Quaternion.LookRotation(facing, Vector3.up);
            view.WindowAnchor = anchor;

            DrawHouseModel(houseRoot, house, site);
            return houseRoot;
        }

        /// <summary>
        /// #609: swaps an already-built house's drawn model for the one Core now
        /// resolves for it, in place on the same <see cref="HouseView"/> — used
        /// the moment a household moves in, so the framing becomes the finished
        /// house with no world rebuild. The old model (or graybox) and its fitted
        /// tap collider are removed and redrawn; the view, its window anchor and
        /// its tap wiring stay as they are. Framing and finished share one
        /// footprint and pivot, so nothing around the house moves.
        /// </summary>
        public static void RedrawHouseModel(HouseView view, House house, HouseSite site)
        {
            var houseRoot = view.gameObject;
            foreach (var child in houseRoot.transform.Cast<Transform>().ToList())
            {
                if (child.name == HouseModelChildName || child.name == HouseFallbackWallsName
                    || child.name == HousePiecesChildName || LodGroups.IsAboveLod0(child))
                {
                    // Detach first so a play-mode Destroy (end of frame) never
                    // leaves the old model findable beside the new one.
                    child.SetParent(null);
                    DestroyObject(child.gameObject);
                }
            }

            // The fitted tap collider is refitted to the new model below.
            foreach (var collider in houseRoot.GetComponents<BoxCollider>())
            {
                collider.enabled = false;
                if (Application.isPlaying)
                {
                    Object.Destroy(collider);
                }
                else
                {
                    Object.DestroyImmediate(collider);
                }
            }

            DrawHouseModel(houseRoot, house, site);
        }

        /// <summary>
        /// Draws the model Core resolves for <paramref name="house"/> under its
        /// root: its stored base's framing while vacant (#609), its finished
        /// Blender model once occupied (#1111), and beside it each installed
        /// piece at its attach point (#783). #464: the names come from the shared
        /// Core.Art resolver, so the world and the house-profile snapshot can never drift.
        /// </summary>
        private static void DrawHouseModel(GameObject houseRoot, House house, HouseSite site)
        {
            var modelName = HouseModelResolver.ResolveModelName(house);
            var model = ForcePrimitiveFallback ? null : Resources.Load<GameObject>(modelName);
            if (model != null)
            {
                BuildHouseModel(houseRoot, model, site, house);
                BuildHousePieces(houseRoot, site, house);
                BuildHouseLevels(houseRoot, site, house, modelName);
                return;
            }

            // The graybox has no levels: drop a group left by an earlier model.
            DestroyLodGroup(houseRoot);

            // Graybox fallback (only reached when the house model itself
            // can't load): a single plain box, so a house — vacant or not —
            // always renders something. Real per-house visual identity comes
            // from the Blender base + its colour scheme, which this fallback
            // never reaches. A vacant house's box keeps the flat vacancy tint
            // (#58) so it still reads as empty without its framing (#609).
            var walls = GameObject.CreatePrimitive(PrimitiveType.Cube);
            walls.name = HouseFallbackWallsName;
            walls.transform.SetParent(houseRoot.transform);
            walls.transform.localScale = new Vector3(HouseFallbackWallsFootprint, HouseFallbackWallsHeight, HouseFallbackWallsFootprint);
            walls.transform.localPosition = new Vector3(0f, HouseFallbackWallsHeight / 2f, 0f);
            Paint(walls, house.IsVacant ? Palette.VacantHouseTintHex : Palette.HouseFallbackHex);
        }

        /// <summary>
        /// The house as its Blender base model (#1111): placed at the house
        /// root (the site's pivot; the models have ground-level pivots), at
        /// 1 : 1 scale, yawed by the site's Blender yaw (a Blender model faces
        /// +Z, so no extra offset), and flipped on its model-local X when the
        /// layout mirrors it. The imported model carries no collider, so a
        /// BoxCollider fitted to the combined renderer bounds goes on the
        /// HouseView object to keep tap interaction (TapRouter raycasts, then
        /// GetComponentInParent) working.
        /// </summary>
        private static void BuildHouseModel(GameObject houseRoot, GameObject model, HouseSite site, House house)
        {
            var visual = Object.Instantiate(model, houseRoot.transform);
            visual.name = HouseModelChildName;
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.Euler(0f, site.YawDegrees, 0f);
            visual.transform.localScale = HouseModelScaleFor(site.Mirrored);

            ApplyHouseTints(visual, house);

            // houseRoot has identity rotation and unit scale at this point,
            // matching TapColliders.AddFitted's requirement.
            TapColliders.AddFitted(houseRoot, visual);
        }

        /// <summary>
        /// #783: draws <paramref name="house"/>'s installed pieces under a
        /// <see cref="HousePiecesChildName"/> child posed exactly like the base model
        /// (the site's Blender yaw, flipped on X when the layout mirrors it), so each
        /// piece, placed at its attach point in the base's model frame, follows the
        /// base. Painted in the house's scheme. Draws nothing for a level-1 house.
        /// </summary>
        private static void BuildHousePieces(GameObject houseRoot, HouseSite site, House house)
        {
            if (HouseModelResolver.ResolvePieceModels(house).Count == 0)
            {
                return;
            }

            var frame = new GameObject(HousePiecesChildName);
            frame.transform.SetParent(houseRoot.transform, false);
            frame.transform.localPosition = Vector3.zero;
            frame.transform.localRotation = Quaternion.Euler(0f, site.YawDegrees, 0f);
            frame.transform.localScale = HouseModelScaleFor(site.Mirrored);
            AddHousePieceModels(frame.transform, house);
        }

        /// <summary>
        /// #975: the house's LOD1 and LOD2 (#972), each under its own child of the house root
        /// (<see cref="LodGroups.LevelName"/>) posed like LOD0: the base's level, and beside it a
        /// pieces frame holding each installed piece's level at its attach point, painted in the
        /// house's scheme. One LODGroup on the house root switches the base and every piece
        /// together (Derek, 2026-12-04), so the house keeps its one root tap collider. If any level
        /// can't load, the house keeps LOD0 at every zoom.
        /// </summary>
        private static void BuildHouseLevels(GameObject houseRoot, HouseSite site, House house, string modelName)
        {
            var pieces = HouseModelResolver.ResolvePieceModels(house);
            var levelRoots = new List<GameObject>();
            var rendererLevels = new List<IReadOnlyList<Renderer>> { HouseLod0Renderers(houseRoot) };
            for (var level = 1; level < ModelLod.MeshLevelCount(LodFamily.House); level++)
            {
                var baseLevel = Resources.Load<GameObject>(ModelLod.LevelResourcePath(LodFamily.House, modelName, level));
                var pieceLevels = pieces
                    .Select(p => Resources.Load<GameObject>(ModelLod.LevelResourcePath(LodFamily.House, p.ModelName, level)))
                    .ToList();
                if (baseLevel == null || pieceLevels.Any(p => p == null))
                {
                    foreach (var made in levelRoots)
                    {
                        DestroyObject(made);
                    }

                    DestroyLodGroup(houseRoot);
                    return;
                }

                var levelRoot = new GameObject(LodGroups.LevelName(level));
                levelRoot.transform.SetParent(houseRoot.transform, false);
                levelRoots.Add(levelRoot);

                var visual = Object.Instantiate(baseLevel, levelRoot.transform);
                visual.name = HouseModelChildName;
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.Euler(0f, site.YawDegrees, 0f);
                visual.transform.localScale = HouseModelScaleFor(site.Mirrored);
                ApplyHouseTints(visual, house);

                if (pieces.Count > 0)
                {
                    var frame = new GameObject(HousePiecesChildName);
                    frame.transform.SetParent(levelRoot.transform, false);
                    frame.transform.localPosition = Vector3.zero;
                    frame.transform.localRotation = Quaternion.Euler(0f, site.YawDegrees, 0f);
                    frame.transform.localScale = HouseModelScaleFor(site.Mirrored);
                    for (var i = 0; i < pieces.Count; i++)
                    {
                        var piece = Object.Instantiate(pieceLevels[i], frame.transform);
                        piece.name = pieces[i].ModelName;
                        piece.transform.localPosition = new Vector3(pieces[i].ModelLocal.X, 0f, pieces[i].ModelLocal.Z);
                        piece.transform.localRotation = Quaternion.identity;
                        piece.transform.localScale = Vector3.one;
                        ApplyHouseTints(piece, house);
                    }
                }

                rendererLevels.Add(levelRoot.GetComponentsInChildren<Renderer>(true));
            }

            LodGroups.Build(houseRoot, LodFamily.House, rendererLevels);
        }

        /// <summary>#975: LOD0 of a house: its base model and its pieces.</summary>
        private static Renderer[] HouseLod0Renderers(GameObject houseRoot)
        {
            return houseRoot.transform.Cast<Transform>()
                .Where(c => c.name == HouseModelChildName || c.name == HousePiecesChildName)
                .SelectMany(c => c.GetComponentsInChildren<Renderer>(true))
                .ToArray();
        }

        private static void DestroyLodGroup(GameObject target)
        {
            var group = target.GetComponent<LODGroup>();
            if (group == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(group);
            }
            else
            {
                Object.DestroyImmediate(group);
            }
        }

        /// <summary>
        /// #783: instantiates each of <paramref name="house"/>'s installed pieces
        /// (Core's <see cref="HouseModelResolver.ResolvePieceModels"/>) under
        /// <paramref name="baseModelFrame"/>, a transform in the base model's local
        /// frame, with its origin on its attach point, and paints them in the house's
        /// scheme. A piece whose model cannot load is skipped. Internal so the #464
        /// house-profile snapshot (<see cref="PortraitSubjects"/>) draws the same pieces.
        /// </summary>
        internal static void AddHousePieceModels(Transform baseModelFrame, House house)
        {
            foreach (var piece in HouseModelResolver.ResolvePieceModels(house))
            {
                var model = Resources.Load<GameObject>(piece.ModelName);
                if (model == null)
                {
                    continue;
                }

                var visual = Object.Instantiate(model, baseModelFrame);
                visual.name = piece.ModelName;
                visual.transform.localPosition = new Vector3(piece.ModelLocal.X, 0f, piece.ModelLocal.Z);
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;
                ApplyHouseTints(visual, house);
            }
        }

        /// <summary>
        /// Paints a house's instantiated Blender model the way the world render
        /// does: in its colour scheme (#906, <see cref="HouseSchemePainter"/>).
        /// #609 retired the vacancy greyscale (#58) that used to follow: a vacant
        /// house now draws its framing model, which the scheme leaves as exported.
        /// Internal so the #464 house-profile snapshot
        /// (<see cref="PortraitSubjects"/>) paints a house's portrait model through
        /// the SAME code the world uses.
        /// </summary>
        internal static void ApplyHouseTints(GameObject visual, House house)
        {
            HouseSchemePainter.Paint(visual, house.SchemeId);
        }

        private static void BuildSun(Transform parent)
        {
            var sun = new GameObject(SunName);
            sun.transform.SetParent(parent);
            // #560: place the Sun well above ground level rather than leaving
            // it at the parent's default origin (map centre, on the grass),
            // where a halo/flare/gizmo could render a visible hotspot.
            sun.transform.position = new Vector3(0f, LightingPreset.SunHeight, 0f);
            sun.transform.rotation = Quaternion.Euler(LightingPreset.SunPitchDegrees, LightingPreset.SunYawDegrees, 0f);

            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = LightingPreset.SunIntensity;
            light.color = CoreColors.FromHex(LightingPreset.SunColorHex);
            light.shadows = LightShadows.Hard;
            // #560: pin "no visible light object" explicitly instead of
            // relying on component defaults. (A freshly AddComponent'd Light
            // defaults its Draw Halo flag off, so no halo renders; the
            // above-ground position is the actual root-cause fix.)
            light.flare = null;
        }

        private static void ApplyAmbientLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = CoreColors.FromHex(LightingPreset.AmbientColorHex);
        }

        private static void Paint(GameObject target, string colorHex)
        {
            var renderer = target.GetComponent<Renderer>();
            var material = new Material(Shader.Find("Standard"));
            material.color = CoreColors.FromHex(colorHex);
            renderer.sharedMaterial = material;
        }
    }
}
