using System;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// Which way a house faces on its lot (#127/#461): squarely toward the road
    /// the lot's front walkway (#128) attaches to. The walkway runs door →
    /// sidewalk, exactly perpendicular to the street on this axis-aligned map
    /// (snapping to the dominant axis is just defensive). A lot with no walkway
    /// falls back to squarely facing the east-west road.
    ///
    /// Where the house stands is <see cref="HouseSite"/>'s call (#1111, the
    /// Blender placement). #789 retired the Kenney kit placement that used to
    /// live here (the ×7 kit scale, the front-setback position and the kit
    /// footprints) together with the Kenney house models.
    ///
    /// The pure helpers (<see cref="FacingToward"/>, <see cref="ModelYawDegrees"/>)
    /// take explicit inputs and never read
    /// <see cref="NeighborhoodLayout.WalkNetwork"/> — WalkNetwork.BuildFrom
    /// calls them MID-BUILD to place each front door, so any network
    /// lookup here would recurse into the build.
    /// </summary>
    public static class HousePlacement
    {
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
        /// The world yaw (Unity convention: degrees, clockwise from above) a
        /// house model gets for a given facing direction: look toward
        /// <paramref name="facing"/>, plus the model's own yaw correction
        /// (Blender houses, #776: <c>BlenderModelAxes.YawOffsetDegrees</c>).
        /// Pure geometry, no engine.
        /// </summary>
        public static float ModelYawDegrees(GridPoint facing, float modelYawOffsetDegrees)
        {
            return (float)(Math.Atan2(facing.X, facing.Z) * 180.0 / Math.PI) + modelYawOffsetDegrees;
        }
    }
}
