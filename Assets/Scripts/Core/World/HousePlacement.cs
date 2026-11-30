using System;
using Doggiehood.Core.Art;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// Front-setback house placement (#127): where a house VISUAL actually
    /// stands on its lot. Lot centers (<see cref="HouseLot.Position"/>,
    /// ±14) stay untouched — they anchor the deferred expansion geometry —
    /// but the rendered house is pulled from the lot center toward the
    /// street it faces, so its front facade sits exactly
    /// <see cref="FrontSetback"/> from the sidewalk's OUTER edge
    /// (RoadWidth/2 + GrassVergeWidth + SidewalkWidth = 5.75m from the
    /// road centerline). The facade position comes from the #125 catalog
    /// (the model-local z = -FootprintZ/2 plane at the game's uniform
    /// scale), so the setback is exact per model.
    ///
    /// The facing rule moved here from WorldBuilder.HouseFrontFacing
    /// (which now delegates): squarely toward the road the lot's front
    /// walkway (#128 — it replaced the driveway stub) attaches to. The
    /// walkway runs door → sidewalk, exactly perpendicular to the street
    /// on this axis-aligned map (snapping to the dominant axis is just
    /// defensive). A lot with no walkway falls back to squarely facing
    /// the east-west road.
    ///
    /// The pure helpers (<see cref="FacingToward"/>, <see cref="PositionFor"/>,
    /// <see cref="ModelYawDegrees"/>) take explicit inputs and never read
    /// <see cref="NeighborhoodLayout.WalkNetwork"/> — WalkNetwork.BuildFrom
    /// calls them MID-BUILD to place each front door, so any network
    /// lookup here would recurse into the build.
    /// </summary>
    public static class HousePlacement
    {
        /// <summary>
        /// Distance from the sidewalk's outer edge to the house's front
        /// facade, in meters. Decision (#127, 2026-07-13): Derek asked for
        /// houses "moved toward their street" without pinning the number;
        /// the agreed sensible range is 2.5-3.5m (at the old lot-centered
        /// placement the facades sat ~4.25m out). 2.75m is the first-pass
        /// pick — toward the near end of the range so the move reads
        /// clearly, while leaving a front yard for the #128 walkways.
        /// Derek tunes it visually in the Editor check afterwards.
        /// </summary>
        public const float FrontSetback = 2.75f;

        /// <summary>
        /// The ONE fixed uniform scale applied to every City Kit house
        /// model. Decision (Derek, 2026-07-14, #145): ×7, the kit-wide
        /// default unless a specific model gets a documented exception
        /// (none today). It replaced the 8m max-footprint normalization
        /// (#122/#128), which gave each model a different scale factor —
        /// houses weren't at the same scale, so doors read different
        /// sizes. ×8 was rejected: building-type-b would have been 14.6m
        /// wide against #129's then-current 15m fence square, failing its
        /// 0.5m margin guard; at ×7 it was 12.8m with 1.1m margin. (#146
        /// replaced that square with house-anchored backyard fences whose
        /// guard is the 0.5m rear-wall clearance — the ×7 decision stands
        /// on its own.) Lives in Core
        /// because the walk network's front walkways start at each
        /// house's door, and the door's world position depends on this
        /// scale — WorldBuilder.HouseKitScale aliases it.
        /// </summary>
        public const float KitScale = 7f;

        /// <summary>
        /// Yaw correction applied after pointing a house model at its
        /// street-front facing: the City Kit Suburban models face model
        /// local -Z (Derek's #122 Editor screenshot evidence), so the
        /// look-at yaw needs a 180° flip. Moved into Core from WorldBuilder
        /// (#128) together with the uniform house scale (now
        /// <see cref="KitScale"/>) — the
        /// door position math needs it engine-free — and still a single
        /// constant (WorldBuilder aliases it) so one flip fixes all
        /// houses if it's ever still wrong.
        /// </summary>
        public const float ModelYawOffsetDegrees = 180f;

        /// <summary>
        /// The direction the house's front should face, as a unit cardinal
        /// direction on the ground plane: toward the sidewalk attach point
        /// of the lot's front walkway (see class docs).
        /// </summary>
        public static GridPoint FrontFacing(HouseLot lot)
        {
            return FrontFacing(lot, NeighborhoodLayout.WalkNetwork);
        }

        /// <summary>
        /// <see cref="FrontFacing(HouseLot)"/> against an explicit walk
        /// network rather than the starting-tile
        /// <see cref="NeighborhoodLayout.WalkNetwork"/> singleton. A zone lot
        /// (#405, id >= 5) has no front-walkway edge in the starting network,
        /// so the single-arg overload falls back to the crude Z-sign guess;
        /// given the #398 map-spanning network (which grows walkway edges onto
        /// unlocked tiles), this returns the real street-ward facing instead.
        /// </summary>
        public static GridPoint FrontFacing(HouseLot lot, WalkNetwork network)
        {
            if (network != null && network.TryGetFrontWalkway(lot.HouseId, out var walkway))
            {
                // Door → sidewalk attach is exactly the street-ward
                // direction of the walkway.
                return FacingToward(walkway.A, walkway.B);
            }

            return new GridPoint(0f, -Math.Sign(lot.Position.Z));
        }

        /// <summary>
        /// #461: the facing the lot's house WILL have once built, resolvable from
        /// a map-spanning <paramref name="network"/> even before the walkway edge
        /// exists. It matches <see cref="FrontFacing(HouseLot, WalkNetwork)"/>
        /// once the walkway is present, but for an as-yet-unbuilt zone lot — whose
        /// trees are pre-baked at unlock (#434/#450) — it projects the lot centre
        /// onto its nearest sidewalk (<see cref="WalkNetwork.TryProjectFrontSidewalk"/>,
        /// the same edge the eventual walkway attaches to) and faces that, instead
        /// of falling to the crude Z-sign guess. Only when the network has no
        /// sidewalk at all does the Z-sign fallback remain.
        /// </summary>
        public static GridPoint PredeterminedFrontFacing(HouseLot lot, WalkNetwork network)
        {
            if (network != null && network.TryGetFrontWalkway(lot.HouseId, out var walkway))
            {
                return FacingToward(walkway.A, walkway.B);
            }

            if (network != null && network.TryProjectFrontSidewalk(lot, out var attach))
            {
                return FacingToward(lot.Position, attach);
            }

            return new GridPoint(0f, -Math.Sign(lot.Position.Z));
        }

        /// <summary>The unit cardinal direction from <paramref name="from"/>
        /// toward <paramref name="toward"/>, snapped to the dominant axis.
        /// Pure — safe for WalkNetwork.BuildFrom to call mid-build.</summary>
        public static GridPoint FacingToward(GridPoint from, GridPoint toward)
        {
            var dx = toward.X - from.X;
            var dz = toward.Z - from.Z;
            return Math.Abs(dx) >= Math.Abs(dz)
                ? new GridPoint(Math.Sign(dx), 0f)
                : new GridPoint(0f, Math.Sign(dz));
        }

        /// <summary>
        /// The world yaw (Unity convention: degrees, clockwise from above)
        /// a kit house model gets for a given facing direction: look toward
        /// <paramref name="facing"/>, plus the art-side
        /// <see cref="ModelYawOffsetDegrees"/> correction. Feed it to
        /// <see cref="HouseModel.FrontDoorWorldPosition"/> to find the
        /// door. Pure geometry, no engine.
        /// </summary>
        public static float ModelYawDegrees(GridPoint facing)
        {
            return ModelYawDegrees(facing, ModelYawOffsetDegrees);
        }

        /// <summary><see cref="ModelYawDegrees(GridPoint)"/> for a model with
        /// its own yaw correction (Blender houses, #776:
        /// <c>BlenderModelAxes.YawOffsetDegrees</c>).</summary>
        public static float ModelYawDegrees(GridPoint facing, float modelYawOffsetDegrees)
        {
            return (float)(Math.Atan2(facing.X, facing.Z) * 180.0 / Math.PI) + modelYawOffsetDegrees;
        }

        /// <summary>
        /// The house's world position at the given uniform scale
        /// (<see cref="KitScale"/> in the game — the same fixed scale
        /// WorldBuilder.BuildHouseModel and the #126 gallery apply, #145):
        /// the lot position shifted along the facing axis only, so the
        /// scaled front facade lands <see cref="FrontSetback"/> beyond
        /// the sidewalk's outer edge. A lot with no front walkway has no
        /// street to set back from and keeps its lot-center position.
        /// </summary>
        public static GridPoint Position(HouseLot lot, float uniformScale)
        {
            return Position(lot, uniformScale, HouseLevelModelTable.MinLevel);
        }

        /// <summary>
        /// <see cref="Position(HouseLot, float)"/> resolved for the house's
        /// actual current <paramref name="level"/> (#454): the front-setback
        /// pivot is computed from that level's mesh depth, so an upgraded
        /// (taller/deeper) facade still lands exactly <see cref="FrontSetback"/>
        /// from the sidewalk instead of drifting off the level-1 calibration.
        /// At <see cref="HouseLevelModelTable.MinLevel"/> it is byte-identical
        /// to the level-blind overload.
        /// </summary>
        public static GridPoint Position(HouseLot lot, float uniformScale, int level)
        {
            if (uniformScale <= 0f)
            {
                throw new ArgumentException("Uniform scale must be positive.", nameof(uniformScale));
            }

            return Position(lot, uniformScale, NeighborhoodLayout.WalkNetwork, level);
        }

        /// <summary>
        /// <see cref="Position(HouseLot, float)"/> against an explicit walk
        /// network rather than the starting-tile
        /// <see cref="NeighborhoodLayout.WalkNetwork"/> singleton (#430). A zone
        /// lot (id >= 5) has no front-walkway edge in the starting network, so
        /// the single-arg overload leaves its house at the un-set-back lot
        /// centre; given the #398 map-spanning network (which grows walkway
        /// edges onto unlocked tiles), this returns the real front-setback
        /// position so the rendered mesh lines up with the walkway's door. The
        /// companion of <see cref="FrontFacing(HouseLot, WalkNetwork)"/>.
        /// </summary>
        public static GridPoint Position(HouseLot lot, float uniformScale, WalkNetwork network)
        {
            return Position(lot, uniformScale, network, HouseLevelModelTable.MinLevel);
        }

        /// <summary>
        /// <see cref="Position(HouseLot, float, WalkNetwork)"/> resolved for the
        /// house's current <paramref name="level"/> (#454) — the level-aware
        /// pivot used by the mesh-rebuild path (WorldBuilder.BuildHouse) so an
        /// upgraded mesh sits at the correct front-setback pivot, not the stale
        /// level-1 one.
        /// </summary>
        public static GridPoint Position(HouseLot lot, float uniformScale, WalkNetwork network, int level)
        {
            if (uniformScale <= 0f)
            {
                throw new ArgumentException("Uniform scale must be positive.", nameof(uniformScale));
            }

            if (network == null || !network.TryGetFrontWalkway(lot.HouseId, out var walkway))
            {
                return lot.Position;
            }

            return PositionFor(lot, uniformScale, walkway.B, level);
        }

        /// <summary>
        /// #461: the front-setback position the lot's house WILL stand at,
        /// resolvable from a map-spanning <paramref name="network"/> before the
        /// walkway edge exists — the position companion of
        /// <see cref="PredeterminedFrontFacing"/>. With the walkway present it is
        /// <see cref="Position(HouseLot, float, WalkNetwork, int)"/>; for an
        /// unbuilt zone lot it pulls back from the nearest sidewalk
        /// (<see cref="WalkNetwork.TryProjectFrontSidewalk"/>) so pre-baked yard
        /// geometry (#434) sits where the built house will. The projected attach
        /// and the eventual walkway attach share the same sidewalk line, and
        /// <see cref="PositionFor(HouseLot, float, GridPoint, int)"/> takes the
        /// lateral coordinate from the lot centre, so the two resolve to the same
        /// point. Falls back to the lot centre only when no sidewalk exists.
        /// </summary>
        public static GridPoint PredeterminedPosition(
            HouseLot lot, float uniformScale, WalkNetwork network, int level)
        {
            if (uniformScale <= 0f)
            {
                throw new ArgumentException("Uniform scale must be positive.", nameof(uniformScale));
            }

            if (network != null && network.TryGetFrontWalkway(lot.HouseId, out var walkway))
            {
                return PositionFor(lot, uniformScale, walkway.B, level);
            }

            if (network != null && network.TryProjectFrontSidewalk(lot, out var attach))
            {
                return PositionFor(lot, uniformScale, attach, level);
            }

            return lot.Position;
        }

        /// <summary>
        /// The house's axis-aligned ground footprint at <see cref="KitScale"/>:
        /// the scaled model footprint (<see cref="HouseModelCatalog"/>)
        /// centered on <see cref="Position"/>, with width/depth swapped when
        /// the house faces along X so the rect matches the house's actual
        /// orientation. The single shared source of the footprint rect —
        /// yard landscaping (#170) rejection-samples trees against it and
        /// quest hidden-item placement (#290) keeps lost toys clear of it,
        /// so both compute the same rect the same way.
        /// </summary>
        public static LotRect HouseFootprint(HouseLot lot)
        {
            return HouseFootprint(lot, HouseLevelModelTable.MinLevel);
        }

        /// <summary>
        /// <see cref="HouseFootprint(HouseLot)"/> sized to the house's current
        /// <paramref name="level"/> mesh (#454): the footprint rect grows with
        /// the upgraded mesh rather than staying pinned to the level-1 model, so
        /// the callers keyed off it (yard trees #170, quest hidden items #290,
        /// the empty-lot marker #434) see the real current footprint. At
        /// <see cref="HouseLevelModelTable.MinLevel"/> it is byte-identical to
        /// the level-blind overload.
        /// </summary>
        public static LotRect HouseFootprint(HouseLot lot, int level)
        {
            var facing = FrontFacing(lot);
            var house = Position(lot, KitScale, level);
            var model = HouseModelCatalog.ForHouse(lot.HouseId, level);
            var halfWidth = KitScale * model.FootprintX / 2f;
            var halfDepth = KitScale * model.FootprintZ / 2f;

            return facing.X != 0f
                ? new LotRect(house.X - halfDepth, house.X + halfDepth, house.Z - halfWidth, house.Z + halfWidth)
                : new LotRect(house.X - halfWidth, house.X + halfWidth, house.Z - halfDepth, house.Z + halfDepth);
        }

        /// <summary>
        /// #461: <see cref="HouseFootprint(HouseLot)"/> resolving the facing and
        /// setback position from an explicit map-spanning <paramref name="network"/>
        /// (via <see cref="PredeterminedFrontFacing"/>/<see cref="PredeterminedPosition"/>)
        /// instead of the starting-tile singleton, so a zone lot's footprint is
        /// oriented to its REAL street-ward facing — even before its house is
        /// built (its trees are pre-baked at unlock, #434/#450). At
        /// <see cref="HouseLevelModelTable.MinLevel"/>.
        /// </summary>
        public static LotRect HouseFootprint(HouseLot lot, WalkNetwork network)
        {
            return HouseFootprint(lot, network, HouseLevelModelTable.MinLevel);
        }

        /// <summary>
        /// #461: <see cref="HouseFootprint(HouseLot, int)"/> against an explicit
        /// <paramref name="network"/> — the level-aware companion of
        /// <see cref="HouseFootprint(HouseLot, WalkNetwork)"/>.
        /// </summary>
        public static LotRect HouseFootprint(HouseLot lot, WalkNetwork network, int level)
        {
            var facing = PredeterminedFrontFacing(lot, network);
            var house = PredeterminedPosition(lot, KitScale, network, level);
            var model = HouseModelCatalog.ForHouse(lot.HouseId, level);
            var halfWidth = KitScale * model.FootprintX / 2f;
            var halfDepth = KitScale * model.FootprintZ / 2f;

            return facing.X != 0f
                ? new LotRect(house.X - halfDepth, house.X + halfDepth, house.Z - halfWidth, house.Z + halfWidth)
                : new LotRect(house.X - halfWidth, house.X + halfWidth, house.Z - halfDepth, house.Z + halfDepth);
        }

        /// <summary>
        /// The house's axis-aligned ground footprint sized to the LARGEST mesh
        /// it can reach across its whole upgrade ladder (#459) — built exactly
        /// like <see cref="HouseFootprint(HouseLot)"/> (same center
        /// <see cref="Position(HouseLot, float)"/>, same width/depth
        /// axis-swap-on-facing) but from <see cref="HouseModelCatalog.MaxFootprint"/>
        /// instead of the level-1 model. Because <see cref="HouseFootprint"/>
        /// is deliberately level-1-invariant while the rendered mesh grows on
        /// upgrade, a tree placed clear of the level-1 footprint at world-build
        /// time can end up inside the upgraded mesh; yard landscaping (#170)
        /// rejection-samples against THIS conservative rect so trees stay clear
        /// of every level the house can reach. Deliberately separate from
        /// <see cref="HouseFootprint"/>: quest hidden-item placement (#290) and
        /// the empty-lot slab (#434) intentionally stay level-1.
        /// </summary>
        public static LotRect MaxHouseFootprint(HouseLot lot)
        {
            var facing = FrontFacing(lot);
            var house = Position(lot, KitScale);
            var (footprintX, footprintZ) = HouseModelCatalog.MaxFootprint(lot.HouseId);
            var halfWidth = KitScale * footprintX / 2f;
            var halfDepth = KitScale * footprintZ / 2f;

            return facing.X != 0f
                ? new LotRect(house.X - halfDepth, house.X + halfDepth, house.Z - halfWidth, house.Z + halfWidth)
                : new LotRect(house.X - halfWidth, house.X + halfWidth, house.Z - halfDepth, house.Z + halfDepth);
        }

        /// <summary>
        /// #461: <see cref="MaxHouseFootprint(HouseLot)"/> resolving facing and
        /// setback position from an explicit map-spanning <paramref name="network"/>
        /// (via <see cref="PredeterminedFrontFacing"/>/<see cref="PredeterminedPosition"/>)
        /// rather than the singleton, so a zone lot's max-across-ladder reservation
        /// — which yard landscaping (#459/#170) rejection-samples trees against —
        /// is oriented to the house's REAL street-ward facing even before it is
        /// built.
        /// </summary>
        public static LotRect MaxHouseFootprint(HouseLot lot, WalkNetwork network)
        {
            var facing = PredeterminedFrontFacing(lot, network);
            var house = PredeterminedPosition(lot, KitScale, network, HouseLevelModelTable.MinLevel);
            var (footprintX, footprintZ) = HouseModelCatalog.MaxFootprint(lot.HouseId);
            var halfWidth = KitScale * footprintX / 2f;
            var halfDepth = KitScale * footprintZ / 2f;

            return facing.X != 0f
                ? new LotRect(house.X - halfDepth, house.X + halfDepth, house.Z - halfWidth, house.Z + halfWidth)
                : new LotRect(house.X - halfWidth, house.X + halfWidth, house.Z - halfDepth, house.Z + halfDepth);
        }

        /// <summary>
        /// Pure form of <see cref="Position"/> for a known sidewalk attach
        /// point (a point on the sidewalk CENTERLINE the lot connects to)
        /// — no network lookup, so WalkNetwork.BuildFrom can use it
        /// mid-build to place each house before its walkway edge exists.
        /// </summary>
        public static GridPoint PositionFor(HouseLot lot, float uniformScale, GridPoint sidewalkAttach)
        {
            return PositionFor(lot, uniformScale, sidewalkAttach, HouseLevelModelTable.MinLevel);
        }

        /// <summary>
        /// <see cref="PositionFor(HouseLot, float, GridPoint)"/> resolved for the
        /// house's current <paramref name="level"/> (#454): the facade half-depth
        /// used to pull the pivot back from the sidewalk comes from that level's
        /// mesh, so an upgraded facade keeps the exact front setback. Pure — no
        /// network lookup, so WalkNetwork can reuse it while (re)attaching a
        /// walkway. At <see cref="HouseLevelModelTable.MinLevel"/> it is
        /// byte-identical to the level-blind overload.
        /// </summary>
        public static GridPoint PositionFor(HouseLot lot, float uniformScale, GridPoint sidewalkAttach, int level)
        {
            if (uniformScale <= 0f)
            {
                throw new ArgumentException("Uniform scale must be positive.", nameof(uniformScale));
            }

            var model = HouseModelCatalog.ForHouse(lot.HouseId, level);
            var facadeHalfDepth = uniformScale * model.FootprintZ / 2f;

            // The attach point sits on the sidewalk CENTERLINE, so the
            // outer edge is half a sidewalk width back toward the lot, and
            // the house center sits FrontSetback + facade half-depth
            // further back still.
            var pullback = WorldDimensions.SidewalkWidth / 2f + FrontSetback + facadeHalfDepth;

            var facing = FacingToward(lot.Position, sidewalkAttach);
            return facing.X != 0f
                ? new GridPoint(sidewalkAttach.X - facing.X * pullback, lot.Position.Z)
                : new GridPoint(lot.Position.X, sidewalkAttach.Z - facing.Z * pullback);
        }
    }
}
