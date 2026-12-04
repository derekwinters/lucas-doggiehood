using System;

namespace Doggiehood.Core.World
{
    /// <summary>A point on a <see cref="RoundedRect"/>'s outline, with the outline's
    /// outward normal there and the direction anticlockwise along it (from +X toward +Z).</summary>
    public readonly struct OutlinePoint
    {
        public GridPoint Point { get; }
        public GridPoint Normal { get; }
        public GridPoint Tangent => new GridPoint(-Normal.Z, Normal.X);

        public OutlinePoint(GridPoint point, GridPoint normal)
        {
            Point = point;
            Normal = normal;
        }
    }

    /// <summary>
    /// #926: a rounded rectangle on the ground — a rectangular core (half-extents along
    /// <see cref="Axis"/> and across it) grown by <see cref="Radius"/> all round. A pool's
    /// water, its rim and a swimming dog's loop are all one of these: the round pool is the
    /// case whose core is a single point, a stadium the case whose core is a line.
    /// </summary>
    public readonly struct RoundedRect
    {
        private const float QuarterTurn = (float)(Math.PI / 2.0);
        private const float HalfTurn = (float)Math.PI;
        private const float ThreeQuarterTurn = (float)(3.0 * Math.PI / 2.0);
        private const float FullTurn = (float)(2.0 * Math.PI);
        private const int CornerCount = 4;

        /// <summary>Below this a length counts as zero.</summary>
        private const float Epsilon = 1e-6f;

        public GridPoint Centre { get; }

        /// <summary>The unit direction of the long (u) axis on the ground. The across (v)
        /// axis is it turned a quarter anticlockwise (from +X toward +Z).</summary>
        public GridPoint Axis { get; }

        public float CoreHalfLength { get; }
        public float CoreHalfWidth { get; }
        public float Radius { get; }

        public RoundedRect(GridPoint centre, GridPoint axis, float coreHalfLength, float coreHalfWidth, float radius)
        {
            if (coreHalfLength < 0f || coreHalfWidth < 0f || radius < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(radius), "A rounded rectangle's sizes are never negative.");
            }

            var length = (float)Math.Sqrt(axis.X * axis.X + axis.Z * axis.Z);
            if (length < Epsilon)
            {
                throw new ArgumentException("The axis has a direction.", nameof(axis));
            }

            Centre = centre;
            Axis = new GridPoint(axis.X / length, axis.Z / length);
            CoreHalfLength = coreHalfLength;
            CoreHalfWidth = coreHalfWidth;
            Radius = radius;
        }

        /// <summary>The outline pushed out by <paramref name="distance"/> all round.</summary>
        public RoundedRect Grown(float distance) =>
            new RoundedRect(Centre, Axis, CoreHalfLength, CoreHalfWidth, Radius + distance);

        /// <summary>The outline's length.</summary>
        public float Perimeter => CornerCount * (CoreHalfLength + CoreHalfWidth) + FullTurn * Radius;

        /// <summary>How far <paramref name="point"/> is outside the outline; negative inside.</summary>
        public float SignedDistance(GridPoint point)
        {
            var (u, v) = ToLocal(point);
            var qu = Math.Abs(u) - CoreHalfLength;
            var qv = Math.Abs(v) - CoreHalfWidth;
            var outside = (float)Math.Sqrt(Math.Max(qu, 0f) * Math.Max(qu, 0f) + Math.Max(qv, 0f) * Math.Max(qv, 0f));
            var inside = Math.Min(Math.Max(qu, qv), 0f);
            return outside + inside - Radius;
        }

        /// <summary>The outline point <paramref name="fraction"/> of the way round it, anticlockwise,
        /// from the middle of the side at the core's +u end. Whole turns wrap. When the outline has
        /// no length (a bare point) the fraction turns the normal round the point instead.</summary>
        public OutlinePoint PointAt(float fraction)
        {
            var f = fraction - (float)Math.Floor(fraction);
            var perimeter = Perimeter;
            if (perimeter < Epsilon)
            {
                return FromLocal(0f, 0f, FullTurn * f);
            }

            var s = f * perimeter;
            var a = CoreHalfLength;
            var b = CoreHalfWidth;
            var arc = QuarterTurn * Radius;

            // From the middle of the +u side, anticlockwise: the rest of that side, then each
            // corner arc and side in turn, ending with the first half of the +u side. A side
            // slides its core point along (du, dv) at a fixed normal; an arc turns its normal
            // round a fixed core corner.
            var pieces = new (float Length, float Cu, float Cv, float Du, float Dv, float Angle, bool IsArc)[]
            {
                (b, a, 0f, 0f, 1f, 0f, false),
                (arc, a, b, 0f, 0f, 0f, true),
                (2f * a, a, b, -1f, 0f, QuarterTurn, false),
                (arc, -a, b, 0f, 0f, QuarterTurn, true),
                (2f * b, -a, b, 0f, -1f, HalfTurn, false),
                (arc, -a, -b, 0f, 0f, HalfTurn, true),
                (2f * a, -a, -b, 1f, 0f, ThreeQuarterTurn, false),
                (arc, a, -b, 0f, 0f, ThreeQuarterTurn, true),
                (b, a, -b, 0f, 1f, 0f, false),
            };

            var last = pieces.Length - 1;
            for (var i = 0; i < pieces.Length; i++)
            {
                var piece = pieces[i];
                if (s <= piece.Length || i == last)
                {
                    var t = Math.Min(s, piece.Length);
                    return piece.IsArc
                        ? FromLocal(piece.Cu, piece.Cv, piece.Angle + (Radius > 0f ? t / Radius : 0f))
                        : FromLocal(piece.Cu + piece.Du * t, piece.Cv + piece.Dv * t, piece.Angle);
                }

                s -= piece.Length;
            }

            return FromLocal(a, 0f, 0f);
        }

        /// <summary>How far round the outline (as a fraction, see <see cref="PointAt"/>) the
        /// outline point nearest <paramref name="point"/> is.</summary>
        public float ParamOf(GridPoint point)
        {
            var (u, v) = ToLocal(point);
            var a = CoreHalfLength;
            var b = CoreHalfWidth;
            var cu = Math.Max(-a, Math.Min(a, u));
            var cv = Math.Max(-b, Math.Min(b, v));
            var du = u - cu;
            var dv = v - cv;
            float angle;
            if (Math.Abs(du) < Epsilon && Math.Abs(dv) < Epsilon)
            {
                // Inside the core: straight out across the nearest of its sides.
                var gaps = new[] { a - u, b - v, a + u, b + v };
                var side = Array.IndexOf(gaps, Min(gaps));
                angle = side * QuarterTurn;
                if (side % 2 == 0)
                {
                    cu = side == 0 ? a : -a;
                }
                else
                {
                    cv = side == 1 ? b : -b;
                }
            }
            else
            {
                angle = (float)Math.Atan2(dv, du);
            }

            var perimeter = Perimeter;
            if (perimeter < Epsilon)
            {
                return Wrap(angle / FullTurn);
            }

            return Wrap(ArcLengthTo(cu, cv, angle) / perimeter);
        }

        /// <summary>The arc length, from the middle of the +u side anticlockwise, to the outline
        /// point standing out from core point (<paramref name="cu"/>, <paramref name="cv"/>) in
        /// direction <paramref name="angle"/> (local).</summary>
        private float ArcLengthTo(float cu, float cv, float angle)
        {
            var a = CoreHalfLength;
            var b = CoreHalfWidth;
            var arc = QuarterTurn * Radius;
            var turn = angle < 0f ? angle + FullTurn : angle;
            var quadrant = Math.Min(CornerCount - 1, (int)(turn / QuarterTurn));
            var into = turn - quadrant * QuarterTurn;
            var onUSide = cu >= a - Epsilon || cu <= -a + Epsilon;
            var onVSide = cv >= b - Epsilon || cv <= -b + Epsilon;

            // Straight sides: the normal is along an axis, the core point anywhere on that side.
            if (Math.Abs(into) < Epsilon || !(onUSide && onVSide))
            {
                switch (Nearest(turn))
                {
                    case 0: return cv >= 0f ? cv : Perimeter + cv;
                    case 1: return b + arc + (a - cu);
                    case 2: return b + arc + 2f * a + arc + (b - cv);
                    default: return b + arc + 2f * a + arc + 2f * b + arc + (cu + a);
                }
            }

            // A corner arc, quadrant by quadrant from the +u,+v corner.
            var start = b + quadrant * arc + (quadrant >= 1 ? 2f * a : 0f) + (quadrant >= 2 ? 2f * b : 0f)
                + (quadrant >= 3 ? 2f * a : 0f);
            return start + into * Radius;
        }

        /// <summary>Which axis direction (0: +u, 1: +v, 2: −u, 3: −v) an angle is nearest.</summary>
        private static int Nearest(float turn) => (int)Math.Round(turn / QuarterTurn) % CornerCount;

        private static float Min(float[] values)
        {
            var min = values[0];
            foreach (var value in values)
            {
                min = Math.Min(min, value);
            }

            return min;
        }

        private static float Wrap(float fraction) => fraction - (float)Math.Floor(fraction);

        private (float U, float V) ToLocal(GridPoint point)
        {
            var dx = point.X - Centre.X;
            var dz = point.Z - Centre.Z;
            return (dx * Axis.X + dz * Axis.Z, -dx * Axis.Z + dz * Axis.X);
        }

        /// <summary>The outline point out from local core point (<paramref name="cu"/>,
        /// <paramref name="cv"/>) in local direction <paramref name="angle"/>.</summary>
        private OutlinePoint FromLocal(float cu, float cv, float angle)
        {
            var nu = (float)Math.Cos(angle);
            var nv = (float)Math.Sin(angle);
            var u = cu + nu * Radius;
            var v = cv + nv * Radius;
            var point = new GridPoint(Centre.X + u * Axis.X - v * Axis.Z, Centre.Z + u * Axis.Z + v * Axis.X);
            var normal = new GridPoint(nu * Axis.X - nv * Axis.Z, nu * Axis.Z + nv * Axis.X);
            return new OutlinePoint(point, normal);
        }
    }
}
