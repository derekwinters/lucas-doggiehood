using System;
using System.Collections.Generic;
using System.Linq;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// #812: what the ground is beside a road tile's roads (docs/specs/world/world-art.md#street-props):
    /// the 0.6 m grass strip between the curb and the sidewalk, and the pavement that crosses it
    /// (intersection landings and box corners, driveway aprons). Built from the tile's sidewalk
    /// runs, so curves, bulbs and corners follow the same lines the sidewalk does.
    /// </summary>
    public sealed class StreetSurface
    {
        private const double Tolerance = 1e-6;
        private const double SampleStep = 0.05;
        private const double EdgeExtension = 1.0;
        private const int IntersectionMinEdges = 3;

        private static readonly double Half = WorldDimensions.TileSize / 2.0;
        private static readonly double SidewalkHalf = WorldDimensions.SidewalkWidth / 2.0;
        private static readonly double GrassHalf = (StreetPropNumbers.GrassOuter - StreetPropNumbers.GrassInner) / 2.0;

        private readonly PavingPoint centre;
        private readonly List<PavingLine> sidewalks;
        private readonly List<(List<PavingPoint> Points, int Side)> verges;
        private readonly List<IReadOnlyList<PavingPoint>> landings;
        private readonly List<IReadOnlyList<PavingPoint>> aprons;

        private StreetSurface(PavingPoint centre, List<PavingLine> sidewalks, List<(List<PavingPoint>, int)> verges,
            List<IReadOnlyList<PavingPoint>> landings, List<IReadOnlyList<PavingPoint>> aprons)
        {
            this.centre = centre;
            this.sidewalks = sidewalks;
            this.verges = verges;
            this.landings = landings;
            this.aprons = aprons;
        }

        /// <summary>The grass strips' centrelines (world), each running the way its sidewalk run
        /// does, ending on the tile edge or at a landing, with the side (+1 left, -1 right) the
        /// road is on.</summary>
        public IReadOnlyList<(IReadOnlyList<PavingPoint> Points, int Side)> VergeLines =>
            verges.Select(v => ((IReadOnlyList<PavingPoint>)v.Points, v.Side)).ToList();

        /// <summary>The paved landings and box corners crossing the strips (world).</summary>
        public IReadOnlyList<IReadOnlyList<PavingPoint>> Landings => landings;

        /// <summary>The surface of a <paramref name="type"/> tile at <paramref name="coordinate"/>,
        /// with <paramref name="aprons"/> (world) crossing its strips.</summary>
        public static StreetSurface For(TileType type, TileCoordinate coordinate,
            IEnumerable<IReadOnlyList<PavingPoint>> aprons)
        {
            if (aprons == null) throw new ArgumentNullException(nameof(aprons));
            var grid = TileGeometry.CenterOf(coordinate);
            var centre = new PavingPoint(grid.X, grid.Z);
            var runs = SidewalkSlabLayout.For(type, centre.X, centre.Z, Array.Empty<PavingPoint>()).Runs;
            var sidewalks = runs.Select(r => r.Line).ToList();
            var verges = new List<(List<PavingPoint>, int)>();
            foreach (var line in sidewalks)
            {
                var (q, t) = line.Frame(line.Length / 2.0);
                var side = PavingPoint.Dot(t.Left, centre - q) > 0.0 ? 1 : -1;
                var verge = PavingGeometry.BandEdge(line, StreetPropNumbers.SidewalkToGrassCentre, side);
                verges.Add((verge, side));
            }

            return new StreetSurface(centre, sidewalks, verges, LandingsOf(type, centre),aprons.ToList());
        }

        /// <summary>Whether every point of <paramref name="footprint"/> (a convex ring, world) is
        /// on the grass strip: in the strip, off the sidewalk, and off every landing and apron.</summary>
        public bool IsOnGrass(IReadOnlyList<PavingPoint> footprint)
        {
            if (footprint == null) throw new ArgumentNullException(nameof(footprint));
            return Samples(footprint).All(IsGrass);
        }

        /// <summary>Whether <paramref name="p"/> (world) is on the grass strip.</summary>
        public bool IsGrass(PavingPoint p)
        {
            if (!verges.Any(v => DistanceToLine(p, Extended(v.Points)) <= GrassHalf + Tolerance)) return false;
            if (sidewalks.Any(s => DistanceToLine(p, s.Points) < SidewalkHalf - Tolerance)) return false;
            return !landings.Concat(aprons).Any(ring => Inside(p, ring));
        }

        /// <summary>The paved landings of an intersection tile: one box corner per real corner,
        /// paved from the road edge to the sidewalk's outer edge along both roads, and one landing
        /// in the verge per arm on each closed side.</summary>
        private static List<IReadOnlyList<PavingPoint>> LandingsOf(TileType type, PavingPoint centre)
        {
            var result = new List<IReadOnlyList<PavingPoint>>();
            var edges = TileCatalog.Get(type).RoadEdges;
            if (edges.Count < IntersectionMinEdges) return result;
            var dirs = edges.Select(StreetPropLayout.Direction).ToList();
            foreach (var d in dirs)
            {
                foreach (var lat in new[] { d.Left, d.Left * -1.0 })
                {
                    if (dirs.Any(o => PavingPoint.Distance(o, lat) < Tolerance))
                    {
                        result.Add(Rect(centre, d, lat, StreetPropNumbers.RoadHalf, StreetPropNumbers.LandingEnd,
                            StreetPropNumbers.RoadHalf, StreetPropNumbers.LandingEnd));
                    }
                    else
                    {
                        result.Add(Rect(centre, d, lat, StreetPropNumbers.GrassOuter, StreetPropNumbers.LandingEnd,
                            StreetPropNumbers.RoadHalf, StreetPropNumbers.GrassOuter));
                    }
                }
            }

            return result;
        }

        private static IReadOnlyList<PavingPoint> Rect(PavingPoint centre, PavingPoint u, PavingPoint v, double u0,
            double u1, double v0, double v1) => new[]
        {
            centre + u * u0 + v * v0, centre + u * u1 + v * v0, centre + u * u1 + v * v1, centre + u * u0 + v * v1,
        };

        /// <summary>A strip's centreline carried on past each end that lies on the tile edge, where
        /// the neighbouring tile's strip continues it straight.</summary>
        private List<PavingPoint> Extended(List<PavingPoint> line)
        {
            var points = new List<PavingPoint>(line);
            if (OnTileEdge(points[0])) points.Insert(0, Beyond(points[1], points[0]));
            if (OnTileEdge(points[points.Count - 1])) points.Add(Beyond(points[points.Count - 2], points[points.Count - 1]));
            return points;
        }

        private static PavingPoint Beyond(PavingPoint from, PavingPoint end)
        {
            var d = end - from;
            return end + d * (EdgeExtension / d.Length);
        }

        internal bool OnTileEdge(PavingPoint p) =>
            Math.Abs(Math.Abs(p.X - centre.X) - Half) < Tolerance || Math.Abs(Math.Abs(p.Z - centre.Z) - Half) < Tolerance;

        private static double DistanceToLine(PavingPoint p, IReadOnlyList<PavingPoint> line)
        {
            var best = double.MaxValue;
            for (var i = 0; i + 1 < line.Count; i++)
            {
                best = Math.Min(best, StreetProp.DistanceToSegment(p, line[i], line[i + 1]));
            }

            return best;
        }

        /// <summary>Whether <paramref name="p"/> lies strictly inside the convex ring.</summary>
        internal static bool Inside(PavingPoint p, IReadOnlyList<PavingPoint> ring)
        {
            var sign = 0;
            for (var i = 0; i < ring.Count; i++)
            {
                var cross = PavingPoint.Cross(ring[(i + 1) % ring.Count] - ring[i], p - ring[i]);
                if (Math.Abs(cross) <= Tolerance) return false;
                var s = Math.Sign(cross);
                if (sign == 0) sign = s;
                else if (s != sign) return false;
            }

            return true;
        }

        /// <summary>Points along the ring's edges, no further apart than the sample step.</summary>
        private static IEnumerable<PavingPoint> Samples(IReadOnlyList<PavingPoint> ring)
        {
            for (var i = 0; i < ring.Count; i++)
            {
                var a = ring[i];
                var b = ring[(i + 1) % ring.Count];
                var steps = Math.Max(1, (int)Math.Ceiling(PavingPoint.Distance(a, b) / SampleStep));
                for (var k = 0; k < steps; k++)
                {
                    yield return a + (b - a) * ((double)k / steps);
                }
            }
        }
    }
}
