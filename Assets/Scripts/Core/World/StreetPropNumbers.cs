namespace Doggiehood.Core.World
{
    /// <summary>
    /// #812: where the street props stand (docs/specs/world/world-art.md#street-props). Widths
    /// and offsets of the road, verge and sidewalk come from <see cref="WorldDimensions"/> and
    /// <see cref="PavingNumbers"/>; the placement distances are Derek's #812 decisions. "Along"
    /// a road is measured from the tile's centreline crossing; "across" from the road's
    /// centreline.
    /// </summary>
    public static class StreetPropNumbers
    {
        /// <summary>The road's edge, across.</summary>
        public const double RoadHalf = WorldDimensions.RoadWidth / 2.0;

        /// <summary>The grass strip's inner edge, across: past the flat curb band.</summary>
        public const double GrassInner = RoadHalf + PavingNumbers.CurbBandWidth;

        /// <summary>The grass strip's outer edge, across: the sidewalk's inner edge.</summary>
        public const double GrassOuter = RoadHalf + WorldDimensions.GrassVergeWidth;

        /// <summary>Where every strip prop stands, across: centred in the 0.6 m of grass.</summary>
        public const double GrassCentre = (GrassInner + GrassOuter) / 2.0;

        /// <summary>The sidewalk's centreline, across.</summary>
        public const double SidewalkCentre = GrassOuter + WorldDimensions.SidewalkWidth / 2.0;

        /// <summary>The sidewalk's outer edge, across; also where a paved intersection corner
        /// ends, along.</summary>
        public const double LandingEnd = GrassOuter + WorldDimensions.SidewalkWidth;

        /// <summary>How far the grass strip's centre sits road-ward of the sidewalk's centreline.</summary>
        public const double SidewalkToGrassCentre = SidewalkCentre - GrassCentre;

        /// <summary>A corner lamp stands this far beyond its paved landing.</summary>
        public const double CornerLampBeyondLanding = 0.5;

        /// <summary>The newspaper box stands this far beyond the corner lamp.</summary>
        public const double NewspaperBoxBeyondLamp = 1.5;

        /// <summary>The bench's centre stands this far beyond its corner's paved landing.</summary>
        public const double BenchBeyondLanding = 2.0;

        /// <summary>The bench's front stands this far behind the sidewalk's outer edge.</summary>
        public const double BenchSetback = 0.3;

        public const double CornerLampStation = LandingEnd + CornerLampBeyondLanding;
        public const double NewspaperBoxStation = CornerLampStation + NewspaperBoxBeyondLamp;
        public const double BenchStation = LandingEnd + BenchBeyondLanding;

        /// <summary>The road kit's stop line: this far beyond the crosswalk's outer edge, this
        /// wide (art-source/blender/environment/roads/dh_road_geom.py, MARKS).</summary>
        public const double StopLineGap = 0.6;
        public const double StopLineWidth = 0.4;

        /// <summary>The stop line's outer edge, along its approach.</summary>
        public const double StopLineOuterEdge =
            SidewalkCentre + WorldDimensions.CrosswalkWidth / 2.0 + StopLineGap + StopLineWidth;

        /// <summary>A stop sign stands this far behind its stop line.</summary>
        public const double StopSignBehindLine = 1.0;

        public const double StopSignStation = StopLineOuterEdge + StopSignBehindLine;

        /// <summary>The hydrant keeps this clear of landings, tile edges, aprons and other props.</summary>
        public const double HydrantClearance = 0.5;

        /// <summary>A mailbox stands centred this far from its walkway's edge.</summary>
        public const double MailboxWalkwayGap = 0.6;

        /// <summary>The hydrant's spot search steps this far along its strip.</summary>
        public const double HydrantSearchStep = 0.01;

        /// <summary>Salt of the bench corner's per-tile seed.</summary>
        public const int BenchSalt = 812;

        /// <summary>The galvanised sign post's square section, the part of a stop sign that stands
        /// on the ground (dh_props.POST_W = 0.055 × the 1.15 prop scale).</summary>
        public const double SignPostWidth = 0.06325;
    }
}
