using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #810: each lot's front walkway and driveway in the approved P1 concrete
    /// (docs/specs/world/world-art.md#sidewalks-front-walkways-and-driveways), and the joints
    /// they put on their sidewalk. <b>Invariant — a walkway's edges and a driveway's edges and
    /// centre always fall on sidewalk joints, and a tile edge is always a joint.</b>
    /// </summary>
    public class LotPavingTests
    {
        private const double Tolerance = 1e-3;
        private const double AreaTolerance = 1e-4;
        private const float ReportTolerance = 0.006f;
        private const double DrivewayWidth = 3.0;
        private const int DrivewaySlabsAcross = 2;

        private static readonly double RoadHalf = WorldDimensions.RoadWidth / 2.0;
        private static readonly double SidewalkInner = RoadHalf + WorldDimensions.GrassVergeWidth;
        private static readonly double SidewalkOuter = SidewalkInner + WorldDimensions.SidewalkWidth;
        private static readonly double SidewalkCentre = SidewalkInner + WorldDimensions.SidewalkWidth / 2.0;

        private static IEnumerable<HouseSite> Sites()
        {
            foreach (var baseId in Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count))
            foreach (var lot in NeighborhoodLayout.HouseLots)
            foreach (var (kind, mirrored) in new[] { (LotKind.Starter, false), (LotKind.Zone, false), (LotKind.Zone, true) })
            {
                yield return HouseSite.Resolve(lot, baseId, mirrored, kind, NeighborhoodLayout.Roads,
                    HousePlacement.FrontFacing(lot));
            }
        }

        private static string Describe(HouseSite site) =>
            $"house {site.Lot.HouseId}, base {site.BaseId}, mirrored {site.Mirrored}, {site.Layout.Kind}";

        private static double GarageCentreX(HouseSite site)
        {
            var side = HousePieces.AttachPoint(site.BaseId, HouseAttachKind.Side);
            var x = side.X + HousePieces.GarageWidth / 2f;
            return site.Layout.Placement.PivotAcross + (site.Mirrored ? -x : x);
        }

        [Test]
        public void TheWalkway_IsTheBottomStepWide_CentredOnTheDoor_FromTheStepToTheSidewalksOuterEdge()
        {
            foreach (var site in Sites())
            {
                var paving = LotPaving.For(site, false);
                var placement = site.Layout.Placement;
                var walk = paving.WalkwayLot;
                var at = Describe(site);
                Assert.That(walk.Width, Is.EqualTo(HousePieces.BottomStepWidth(site.BaseId)).Within(Tolerance), at);
                Assert.That(walk.CenterX,
                    Is.EqualTo(placement.PivotAcross + HousePieces.FrontDoorX(site.BaseId, site.Mirrored)).Within(Tolerance), at);
                Assert.That(walk.MinY, Is.EqualTo(SidewalkOuter).Within(Tolerance), at);
                Assert.That(walk.MaxY,
                    Is.EqualTo(placement.PivotDepth + HousePieces.BottomStepFrontY(site.BaseId) + PavingNumbers.WalkwayTuck)
                        .Within(Tolerance), at);

                Assert.That(paving.WalkwaySlabs, Is.Not.Empty, at);
                Assert.That(paving.WalkwaySlabs.Sum(s => s.Area), Is.EqualTo(walk.Width * walk.Height).Within(AreaTolerance), at);
                var world = site.Frame.ToWorld(walk);
                foreach (var p in paving.WalkwaySlabs.SelectMany(s => s.Outline))
                {
                    Assert.That(p.X, Is.InRange(world.MinX - Tolerance, world.MaxX + Tolerance), at);
                    Assert.That(p.Z, Is.InRange(world.MinZ - Tolerance, world.MaxZ + Tolerance), at);
                }
            }
        }

        [Test]
        public void TheWalkwaysSlabs_AreAboutTheJointSpacingLong_CompressedToFit()
        {
            foreach (var site in Sites())
            {
                var paving = LotPaving.For(site, false);
                var length = paving.WalkwayLot.Height;
                var count = Math.Max(1, (int)Math.Round(length / PavingNumbers.JointSpacing, MidpointRounding.ToEven));
                Assert.That(paving.WalkwaySlabs.Count, Is.EqualTo(count), Describe(site));
                foreach (var slab in paving.WalkwaySlabs)
                {
                    Assert.That(slab.Area, Is.EqualTo(paving.WalkwayLot.Width * length / count).Within(AreaTolerance), Describe(site));
                }
            }
        }

        [Test]
        public void CoresWalkPath_IsUnchanged_AndRunsDownTheMiddleOfTheWalkway()
        {
            var state = GameState.CreateNew();
            foreach (var house in state.Houses)
            {
                var site = HouseSite.For(state.GetHouseLot(house.Id), state);
                var paving = LotPaving.For(site, false);
                Assert.That(state.WalkNetwork.TryGetFrontWalkway(house.Id, out var edge), Is.True);
                Assert.That(edge.Width, Is.EqualTo(WorldDimensions.SidewalkWidth), $"house {house.Id}");
                var middle = site.Frame.ToWorld((float)paving.WalkwayLot.CenterX, (float)SidewalkCentre);
                var alongX = Math.Abs(site.Frame.Facing.X) > 0f;
                var lateralOfEdge = alongX ? edge.A.Z : edge.A.X;
                Assert.That(lateralOfEdge, Is.EqualTo(alongX ? middle.Z : middle.X).Within(Tolerance), $"house {house.Id}");
                Assert.That(alongX ? edge.B.Z : edge.B.X, Is.EqualTo(lateralOfEdge).Within(Tolerance), $"house {house.Id}");
            }
        }

        [Test]
        public void AHouseWithAGarage_GetsAThreeMetreDriveway_CentredOnTheGarage_FromTheApronToTheRoadEdge()
        {
            foreach (var site in Sites())
            {
                var paving = LotPaving.For(site, true);
                var garage = site.Layout.Placement.ToLot(
                    HousePieces.Get(site.BaseId, HousePieceType.Garage, site.Mirrored).Footprint);
                var at = Describe(site);
                Assert.That(paving.DrivewayLot.HasValue, Is.True, at);
                Assert.That(paving.ApronLot.HasValue, Is.True, at);
                var drive = paving.DrivewayLot.Value;
                var apron = paving.ApronLot.Value;
                Assert.That(drive.Width, Is.EqualTo(DrivewayWidth).Within(Tolerance), at);
                Assert.That(drive.CenterX, Is.EqualTo(GarageCentreX(site)).Within(Tolerance), at);
                Assert.That(drive.MinY, Is.EqualTo(SidewalkOuter).Within(Tolerance), at);
                Assert.That(drive.MaxY, Is.EqualTo(garage.MinY).Within(Tolerance), at);
                Assert.That(apron.MinX, Is.EqualTo(drive.MinX).Within(Tolerance), at);
                Assert.That(apron.MaxX, Is.EqualTo(drive.MaxX).Within(Tolerance), at);
                Assert.That(apron.MinY, Is.EqualTo(RoadHalf).Within(Tolerance), at);
                Assert.That(apron.MaxY, Is.EqualTo(SidewalkInner).Within(Tolerance), at);

                // Two slabs across, and the sidewalk runs straight across between drive and apron.
                var slabs = paving.DrivewaySlabs;
                Assert.That(slabs.Sum(s => s.Area), Is.EqualTo(drive.Width * drive.Height + apron.Width * apron.Height)
                    .Within(AreaTolerance), at);
                var across = slabs.Select(s => Math.Round(LotX(site, s.CentroidX, s.CentroidZ), 3)).Distinct().Count();
                Assert.That(across, Is.EqualTo(DrivewaySlabsAcross), at);
                foreach (var slab in slabs)
                {
                    var y = LotY(site, slab.CentroidX, slab.CentroidZ);
                    Assert.That(y < SidewalkInner || y > SidewalkOuter, Is.True, at + ": a driveway slab on the sidewalk");
                }
            }
        }

        [Test]
        public void TheDriveway_MatchesTheApprovedArt_OnEveryBase()
        {
            // The paving check's drive_x_lines: the driveway's two edges and centre joint, in the
            // lot scene's frame (the base's own, unmirrored).
            var report = BottomStepTests.LoadReport().GetProperty("alignment_p1");
            foreach (var site in Sites().Where(s => !s.Mirrored))
            {
                var lines = report.GetProperty("base_" + site.BaseId).GetProperty("drive_x_lines").EnumerateArray()
                    .Select(e => e.GetSingle()).ToList();
                var drive = LotPaving.For(site, true).DrivewayLot.Value;
                var pivot = site.Layout.Placement.PivotAcross;
                Assert.That(drive.MinX - pivot, Is.EqualTo(lines[0]).Within(ReportTolerance), Describe(site));
                Assert.That(drive.CenterX - pivot, Is.EqualTo(lines[1]).Within(ReportTolerance), Describe(site));
                Assert.That(drive.MaxX - pivot, Is.EqualTo(lines[2]).Within(ReportTolerance), Describe(site));
            }
        }

        [Test]
        public void AHouseWithoutAGarage_GetsNoDriveway()
        {
            foreach (var site in Sites())
            {
                var paving = LotPaving.For(site, false);
                Assert.That(paving.DrivewayLot.HasValue, Is.False, Describe(site));
                Assert.That(paving.ApronLot.HasValue, Is.False, Describe(site));
                Assert.That(paving.DrivewaySlabs, Is.Empty, Describe(site));
                Assert.That(paving.Frontage.Count, Is.EqualTo(2), Describe(site));
            }
        }

        [Test]
        public void TheLotLayoutReservesTheDrivewayTheWorldDraws()
        {
            foreach (var site in Sites())
            {
                var reserved = site.Layout.Reservations.First(r => r.Kind == LotReservationKind.Driveway).Shape.Bounds;
                var drive = LotPaving.For(site, true).DrivewayLot.Value;
                Assert.That(reserved.MinX, Is.EqualTo(drive.MinX).Within(Tolerance), Describe(site));
                Assert.That(reserved.MaxX, Is.EqualTo(drive.MaxX).Within(Tolerance), Describe(site));
            }
        }

        [Test]
        public void TheWalkwaysEdges_AndTheDrivewaysEdgesAndCentre_AreSidewalkJoints()
        {
            foreach (var site in Sites())
            {
                foreach (var garaged in new[] { false, true })
                {
                    var paving = LotPaving.For(site, garaged);
                    var tile = LotBounds.NearestTileCoordinate(site.Lot.Position);
                    var sidewalk = SidewalkSlabLayout.For(TileType.FourWay, tile, paving.Frontage);
                    var lines = new List<double> { paving.WalkwayLot.MinX, paving.WalkwayLot.MaxX };
                    if (garaged)
                    {
                        var d = paving.DrivewayLot.Value;
                        lines.AddRange(new double[] { d.MinX, d.CenterX, d.MaxX });
                    }

                    Assert.That(paving.Frontage.Count, Is.EqualTo(lines.Count), Describe(site));
                    foreach (var x in lines)
                    {
                        var p = site.Frame.ToWorld((float)x, (float)SidewalkCentre);
                        Assert.That(IsJoint(sidewalk, new PavingPoint(p.X, p.Z)), Is.True,
                            $"{Describe(site)}, garage {garaged}: lot x {x} is not a sidewalk joint");
                    }
                }
            }
        }

        [Test]
        public void ADrivewayAddsNoWalkNetworkEdge()
        {
            var state = GameState.CreateNew();
            var before = state.WalkNetwork.Edges.Count;
            var garageLevel = HousePieces.LevelAddingPiece(HousePieceType.Garage);
            foreach (var house in state.Houses.ToList())
            {
                state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(garageLevel));
                Assert.That(state.TryUpgradeHouse(house.Id), Is.True);
                Assert.That(LotPaving.For(state, house.Id).DrivewaySlabs, Is.Not.Empty);
            }

            Assert.That(state.WalkNetwork.Edges.Count, Is.EqualTo(before));
            Assert.That(state.WalkNetwork.Edges.Count(e => e.Kind == WalkEdgeKind.FrontWalkway), Is.EqualTo(state.Houses.Count));
        }

        [Test]
        public void ATilesSidewalk_TakesTheJointsOfEveryBuiltHouseOnIt_AndADrivewayOnceTheGarageIsIn()
        {
            var state = GameState.CreateNew();
            var origin = new TileCoordinate(0, 0);
            var house = state.Houses.First();
            var site = HouseSite.For(state.GetHouseLot(house.Id), state);

            var bare = TilePaving.SidewalkFor(state, origin);
            foreach (var other in state.Houses)
            {
                foreach (var p in LotPaving.For(state, other.Id).Frontage)
                {
                    Assert.That(IsJoint(bare, p), Is.True, $"house {other.Id} walkway joint {p}");
                }
            }

            var garageLevel = HousePieces.LevelAddingPiece(HousePieceType.Garage);
            state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(garageLevel));
            Assert.That(state.TryUpgradeHouse(house.Id), Is.True);
            var garaged = TilePaving.SidewalkFor(state, origin);
            var drive = LotPaving.For(state, house.Id).DrivewayLot.Value;
            foreach (var x in new[] { drive.MinX, drive.CenterX, drive.MaxX })
            {
                var p = site.Frame.ToWorld((float)x, (float)SidewalkCentre);
                Assert.That(IsJoint(garaged, new PavingPoint(p.X, p.Z)), Is.True, $"driveway line {x}");
                Assert.That(IsJoint(bare, new PavingPoint(p.X, p.Z)), Is.False, $"driveway line {x} before the garage");
            }
        }

        private static double LotX(HouseSite site, double x, double z)
        {
            var f = site.Frame;
            return (x - f.Origin.X) * f.Right.X + (z - f.Origin.Z) * f.Right.Z;
        }

        private static double LotY(HouseSite site, double x, double z)
        {
            var f = site.Frame;
            return -((x - f.Origin.X) * f.Facing.X + (z - f.Origin.Z) * f.Facing.Z);
        }

        /// <summary>Whether <paramref name="p"/> (on a sidewalk centreline) lies on one of the
        /// layout's joints: a station of the run it lies on.</summary>
        internal static bool IsJoint(SidewalkSlabLayout layout, PavingPoint p)
        {
            foreach (var run in layout.Runs)
            {
                var s = run.Line.Project(p);
                if (PavingPoint.Distance(run.Line.Interpolate(s), p) > Tolerance) continue;
                if (run.Intervals.Any(iv => Math.Abs(iv.S0 - s) < Tolerance || Math.Abs(iv.S1 - s) < Tolerance)) return true;
            }

            return false;
        }
    }
}
