using System;
using System.Collections.Generic;
using System.Linq;

namespace Doggiehood.Core.World
{
    /// <summary>#808: the four directions a lot's mow stripes may run (Derek, 2026-11-24; the
    /// ground set's dh_mow_stripes.PATTERNS). Left and right are as seen from the street.</summary>
    public enum MowPattern
    {
        /// <summary>From the street to the back, parallel to the house's side walls.</summary>
        FrontToBack,

        /// <summary>Across the lot, parallel to the house front.</summary>
        SideToSide,

        /// <summary>Toward the back and to the left.</summary>
        DiagonalLeft,

        /// <summary>Toward the back and to the right.</summary>
        DiagonalRight,
    }

    /// <summary>
    /// #808: one lot's mow-stripe settings: a strength from 0 (exactly an unmowed lawn) to 1, and
    /// a <see cref="MowPattern"/>. Every lot is <see cref="Unmowed"/> for now; the mowing chore
    /// (#820) is what will raise the strength.
    /// </summary>
    public readonly struct LotMowStripes
    {
        public static readonly LotMowStripes Unmowed = new LotMowStripes(0.0, MowPattern.FrontToBack);

        public LotMowStripes(double strength, MowPattern pattern)
        {
            Strength = Math.Min(1.0, Math.Max(0.0, strength));
            Pattern = pattern;
        }

        public double Strength { get; }
        public MowPattern Pattern { get; }
    }

    /// <summary>
    /// #808: what the lawn shader needs to draw one lot's stripes, all on the world axes: the
    /// lot's lawn rectangle (centre and half sizes), the unit direction across the stripes, the
    /// stripe width and the strength. Core turns the pattern into that direction, so the shader
    /// has no notion of patterns. <see cref="Multiplier"/> is the shader's colour rule
    /// (dh_mow_stripes.multiplier), mirrored here so it can be tested.
    /// </summary>
    public readonly struct LawnStripeLot
    {
        private const double DiagonalDegrees = 45.0;
        private const double RightAngleDegrees = 90.0;
        private const double DegreesToRadians = Math.PI / 180.0;
        private static readonly (double R, double G, double B) Unchanged = (1.0, 1.0, 1.0);

        private LawnStripeLot(double centreX, double centreZ, double halfX, double halfZ, double normalX, double normalZ,
            double strength)
        {
            CentreX = centreX;
            CentreZ = centreZ;
            HalfX = halfX;
            HalfZ = halfZ;
            NormalX = normalX;
            NormalZ = normalZ;
            Strength = strength;
        }

        public double CentreX { get; }
        public double CentreZ { get; }
        public double HalfX { get; }
        public double HalfZ { get; }

        /// <summary>The unit direction across the stripes: the one a stripe's width is measured in.</summary>
        public double NormalX { get; }
        public double NormalZ { get; }

        public double Width => LawnNumbers.StripeWidth;
        public double Strength { get; }

        /// <summary>The stripes of a lot whose lawn rectangle is <paramref name="lawn"/> and whose
        /// house faces the street along <paramref name="facing"/> (a cardinal unit direction).</summary>
        public static LawnStripeLot For(LotRect lawn, GridPoint facing, LotMowStripes stripes)
        {
            // Seen from the street: forward runs to the back of the lot, right is the viewer's right.
            var forwardX = -(double)facing.X;
            var forwardZ = -(double)facing.Z;
            var rightX = forwardZ;
            var rightZ = -forwardX;
            var angle = PatternDegrees(stripes.Pattern) * DegreesToRadians;
            var cos = Math.Cos(angle);
            var sin = Math.Sin(angle);
            return new LawnStripeLot(lawn.Center.X, lawn.Center.Z, lawn.Width / 2.0, lawn.Depth / 2.0,
                rightX * cos + forwardX * sin, rightZ * cos + forwardZ * sin, stripes.Strength);
        }

        /// <summary>The pattern's angle from the lot's across direction to the stripe normal,
        /// toward the back of the lot (dh_mow_stripes.PATTERNS).</summary>
        public static double PatternDegrees(MowPattern pattern)
        {
            switch (pattern)
            {
                case MowPattern.FrontToBack: return 0.0;
                case MowPattern.SideToSide: return RightAngleDegrees;
                case MowPattern.DiagonalLeft: return DiagonalDegrees;
                case MowPattern.DiagonalRight: return -DiagonalDegrees;
                default: throw new ArgumentOutOfRangeException(nameof(pattern), pattern, null);
            }
        }

        /// <summary>The (r, g, b) colour multiplier the stripes put on the lawn at world
        /// (<paramref name="x"/>, <paramref name="z"/>): exactly 1 at strength 0 and outside the
        /// lot's lawn, so an unmowed lot, the paving, the verge and the neighbours never change.</summary>
        public (double R, double G, double B) Multiplier(double x, double z)
        {
            if (Strength <= 0.0)
            {
                return Unchanged;
            }

            var dx = x - CentreX;
            var dz = z - CentreZ;
            var mask = Smooth01((HalfX - Math.Abs(dx)) / LawnNumbers.StripeEdgeFade)
                * Smooth01((HalfZ - Math.Abs(dz)) / LawnNumbers.StripeEdgeFade);
            if (mask <= 0.0)
            {
                return Unchanged;
            }

            var across = dx * NormalX + dz * NormalZ;
            var wave = Math.Max(-1.0, Math.Min(1.0,
                LawnNumbers.StripeEdgeSharpness * Math.Sin(Math.PI * across / Width)));
            var k = wave * mask * Strength;
            return (1.0 + LawnNumbers.StripeAmplitudeR * k, 1.0 + LawnNumbers.StripeAmplitudeG * k,
                1.0 + LawnNumbers.StripeAmplitudeB * k);
        }

        private static double Smooth01(double t)
        {
            t = Math.Max(0.0, Math.Min(1.0, t));
            return t * t * (3.0 - 2.0 * t);
        }
    }

    /// <summary>
    /// #808: the stripe settings of every lot on a tile, for that tile's lawn. A lot's lawn
    /// rectangle is its quadrant with each road-side edge pulled in to the sidewalk's outer edge
    /// (<see cref="LotBounds.ClearRoadCorridors"/>), so stripes stop at the sidewalk and at the
    /// lot line to a neighbour.
    /// </summary>
    public static class LawnStripes
    {
        /// <summary>A tile has at most one lot per quadrant.</summary>
        public const int MaxLotsPerTile = 4;

        /// <summary>The lots on tile <paramref name="coordinate"/>: the starting lots on the
        /// starting intersection, the catalog lots on any other placed tile.</summary>
        public static IReadOnlyList<HouseLot> LotsOn(GameState state, TileCoordinate coordinate)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            return NeighborhoodLayout.HouseLots
                .Where(lot => LotBounds.NearestTileCoordinate(lot.Position).Equals(coordinate))
                .Concat(state.LotsForUnlockedTile(coordinate))
                .ToList();
        }

        public static IReadOnlyList<LawnStripeLot> ForTile(GameState state, TileCoordinate coordinate)
        {
            var lots = LotsOn(state, coordinate);
            if (lots.Count == 0)
            {
                return Array.Empty<LawnStripeLot>();
            }

            var roads = LotBounds.RoadsFor(coordinate, state.Map.GetTileAt(coordinate));
            return lots.Select(lot => LawnStripeLot.For(
                    LotBounds.ClearRoadCorridors(LotBounds.QuadrantBounds(lot), roads),
                    HousePlacement.PredeterminedFrontFacing(lot, state.WalkNetwork),
                    state.MowStripesFor(lot.HouseId)))
                .ToList();
        }
    }
}
