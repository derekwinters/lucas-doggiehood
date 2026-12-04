namespace Doggiehood.Core.World
{
    /// <summary>#810: where the world finds the P1 concrete material. The slabs are built at run
    /// time from Core's layout, so the staged paving exports are loaded only for their one
    /// material (colour atlas, normal atlas, vertex-colour tone).</summary>
    public static class PavingArt
    {
        /// <summary>Resources key of the staged export the material is read from: the starter
        /// lot's walkway and driveway (Assets/Art/World/paving/Resources/exports/).</summary>
        public const string MaterialModelResource = "exports/paving_p1_lot";

        /// <summary>The concrete material's name in every P1 export.</summary>
        public const string MaterialName = "DH_Paving_concrete_classic";
    }

    /// <summary>
    /// The approved P1 paving's numbers (#803/#851, #810): broom-finished concrete slabs for the
    /// sidewalk, the front walkway and the driveway, with tooled joints about every 1.5 m drawn
    /// in the texture. Each value is the paving set's own (art-source/blender/environment/paving:
    /// dh_paving_geom.py, dh_paving_tex.py, dh_paving.py), so Core lays out exactly the slabs
    /// the approved renders show (docs/specs/world/world-art.md#sidewalks-front-walkways-and-driveways).
    /// Footprint widths and offsets are never declared here: they come from
    /// <see cref="WorldDimensions"/>.
    /// </summary>
    public static class PavingNumbers
    {
        /// <summary>Target slab length along a run, metres (P1's tooled joints).</summary>
        public const double JointSpacing = 1.5;

        /// <summary>No sidewalk run slab is shorter than this (half the spacing): a shorter gap
        /// drops a soft joint.</summary>
        public const double MinRunSlab = 0.75;

        /// <summary>The flat curb band along the asphalt edge, inside the verge (the road kit's
        /// dh_ground.CURB_W). The sidewalk's box corners and landings stop at it.</summary>
        public const double CurbBandWidth = 0.15;

        /// <summary>A joint is cut this far either side of a run's centreline, past the 1 m half
        /// band, so it also crosses the sidewalk at a kink (dh_paving_geom.CUT_REACH).</summary>
        public const double CutReachPastBand = 0.25;

        /// <summary>A joint's direction comes from the chords this far either side of its
        /// station, so at a kink it is cut on the bisector (dh_paving_geom.TANGENT_EPS).</summary>
        public const double TangentChord = 0.3;

        /// <summary>Arc tessellation step, degrees (dh_road_geom.ARC_STEP).</summary>
        public const double ArcStepDegrees = 3.0;

        /// <summary>The buffer's round-join resolution: segments per quarter circle (shapely's
        /// default quad_segs, which the paving set's sidewalk outline uses).</summary>
        public const int QuarterCircleSegments = 30;

        /// <summary>Seed of the slab hash (dh_paving_geom.HASH_SEED).</summary>
        public const int HashSeed = 803;

        /// <summary>Slab variants in the concrete atlas (dh_paving_tex.N_VARIANTS).</summary>
        public const int VariantCount = 8;

        /// <summary>Per-slab grey tone range, carried in the vertex colour.</summary>
        public const double ToneMin = 0.95;
        public const double ToneMax = 1.0;

        /// <summary>The hash reads a slab's world centre rounded to this many steps per metre (cm).</summary>
        public const double HashStepsPerMetre = 100.0;

        /// <summary>The walkway runs this far under the bottom step, so no lawn shows at the
        /// step (dh_paving.WALK_TUCK).</summary>
        public const double WalkwayTuck = 0.05;

        /// <summary>Every concrete surface's top above the lawn, metres. The dogs' walking height
        /// (<see cref="WorldDimensions.SidewalkSurfaceHeight"/>) is this value (#839).</summary>
        public const float SurfaceHeight = 0.012f;

        /// <summary>The concrete atlas: <see cref="AtlasColumns"/> x <see cref="AtlasRows"/> slots
        /// of a <see cref="AtlasCell"/> px slab with <see cref="AtlasPad"/> px of padding
        /// (dh_paving_tex: 1024 x 512).</summary>
        public const int AtlasColumns = 4;
        public const int AtlasRows = 2;
        public const int AtlasCell = 240;
        public const int AtlasPad = 8;
    }
}
