namespace Doggiehood.Core.World
{
    /// <summary>
    /// Locked standard world dimensions (#105), in meters. This is the
    /// single source of truth for these 7 measurements — every other
    /// standard/road/sidewalk/crosswalk-shaped constant elsewhere in Core
    /// should reference these rather than re-declaring the literal.
    ///
    /// These values are the geometric basis for the deferred tile catalog
    /// and multi-tile grid/placement system (#109) — see
    /// docs/specs/world/tile-catalog.md — and for today's Road/Sidewalk
    /// geometry and walk network (#106) — see
    /// docs/specs/world/sidewalks.md. RoadWidth, GrassVergeWidth, and
    /// SidewalkWidth are wired up via Road/Sidewalk/WalkNetwork;
    /// CrosswalkWidth is wired up via WalkNetwork's Crosswalk edges, and
    /// CulDeSacBulbRadius/RoadBendCornerRadius via its curved corners (#581).
    /// (#583 removed a seventh, OpposingTurnArchRadius, along with the
    /// OpposingTurns tile types it described.)
    /// </summary>
    public static class WorldDimensions
    {
        /// <summary>Square tile footprint: 60m x 60m.</summary>
        public const float TileSize = 60f;

        /// <summary>
        /// Road width. Same concept as the existing
        /// <see cref="NeighborhoodLayout.StreetWidth"/>.
        /// </summary>
        public const float RoadWidth = 6f;

        /// <summary>
        /// Setback between the road edge and the sidewalk. 0.75m since
        /// Derek's midpoint request (2026-07-13, in conversation, Editor
        /// review): at 0m (his earlier same-day decision, superseding the
        /// original #106 1.5m verge) the dogs' walk line sat at 4m —
        /// "a little too close to the road"; at 1.5m it sat at 5.5m. The
        /// midpoint puts the sidewalk centerline at
        /// RoadWidth/2 + 0.75 + SidewalkWidth/2 = 4.75m — still within the
        /// City Kit road tiles' modeled raised curb+sidewalk band (3-5m
        /// from the centerline at tile scale 10), near its outer edge
        /// (#121/#122). Note this is now a LOGICAL setback for dog
        /// placement: the kit tiles cover 3-5m with pavement, so no visual
        /// grass strip appears in the kit path — Derek's "no grass verge"
        /// decision was about visuals and stands. Only WorldBuilder's
        /// primitive fallback renders it as an actual grass strip.
        /// </summary>
        public const float GrassVergeWidth = 0.75f;

        /// <summary>Sidewalk width.</summary>
        public const float SidewalkWidth = 2f;

        /// <summary>Crosswalk width.</summary>
        public const float CrosswalkWidth = 3f;

        /// <summary>Cul-de-sac bulb radius.</summary>
        public const float CulDeSacBulbRadius = 9f;

        /// <summary>
        /// The corner radius of a plain <c>Turn*</c>/<c>road-bend</c> tile's
        /// road centerline (#581): the walk network curves a bend's sidewalks
        /// concentrically about this radius instead of cutting a straight chord
        /// through the tile centre.
        ///
        /// Measured directly from the shared road-bend tile mesh
        /// (Assets/Art/Roads/CityKitRoads/Resources/road-bend.fbx) the same way
        /// the Kenney-era sidewalk height (0.2m, retired by #839) was measured
        /// from road-straight.fbx. The bend's asphalt is bounded by two concentric
        /// quarter-circle arcs about the tile-mesh corner — an inner edge at raw
        /// radius 20 and an outer edge at raw radius 80 (the same 60-raw road
        /// width the straight tile has) — so the road centerline traces the
        /// midline arc at raw radius 50. The same raw-to-world chain that turns
        /// the mesh's 2-raw curb into 0.2m — Unity's default cm-to-m FBX import
        /// (/100) then WorldBuilder.RoadTileScale (x10), i.e. raw x 0.1 — gives
        /// 50 raw -> 5.0m. The arc is tangent to each straight arm's centerline
        /// 5m out from the junction centre.
        /// </summary>
        public const float RoadBendCornerRadius = 5f;

        /// <summary>
        /// World-Y of the road/crosswalk surface — the ground plane most
        /// world geometry (and, historically, every dog) is placed on.
        /// Named rather than left as a bare literal per #161 (no inline
        /// numeric literals for geometry/tuning values) even though the
        /// value itself is 0.
        /// </summary>
        public const float RoadSurfaceHeight = 0f;

        /// <summary>
        /// World-Y of the sidewalk and front-walkway surface the dogs walk on,
        /// above <see cref="RoadSurfaceHeight"/> (#151: a dog placed at a
        /// single fixed Y clips its legs into a raised paved surface).
        ///
        /// #839: it is the top of the concrete the world actually draws — the
        /// approved P1 paving (#803/#810), whose every surface sits
        /// <see cref="PavingNumbers.SurfaceHeight"/> (0.012 m) above the lawn
        /// (art-source/blender/environment/paving README → Heights). It is
        /// that constant, not a copy of it, so the walking height cannot go
        /// stale when the paving changes; the 0.2 m it used to be was the
        /// retired Kenney road tile's raised curb. Invariant: a dog's walking
        /// height on a paved surface equals the top of the model drawn there.
        /// </summary>
        public const float SidewalkSurfaceHeight = PavingNumbers.SurfaceHeight;
    }
}
