namespace Doggiehood.Core.World
{
    /// <summary>
    /// #660: the delivery truck's physical footprint as it relates to crosswalk
    /// right-of-way — how long the body is, how far its bumper and tail reach
    /// past its pivot, and the hard geometric budget those two setbacks must
    /// fit inside.
    ///
    /// This lives in Core rather than on the Unity <c>DeliveryTruckView</c>
    /// because it is a RULE, not a rendering detail: the analysis on #658 proved
    /// that a truck longer than the clear gap between an intersection's two
    /// crosswalk bands necessarily holds BOTH bands at once, so two oncoming
    /// trucks can acquire them in opposite order and wedge permanently — a
    /// lock-ordering cycle that also freezes any dog waiting to cross. The
    /// property used to live only in a comment, so a later scale tweak could
    /// silently reintroduce the deadlock; here it is derived from the locked
    /// <see cref="WorldDimensions"/> constants and pinned by Core tests, so a
    /// road-layout or truck-scale change fails CI instead of freezing the game.
    ///
    /// The view still MEASURES its real body at spawn (renderer bounds of the
    /// body it actually got) and derives its setbacks through this type; the
    /// nominal figures here are what the constraint is checked against, and an
    /// EditMode test ties the measurement back to them.
    /// </summary>
    public static class DeliveryTruckFootprint
    {
        /// <summary>
        /// Bumper-to-bumper length of the Blender delivery truck's body (#924,
        /// #930), in metres — the Z size of its export
        /// (art-source/blender/vehicles/delivery-truck/exports/delivery_truck_stats.json),
        /// which a Core test checks against this figure. Bounded above by
        /// <see cref="MaxBodyLength"/>: the truck has to fit between an
        /// intersection's crosswalk bands, so this is not a free visual dial. A
        /// 9.75m body — half again longer than the 6.5m gap — is what deadlocked
        /// #658. At 4.875m the two setbacks total 5.375m against the 6.5m gap:
        /// 1.125m of margin, enough to absorb a later road-geometry change.
        /// </summary>
        public const float BodyLength = 4.875f;

        /// <summary>
        /// Side-to-side width of the Blender delivery truck's body (#924, #930),
        /// in metres — the X size of the same export, mirrors included.
        ///
        /// #672 is what makes the width a budgeted dimension rather than a
        /// rendering detail: once the truck sits a lane offset off the centerline,
        /// its outer side is what decides whether "keep right" put a bumper over
        /// the curb. See <see cref="FitsInsideItsLane"/>.
        /// </summary>
        public const float BodyWidth = 2.25f;

        /// <summary>
        /// #639: the daylight left between the truck's front bumper and a
        /// crosswalk's near edge when it yields, so it reads as waiting BEHIND
        /// the stripes rather than nosing onto them.
        /// </summary>
        public const float CrosswalkStopGap = 0.5f;

        /// <summary>
        /// Distance between an intersection's two opposing crosswalk bands,
        /// centre to centre: each sits one crossing-road sidewalk-centre offset
        /// out from the intersection (<see cref="TileCrosswalkGeometry.CrosswalkOffset"/>,
        /// the same place <see cref="WalkNetwork"/> puts its crosswalk edges),
        /// one on either side. Kept as this type's own name for the figure, but
        /// derived from the one road-geometry declaration of it (#673 needs the
        /// same spacing to decide which bands share an intersection).
        /// </summary>
        public const float CrosswalkSpacing = TileCrosswalkGeometry.BandSpacing;

        /// <summary>
        /// The clear roadway between an intersection's two crosswalk bands: the
        /// spacing less one band's own along-road width. A vehicle whose whole
        /// crosswalk footprint fits in here can be clear of one band before it
        /// reaches the next, so it never holds both at once.
        /// </summary>
        public const float ClearGapBetweenCrosswalkBands =
            CrosswalkSpacing - WorldDimensions.CrosswalkWidth;

        /// <summary>The longest body that satisfies
        /// <see cref="FitsBetweenCrosswalkBands"/>, from substituting the two
        /// setbacks below into that inequality: <c>(L/2 + gap) + L/2 &lt; gapBetweenBands</c>
        /// reduces to <c>L &lt; gapBetweenBands - stopGap</c>.</summary>
        public const float MaxBodyLength = ClearGapBetweenCrosswalkBands - CrosswalkStopGap;

        /// <summary>The truck body's length along its travel axis — what the view
        /// should measure on the model path.</summary>
        public static float NominalBodyLength => BodyLength;

        /// <summary>#672: the truck body's width across its travel axis — the
        /// dimension the lane budget below is spent on.</summary>
        public static float NominalBodyWidth => BodyWidth;

        /// <summary>
        /// #672: the widest body that still fits in its lane. The vehicle's centre
        /// sits <see cref="RoadLane.Offset"/> off the centerline, so only
        /// <c>RoadWidth/2 - laneOffset</c> of pavement remains outboard of it, and
        /// the body may reach half its width into that. (Written multiplier-last,
        /// like <see cref="CrosswalkSpacing"/>, so the #105 duplicate-dimension
        /// source guard reads the <c>2</c> as the multiplier it is rather than as
        /// a re-declared <see cref="WorldDimensions.SidewalkWidth"/>.)
        /// </summary>
        public const float MaxBodyWidth = (WorldDimensions.RoadWidth / 2f - RoadLane.Offset) * 2f;

        /// <summary>
        /// THE lane constraint (#672). Keeping right is only a fix if the whole
        /// body stays on the pavement once it is over there:
        ///
        ///     laneOffset + bodyWidth / 2  &lt;=  RoadWidth / 2
        ///
        /// Otherwise moving the truck out of the middle of the road would just put
        /// its outer side on the sidewalk instead — the same technically-correct-
        /// but-wrong trade the #538 "never leaves the roadway" invariant exists to
        /// rule out. Unlike <see cref="FitsBetweenCrosswalkBands"/> this one allows
        /// equality: a body exactly as wide as its lane touches the curb line but
        /// never crosses it, and nothing deadlocks at the boundary.
        /// </summary>
        public static bool FitsInsideItsLane(float bodyWidth)
        {
            return RoadLane.Offset + bodyWidth / 2f <= WorldDimensions.RoadWidth / 2f;
        }

        /// <summary>#639: how far ahead of the truck's pivot its front bumper
        /// stops short of a crosswalk band — half a body, plus the stop gap. The
        /// pivot is the centre of the body, so stopping THAT at a band's near
        /// edge would leave the whole front half overhanging it.</summary>
        public static float FrontSetbackFor(float bodyLength)
        {
            return bodyLength / 2f + CrosswalkStopGap;
        }

        /// <summary>#658: how far behind the truck's pivot its tail trails —
        /// half a body — so a band is only released once the tail, not the
        /// pivot, has cleared it.</summary>
        public static float RearSetbackFor(float bodyLength)
        {
            return bodyLength / 2f;
        }

        /// <summary>
        /// THE constraint (#660). Both setbacks are drawn from the same body, and
        /// both must fit inside the clear gap between an intersection's bands:
        ///
        ///     frontSetback + rearSetback  &lt;  ClearGapBetweenCrosswalkBands
        ///
        /// Strictly less than: at equality the truck's two ends touch both bands
        /// at the same instant, which is already enough for two oncoming trucks
        /// to hold one band each and deadlock (#658).
        /// </summary>
        public static bool FitsBetweenCrosswalkBands(float bodyLength)
        {
            return FrontSetbackFor(bodyLength) + RearSetbackFor(bodyLength)
                   < ClearGapBetweenCrosswalkBands;
        }
    }
}
