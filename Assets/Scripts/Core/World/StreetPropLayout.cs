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
        private const double SameSpot = 1e-6;
        private const double Tolerance = 1e-9;

        /// <summary>The tile edges, clockwise from north.</summary>
        private static readonly TileEdge[] Edges = { TileEdge.North, TileEdge.East, TileEdge.South, TileEdge.West };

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

            // Mailboxes: one per built house. Every lot's spot keeps the hydrant away, built or not.
            var mailboxSpots = lots.Select(l => (l.Built, Spot: MailboxOf(l.Site, coordinate))).ToList();
            props.AddRange(mailboxSpots.Where(m => m.Built).Select(m => m.Spot));

            // Lamps at property lines: this tile's own, and the ones its neighbours own on its edges.
            var surface = StreetSurface.For(type, coordinate, lots.Select(l => ApronOf(l.Site)));
            var lamps = PropertyLineLamps(type, coordinate, lots, tileAt, surface);
            props.AddRange(lamps.Where(l => l.Owned).Select(l => l.Lamp));

            var obstacles = props.Select(p => p.Footprint)
                .Concat(lamps.Where(l => !l.Owned).Select(l => l.Lamp.Footprint))
                .Concat(mailboxSpots.Where(m => !m.Built).Select(m => m.Spot.Footprint))
                .Concat(lots.Select(l => ApronOf(l.Site)))
                .Concat(surface.Landings)
                .ToList();
            var hydrant = Hydrant(type, coordinate, lots, surface, obstacles);
            if (hydrant.HasValue) props.Add(hydrant.Value);
            return props;
        }

        /// <summary>The mailbox <paramref name="site"/>'s house would have: in its faced road's
        /// grass strip, on the side of its walkway away from its driveway, centred
        /// <see cref="StreetPropNumbers.MailboxWalkwayGap"/> from the walkway's edge.</summary>
        internal static StreetProp MailboxOf(HouseSite site, TileCoordinate coordinate)
        {
            var walkway = LotPaving.For(site, false).WalkwayLot;
            var garageX = (double)site.Layout.Placement.PivotAcross + HousePieces.GarageCenterX(site.BaseId, site.Mirrored);
            var x = garageX > walkway.CenterX
                ? walkway.MinX - StreetPropNumbers.MailboxWalkwayGap
                : walkway.MaxX + StreetPropNumbers.MailboxWalkwayGap;
            var facing = new PavingPoint(site.Frame.Facing.X, site.Frame.Facing.Z);
            return new StreetProp(StreetPropKind.Mailbox, coordinate,
                LotPoint(site.Frame, x, StreetPropNumbers.GrassCentre), facing);
        }

        /// <summary>
        /// The lamps where property lines cross the tile's grass strips: each quarter boundary
        /// with a lot on at least one side, and each tile edge with a lot on at least one side
        /// (this tile's or its neighbour's). A tile owns the lamps on its north and east edges,
        /// whose neighbours come after it in row-major order; the others belong to its south and
        /// west neighbours. A lamp whose footprint would not be wholly on grass is left out.
        /// </summary>
        private static List<(StreetProp Lamp, bool Owned)> PropertyLineLamps(TileType type, TileCoordinate coordinate,
            IReadOnlyList<StreetPropLot> lots, Func<TileCoordinate, TileType?> tileAt, StreetSurface surface)
        {
            var grid = TileGeometry.CenterOf(coordinate);
            var centre = new PavingPoint(grid.X, grid.Z);
            var half = WorldDimensions.TileSize / 2.0;
            var mine = new HashSet<Quadrant>(lots.Select(l => l.Site.Lot.Quadrant));
            var found = new List<(StreetProp Lamp, bool Owned)>();

            void Consider(PavingPoint at, PavingPoint front, bool owned)
            {
                if (found.Any(f => PavingPoint.Distance(f.Lamp.Position, at) < SameSpot)) return;
                var lamp = new StreetProp(StreetPropKind.LampPost, coordinate, at, front);
                if (surface.IsOnGrass(lamp.GroundFootprint)) found.Add((lamp, owned));
            }

            foreach (var (points, side) in surface.VergeLines)
            {
                for (var i = 0; i + 1 < points.Count; i++)
                {
                    var front = (points[i + 1] - points[i]).Left * side;
                    front = front * (1.0 / front.Length);

                    // Quarter boundaries: the half-axes from the tile's centre to its edges.
                    foreach (var edge in Edges)
                    {
                        var e = Direction(edge);
                        if (!PavingGeometry.TryCross(points[i], points[i + 1], centre, centre + e * half, out var at, out _))
                        {
                            continue;
                        }

                        var a = QuadrantOf(Math.Sign(e.X + e.Left.X), Math.Sign(e.Z + e.Left.Z));
                        var b = QuadrantOf(Math.Sign(e.X - e.Left.X), Math.Sign(e.Z - e.Left.Z));
                        if (mine.Contains(a) || mine.Contains(b)) Consider(at, front, true);
                    }

                    // Tile edges: the strip's ends that lie on one.
                    foreach (var end in new[] { i == 0 ? points[0] : (PavingPoint?)null, i + 2 == points.Count ? points[i + 1] : (PavingPoint?)null })
                    {
                        if (end == null || !surface.OnTileEdge(end.Value)) continue;
                        var local = end.Value - centre;
                        var edge = Math.Abs(Math.Abs(local.X) - half) < SameSpot
                            ? (local.X > 0.0 ? TileEdge.East : TileEdge.West)
                            : (local.Z > 0.0 ? TileEdge.North : TileEdge.South);
                        var here = QuadrantOf(Math.Sign(local.X), Math.Sign(local.Z));
                        var e = Direction(edge);
                        var there = QuadrantOf(Math.Sign(local.X - 2.0 * e.X * half), Math.Sign(local.Z - 2.0 * e.Z * half));
                        var neighbour = tileAt(coordinate.Neighbor(edge));
                        var lotThere = neighbour.HasValue && TileLotCatalog.LotsFor(neighbour.Value).ContainsKey(there);
                        if (!mine.Contains(here) && !lotThere) continue;
                        Consider(end.Value, front, edge == TileEdge.North || edge == TileEdge.East);
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// The tile's fire hydrant: at the first corner clockwise from north-east whose strip has
        /// room, at the first spot along that strip from its corner end that keeps it
        /// <see cref="StreetPropNumbers.HydrantClearance"/> clear of the tile's edges and of every
        /// one of <paramref name="obstacles"/>; none when no corner has room.
        /// </summary>
        private static StreetProp? Hydrant(TileType type, TileCoordinate coordinate, IReadOnlyList<StreetPropLot> lots,
            StreetSurface surface, IReadOnlyList<IReadOnlyList<PavingPoint>> obstacles)
        {
            var grid = TileGeometry.CenterOf(coordinate);
            var centre = new PavingPoint(grid.X, grid.Z);
            var limit = WorldDimensions.TileSize / 2.0 - StreetPropNumbers.HydrantClearance;
            var width = StreetPropModels.Width(StreetPropKind.FireHydrant);
            foreach (var corner in Clockwise)
            {
                foreach (var (start, dir, length, front) in HydrantStrips(type, coordinate, corner, lots))
                {
                    var steps = (int)Math.Floor((length - width) / StreetPropNumbers.HydrantSearchStep);
                    for (var k = 0; k <= steps; k++)
                    {
                        var s = width / 2.0 + k * StreetPropNumbers.HydrantSearchStep;
                        var hydrant = new StreetProp(StreetPropKind.FireHydrant, coordinate, centre + start + dir * s, front);
                        var footprint = hydrant.Footprint;
                        if (footprint.Any(p => Math.Abs(p.X - centre.X) > limit + Tolerance
                                || Math.Abs(p.Z - centre.Z) > limit + Tolerance))
                        {
                            continue;
                        }

                        if (obstacles.Any(o => StreetProp.Distance(o, footprint) < StreetPropNumbers.HydrantClearance - Tolerance))
                        {
                            continue;
                        }

                        if (surface.IsOnGrass(footprint)) return hydrant;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// The straight grass strips (tile-local) a corner's hydrant may stand on, in search order,
        /// each from its corner end: an intersection corner's side strip from its landing; the
        /// strip in a quarter of a straight, a bend or a cul-de-sac from the tile edge. A bend's
        /// cupped quarter has two, searched from the edge that comes first clockwise from north.
        /// </summary>
        private static IEnumerable<(PavingPoint Start, PavingPoint Dir, double Length, PavingPoint Front)> HydrantStrips(
            TileType type, TileCoordinate coordinate, Quadrant corner, IReadOnlyList<StreetPropLot> lots)
        {
            var half = WorldDimensions.TileSize / 2.0;
            var grass = StreetPropNumbers.GrassCentre;
            var edges = Edges.Where(TileCatalog.Get(type).RoadEdges.Contains).ToList();
            var (sx, sz) = Signs(corner);
            var q = new PavingPoint(sx, sz);
            var dirs = edges.Select(Direction).ToList();

            if (dirs.Count >= IntersectionMinEdges)
            {
                if (!IntersectionCorners(type).Contains(corner)) yield break;
                var (along, side) = SideStrip(corner, lots.FirstOrDefault(l => l.Site.Lot.Quadrant == corner), coordinate);
                yield return (along * StreetPropNumbers.LandingEnd + side * grass, along,
                    half - StreetPropNumbers.LandingEnd, side * -1.0);
                yield break;
            }

            if (dirs.Count == 1)
            {
                var d = dirs[0];
                if (PavingPoint.Dot(q, d) <= 0.0) yield break;
                var w = Across(q, d);
                yield return (d * half + w * grass, d * -1.0, half - CulDeSacStripEnd, w * -1.0);
                yield break;
            }

            if (PavingPoint.Dot(dirs[0], dirs[1]) < 0.0)
            {
                // A straight: the strip beside the quarter runs from the edge to the centreline crossing.
                var d = PavingPoint.Dot(q, dirs[0]) > 0.0 ? dirs[0] : dirs[1];
                var w = Across(q, d);
                yield return (d * half + w * grass, d * -1.0, half, w * -1.0);
                yield break;
            }

            // A bend: the straight parts of its strips, up to where they curve round its corner.
            var bendStraight = half - WorldDimensions.RoadBendCornerRadius;
            var inA = PavingPoint.Dot(q, dirs[0]) > 0.0;
            var inB = PavingPoint.Dot(q, dirs[1]) > 0.0;
            if (inA && inB)
            {
                yield return (dirs[0] * half + dirs[1] * grass, dirs[0] * -1.0, bendStraight, dirs[1] * -1.0);
                yield return (dirs[1] * half + dirs[0] * grass, dirs[1] * -1.0, bendStraight, dirs[0] * -1.0);
            }
            else if (inA || inB)
            {
                var d = inA ? dirs[0] : dirs[1];
                var other = inA ? dirs[1] : dirs[0];
                yield return (d * half - other * grass, d * -1.0, bendStraight, other);
            }
        }

        /// <summary>The unit direction across road <paramref name="d"/> toward quarter
        /// <paramref name="q"/>.</summary>
        private static PavingPoint Across(PavingPoint q, PavingPoint d)
        {
            var left = d.Left;
            return PavingPoint.Dot(q, left) > 0.0 ? left : left * -1.0;
        }

        /// <summary>Where a cul-de-sac's straight grass strip meets its bulb, along its arm: the
        /// strip's centreline is the sidewalk's path moved road-ward, so the straight part ends
        /// where it meets the bulb's arc moved the same way.</summary>
        private static readonly double CulDeSacStripEnd = CulDeSacBulbCentre()
            - Math.Sqrt(Sq(WorldDimensions.CulDeSacBulbRadius - StreetPropNumbers.SidewalkToGrassCentre)
                        - Sq(StreetPropNumbers.GrassCentre));

        private static double CulDeSacBulbCentre() =>
            Math.Sqrt(Sq(WorldDimensions.CulDeSacBulbRadius) - Sq(StreetPropNumbers.SidewalkCentre));

        private static double Sq(double v) => v * v;

        /// <summary>Every street prop in <paramref name="state"/>: those of each placed road tile
        /// (the starting intersection and every unlocked tile), tile by tile in map order.</summary>
        public static IReadOnlyList<StreetProp> For(GameState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            return state.Map.Tiles.Keys.SelectMany(tile => ForTile(state, tile)).ToList();
        }

        /// <summary>The props the tile at <paramref name="coordinate"/> in <paramref name="state"/>
        /// owns: its lots as the game resolves them, built where a house stands, and its
        /// neighbours from the live map, then the target map.</summary>
        public static IReadOnlyList<StreetProp> ForTile(GameState state, TileCoordinate coordinate)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (!state.Map.HasTileAt(coordinate)) return Array.Empty<StreetProp>();
            var type = state.Map.GetTileAt(coordinate);
            if (TileCatalog.Get(type).RoadEdges.Count == 0) return Array.Empty<StreetProp>();
            var built = new HashSet<int>(state.Houses.Select(h => h.Id));
            var lots = NeighborhoodLayout.HouseLots
                .Where(l => LotBounds.NearestTileCoordinate(l.Position).Equals(coordinate))
                .Concat(state.LotsForUnlockedTile(coordinate))
                .Select(l => new StreetPropLot(HouseSite.For(l, state), built.Contains(l.HouseId)))
                .ToList();
            return ForTile(type, coordinate, lots, c => TypeAt(state, c));
        }

        private static TileType? TypeAt(GameState state, TileCoordinate coordinate)
        {
            if (state.Map.HasTileAt(coordinate)) return state.Map.GetTileAt(coordinate);
            if (state.TargetMap != null && state.TargetMap.HasTileAt(coordinate)) return state.TargetMap.GetTileAt(coordinate);
            return null;
        }

        /// <summary>The driveway apron <paramref name="site"/>'s lot has once its garage is built
        /// (world): where it crosses the verge, built or not.</summary>
        public static IReadOnlyList<PavingPoint> ApronOf(HouseSite site)
        {
            if (site == null) throw new ArgumentNullException(nameof(site));
            var apron = LotPaving.For(site, true).ApronLot.Value;
            return new[]
            {
                LotPoint(site.Frame, apron.MinX, apron.MinY), LotPoint(site.Frame, apron.MaxX, apron.MinY),
                LotPoint(site.Frame, apron.MaxX, apron.MaxY), LotPoint(site.Frame, apron.MinX, apron.MaxY),
            };
        }

        /// <summary>A lot-space point in the world, in double precision.</summary>
        private static PavingPoint LotPoint(LotFrame frame, double x, double y) => new PavingPoint(
            frame.Origin.X + frame.Right.X * x - frame.Facing.X * y,
            frame.Origin.Z + frame.Right.Z * x - frame.Facing.Z * y);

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
