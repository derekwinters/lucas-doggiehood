using System;
using System.Collections.Generic;
using System.Linq;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// #810: one lot's front walkway and, once its house has a garage, its driveway, in the
    /// approved P1 concrete (docs/specs/world/world-art.md#sidewalks-front-walkways-and-driveways),
    /// and the joints they put on the sidewalk they meet (<see cref="Frontage"/>):
    /// <list type="bullet">
    /// <item>the walkway is as wide as the base's bottom front step, centred on the door, from
    /// the step (tucked under it) to the sidewalk's outer edge, in equal slabs of about 1.5 m. It
    /// is visual only: the walk edge dogs use is unchanged and runs down its middle;</item>
    /// <item>the driveway is 3.0 m wide (two 1.5 m slabs across), centred on the garage, from the
    /// garage apron to the sidewalk's outer edge, with an apron of the same width across the verge
    /// to the road edge. The sidewalk runs straight across it, and it adds no walk-network
    /// edge.</item>
    /// </list>
    /// Lot space as <see cref="LotLayout"/>: X across, Y the distance from the faced road's centre line.
    /// </summary>
    public sealed class LotPaving
    {
        private static readonly double RoadHalf = WorldDimensions.RoadWidth / 2.0;
        private static readonly double SidewalkInner = RoadHalf + WorldDimensions.GrassVergeWidth;
        private static readonly double SidewalkOuter = SidewalkInner + WorldDimensions.SidewalkWidth;
        private static readonly double SidewalkCentre = SidewalkInner + WorldDimensions.SidewalkWidth / 2.0;
        private static readonly double DrivewayHalf = LotLayout.DrivewayWidth / 2.0;

        private LotPaving(HouseRect walkwayLot, IReadOnlyList<PavingSlab> walkwaySlabs, HouseRect? drivewayLot,
            HouseRect? apronLot, IReadOnlyList<PavingSlab> drivewaySlabs, IReadOnlyList<PavingPoint> frontage)
        {
            WalkwayLot = walkwayLot;
            WalkwaySlabs = walkwaySlabs;
            DrivewayLot = drivewayLot;
            ApronLot = apronLot;
            DrivewaySlabs = drivewaySlabs;
            Frontage = frontage;
        }

        /// <summary>The walkway's rectangle in lot space.</summary>
        public HouseRect WalkwayLot { get; }

        public IReadOnlyList<PavingSlab> WalkwaySlabs { get; }

        /// <summary>The driveway from the sidewalk's outer edge to the garage apron, in lot space;
        /// none without a garage.</summary>
        public HouseRect? DrivewayLot { get; }

        /// <summary>The driveway's apron across the verge, from the road edge to the sidewalk's
        /// inner edge, in lot space; none without a garage.</summary>
        public HouseRect? ApronLot { get; }

        /// <summary>The driveway's and its apron's slabs; empty without a garage.</summary>
        public IReadOnlyList<PavingSlab> DrivewaySlabs { get; }

        /// <summary>The world points on the sidewalk's centreline where this lot puts a fixed
        /// joint: the walkway's two edges, then the driveway's two edges and its centre.</summary>
        public IReadOnlyList<PavingPoint> Frontage { get; }

        /// <summary>The paving of house <paramref name="houseId"/>'s lot in <paramref name="state"/>,
        /// with a driveway once its garage is installed.</summary>
        public static LotPaving For(GameState state, int houseId)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var house = state.Houses.FirstOrDefault(h => h.Id == houseId)
                ?? throw new ArgumentException($"No house {houseId}.", nameof(houseId));
            return For(HouseSite.For(state.GetHouseLot(houseId), state), HasGarage(house));
        }

        /// <summary>Whether <paramref name="house"/> has its garage installed (level 2 on).</summary>
        public static bool HasGarage(House house) =>
            house.Level >= HousePieces.LevelAddingPiece(HousePieceType.Garage);

        /// <summary>The paving of <paramref name="site"/>'s lot, with a driveway when
        /// <paramref name="hasGarage"/>.</summary>
        public static LotPaving For(HouseSite site, bool hasGarage)
        {
            if (site == null) throw new ArgumentNullException(nameof(site));
            var frame = site.Frame;
            var placement = site.Layout.Placement;
            var baseId = site.BaseId;
            var mirrored = site.Mirrored;

            var doorX = (double)placement.PivotAcross + HousePieces.FrontDoorX(baseId, mirrored);
            var halfStep = HousePieces.BottomStepWidth(baseId) / 2.0;
            var top = (double)placement.PivotDepth + HousePieces.BottomStepFrontY(baseId) + PavingNumbers.WalkwayTuck;
            var walkwayLot = Rect(doorX - halfStep, doorX + halfStep, SidewalkOuter, top);
            var axis = new PavingLine(new[] { World(frame, doorX, top), World(frame, doorX, SidewalkOuter) });
            var intervals = SidewalkSlabLayout.Divide(0.0, axis.Length, PavingNumbers.JointSpacing);
            var walkwaySlabs = SidewalkSlabLayout.RunSlabs(axis,
                intervals.Zip(intervals.Skip(1), (a, b) => new SidewalkJointInterval(a, b, false)).ToList(),
                0, 2.0 * halfStep, new PavingPoint(0.0, 0.0)).ToList();
            var frontage = new List<PavingPoint>
            {
                World(frame, doorX - halfStep, SidewalkCentre), World(frame, doorX + halfStep, SidewalkCentre),
            };

            if (!hasGarage)
            {
                return new LotPaving(walkwayLot, walkwaySlabs, null, null, Array.Empty<PavingSlab>(), frontage);
            }

            var garage = placement.ToLot(HousePieces.Get(baseId, HousePieceType.Garage, mirrored).Footprint);
            var garageX = (double)placement.PivotAcross + HousePieces.GarageCenterX(baseId, mirrored);
            var x0 = garageX - DrivewayHalf;
            var x1 = garageX + DrivewayHalf;
            var drive = Rect(x0, x1, SidewalkOuter, garage.MinY);
            var apron = Rect(x0, x1, RoadHalf, SidewalkInner);
            var drivewaySlabs = new List<PavingSlab>();
            foreach (var (y0, y1) in new[] { (SidewalkOuter, (double)garage.MinY), (RoadHalf, SidewalkInner) })
            {
                var xs = SidewalkSlabLayout.Divide(x0, x1, LotLayout.DrivewaySlabWidth);
                var ys = SidewalkSlabLayout.Divide(y0, y1, PavingNumbers.JointSpacing);
                for (var i = 0; i + 1 < xs.Count; i++)
                {
                    for (var k = 0; k + 1 < ys.Count; k++)
                    {
                        var outline = new[]
                        {
                            World(frame, xs[i], ys[k]), World(frame, xs[i + 1], ys[k]),
                            World(frame, xs[i + 1], ys[k + 1]), World(frame, xs[i], ys[k + 1]),
                        };
                        drivewaySlabs.Add(SidewalkSlabLayout.BoxSlab(outline, new PavingPoint(0.0, 0.0)));
                    }
                }
            }

            frontage.Add(World(frame, x0, SidewalkCentre));
            frontage.Add(World(frame, garageX, SidewalkCentre));
            frontage.Add(World(frame, x1, SidewalkCentre));
            return new LotPaving(walkwayLot, walkwaySlabs, drive, apron, drivewaySlabs, frontage);
        }

        private static HouseRect Rect(double minX, double maxX, double minY, double maxY) =>
            new HouseRect((float)minX, (float)maxX, (float)minY, (float)maxY);

        /// <summary>A lot-space point in the world, in double precision (<see cref="LotFrame.ToWorld(float, float)"/>).</summary>
        private static PavingPoint World(LotFrame frame, double x, double y) => new PavingPoint(
            frame.Origin.X + frame.Right.X * x - frame.Facing.X * y,
            frame.Origin.Z + frame.Right.Z * x - frame.Facing.Z * y);
    }

    /// <summary>
    /// #810: a placed road tile's sidewalk slabs in a game: its type's layout, with a fixed joint
    /// at every walkway and driveway edge (and driveway centre) of the built houses on it, so the
    /// joints line up (<see cref="SidewalkSlabLayout"/>).
    /// </summary>
    public static class TilePaving
    {
        private static readonly double Reach = WorldDimensions.TileSize / 2.0 + WorldDimensions.SidewalkWidth;

        /// <summary>The sidewalk of the tile at <paramref name="coordinate"/> in <paramref name="state"/>.</summary>
        public static SidewalkSlabLayout SidewalkFor(GameState state, TileCoordinate coordinate)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var centre = TileGeometry.CenterOf(coordinate);
            var frontage = state.Houses
                .SelectMany(h => LotPaving.For(state, h.Id).Frontage)
                .Where(p => Math.Abs(p.X - centre.X) <= Reach && Math.Abs(p.Z - centre.Z) <= Reach)
                .ToList();
            return SidewalkSlabLayout.For(state.Map.GetTileAt(coordinate), coordinate, frontage);
        }
    }
}
