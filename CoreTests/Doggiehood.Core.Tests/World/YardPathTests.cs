using System;
using System.Collections.Generic;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #937: the back-yard half of a dog's trip through its own house — the
    /// fixed back-door spot each house has, and the small yard path a dog
    /// walks from it to a target inside its own back yard, clear of the house,
    /// the fence line and every yard object.
    /// </summary>
    public class YardPathTests
    {
        private const float Tolerance = 0.0001f;

        /// <summary>How finely a path leg is sampled when checking that every
        /// point along it (not just its corners) keeps its clearance.</summary>
        private const float SampleStep = 0.05f;

        /// <summary>How many evenly spaced target points per axis the real-lot
        /// tests try across each back yard.</summary>
        private const int TargetGridPerAxis = 7;

        // -------------------------------------------------------------
        // Back-door spot.
        // -------------------------------------------------------------

        [Test]
        public void BackDoorSpot_ForEveryHouse_LiesInsideItsOwnBackYard_ClearOfTheHouseAndTheFence()
        {
            var state = GameState.CreateNew();

            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var region = YardPath.RegionFor(lot, state);
                var spot = YardPath.BackDoorSpotFor(lot);

                Assert.That(LotBounds.BackYard(lot).Contains(spot), Is.True,
                    $"lot {lot.HouseId}: the back-door spot is inside its own back yard");
                Assert.That(HousePlacement.MaxHouseFootprint(lot).DistanceTo(spot),
                    Is.GreaterThanOrEqualTo(YardPath.DogClearance - Tolerance),
                    $"lot {lot.HouseId}: a dog standing on the back-door spot is clear of the house at any level");

                foreach (var run in LotFence.GeometryFor(lot))
                {
                    Assert.That(DistanceToSegment(spot, run.A, run.B),
                        Is.GreaterThanOrEqualTo(YardPath.DogClearance - Tolerance),
                        $"lot {lot.HouseId}: a dog on the back-door spot is clear of the fence line");
                }

                Assert.That(region.BackDoor, Is.EqualTo(spot),
                    $"lot {lot.HouseId}: the region carries the same back-door spot");
            }
        }

        [Test]
        public void BackDoorSpot_IsBehindTheRearWall_AndDeterministicPerLot()
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var first = YardPath.BackDoorSpotFor(lot);
                var second = YardPath.BackDoorSpotFor(lot);
                Assert.That(second, Is.EqualTo(first), $"lot {lot.HouseId}: the back-door spot never moves");

                // Behind the house: against the facing direction from its centre.
                var facing = HousePlacement.FrontFacing(lot);
                var centre = HousePlacement.MaxHouseFootprint(lot).Center;
                var along = (first.X - centre.X) * facing.X + (first.Z - centre.Z) * facing.Z;
                Assert.That(along, Is.LessThan(0f), $"lot {lot.HouseId}: the back door is behind the house");
            }
        }

        // -------------------------------------------------------------
        // Pure yard path.
        // -------------------------------------------------------------

        private static BackYardRegion OpenYard(params YardObstacle[] obstacles)
        {
            // A 20 x 12 m back yard behind a house facing +Z, fenced along its
            // far edge, with whatever yard objects the test adds.
            var yard = new LotRect(-10f, 10f, -12f, 0f);
            var house = new LotRect(-4f, 4f, 0f, 6f);
            var fence = new[] { new FenceRun(new GridPoint(-10f, -11f), new GridPoint(10f, -11f)) };
            var facing = new GridPoint(0f, 1f);
            return new BackYardRegion(yard, house, fence, obstacles, YardPath.BackDoorSpot(house, facing));
        }

        [Test]
        public void TryPlan_InAnOpenYard_RunsFromTheBackDoorToTheTarget()
        {
            var region = OpenYard();
            var target = new GridPoint(6f, -8f);

            Assert.That(YardPath.TryPlan(region, region.BackDoor, target, out var path), Is.True);
            Assert.That(path[0], Is.EqualTo(region.BackDoor), "the path starts on the back-door spot");
            Assert.That(path[path.Count - 1], Is.EqualTo(target), "the path ends on the target");
            AssertPathKeepsClear(region, path, "open yard");
        }

        [Test]
        public void TryPlan_RoutesAroundAYardObject_RatherThanThroughIt()
        {
            // A tree standing squarely between the back door and the target.
            var tree = new YardObstacle(new GridPoint(0f, -5f), 1.5f);
            var region = OpenYard(tree);
            var target = new GridPoint(0f, -9f);

            Assert.That(YardPath.TryPlan(region, region.BackDoor, target, out var path), Is.True);
            AssertPathKeepsClear(region, path, "around a tree");
        }

        [Test]
        public void TryPlan_ToATargetInsideAYardObject_OrBeyondTheFence_OrOutsideTheYard_FindsNoPath()
        {
            var tree = new YardObstacle(new GridPoint(5f, -5f), 1.5f);
            var region = OpenYard(tree);

            Assert.That(YardPath.TryPlan(region, region.BackDoor, tree.Position, out _), Is.False,
                "the dog cannot stand inside a tree");
            Assert.That(YardPath.TryPlan(region, region.BackDoor, new GridPoint(0f, -11.5f), out _), Is.False,
                "the strip beyond the fence is not reachable without crossing it");
            Assert.That(YardPath.TryPlan(region, region.BackDoor, new GridPoint(30f, -5f), out _), Is.False,
                "a point outside the back yard is never a yard target");
        }

        [Test]
        public void TryPlan_WhenTheYardIsWalledOff_FindsNoPath()
        {
            // A wall of yard objects cutting the yard in two.
            var wall = new List<YardObstacle>();
            for (var x = -10f; x <= 10f; x += 1f)
            {
                wall.Add(new YardObstacle(new GridPoint(x, -5f), 1f));
            }

            var region = OpenYard(wall.ToArray());

            Assert.That(YardPath.TryPlan(region, region.BackDoor, new GridPoint(0f, -9f), out var path), Is.False);
            Assert.That(path, Is.Null);
        }

        // -------------------------------------------------------------
        // Real lots.
        // -------------------------------------------------------------

        [Test]
        public void TryPlan_OnEveryRealLot_StaysInsideItsOwnBackYard_ClearOfTheHouseFenceAndYardObjects()
        {
            var state = GameState.CreateNew();

            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var region = YardPath.RegionFor(lot, state);
                var planned = 0;

                foreach (var target in TargetsAcross(region.Yard))
                {
                    if (!YardPath.TryPlan(region, region.BackDoor, target, out var path))
                    {
                        continue;
                    }

                    planned++;
                    AssertPathKeepsClear(region, path, $"lot {lot.HouseId} -> ({target.X}, {target.Z})");
                }

                Assert.That(planned, Is.GreaterThan(0),
                    $"lot {lot.HouseId}: some of its back yard is reachable from the back door");
            }
        }

        [Test]
        public void YardPath_NeverEntersAnotherLot()
        {
            // Invariant (#937): a dog only ever enters its own house and its
            // own back yard. Aiming it at every neighbour's back yard finds no
            // path, and every path it does find stays out of every other lot.
            var state = GameState.CreateNew();
            var lots = NeighborhoodLayout.HouseLots;

            foreach (var lot in lots)
            {
                var region = YardPath.RegionFor(lot, state);

                foreach (var other in lots)
                {
                    if (other.HouseId == lot.HouseId)
                    {
                        continue;
                    }

                    foreach (var target in TargetsAcross(LotBounds.BackYard(other)))
                    {
                        Assert.That(YardPath.TryPlan(region, region.BackDoor, target, out _), Is.False,
                            $"lot {lot.HouseId}: a dog never paths into lot {other.HouseId}'s back yard");
                    }
                }

                foreach (var target in TargetsAcross(region.Yard))
                {
                    if (!YardPath.TryPlan(region, region.BackDoor, target, out var path))
                    {
                        continue;
                    }

                    foreach (var point in Sample(path))
                    {
                        foreach (var other in lots)
                        {
                            if (other.HouseId == lot.HouseId)
                            {
                                continue;
                            }

                            Assert.That(StrictlyInside(LotBounds.QuadrantBounds(other), point), Is.False,
                                $"lot {lot.HouseId}: its yard path never enters lot {other.HouseId}");
                        }
                    }
                }
            }
        }

        [Test]
        public void RegionFor_CountsTheTreesDecorationsAndPoolAsYardObjects()
        {
            var state = GameState.CreateNew();
            var lot = NeighborhoodLayout.HouseLots[0];
            var bare = YardPath.RegionFor(lot, state);

            Assert.That(bare.Obstacles.Count, Is.EqualTo(YardLandscaping.BackTreesFor(lot).Count),
                "with nothing placed, the back trees are the yard objects");

            state.AddPlacedItem(lot.HouseId, Doggiehood.Core.Economy.ItemCatalog.PoolItemName);
            Assert.That(PoolPlacement.TryPositionFor(lot, state, out var pool), Is.True);
            var withPool = YardPath.RegionFor(lot, state);

            Assert.That(withPool.Obstacles.Count, Is.EqualTo(bare.Obstacles.Count + 1));
            Assert.That(withPool.Obstacles[withPool.Obstacles.Count - 1].Position, Is.EqualTo(pool));
            Assert.That(withPool.Obstacles[withPool.Obstacles.Count - 1].Radius,
                Is.EqualTo(PoolPlacement.PoolFootprintRadius));
        }

        // -------------------------------------------------------------
        // Helpers.
        // -------------------------------------------------------------

        private static void AssertPathKeepsClear(BackYardRegion region, IReadOnlyList<GridPoint> path, string label)
        {
            foreach (var point in Sample(path))
            {
                Assert.That(region.Yard.Contains(point), Is.True, $"{label}: ({point.X}, {point.Z}) is in the yard");
                Assert.That(region.House.DistanceTo(point),
                    Is.GreaterThanOrEqualTo(YardPath.DogClearance - Tolerance), $"{label}: clear of the house");

                foreach (var run in region.Fence)
                {
                    Assert.That(DistanceToSegment(point, run.A, run.B),
                        Is.GreaterThanOrEqualTo(YardPath.DogClearance - Tolerance), $"{label}: clear of the fence");
                }

                foreach (var obstacle in region.Obstacles)
                {
                    Assert.That(Distance(point, obstacle.Position),
                        Is.GreaterThanOrEqualTo(obstacle.Radius + YardPath.DogClearance - Tolerance),
                        $"{label}: clear of every yard object");
                }
            }
        }

        private static IEnumerable<GridPoint> TargetsAcross(LotRect rect)
        {
            for (var i = 0; i < TargetGridPerAxis; i++)
            {
                for (var j = 0; j < TargetGridPerAxis; j++)
                {
                    var tx = (i + 0.5f) / TargetGridPerAxis;
                    var tz = (j + 0.5f) / TargetGridPerAxis;
                    yield return new GridPoint(
                        rect.MinX + tx * rect.Width,
                        rect.MinZ + tz * rect.Depth);
                }
            }
        }

        private static IEnumerable<GridPoint> Sample(IReadOnlyList<GridPoint> path)
        {
            yield return path[0];
            for (var i = 1; i < path.Count; i++)
            {
                var a = path[i - 1];
                var b = path[i];
                var length = Distance(a, b);
                var steps = Math.Max(1, (int)Math.Ceiling(length / SampleStep));
                for (var s = 1; s <= steps; s++)
                {
                    var t = (float)s / steps;
                    yield return new GridPoint(a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t);
                }
            }
        }

        private static bool StrictlyInside(LotRect rect, GridPoint point)
        {
            return point.X > rect.MinX + Tolerance && point.X < rect.MaxX - Tolerance
                && point.Z > rect.MinZ + Tolerance && point.Z < rect.MaxZ - Tolerance;
        }

        private static float Distance(GridPoint a, GridPoint b)
        {
            var dx = a.X - b.X;
            var dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float DistanceToSegment(GridPoint point, GridPoint a, GridPoint b)
        {
            var abx = b.X - a.X;
            var abz = b.Z - a.Z;
            var lengthSquared = abx * abx + abz * abz;
            if (lengthSquared <= 0f)
            {
                return Distance(point, a);
            }

            var t = ((point.X - a.X) * abx + (point.Z - a.Z) * abz) / lengthSquared;
            t = Math.Max(0f, Math.Min(1f, t));
            return Distance(point, new GridPoint(a.X + t * abx, a.Z + t * abz));
        }
    }
}
