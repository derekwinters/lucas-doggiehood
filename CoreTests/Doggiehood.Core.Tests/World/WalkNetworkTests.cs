using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #106/#128: the walk network graph generated from NeighborhoodLayout's
    /// roads and house lots — sidewalks on both sides of every road
    /// segment, crosswalks wherever the network needs to continue across a
    /// road, and front walkways connecting each house's FRONT DOOR to its
    /// street-facing sidewalk. The walkways REPLACED the old driveway stubs
    /// (Derek's decision on #128: the neighborhood has no driveways), but
    /// keep the stubs' two contracts: general wander never enters one, and
    /// a walkway is the only way on/off a lot. The resulting network must
    /// stay fully connected and support real shortest-path queries.
    /// </summary>
    public class WalkNetworkTests
    {
        private static WalkNetwork BuildStartingNetwork()
        {
            return WalkNetwork.BuildFrom(NeighborhoodLayout.Roads, NeighborhoodLayout.HouseLots);
        }

        private static float SidewalkOffsetMagnitude()
        {
            return WorldDimensions.RoadWidth / 2f + WorldDimensions.GrassVergeWidth + WorldDimensions.SidewalkWidth / 2f;
        }

        /// <summary>The lot's front-door position, derived only from public
        /// placement APIs — since #1111 the Blender site's door, the same one
        /// WorldBuilder draws the house around — so the walkway tests can't
        /// drift from reality.</summary>
        private static GridPoint ExpectedDoor(HouseLot lot)
        {
            return HouseSite.For(lot).FrontDoor;
        }

        [Test]
        public void BuildFrom_DeclaresSidewalkEdgesOnBothSidesOfEveryRoad()
        {
            var network = BuildStartingNetwork();
            var offset = SidewalkOffsetMagnitude();

            foreach (var road in NeighborhoodLayout.Roads)
            {
                var sidewalkEdges = network.Edges.Where(e => e.Kind == WalkEdgeKind.Sidewalk).ToList();

                bool OnPositiveSide(WalkEdge e) => road.Orientation == StreetOrientation.NorthSouth
                    ? Math.Abs(e.A.X - offset) < 0.01f && Math.Abs(e.B.X - offset) < 0.01f
                    : Math.Abs(e.A.Z - offset) < 0.01f && Math.Abs(e.B.Z - offset) < 0.01f;

                bool OnNegativeSide(WalkEdge e) => road.Orientation == StreetOrientation.NorthSouth
                    ? Math.Abs(e.A.X + offset) < 0.01f && Math.Abs(e.B.X + offset) < 0.01f
                    : Math.Abs(e.A.Z + offset) < 0.01f && Math.Abs(e.B.Z + offset) < 0.01f;

                Assert.That(sidewalkEdges.Any(OnPositiveSide), Is.True,
                    $"expected a sidewalk edge on the positive side of {road.Orientation} road");
                Assert.That(sidewalkEdges.Any(OnNegativeSide), Is.True,
                    $"expected a sidewalk edge on the negative side of {road.Orientation} road");
            }
        }

        [Test]
        public void BuildFrom_SidewalkEdges_UseTheLockedSidewalkWidth()
        {
            var network = BuildStartingNetwork();

            foreach (var edge in network.Edges.Where(e => e.Kind == WalkEdgeKind.Sidewalk))
            {
                Assert.That(edge.Width, Is.EqualTo(WorldDimensions.SidewalkWidth));
            }
        }

        [Test]
        public void BuildFrom_CreatesExactlyFourCrosswalks_OnePerRoadArm()
        {
            // #106: the standard 4-crosswalk box at the one intersection —
            // N, S, E, W arms of the two crossing roads.
            var network = BuildStartingNetwork();

            var crosswalks = network.Edges.Where(e => e.Kind == WalkEdgeKind.Crosswalk).ToList();

            Assert.That(crosswalks.Count, Is.EqualTo(4));
            Assert.That(crosswalks.All(e => e.Width == WorldDimensions.CrosswalkWidth), Is.True);
        }

        [Test]
        public void BuildFrom_CreatesOneFrontWalkwayPerHouseLot()
        {
            // #128: every lot's single connection to the sidewalk network
            // is its front walkway, queryable by house id.
            var network = BuildStartingNetwork();

            var walkways = network.Edges.Where(e => e.Kind == WalkEdgeKind.FrontWalkway).ToList();

            Assert.That(walkways.Count, Is.EqualTo(NeighborhoodLayout.HouseLots.Count));

            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                Assert.That(network.TryGetFrontWalkway(lot.HouseId, out var walkway), Is.True,
                    $"expected a front walkway for house {lot.HouseId}");
                Assert.That(walkways.Any(w => w.A.Equals(walkway.A) && w.B.Equals(walkway.B)), Is.True,
                    $"house {lot.HouseId}'s walkway must be one of the network's FrontWalkway edges");
                Assert.That(walkway.Width, Is.EqualTo(WorldDimensions.SidewalkWidth));
            }
        }

        [Test]
        public void FrontWalkways_RunFromTheFrontDoorToTheSidewalkLine_PerpendicularToTheStreet()
        {
            // #128: the walkway starts at the door position the #125
            // catalog defines for the #127 setback-adjusted house position,
            // and ends on the street-facing sidewalk's centerline, running
            // perpendicular to the street (this map's roads are
            // axis-aligned, so perpendicular = the lateral coordinate is
            // identical at both ends).
            var network = BuildStartingNetwork();
            var offset = SidewalkOffsetMagnitude();

            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                Assert.That(network.TryGetFrontWalkway(lot.HouseId, out var walkway), Is.True);

                var door = ExpectedDoor(lot);
                Assert.That(walkway.A.X, Is.EqualTo(door.X).Within(0.001f),
                    $"house {lot.HouseId} walkway must start at the front door (X)");
                Assert.That(walkway.A.Z, Is.EqualTo(door.Z).Within(0.001f),
                    $"house {lot.HouseId} walkway must start at the front door (Z)");

                var facing = HousePlacement.FrontFacing(lot);
                if (facing.X != 0f)
                {
                    Assert.That(Math.Abs(walkway.B.X), Is.EqualTo(offset).Within(0.001f),
                        $"house {lot.HouseId} walkway must end on the sidewalk centerline");
                    Assert.That(walkway.B.Z, Is.EqualTo(walkway.A.Z).Within(0.001f),
                        $"house {lot.HouseId} walkway must be perpendicular to its street");
                }
                else
                {
                    Assert.That(Math.Abs(walkway.B.Z), Is.EqualTo(offset).Within(0.001f),
                        $"house {lot.HouseId} walkway must end on the sidewalk centerline");
                    Assert.That(walkway.B.X, Is.EqualTo(walkway.A.X).Within(0.001f),
                        $"house {lot.HouseId} walkway must be perpendicular to its street");
                }
            }
        }

        [Test]
        public void FrontWalkways_LengthsVaryPerHouse_ByHowFarTheStepsStandForwardOfTheFrontLine()
        {
            // #1111 (was the Kenney door recess of gallery pass 1): each base's
            // front line sits HouseLotPlacement.FrontSetback from the sidewalk's
            // outer edge, and its walkway ends at the front-most step, which stands
            // forward of that line by a per-base amount — the "Front → sidewalk"
            // column of house-design.md. So the walkway runs SidewalkWidth/2 (to the
            // sidewalk centerline) plus that per-base distance. Guards against
            // anything quietly re-pinning one uniform length.
            var network = BuildStartingNetwork();
            var lengths = new List<float>();

            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                Assert.That(network.TryGetFrontWalkway(lot.HouseId, out var walkway), Is.True);

                var baseId = HouseDesignAssignment.For(lot.HouseId).BaseId;
                var stepsForward = HouseBases.Get(baseId).FrontLineY - HousePieces.BaseFootprint(baseId).MinY;
                Assert.That(stepsForward, Is.GreaterThan(0f),
                    $"house {lot.HouseId}'s steps stand forward of its front line");
                var expected = WorldDimensions.SidewalkWidth / 2f + HouseLotPlacement.FrontSetback - stepsForward;
                Assert.That(walkway.Length, Is.EqualTo(expected).Within(0.001f),
                    $"house {lot.HouseId} walkway length");
                lengths.Add(walkway.Length);
            }

            Assert.That(lengths.Distinct().Count(), Is.GreaterThan(1), "not one uniform length");
        }

        [Test]
        public void BuildFrom_TheDrivewayStubIsGone_ReplacedByTheFrontWalkway()
        {
            // Decision (Derek, #128): the neighborhood has NO driveways —
            // the front walkway REPLACES the DrivewayStub edge outright
            // (rename, not coexistence), and the lot-side node of a lot's
            // connection is now the front door, not the lot center.
            Assert.That(Enum.GetNames(typeof(WalkEdgeKind)), Has.No.Member("DrivewayStub"));

            var network = BuildStartingNetwork();
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                Assert.That(network.Edges.Any(e => e.A.Equals(lot.Position) || e.B.Equals(lot.Position)),
                    Is.False, $"no edge should attach to house {lot.HouseId}'s lot center anymore");
            }
        }

        [Test]
        public void BuildFrom_ResultingNetwork_IsFullyConnected()
        {
            var network = BuildStartingNetwork();

            Assert.That(network.IsFullyConnected(), Is.True);
        }

        [Test]
        public void FindPath_FromAnywhereOnTheNetwork_ReachesAFrontDoorViaItsWalkway()
        {
            var network = BuildStartingNetwork();
            var lot = NeighborhoodLayout.GetHouseLot(3); // SouthEast
            Assert.That(network.TryGetFrontWalkway(lot.HouseId, out var walkway), Is.True);
            var door = walkway.A;

            // Start from a node on the far side of the network (a
            // north-west sidewalk arm point) to force a real multi-edge
            // route, not a trivial single hop.
            var start = new GridPoint(-SidewalkOffsetMagnitude(), 20f);
            var path = network.FindPath(start, door);

            Assert.That(path.Count, Is.GreaterThan(1));
            Assert.That(path[path.Count - 1], Is.EqualTo(door));

            // Every consecutive pair in the path must be a real edge in the network.
            for (var i = 0; i + 1 < path.Count; i++)
            {
                var a = path[i];
                var b = path[i + 1];
                Assert.That(network.Edges.Any(e => (e.A.Equals(a) && e.B.Equals(b)) || (e.A.Equals(b) && e.B.Equals(a))),
                    Is.True, $"no network edge between {a} and {b}");
            }

            // The final hop must be the front walkway (the only edge that
            // ever touches the house's door node).
            var lastEdgeKind = network.Edges.First(e =>
                (e.A.Equals(path[path.Count - 2]) && e.B.Equals(door))
                || (e.B.Equals(path[path.Count - 2]) && e.A.Equals(door))).Kind;
            Assert.That(lastEdgeKind, Is.EqualTo(WalkEdgeKind.FrontWalkway));
        }

        [Test]
        public void NearestWalkableNode_NeverReturnsAFrontDoorNode()
        {
            // #106/#128: wander must never snap onto a walkway-only node (a
            // house's front door), even if queried from right next to one.
            var network = BuildStartingNetwork();
            Assert.That(network.TryGetFrontWalkway(1, out var walkway), Is.True);

            var nearest = network.NearestWalkableNode(walkway.A);

            Assert.That(nearest, Is.Not.EqualTo(walkway.A));
        }

        [Test]
        public void FindPath_NeverRoutesThroughAnotherHousesFrontDoor()
        {
            var network = BuildStartingNetwork();
            var otherDoors = NeighborhoodLayout.HouseLots
                .Where(l => l.HouseId != 3)
                .Select(l =>
                {
                    network.TryGetFrontWalkway(l.HouseId, out var w);
                    return w.A;
                })
                .ToHashSet();
            Assert.That(network.TryGetFrontWalkway(3, out var target), Is.True);

            var start = new GridPoint(-SidewalkOffsetMagnitude(), 20f);
            var path = network.FindPath(start, target.A);

            Assert.That(path.Any(otherDoors.Contains), Is.False);
        }

        [Test]
        public void RefreshFrontWalkway_AfterALevelChange_KeepsTheDoorNode_AndTheAttach()
        {
            // #454 re-aligned the walkway to each Kenney level's door. Since #1111
            // the door comes from the Blender placement, which no upgrade moves
            // (house-design.md: "Nothing moves when a piece is added"), so a
            // refresh at a new level must leave the walkway exactly where it was.
            var network = BuildStartingNetwork();
            var lot = NeighborhoodLayout.GetHouseLot(1);
            Assert.That(network.TryGetFrontWalkway(lot.HouseId, out var before), Is.True);

            const int newLevel = 2;
            Assert.That(network.RefreshFrontWalkway(lot, newLevel), Is.True);
            Assert.That(network.TryGetFrontWalkway(lot.HouseId, out var after), Is.True);

            Assert.That(after.A, Is.EqualTo(before.A), "the door node stays at the Blender door");
            Assert.That(after.B, Is.EqualTo(before.B), "the attach stays on the sidewalk where it was");
            Assert.That(after.A.X, Is.EqualTo(ExpectedDoor(lot).X).Within(0.001f));
            Assert.That(after.A.Z, Is.EqualTo(ExpectedDoor(lot).Z).Within(0.001f));

            // The walkway stays perpendicular to the street (this map is axis-aligned).
            var facing = HousePlacement.FrontFacing(lot);
            if (facing.X != 0f)
            {
                Assert.That(after.B.Z, Is.EqualTo(after.A.Z).Within(0.001f),
                    "walkway must stay perpendicular to its street after refresh");
            }
            else
            {
                Assert.That(after.B.X, Is.EqualTo(after.A.X).Within(0.001f),
                    "walkway must stay perpendicular to its street after refresh");
            }

            // Exactly one front walkway remains for the house, and the graph is
            // still fully connected (the re-attach re-splits the sidewalk).
            Assert.That(
                network.Edges.Count(e => e.Kind == WalkEdgeKind.FrontWalkway
                    && e.A.Equals(after.A) && e.B.Equals(after.B)),
                Is.EqualTo(1), "exactly one refreshed front walkway for the house");
            Assert.That(network.Edges.Count(e => e.Kind == WalkEdgeKind.FrontWalkway),
                Is.EqualTo(NeighborhoodLayout.HouseLots.Count),
                "no extra or dropped front walkways after refresh");
            Assert.That(network.IsFullyConnected(), Is.True,
                "the network stays fully connected after a walkway refresh");
        }

        [Test]
        public void RefreshFrontWalkway_AtTheTopLevel_KeepsTheAttach_AndStaysConnected()
        {
            // #454 slid the attach along the sidewalk when a Kenney level's door
            // sat off-centre. Since #1111 the door is fixed by the Blender
            // placement, so even at the top level the attach stays put and the
            // graph stays fully connected with the door reachable.
            var network = BuildStartingNetwork();
            var lot = NeighborhoodLayout.GetHouseLot(1);
            Assert.That(network.TryGetFrontWalkway(lot.HouseId, out var before), Is.True);

            const int topLevel = 4;
            Assert.That(network.RefreshFrontWalkway(lot, topLevel), Is.True);
            Assert.That(network.TryGetFrontWalkway(lot.HouseId, out var after), Is.True);

            Assert.That(after, Is.EqualTo(before), "the walkway does not move at the top level");
            var facing = HousePlacement.FrontFacing(lot);
            if (facing.X != 0f)
            {
                Assert.That(after.B.Z, Is.EqualTo(after.A.Z).Within(0.001f), "still perpendicular");
            }
            else
            {
                Assert.That(after.B.X, Is.EqualTo(after.A.X).Within(0.001f), "still perpendicular");
            }

            Assert.That(network.IsFullyConnected(), Is.True,
                "the network stays fully connected");

            // A dog can still path from across the network to the door.
            var start = new GridPoint(-SidewalkOffsetMagnitude(), 20f);
            var path = network.FindPath(start, after.A);
            Assert.That(path.Count, Is.GreaterThan(1));
            Assert.That(path[path.Count - 1], Is.EqualTo(after.A),
                "the refreshed door is still reachable over the network");
        }

        [Test]
        public void RefreshFrontWalkway_AtTheSameLevel_LeavesTheWalkwayInPlace()
        {
            // #454 guard: refreshing at level 1 (the as-built level) must
            // reproduce the same walkway edge — the refresh path is a superset,
            // not a behavior change for a never-upgraded house.
            var network = BuildStartingNetwork();
            var lot = NeighborhoodLayout.GetHouseLot(2);
            Assert.That(network.TryGetFrontWalkway(lot.HouseId, out var before), Is.True);

            Assert.That(network.RefreshFrontWalkway(lot, 1), Is.True);
            Assert.That(network.TryGetFrontWalkway(lot.HouseId, out var after), Is.True);

            Assert.That(after.A.X, Is.EqualTo(before.A.X).Within(0.0001f));
            Assert.That(after.A.Z, Is.EqualTo(before.A.Z).Within(0.0001f));
            Assert.That(after.B.X, Is.EqualTo(before.B.X).Within(0.0001f));
            Assert.That(after.B.Z, Is.EqualTo(before.B.Z).Within(0.0001f));
            Assert.That(network.IsFullyConnected(), Is.True);
        }

        [Test]
        public void GroundHeight_OnASidewalkEdge_IsTheSidewalkSurfaceHeight()
        {
            // #151: the Kenney City Kit road tiles model the sidewalk band
            // raised above the road surface — a dog hopping between two
            // nodes joined by a Sidewalk edge must snap up to that surface,
            // not stay at the road's Y.
            var network = BuildStartingNetwork();
            var sidewalkEdge = network.Edges.First(e => e.Kind == WalkEdgeKind.Sidewalk);

            Assert.That(network.GroundHeight(sidewalkEdge.A, sidewalkEdge.B),
                Is.EqualTo(WorldDimensions.SidewalkSurfaceHeight));
            Assert.That(network.GroundHeight(sidewalkEdge.B, sidewalkEdge.A),
                Is.EqualTo(WorldDimensions.SidewalkSurfaceHeight),
                "must resolve the same edge regardless of query direction");
        }

        [Test]
        public void SidewalkAndWalkwayHeights_AreTheDrawnConcreteTop()
        {
            // #839: a dog on a sidewalk or front walkway stands on the drawn
            // P1 concrete (WorldBuilder lays every paving mesh at
            // PavingNumbers.SurfaceHeight), so both the hop and the point
            // queries resolve to that top — 0.012 m, not the Kenney 0.2 m.
            var network = BuildStartingNetwork();
            var sidewalkEdge = network.Edges.First(e => e.Kind == WalkEdgeKind.Sidewalk);
            Assert.That(network.TryGetFrontWalkway(1, out var walkway), Is.True);
            var onBand = new GridPoint(
                (sidewalkEdge.A.X + sidewalkEdge.B.X) / 2f,
                (sidewalkEdge.A.Z + sidewalkEdge.B.Z) / 2f);
            var onWalkway = new GridPoint((walkway.A.X + walkway.B.X) / 2f, (walkway.A.Z + walkway.B.Z) / 2f);

            Assert.That(network.GroundHeight(sidewalkEdge.A, sidewalkEdge.B), Is.EqualTo(PavingNumbers.SurfaceHeight));
            Assert.That(network.GroundHeight(walkway.A, walkway.B), Is.EqualTo(PavingNumbers.SurfaceHeight));
            Assert.That(network.SurfaceHeightAt(onBand), Is.EqualTo(PavingNumbers.SurfaceHeight));
            Assert.That(network.SurfaceHeightAt(onWalkway), Is.EqualTo(PavingNumbers.SurfaceHeight));
        }

        [Test]
        public void GroundHeight_OnACrosswalkEdge_IsTheRoadSurfaceHeight()
        {
            // Crosswalks are painted flat onto the road itself (#106) —
            // never raised — so crossing one must keep a dog at road level,
            // even though both of a crosswalk's endpoint nodes also carry
            // sidewalk edges of their own (the box-corner nodes).
            var network = BuildStartingNetwork();
            var crosswalkEdge = network.Edges.First(e => e.Kind == WalkEdgeKind.Crosswalk);

            Assert.That(network.GroundHeight(crosswalkEdge.A, crosswalkEdge.B),
                Is.EqualTo(WorldDimensions.RoadSurfaceHeight));
        }

        [Test]
        public void GroundHeight_OnAFrontWalkwayEdge_IsTheSidewalkSurfaceHeight()
        {
            // The paver walkway attaches directly to the sidewalk it
            // connects to, so it shares that raised surface.
            var network = BuildStartingNetwork();
            Assert.That(network.TryGetFrontWalkway(1, out var walkway), Is.True);

            Assert.That(network.GroundHeight(walkway.A, walkway.B),
                Is.EqualTo(WorldDimensions.SidewalkSurfaceHeight));
        }

        [Test]
        public void GroundHeight_BetweenUnconnectedPoints_FallsBackToTheRoadSurfaceHeight()
        {
            var network = BuildStartingNetwork();
            var farAway = new GridPoint(9999f, 9999f);

            Assert.That(network.GroundHeight(farAway, farAway),
                Is.EqualTo(WorldDimensions.RoadSurfaceHeight));
        }

        [Test]
        public void SurfaceHeightAt_OnASidewalkBand_IsTheSidewalkSurfaceHeight()
        {
            // #580: the lost-item finder ring needs the SAME tile-aware surface
            // height dogs get from GroundHeight, but for a single hidden-item
            // POINT rather than a graph hop. A point sitting on a raised
            // sidewalk band must resolve to the sidewalk's raised surface, so
            // the ring floats on top of that band's mesh instead of being
            // buried inside/under it (the road-occlusion playtest repro).
            var network = BuildStartingNetwork();
            var sidewalkEdge = network.Edges.First(e => e.Kind == WalkEdgeKind.Sidewalk);
            var onBand = new GridPoint(
                (sidewalkEdge.A.X + sidewalkEdge.B.X) / 2f,
                (sidewalkEdge.A.Z + sidewalkEdge.B.Z) / 2f);

            Assert.That(network.SurfaceHeightAt(onBand),
                Is.EqualTo(WorldDimensions.SidewalkSurfaceHeight));
        }

        [Test]
        public void SurfaceHeightAt_OnTheRoadSurface_IsTheRoadSurfaceHeight()
        {
            // A crosswalk's midpoint is the road centerline between the two
            // facing sidewalks — flat road surface, not the raised band — so it
            // stays at road level, matching GroundHeight's Crosswalk ->
            // RoadSurfaceHeight rule.
            var network = BuildStartingNetwork();
            var crosswalkEdge = network.Edges.First(e => e.Kind == WalkEdgeKind.Crosswalk);
            var onRoad = new GridPoint(
                (crosswalkEdge.A.X + crosswalkEdge.B.X) / 2f,
                (crosswalkEdge.A.Z + crosswalkEdge.B.Z) / 2f);

            Assert.That(network.SurfaceHeightAt(onRoad),
                Is.EqualTo(WorldDimensions.RoadSurfaceHeight));
        }

        [Test]
        public void SurfaceHeightAt_OffEveryPavedBand_FallsBackToTheRoadSurfaceHeight()
        {
            // Grass / open lot away from every sidewalk band sits on the base
            // ground plane at road level, so an on-grass item's ring keeps its
            // pre-existing flat placement (#549 on-grass regression guard).
            var network = BuildStartingNetwork();
            var farAway = new GridPoint(9999f, 9999f);

            Assert.That(network.SurfaceHeightAt(farAway),
                Is.EqualTo(WorldDimensions.RoadSurfaceHeight));
        }
    }
}
