using System;
using System.Collections.Generic;
using System.Linq;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// #812: where every street prop on a road tile stands
    /// (docs/specs/world/world-art.md#street-props), as a pure function of the tile, its lots and
    /// the tiles around it. Nothing is saved: the props are rebuilt from the map and the houses
    /// on every launch.
    /// </summary>
    public static class StreetPropLayout
    {
        private const int IntersectionMinEdges = 3;
        private const int SeedColMultiplier = 73856093;
        private const int SeedRowMultiplier = 19349663;

        /// <summary>The four corners, clockwise from north-east.</summary>
        private static readonly Quadrant[] Clockwise =
        {
            Quadrant.NorthEast, Quadrant.SouthEast, Quadrant.SouthWest, Quadrant.NorthWest,
        };

        /// <summary>An intersection's real corners (both roads beside it), clockwise from
        /// north-east: four on a four-way, the two stem-side corners on a tee, none elsewhere.</summary>
        public static IReadOnlyList<Quadrant> IntersectionCorners(TileType type)
        {
            var edges = TileCatalog.Get(type).RoadEdges;
            if (edges.Count < IntersectionMinEdges) return Array.Empty<Quadrant>();
            return Clockwise.Where(q => edges.Contains(NorthSouthEdge(q)) && edges.Contains(EastWestEdge(q))).ToList();
        }

        /// <summary>The corner whose side strip holds the intersection's newspaper box: the first
        /// corner clockwise from north-east; none off an intersection.</summary>
        public static Quadrant? NewspaperBoxCorner(TileType type)
        {
            var corners = IntersectionCorners(type);
            return corners.Count == 0 ? (Quadrant?)null : corners[0];
        }

        /// <summary>The corner whose lawn holds the intersection's bench: picked from the tile's
        /// seed among the corners the newspaper box does not take; none off an intersection.</summary>
        public static Quadrant? BenchCorner(TileType type, TileCoordinate coordinate)
        {
            var box = NewspaperBoxCorner(type);
            if (box == null) return null;
            var choices = IntersectionCorners(type).Where(q => q != box.Value).ToList();
            return choices[new Random(BenchSeed(coordinate)).Next(choices.Count)];
        }

        /// <summary>The seed of a tile's bench pick.</summary>
        public static int BenchSeed(TileCoordinate coordinate) =>
            unchecked(coordinate.Col * SeedColMultiplier ^ coordinate.Row * SeedRowMultiplier ^ StreetPropNumbers.BenchSalt);

        /// <summary>
        /// The props the tile of <paramref name="type"/> at <paramref name="coordinate"/> owns, in
        /// the world. <paramref name="lots"/> are the tile's lots; <paramref name="tileAt"/> names
        /// the type of a neighbouring tile (null when there is none).
        /// </summary>
        public static IReadOnlyList<StreetProp> ForTile(TileType type, TileCoordinate coordinate,
            IReadOnlyList<StreetPropLot> lots, Func<TileCoordinate, TileType?> tileAt)
        {
            if (lots == null) throw new ArgumentNullException(nameof(lots));
            if (tileAt == null) throw new ArgumentNullException(nameof(tileAt));
            var centreGrid = TileGeometry.CenterOf(coordinate);
            var centre = new PavingPoint(centreGrid.X, centreGrid.Z);
            var props = new List<StreetProp>();

            void Add(StreetPropKind kind, PavingPoint local, PavingPoint front) =>
                props.Add(new StreetProp(kind, coordinate, centre + local, front));

            // Stop signs: one per stopping approach, in the strip on the right of the traffic coming in.
            foreach (var edge in IntersectionStops.StoppingApproaches(type))
            {
                var d = Direction(edge);
                var right = new PavingPoint(-d.Z, d.X);
                Add(StreetPropKind.StopSign, d * StreetPropNumbers.StopSignStation + right * StreetPropNumbers.GrassCentre, d);
            }

            // The corner props, each on its corner's side strip.
            var box = NewspaperBoxCorner(type);
            var bench = BenchCorner(type, coordinate);
            foreach (var corner in IntersectionCorners(type))
            {
                var lot = lots.FirstOrDefault(l => l.Site.Lot.Quadrant == corner);
                var (along, side) = SideStrip(corner, lot, coordinate);
                var road = side * -1.0;
                Add(StreetPropKind.LampPost, along * StreetPropNumbers.CornerLampStation + side * StreetPropNumbers.GrassCentre,
                    road);
                if (corner == box)
                {
                    Add(StreetPropKind.NewspaperBox,
                        along * StreetPropNumbers.NewspaperBoxStation + side * StreetPropNumbers.GrassCentre, road);
                }

                if (corner == bench)
                {
                    Add(StreetPropKind.Bench, along * StreetPropNumbers.BenchStation + side * BenchAcross, road);
                }
            }

            return props;
        }

        /// <summary>The bench's centre, across its side street: its front
        /// <see cref="StreetPropNumbers.BenchSetback"/> behind the sidewalk's outer edge.</summary>
        public static readonly double BenchAcross = StreetPropNumbers.LandingEnd + StreetPropNumbers.BenchSetback
            + StreetPropModels.Depth(StreetPropKind.Bench) / 2.0;

        /// <summary>
        /// A corner's side strip, as the unit direction along its road and the unit direction
        /// from that road's centreline out to the strip: the strip along the road the corner lot's
        /// house does not face. A lot facing east or west looks at the north–south road, so its
        /// side street runs east–west. A corner with no lot takes the side its tile's seed picks.
        /// </summary>
        internal static (PavingPoint Along, PavingPoint Side) SideStrip(Quadrant corner, StreetPropLot lot,
            TileCoordinate coordinate)
        {
            var (sx, sz) = Signs(corner);
            var northSouth = new PavingPoint(0.0, sz);
            var eastWest = new PavingPoint(sx, 0.0);
            var facesNorthSouthRoad = lot != null
                ? lot.Site.Frame.Facing.X != 0f
                : new Random(BenchSeed(coordinate) + (int)corner).Next(2) == 0;
            return facesNorthSouthRoad ? (eastWest, northSouth) : (northSouth, eastWest);
        }

        internal static (int X, int Z) Signs(Quadrant quadrant)
        {
            switch (quadrant)
            {
                case Quadrant.NorthEast: return (1, 1);
                case Quadrant.NorthWest: return (-1, 1);
                case Quadrant.SouthEast: return (1, -1);
                case Quadrant.SouthWest: return (-1, -1);
                default: throw new ArgumentOutOfRangeException(nameof(quadrant), quadrant, null);
            }
        }

        internal static Quadrant QuadrantOf(int sx, int sz) =>
            sz > 0 ? (sx > 0 ? Quadrant.NorthEast : Quadrant.NorthWest) : (sx > 0 ? Quadrant.SouthEast : Quadrant.SouthWest);

        private static TileEdge NorthSouthEdge(Quadrant q) => Signs(q).Z > 0 ? TileEdge.North : TileEdge.South;

        private static TileEdge EastWestEdge(Quadrant q) => Signs(q).X > 0 ? TileEdge.East : TileEdge.West;

        internal static PavingPoint Direction(TileEdge edge)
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
