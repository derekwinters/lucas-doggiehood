using System;
using System.Collections.Generic;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// #812: one placed street prop: its kind, the tile that owns it, where its model's origin
    /// stands on the ground (world X east, Z north) and the unit direction its front faces.
    /// Its footprint is its model's plan size centred on that spot.
    /// </summary>
    public readonly struct StreetProp
    {
        private const double RadiansToDegrees = 180.0 / Math.PI;
        private const double Half = 0.5;

        public StreetProp(StreetPropKind kind, TileCoordinate tile, PavingPoint position, PavingPoint front)
        {
            Kind = kind;
            Tile = tile;
            Position = position;
            Front = front * (1.0 / front.Length);
        }

        public StreetPropKind Kind { get; }
        public TileCoordinate Tile { get; }
        public PavingPoint Position { get; }

        /// <summary>The unit direction the model's front (model-local +Z) faces.</summary>
        public PavingPoint Front { get; }

        /// <summary>The world yaw (Unity: degrees clockwise from above, 0 facing +Z north) that
        /// turns the model's front to <see cref="Front"/>.</summary>
        public double YawDegrees => Math.Atan2(Front.X, Front.Z) * RadiansToDegrees;

        /// <summary>The model's plan footprint: its width across the front, its depth front to back.</summary>
        public IReadOnlyList<PavingPoint> Footprint =>
            Rectangle(Position, Front, StreetPropModels.Width(Kind), StreetPropModels.Depth(Kind));

        /// <summary>What stands on the ground: the whole footprint, except a stop sign, which
        /// stands on its post (its sign plate overhangs above head height).</summary>
        public IReadOnlyList<PavingPoint> GroundFootprint => Kind == StreetPropKind.StopSign
            ? Rectangle(Position, Front, StreetPropNumbers.SignPostWidth, StreetPropNumbers.SignPostWidth)
            : Footprint;

        /// <summary>The same prop moved by <paramref name="offset"/>.</summary>
        public StreetProp Translated(PavingPoint offset) => new StreetProp(Kind, Tile, Position + offset, Front);

        /// <summary>A rectangle <paramref name="width"/> across <paramref name="front"/> and
        /// <paramref name="depth"/> along it, centred on <paramref name="centre"/>.</summary>
        public static IReadOnlyList<PavingPoint> Rectangle(PavingPoint centre, PavingPoint front, double width, double depth)
        {
            var f = front * (1.0 / front.Length);
            var across = f.Left * (width * Half);
            var along = f * (depth * Half);
            return new[] { centre - across - along, centre + across - along, centre + across + along, centre - across + along };
        }

        /// <summary>The gap between two convex polygons; 0 when they touch or overlap.</summary>
        public static double Distance(IReadOnlyList<PavingPoint> a, IReadOnlyList<PavingPoint> b)
        {
            if (Overlaps(a, b) && Overlaps(b, a)) return 0.0;
            var best = double.MaxValue;
            foreach (var p in a) best = Math.Min(best, DistanceToRing(p, b));
            foreach (var p in b) best = Math.Min(best, DistanceToRing(p, a));
            return best;
        }

        /// <summary>The distance from <paramref name="p"/> to the closed ring's nearest edge.</summary>
        public static double DistanceToRing(PavingPoint p, IReadOnlyList<PavingPoint> ring)
        {
            var best = double.MaxValue;
            for (var i = 0; i < ring.Count; i++)
            {
                best = Math.Min(best, DistanceToSegment(p, ring[i], ring[(i + 1) % ring.Count]));
            }

            return best;
        }

        public static double DistanceToSegment(PavingPoint p, PavingPoint a, PavingPoint b)
        {
            var d = b - a;
            var len2 = PavingPoint.Dot(d, d);
            var f = len2 > 0.0 ? Math.Max(0.0, Math.Min(1.0, PavingPoint.Dot(p - a, d) / len2)) : 0.0;
            return PavingPoint.Distance(p, a + d * f);
        }

        /// <summary>Whether no edge of <paramref name="a"/> separates the two (one half of the
        /// separating-axis test for convex polygons).</summary>
        private static bool Overlaps(IReadOnlyList<PavingPoint> a, IReadOnlyList<PavingPoint> b)
        {
            for (var i = 0; i < a.Count; i++)
            {
                var edge = a[(i + 1) % a.Count] - a[i];
                var axis = edge.Left;
                double minA = double.MaxValue, maxA = double.MinValue, minB = double.MaxValue, maxB = double.MinValue;
                foreach (var p in a)
                {
                    var v = PavingPoint.Dot(p, axis);
                    minA = Math.Min(minA, v);
                    maxA = Math.Max(maxA, v);
                }

                foreach (var p in b)
                {
                    var v = PavingPoint.Dot(p, axis);
                    minB = Math.Min(minB, v);
                    maxB = Math.Max(maxB, v);
                }

                if (maxA < minB || maxB < minA) return false;
            }

            return true;
        }

        public override string ToString() => $"{Kind} at {Position} facing {Front}";
    }

    /// <summary>#812: one lot of a tile, as the street props see it: its house's site (facing,
    /// walkway, driveway) and whether its house is built (only a built house has a mailbox).</summary>
    public sealed class StreetPropLot
    {
        public StreetPropLot(HouseSite site, bool built)
        {
            Site = site ?? throw new ArgumentNullException(nameof(site));
            Built = built;
        }

        public HouseSite Site { get; }
        public bool Built { get; }
    }
}
