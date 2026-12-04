using System;
using System.Collections.Generic;

namespace Doggiehood.Core.World
{
    /// <summary>#810: a ground point for the paving layout, in double precision so Core
    /// reproduces the paving set's slab centres to well under a centimetre (X east, Z north).</summary>
    public readonly struct PavingPoint
    {
        public double X { get; }
        public double Z { get; }

        public PavingPoint(double x, double z)
        {
            X = x;
            Z = z;
        }

        public static PavingPoint operator +(PavingPoint a, PavingPoint b) => new PavingPoint(a.X + b.X, a.Z + b.Z);
        public static PavingPoint operator -(PavingPoint a, PavingPoint b) => new PavingPoint(a.X - b.X, a.Z - b.Z);
        public static PavingPoint operator *(PavingPoint a, double s) => new PavingPoint(a.X * s, a.Z * s);

        public double Length => Math.Sqrt(X * X + Z * Z);

        /// <summary>This direction turned a quarter left (counter-clockwise seen from above).</summary>
        public PavingPoint Left => new PavingPoint(-Z, X);

        public static double Cross(PavingPoint a, PavingPoint b) => a.X * b.Z - a.Z * b.X;
        public static double Dot(PavingPoint a, PavingPoint b) => a.X * b.X + a.Z * b.Z;
        public static double Distance(PavingPoint a, PavingPoint b) => (a - b).Length;

        public override string ToString() => $"({X}, {Z})";
    }

    /// <summary>
    /// #810: a polyline measured by distance along it, as shapely measures a LineString: what a
    /// sidewalk run, a walkway axis or a joint station is placed on.
    /// </summary>
    public sealed class PavingLine
    {
        private const double MinChord = 1e-9;

        private readonly PavingPoint[] points;
        private readonly double[] at;

        public PavingLine(IReadOnlyList<PavingPoint> points)
        {
            if (points == null || points.Count < 2) throw new ArgumentException("A line needs two points.", nameof(points));
            this.points = new PavingPoint[points.Count];
            at = new double[points.Count];
            for (var i = 0; i < points.Count; i++)
            {
                this.points[i] = points[i];
                if (i > 0) at[i] = at[i - 1] + PavingPoint.Distance(points[i - 1], points[i]);
            }
        }

        public IReadOnlyList<PavingPoint> Points => points;
        public double Length => at[at.Length - 1];
        public PavingPoint Start => points[0];
        public PavingPoint End => points[points.Length - 1];

        /// <summary>The point <paramref name="s"/> metres along the line (clamped to its ends).</summary>
        public PavingPoint Interpolate(double s)
        {
            if (s <= 0.0) return points[0];
            for (var i = 1; i < points.Length; i++)
            {
                if (at[i] >= s)
                {
                    var seg = at[i] - at[i - 1];
                    var f = seg > 0.0 ? (s - at[i - 1]) / seg : 0.0;
                    return points[i - 1] + (points[i] - points[i - 1]) * f;
                }
            }

            return End;
        }

        /// <summary>The distance along the line of its nearest point to <paramref name="p"/>.</summary>
        public double Project(PavingPoint p)
        {
            var best = double.MaxValue;
            var bestS = 0.0;
            for (var i = 1; i < points.Length; i++)
            {
                var a = points[i - 1];
                var d = points[i] - a;
                var len2 = PavingPoint.Dot(d, d);
                var f = len2 > 0.0 ? Math.Max(0.0, Math.Min(1.0, PavingPoint.Dot(p - a, d) / len2)) : 0.0;
                var q = a + d * f;
                var dist = PavingPoint.Distance(p, q);
                if (dist < best)
                {
                    best = dist;
                    bestS = at[i - 1] + (at[i] - at[i - 1]) * f;
                }
            }

            return bestS;
        }

        /// <summary>The point at <paramref name="s"/> and the unit direction of the line there: the
        /// average of the unit chords <see cref="PavingNumbers.TangentChord"/> either side, so at a
        /// kink it is the bisector (dh_paving_geom._frame).</summary>
        public (PavingPoint Point, PavingPoint Direction) Frame(double s)
        {
            var q = Interpolate(s);
            var t = new PavingPoint(0.0, 0.0);
            var before = Interpolate(Math.Max(0.0, s - PavingNumbers.TangentChord));
            var after = Interpolate(Math.Min(Length, s + PavingNumbers.TangentChord));
            foreach (var (a, b) in new[] { (before, q), (q, after) })
            {
                var d = b - a;
                var m = d.Length;
                if (m > MinChord) t = t + d * (1.0 / m);
            }

            return (q, t * (1.0 / t.Length));
        }

        /// <summary>The same line moved by <paramref name="offset"/>.</summary>
        public PavingLine Translated(PavingPoint offset)
        {
            var moved = new PavingPoint[points.Length];
            for (var i = 0; i < points.Length; i++) moved[i] = points[i] + offset;
            return new PavingLine(moved);
        }
    }

    /// <summary>#810: plane geometry the paving layout needs: polygon area and centre, segment
    /// crossings, and a run's band edge as shapely's buffer draws it.</summary>
    public static class PavingGeometry
    {
        private const double ParallelTolerance = 1e-12;
        private const double ParameterTolerance = 1e-9;
        private const double FullTurn = 2.0 * Math.PI;
        private const double QuarterTurn = Math.PI / 2.0;

        /// <summary>A buffer join adds a fillet only when its two offset points are at least this
        /// share of the offset apart (GEOS OFFSET_SEGMENT_SEPARATION_FACTOR).</summary>
        private const double OffsetSeparationFactor = 1e-3;

        /// <summary>Signed area (positive counter-clockwise seen from above, X east and Z north).</summary>
        public static double SignedArea(IReadOnlyList<PavingPoint> ring)
        {
            var sum = 0.0;
            for (var i = 0; i < ring.Count; i++)
            {
                var a = ring[i];
                var b = ring[(i + 1) % ring.Count];
                sum += a.X * b.Z - b.X * a.Z;
            }

            return sum / 2.0;
        }

        /// <summary>The polygon's area centroid.</summary>
        public static PavingPoint Centroid(IReadOnlyList<PavingPoint> ring)
        {
            // Relative to the first vertex, as GEOS does, so far-off coordinates keep their precision.
            var o = ring[0];
            double sx = 0.0, sz = 0.0, area2 = 0.0;
            for (var i = 0; i < ring.Count; i++)
            {
                var a = ring[i] - o;
                var b = ring[(i + 1) % ring.Count] - o;
                var c = a.X * b.Z - b.X * a.Z;
                area2 += c;
                sx += (a.X + b.X) * c;
                sz += (a.Z + b.Z) * c;
            }

            return new PavingPoint(o.X + sx / (3.0 * area2), o.Z + sz / (3.0 * area2));
        }

        /// <summary>Where segments a0–a1 and b0–b1 cross, with the fraction along a; parallel
        /// segments never cross.</summary>
        public static bool TryCross(PavingPoint a0, PavingPoint a1, PavingPoint b0, PavingPoint b1,
            out PavingPoint at, out double alongA)
        {
            var r = a1 - a0;
            var s = b1 - b0;
            var den = PavingPoint.Cross(r, s);
            at = default;
            alongA = 0.0;
            if (Math.Abs(den) < ParallelTolerance) return false;
            var t = PavingPoint.Cross(b0 - a0, s) / den;
            var u = PavingPoint.Cross(b0 - a0, r) / den;
            if (t < -ParameterTolerance || t > 1.0 + ParameterTolerance || u < -ParameterTolerance
                || u > 1.0 + ParameterTolerance)
            {
                return false;
            }

            alongA = Math.Max(0.0, Math.Min(1.0, t));
            at = a0 + r * alongA;
            return true;
        }

        /// <summary>
        /// One side of the band <paramref name="halfWidth"/> either side of
        /// <paramref name="line"/>, as shapely's round-join buffer outlines it: each segment
        /// moved out, a fillet round the outside of each turn, the crossing on the inside, and
        /// any loop an inside turn makes cut away. <paramref name="side"/> is +1 for the line's
        /// left, -1 for its right.
        /// </summary>
        public static List<PavingPoint> BandEdge(PavingLine line, double halfWidth, int side)
        {
            var pts = line.Points;
            var n = pts.Count;
            var dirs = new PavingPoint[n - 1];
            var o0 = new PavingPoint[n - 1];
            var o1 = new PavingPoint[n - 1];
            for (var i = 0; i < n - 1; i++)
            {
                var d = pts[i + 1] - pts[i];
                dirs[i] = d * (1.0 / d.Length);
                var off = dirs[i].Left * (side * halfWidth);
                o0[i] = pts[i] + off;
                o1[i] = pts[i + 1] + off;
            }

            var raw = new List<PavingPoint> { o0[0] };
            var quantum = QuarterTurn / PavingNumbers.QuarterCircleSegments;
            for (var i = 1; i < n - 1; i++)
            {
                var cross = PavingPoint.Cross(dirs[i - 1], dirs[i]);
                if (Math.Abs(cross) < ParallelTolerance)
                {
                    raw.Add(o1[i - 1]);
                    continue;
                }

                var outside = side * cross < 0.0;
                if (outside)
                {
                    raw.Add(o1[i - 1]);
                    if (PavingPoint.Distance(o1[i - 1], o0[i]) >= halfWidth * OffsetSeparationFactor)
                    {
                        var turn = Math.Sign(cross);
                        var start = Math.Atan2(o1[i - 1].Z - pts[i].Z, o1[i - 1].X - pts[i].X);
                        var end = Math.Atan2(o0[i].Z - pts[i].Z, o0[i].X - pts[i].X);
                        if (turn < 0 && start <= end) start += FullTurn;
                        if (turn > 0 && start >= end) start -= FullTurn;
                        var total = Math.Abs(start - end);
                        var segs = (int)(total / quantum + 0.5);
                        for (var k = 1; k < segs; k++)
                        {
                            var angle = start + turn * k * (total / segs);
                            raw.Add(pts[i] + new PavingPoint(Math.Cos(angle), Math.Sin(angle)) * halfWidth);
                        }

                        raw.Add(o0[i]);
                    }
                }
                else if (TryCross(o0[i - 1], o1[i - 1], o0[i], o1[i], out var x, out _))
                {
                    raw.Add(x);
                }
                else
                {
                    raw.Add(o1[i - 1]);
                    raw.Add(pts[i]);
                    raw.Add(o0[i]);
                }
            }

            raw.Add(o1[n - 2]);
            return WithoutLoops(raw);
        }

        /// <summary>The polyline with every loop it makes by crossing itself cut away, outermost
        /// first: the boundary of the region the loops lie inside.</summary>
        public static List<PavingPoint> WithoutLoops(List<PavingPoint> pts)
        {
            var i = 0;
            while (i < pts.Count - 1)
            {
                var spliced = false;
                for (var j = pts.Count - 2; j > i + 1; j--)
                {
                    if (TryCross(pts[i], pts[i + 1], pts[j], pts[j + 1], out var x, out _))
                    {
                        var kept = new List<PavingPoint>();
                        for (var k = 0; k <= i; k++) kept.Add(pts[k]);
                        kept.Add(x);
                        for (var k = j + 1; k < pts.Count; k++) kept.Add(pts[k]);
                        pts = kept;
                        spliced = true;
                        break;
                    }
                }

                if (!spliced) i++;
            }

            return pts;
        }

        /// <summary>Where along <paramref name="edge"/> (vertex index plus fraction) the segment
        /// c0–c1 crosses it, taking the crossing nearest <paramref name="near"/>; false when it
        /// does not cross.</summary>
        public static bool TryLocate(IReadOnlyList<PavingPoint> edge, PavingPoint c0, PavingPoint c1, PavingPoint near,
            out double position, out PavingPoint point)
        {
            position = 0.0;
            point = default;
            var best = double.MaxValue;
            for (var i = 0; i < edge.Count - 1; i++)
            {
                if (!TryCross(edge[i], edge[i + 1], c0, c1, out var x, out var f)) continue;
                var d = PavingPoint.Distance(x, near);
                if (d < best - ParameterTolerance)
                {
                    best = d;
                    position = i + f;
                    point = x;
                }
            }

            return best < double.MaxValue;
        }

        /// <summary>The part of <paramref name="edge"/> from position <paramref name="from"/> to
        /// <paramref name="to"/> (vertex index plus fraction), both ends included.</summary>
        public static List<PavingPoint> Slice(IReadOnlyList<PavingPoint> edge, double from, PavingPoint fromPoint,
            double to, PavingPoint toPoint)
        {
            var part = new List<PavingPoint> { fromPoint };
            for (var k = (int)Math.Floor(from) + 1; k < to; k++) part.Add(edge[k]);
            part.Add(toPoint);
            return part;
        }
    }
}
