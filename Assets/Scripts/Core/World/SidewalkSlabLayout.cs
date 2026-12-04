using System;
using System.Collections.Generic;
using System.Linq;

namespace Doggiehood.Core.World
{
    /// <summary>#810: one stretch of a sidewalk run between two joints, as distances along the
    /// run. A box stretch is one slab (a bend's inner corner); any other is one run slab.</summary>
    public readonly struct SidewalkJointInterval
    {
        public double S0 { get; }
        public double S1 { get; }
        public bool IsBox { get; }

        public SidewalkJointInterval(double s0, double s1, bool isBox)
        {
            S0 = s0;
            S1 = s1;
            IsBox = isBox;
        }
    }

    /// <summary>#810: one run of a tile's sidewalk: its centreline in the world and its joints.</summary>
    public sealed class SidewalkRun
    {
        public SidewalkRun(PavingLine line, IReadOnlyList<SidewalkJointInterval> intervals)
        {
            Line = line;
            Intervals = intervals;
        }

        public PavingLine Line { get; }
        public double Length => Line.Length;
        public IReadOnlyList<SidewalkJointInterval> Intervals { get; }
    }

    /// <summary>
    /// #810: one road tile's sidewalk cut into the approved P1 concrete slabs, exactly as the
    /// paving set cuts it (art-source/blender/environment/paving/dh_paving_geom.py; the
    /// footprint is the road kit's, which matches <see cref="WorldDimensions"/>):
    /// <list type="bullet">
    /// <item>a tile edge is always a joint, so no slab straddles two tiles;</item>
    /// <item>each run is cut at fixed joints first (a box corner, a crosswalk landing, a bend's
    /// tangent points or inner corner, a cul-de-sac's kinks, and every frontage point a lot puts
    /// on it), then each stretch between two of them is split into round(length / 1.5) equal
    /// slabs; a stretch shorter than 0.75 m drops a soft joint (a straight tile's centre);</item>
    /// <item>a four-way or tee box corner is a 2 x 2 m slab, two 0.6 x 2 m landings and a
    /// 0.6 m square; a tee's closed-side landing is its own slab; a bend's inner corner is one
    /// slab.</item>
    /// </list>
    /// <b>Invariant — a walkway's edges and a driveway's edges and centre always fall on
    /// sidewalk joints, and a tile edge is always a joint</b> (docs/specs/world/world-art.md):
    /// each lot's frontage points are fixed joints of the run they lie on.
    /// </summary>
    public sealed class SidewalkSlabLayout
    {
        private const double StationDigits = 9;
        private const double SliverTolerance = 1e-9;
        private const double SpanTolerance = 1e-6;
        private const double OnLineTolerance = 1e-6;
        private const double DuplicateTolerance = 1e-9;
        private const int FourWayEdges = 4;
        private const int TeeEdges = 3;
        private const int TwoEdges = 2;
        private const double DegreesToRadians = Math.PI / 180.0;

        private static readonly double Half = WorldDimensions.TileSize / 2.0;
        private static readonly double RoadHalf = WorldDimensions.RoadWidth / 2.0;
        private static readonly double Band = WorldDimensions.SidewalkWidth;
        private static readonly double Offset = RoadHalf + WorldDimensions.GrassVergeWidth + Band / 2.0;
        private static readonly double BandIn = Offset - Band / 2.0;
        private static readonly double BandOut = Offset + Band / 2.0;
        private static readonly double VergeIn = RoadHalf + PavingNumbers.CurbBandWidth;
        private static readonly double CutReach = Band / 2.0 + PavingNumbers.CutReachPastBand;

        private SidewalkSlabLayout(TileType type, IReadOnlyList<SidewalkRun> runs, IReadOnlyList<PavingSlab> slabs)
        {
            Type = type;
            Runs = runs;
            Slabs = slabs;
        }

        public TileType Type { get; }
        public IReadOnlyList<SidewalkRun> Runs { get; }
        public IReadOnlyList<PavingSlab> Slabs { get; }

        /// <summary>The sidewalk of a <paramref name="type"/> tile at
        /// <paramref name="coordinate"/>, with a joint at every <paramref name="frontage"/> point
        /// (world) that lies on one of its runs.</summary>
        public static SidewalkSlabLayout For(TileType type, TileCoordinate coordinate, IEnumerable<PavingPoint> frontage)
        {
            var centre = TileGeometry.CenterOf(coordinate);
            return For(type, centre.X, centre.Z, frontage);
        }

        /// <summary>The sidewalk of a <paramref name="type"/> tile centred at
        /// (<paramref name="centreX"/>, <paramref name="centreZ"/>).</summary>
        public static SidewalkSlabLayout For(TileType type, double centreX, double centreZ, IEnumerable<PavingPoint> frontage)
        {
            if (frontage == null) throw new ArgumentNullException(nameof(frontage));
            var centre = new PavingPoint(centreX, centreZ);
            var local = frontage.Select(p => p - centre).ToList();
            var dirs = TileCatalog.Get(type).RoadEdges.Select(Direction).ToList();
            var runs = new List<(PavingLine Line, List<SidewalkJointInterval> Intervals)>();
            var boxes = new List<IReadOnlyList<PavingPoint>>();

            if (dirs.Count == FourWayEdges || dirs.Count == TeeEdges)
            {
                Crossing(dirs, local, runs, boxes);
            }
            else if (dirs.Count == TwoEdges && Math.Abs(dirs[0].X + dirs[1].X) + Math.Abs(dirs[0].Z + dirs[1].Z) < SpanTolerance)
            {
                Straight(dirs[0], local, runs);
            }
            else if (dirs.Count == TwoEdges)
            {
                Bend(dirs[0], dirs[1], local, runs);
            }
            else if (dirs.Count == 1)
            {
                CulDeSac(dirs[0], local, runs);
            }

            var slabs = new List<PavingSlab>();
            for (var i = 0; i < runs.Count; i++)
            {
                slabs.AddRange(RunSlabs(runs[i].Line, runs[i].Intervals, i, Band, centre));
            }

            foreach (var box in boxes)
            {
                slabs.Add(BoxSlab(box, centre));
            }

            var worldRuns = runs.Select(r => new SidewalkRun(r.Line.Translated(centre), r.Intervals)).ToList();
            return new SidewalkSlabLayout(type, worldRuns, slabs);
        }

        /// <summary>The slabs along <paramref name="line"/> (local), one per interval, each the band
        /// <paramref name="width"/> wide between the joints cut at its two stations.</summary>
        internal static IEnumerable<PavingSlab> RunSlabs(PavingLine line, IReadOnlyList<SidewalkJointInterval> intervals,
            int runIndex, double width, PavingPoint centre)
        {
            var left = PavingGeometry.BandEdge(line, width / 2.0, 1);
            var right = PavingGeometry.BandEdge(line, width / 2.0, -1);
            var reach = width / 2.0 + PavingNumbers.CutReachPastBand;
            var worldLine = line.Translated(centre);
            foreach (var iv in intervals)
            {
                var (l0, lp0) = Locate(line, left, iv.S0, reach);
                var (l1, lp1) = Locate(line, left, iv.S1, reach);
                var (r0, rp0) = Locate(line, right, iv.S0, reach);
                var (r1, rp1) = Locate(line, right, iv.S1, reach);
                var outline = PavingGeometry.Slice(left, l0, lp0, l1, lp1);
                var back = PavingGeometry.Slice(right, r0, rp0, r1, rp1);
                back.Reverse();
                outline.AddRange(back);
                var ring = Clean(outline);
                var centroid = PavingGeometry.Centroid(ring) + centre;
                var mode = iv.IsBox ? PavingSlabMode.Box : PavingSlabMode.Run;
                yield return new PavingSlab(ring.Select(p => p + centre).ToList(), mode, iv.IsBox ? -1 : runIndex,
                    worldLine, iv.S0, iv.S1, width, centroid);
            }
        }

        /// <summary>A box slab (local outline) in the world.</summary>
        internal static PavingSlab BoxSlab(IReadOnlyList<PavingPoint> outline, PavingPoint centre)
        {
            var centroid = PavingGeometry.Centroid(outline) + centre;
            return new PavingSlab(outline.Select(p => p + centre).ToList(), PavingSlabMode.Box, -1, null, 0.0, 0.0, 0.0,
                centroid);
        }

        /// <summary>Where the joint at station <paramref name="s"/> meets one band edge.</summary>
        private static (double Position, PavingPoint Point) Locate(PavingLine line, List<PavingPoint> edge, double s,
            double reach)
        {
            if (s <= DuplicateTolerance) return (0.0, edge[0]);
            if (s >= line.Length - DuplicateTolerance) return (edge.Count - 1, edge[edge.Count - 1]);
            var (q, t) = line.Frame(s);
            var n = t.Left;
            if (!PavingGeometry.TryLocate(edge, q - n * reach, q + n * reach, q, out var position, out var point))
            {
                throw new InvalidOperationException($"The joint at {s} m does not cross the sidewalk's edge.");
            }

            return (position, point);
        }

        private static List<PavingPoint> Clean(List<PavingPoint> ring)
        {
            var clean = new List<PavingPoint>();
            foreach (var p in ring)
            {
                if (clean.Count == 0 || PavingPoint.Distance(clean[clean.Count - 1], p) > DuplicateTolerance) clean.Add(p);
            }

            while (clean.Count > 1 && PavingPoint.Distance(clean[0], clean[clean.Count - 1]) <= DuplicateTolerance)
            {
                clean.RemoveAt(clean.Count - 1);
            }

            return clean;
        }

        private static void Straight(PavingPoint d, List<PavingPoint> frontage,
            List<(PavingLine, List<SidewalkJointInterval>)> runs)
        {
            foreach (var side in new[] { 1, -1 })
            {
                var lat = d.Left * side;
                var line = new PavingLine(new[] { d * -Half + lat * Offset, d * Half + lat * Offset });
                var stations = new List<double> { 0.0, Half, 2.0 * Half };
                stations.AddRange(FrontageStations(line, frontage));
                runs.Add((line, Intervals(stations, new[] { Half }, Array.Empty<(double, double)>())));
            }
        }

        private static void Crossing(List<PavingPoint> dirs, List<PavingPoint> frontage,
            List<(PavingLine, List<SidewalkJointInterval>)> runs, List<IReadOnlyList<PavingPoint>> boxes)
        {
            var corners = new List<(PavingPoint, PavingPoint)>();
            foreach (var d in dirs)
            {
                foreach (var side in new[] { 1, -1 })
                {
                    var lat = d.Left * side;
                    double start;
                    var fixedStations = new List<double>();
                    if (Has(dirs, lat))
                    {
                        start = BandOut;
                        fixedStations.Add(BandOut);
                        fixedStations.Add(Half);
                        if (!corners.Any(c => Same(c.Item1 + c.Item2, d + lat))) corners.Add((d, lat));
                    }
                    else
                    {
                        start = 0.0;
                        fixedStations.Add(0.0);
                        fixedStations.Add(Half);
                        fixedStations.Add(BandIn);
                        fixedStations.Add(BandOut);
                        // The crosswalk landing in the verge on a closed side is its own slab.
                        boxes.Add(Rect(d, lat, BandIn, BandOut, VergeIn, BandIn));
                    }

                    var line = new PavingLine(new[] { d * start + lat * Offset, d * Half + lat * Offset });
                    var stations = fixedStations.Select(s => s - start).ToList();
                    stations.AddRange(FrontageStations(line, frontage));
                    runs.Add((line, Intervals(stations, Array.Empty<double>(), Array.Empty<(double, double)>())));
                }
            }

            // Each box corner: the 2 x 2 m slab, the two crosswalk landings and the small square.
            foreach (var (u, v) in corners)
            {
                foreach (var (a0, a1) in new[] { (VergeIn, BandIn), (BandIn, BandOut) })
                {
                    foreach (var (b0, b1) in new[] { (VergeIn, BandIn), (BandIn, BandOut) })
                    {
                        boxes.Add(Rect(u, v, a0, a1, b0, b1));
                    }
                }
            }
        }

        private static void Bend(PavingPoint a, PavingPoint b, List<PavingPoint> frontage,
            List<(PavingLine, List<SidewalkJointInterval>)> runs)
        {
            var radius = (double)WorldDimensions.RoadBendCornerRadius;
            var corner = a * radius + b * radius;
            // The inner run first (its rounded corner is one slab), then the outer (tangent points).
            foreach (var side in new[] { 1, -1 })
            {
                var r = Math.Abs(radius - side * Offset);
                var pa = a * radius + b * (side * Offset);
                var pb = b * radius + a * (side * Offset);
                var path = new List<PavingPoint> { a * Half + b * (side * Offset) };
                path.AddRange(Arc(pa, pb, corner, r));
                path.Add(b * Half + a * (side * Offset));
                var line = new PavingLine(path);
                var length = line.Length;
                var k = side > 0 ? Half - BandOut : Half - radius;
                var stations = new List<double> { 0.0, k, length - k, length };
                stations.AddRange(FrontageStations(line, frontage));
                var spans = side > 0 ? new[] { (k, length - k) } : Array.Empty<(double, double)>();
                runs.Add((line, Intervals(stations, Array.Empty<double>(), spans)));
            }
        }

        private static void CulDeSac(PavingPoint d, List<PavingPoint> frontage,
            List<(PavingLine, List<SidewalkJointInterval>)> runs)
        {
            var bulb = (double)WorldDimensions.CulDeSacBulbRadius;
            var back = Math.Sqrt(bulb * bulb - Offset * Offset);
            var centre = d * back;
            var e1 = d.Left * Offset;
            var e2 = d.Left * -Offset;
            var path = new List<PavingPoint> { d * Half + e1 };
            path.AddRange(Arc(e1, e2, centre, bulb));
            path.Add(d * Half + e2);
            var line = new PavingLine(path);
            var length = line.Length;
            var stations = new List<double> { 0.0, Half, length - Half, length };
            stations.AddRange(FrontageStations(line, frontage));
            runs.Add((line, Intervals(stations, Array.Empty<double>(), Array.Empty<(double, double)>())));
        }

        /// <summary>The distances along <paramref name="line"/> of the frontage points on its band.</summary>
        internal static IEnumerable<double> FrontageStations(PavingLine line, IEnumerable<PavingPoint> frontage)
        {
            foreach (var p in frontage)
            {
                var s = line.Project(p);
                if (s > OnLineTolerance && s < line.Length - OnLineTolerance
                    && PavingPoint.Distance(p, line.Interpolate(s)) <= Band / 2.0 + OnLineTolerance)
                {
                    yield return s;
                }
            }
        }

        /// <summary>Fixed stations → joint intervals (dh_paving_geom._intervals): a stretch
        /// shorter than <see cref="PavingNumbers.MinRunSlab"/> drops a soft station at either
        /// end; each stretch is then split into equal slabs, except a box span.</summary>
        internal static List<SidewalkJointInterval> Intervals(IEnumerable<double> fixedStations, IEnumerable<double> soft,
            IReadOnlyList<(double S0, double S1)> boxSpans)
        {
            var st = fixedStations.Select(s => Math.Round(s, (int)StationDigits)).Distinct().OrderBy(s => s).ToList();
            var softSet = new HashSet<double>(soft.Select(s => Math.Round(s, (int)StationDigits)));
            var changed = true;
            while (changed)
            {
                changed = false;
                for (var i = 0; i + 1 < st.Count; i++)
                {
                    if (st[i + 1] - st[i] >= PavingNumbers.MinRunSlab - SliverTolerance) continue;
                    var drop = softSet.Contains(st[i]) ? i : softSet.Contains(st[i + 1]) ? i + 1 : -1;
                    if (drop < 0) continue;
                    st.RemoveAt(drop);
                    changed = true;
                    break;
                }
            }

            var result = new List<SidewalkJointInterval>();
            for (var i = 0; i + 1 < st.Count; i++)
            {
                var a = st[i];
                var b = st[i + 1];
                if (boxSpans.Any(span => Math.Abs(a - span.S0) < SpanTolerance && Math.Abs(b - span.S1) < SpanTolerance))
                {
                    result.Add(new SidewalkJointInterval(a, b, true));
                    continue;
                }

                var pts = Divide(a, b, PavingNumbers.JointSpacing);
                for (var k = 0; k + 1 < pts.Count; k++) result.Add(new SidewalkJointInterval(pts[k], pts[k + 1], false));
            }

            return result;
        }

        /// <summary>a..b split into round((b - a) / spacing) equal parts (at least one).</summary>
        internal static List<double> Divide(double a, double b, double spacing)
        {
            var n = Math.Max(1, (int)Math.Round((b - a) / spacing, MidpointRounding.ToEven));
            var pts = new List<double>();
            for (var i = 0; i <= n; i++) pts.Add(a + (b - a) * i / n);
            return pts;
        }

        /// <summary>Points on the circle (<paramref name="c"/>, <paramref name="r"/>) along the
        /// shorter way from <paramref name="p0"/> to <paramref name="p1"/>, every 3 degrees or
        /// less, welded to both ends (dh_road_geom._arc_between).</summary>
        internal static List<PavingPoint> Arc(PavingPoint p0, PavingPoint p1, PavingPoint c, double r)
        {
            var a0 = Math.Atan2(p0.Z - c.Z, p0.X - c.X);
            var a1 = Math.Atan2(p1.Z - c.Z, p1.X - c.X);
            var sweep = a1 - a0;
            while (sweep > Math.PI) sweep -= 2.0 * Math.PI;
            while (sweep < -Math.PI) sweep += 2.0 * Math.PI;
            a1 = a0 + sweep;
            var step = PavingNumbers.ArcStepDegrees * DegreesToRadians;
            var n = Math.Max(TwoEdges, (int)Math.Ceiling(Math.Abs(a1 - a0) / step));
            var pts = new List<PavingPoint>();
            for (var i = 0; i <= n; i++)
            {
                var angle = a0 + (a1 - a0) * i / n;
                pts.Add(new PavingPoint(c.X + r * Math.Cos(angle), c.Z + r * Math.Sin(angle)));
            }

            pts[0] = p0;
            pts[n] = p1;
            return pts;
        }

        /// <summary>The rectangle along <paramref name="d"/> from <paramref name="s0"/> to
        /// <paramref name="s1"/> and along <paramref name="lat"/> from <paramref name="l0"/> to
        /// <paramref name="l1"/>.</summary>
        private static IReadOnlyList<PavingPoint> Rect(PavingPoint d, PavingPoint lat, double s0, double s1, double l0,
            double l1) => new[]
        {
            d * s0 + lat * l0, d * s1 + lat * l0, d * s1 + lat * l1, d * s0 + lat * l1,
        };

        private static bool Has(IEnumerable<PavingPoint> dirs, PavingPoint v) => dirs.Any(d => Same(d, v));

        private static bool Same(PavingPoint a, PavingPoint b) =>
            Math.Abs(a.X - b.X) < SpanTolerance && Math.Abs(a.Z - b.Z) < SpanTolerance;

        private static PavingPoint Direction(TileEdge edge)
        {
            switch (edge)
            {
                case TileEdge.North: return new PavingPoint(0.0, 1.0);
                case TileEdge.South: return new PavingPoint(0.0, -1.0);
                case TileEdge.East: return new PavingPoint(1.0, 0.0);
                case TileEdge.West: return new PavingPoint(-1.0, 0.0);
                default: throw new ArgumentOutOfRangeException(nameof(edge), edge, null);
            }
        }
    }
}
