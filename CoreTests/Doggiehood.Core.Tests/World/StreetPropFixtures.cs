using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#812 test support: the lots of one road tile, every house built, each lot facing
    /// one of the roads it borders, for <see cref="StreetPropLayout.ForTile"/>.</summary>
    public static class StreetPropFixtures
    {
        public static readonly TileCoordinate At = new TileCoordinate(3, -2);

        public static IEnumerable<TileType> RoadTypes() =>
            TileCatalog.Types.Where(t => TileCatalog.Get(t).RoadEdges.Count > 0).OrderBy(t => t.ToString());

        public static IEnumerable<TileType> IntersectionTypes() =>
            RoadTypes().Where(t => TileCatalog.Get(t).RoadEdges.Count >= 3);

        public static (int X, int Z) Signs(Quadrant quadrant)
        {
            switch (quadrant)
            {
                case Quadrant.NorthEast: return (1, 1);
                case Quadrant.NorthWest: return (-1, 1);
                case Quadrant.SouthEast: return (1, -1);
                default: return (-1, -1);
            }
        }

        /// <summary>The street-ward facings a lot in <paramref name="quadrant"/> could have: toward
        /// the north–south road when the tile has that arm beside it, toward the east–west road
        /// likewise.</summary>
        public static IReadOnlyList<GridPoint> FacingsFor(TileType type, Quadrant quadrant)
        {
            var edges = TileCatalog.Get(type).RoadEdges;
            var (sx, sz) = Signs(quadrant);
            var facings = new List<GridPoint>();
            if (edges.Contains(sz > 0 ? TileEdge.North : TileEdge.South)) facings.Add(new GridPoint(-sx, 0f));
            if (edges.Contains(sx > 0 ? TileEdge.East : TileEdge.West)) facings.Add(new GridPoint(0f, -sz));
            return facings;
        }

        public static IReadOnlyList<HouseLot> LotsOf(TileType type, TileCoordinate at)
        {
            var centre = TileGeometry.CenterOf(at);
            return TileLotCatalog.LotsFor(type)
                .Select(pair => new HouseLot(FrontierHouseId.For(at, pair.Key), pair.Key,
                    new GridPoint(centre.X + pair.Value.X, centre.Z + pair.Value.Z)))
                .ToList();
        }

        public static HouseSite SiteOf(HouseLot lot, TileType type, int baseId, bool mirrored, GridPoint facing) =>
            HouseSite.Resolve(lot, baseId, mirrored, HouseSite.KindFor(lot, type), LotBounds.RoadsFor(lot, type), facing,
                type);

        /// <summary>The tile's lots, built, each facing its first (or last) possible road.</summary>
        public static List<StreetPropLot> Lots(TileType type, TileCoordinate at, int baseId, bool mirrored,
            bool lastFacing = false, bool built = true)
        {
            return LotsOf(type, at).Select(lot =>
            {
                var facings = FacingsFor(type, lot.Quadrant);
                var facing = lastFacing ? facings[facings.Count - 1] : facings[0];
                return new StreetPropLot(SiteOf(lot, type, baseId, mirrored, facing), built);
            }).ToList();
        }

        public static IReadOnlyList<StreetProp> Props(TileType type, TileCoordinate at, int baseId, bool mirrored,
            bool lastFacing = false, bool built = true) =>
            StreetPropLayout.ForTile(type, at, Lots(type, at, baseId, mirrored, lastFacing, built), _ => null);

        /// <summary>Every configuration the invariant sweeps use: each road tile type, both facings
        /// of a corner lot, both mirror states and a spread of bases.</summary>
        public static IEnumerable<(TileType Type, int BaseId, bool Mirrored, bool LastFacing)> Configurations()
        {
            foreach (var type in RoadTypes())
            foreach (var baseId in Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count))
            foreach (var mirrored in new[] { false, true })
            foreach (var lastFacing in new[] { false, true })
            {
                yield return (type, baseId, mirrored, lastFacing);
            }
        }

        public static PavingPoint Local(PavingPoint world, TileCoordinate at)
        {
            var centre = TileGeometry.CenterOf(at);
            return new PavingPoint(world.X - centre.X, world.Z - centre.Z);
        }

        public static PavingPoint Dir(TileEdge edge)
        {
            switch (edge)
            {
                case TileEdge.North: return new PavingPoint(0, 1);
                case TileEdge.South: return new PavingPoint(0, -1);
                case TileEdge.East: return new PavingPoint(1, 0);
                default: return new PavingPoint(-1, 0);
            }
        }

        public static string Describe(TileType type, int baseId, bool mirrored, bool lastFacing) =>
            $"{type}, base {baseId}, mirrored {mirrored}, {(lastFacing ? "last" : "first")} facing";

        public static double Distance(PavingPoint a, PavingPoint b) => PavingPoint.Distance(a, b);

        public static bool Near(PavingPoint a, PavingPoint b, double tolerance) => Distance(a, b) <= tolerance;

        public static double Abs(double v) => Math.Abs(v);
    }
}
