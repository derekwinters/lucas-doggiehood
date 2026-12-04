using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #129/#813: layout math for drawing LotFence runs from the approved
    /// Blender fence pieces. Panels follow the compress-to-fit rule (as the
    /// walkway pavers do): a whole number of nominal 2.375 m bays per run, each
    /// shrunk to exactly length/count, never stretched past a full bay, so the
    /// panels' ends land precisely on the run's ends. Panels contain no posts,
    /// so posts are placed separately at every joint: a line post between two
    /// panels, a corner post where two runs meet, and an end post where a
    /// connector meets the house (world-art.md → Fences).
    ///
    /// Model axes (BlenderModelAxes, #776): a fence piece's run follows
    /// Blender +X, which imports as Unity model-local -X; its finished face is
    /// Blender -Y, which imports as Unity +Z. Under Unity's yaw (clockwise from
    /// above) local +X lands on world (cos yaw, -sin yaw), local +Z on
    /// (sin yaw, cos yaw).
    /// </summary>
    public class FenceTilingTests
    {
        private const float Tolerance = 0.001f;

        [Test]
        public void TheNominalPanel_IsTheApprovedBay_SoThePieceCountPerRunIsUnchanged()
        {
            // #813 kept the 2.375 m bay; the Blender panel is that long
            // (FenceStylesTests measures the export against it).
            Assert.That(FenceTiling.NominalPanelLength, Is.EqualTo(2.375f).Within(0.0001f));
        }

        [TestCase("PieceModelLength")]
        [TestCase("Scale")]
        public void TheRetiredKitPieceMeasurements_AreGone(string retiredField)
        {
            // #1027: the bay used to be worked out from the retired third-party
            // fence piece's length and scale; nothing is measured from it any more.
            Assert.That(typeof(FenceTiling).GetField(retiredField), Is.Null, retiredField);
        }

        [Test]
        public void PiecesAlong_CoverEachFenceRunExactly_WithoutGapsOrStretching()
        {
            foreach (var (lot, runs) in RealFences())
            {
                foreach (var run in runs)
                {
                    var pieces = FenceTiling.PiecesAlong(run);
                    Assert.That(pieces, Is.Not.Empty, $"lot {lot}: run has no pieces");

                    // Today's piece count: enough whole nominal bays to cover the run.
                    var expectedCount = Math.Max(1, (int)Math.Ceiling(run.Length / FenceTiling.NominalPanelLength - 0.0001f));
                    Assert.That(pieces.Count, Is.EqualTo(expectedCount), $"lot {lot}: panel count");

                    // Panels compress to fit, never stretch past a bay.
                    foreach (var piece in pieces)
                    {
                        Assert.That(piece.Kind, Is.EqualTo(FencePieceKind.Panel));
                        Assert.That(piece.LengthScale, Is.LessThanOrEqualTo(1f + 0.0001f),
                            $"lot {lot}: a panel is stretched past a full bay");
                    }

                    // Together the panels span exactly the run's length.
                    var totalLength = pieces.Sum(p => p.LengthScale * FenceTiling.NominalPanelLength);
                    Assert.That(totalLength, Is.EqualTo(run.Length).Within(Tolerance),
                        $"lot {lot}: panels must cover the run exactly");

                    // Contiguous, end to end (panels are centred on their pivot).
                    var pieceLength = pieces[0].LengthScale * FenceTiling.NominalPanelLength;
                    AssertAtDistanceAlongRun(run, pieces[0].Position, pieceLength / 2f,
                        $"lot {lot}: first panel must start at the run's A end");
                    AssertAtDistanceAlongRun(run, pieces[pieces.Count - 1].Position,
                        run.Length - pieceLength / 2f,
                        $"lot {lot}: last panel must end at the run's B end");

                    for (var i = 0; i + 1 < pieces.Count; i++)
                    {
                        Assert.That(Distance(pieces[i].Position, pieces[i + 1].Position),
                            Is.EqualTo(pieceLength).Within(Tolerance),
                            $"lot {lot}: panels {i} and {i + 1} are not contiguous");
                    }
                }
            }
        }

        [Test]
        public void PiecesAlong_YawPointsTheModelLengthAxisAlongTheRun()
        {
            foreach (var (lot, runs) in RealFences())
            {
                foreach (var run in runs)
                {
                    var (dirX, dirZ) = Direction(run);
                    foreach (var piece in FenceTiling.PiecesAlong(run))
                    {
                        var radians = piece.YawDegrees * Math.PI / 180.0;
                        Assert.That(Math.Cos(radians), Is.EqualTo(dirX).Within(Tolerance), $"lot {lot}: yaw X");
                        Assert.That(-Math.Sin(radians), Is.EqualTo(dirZ).Within(Tolerance), $"lot {lot}: yaw Z");
                    }
                }
            }
        }

        [Test]
        public void PiecesAlong_DegenerateRun_YieldsNoPieces()
        {
            var point = new GridPoint(1f, 2f);
            Assert.That(FenceTiling.PiecesAlong(new FenceRun(point, point)), Is.Empty);
        }

        [Test]
        public void LayOut_PutsTheSamePanelsAsPiecesAlong_OnEveryRun()
        {
            foreach (var (lot, runs) in RealFences())
            {
                var panels = FenceTiling.LayOut(runs).Where(p => p.Kind == FencePieceKind.Panel).ToList();
                var expected = runs.SelectMany(FenceTiling.PiecesAlong).ToList();
                Assert.That(panels.Count, Is.EqualTo(expected.Count), $"lot {lot}: panel count");
                for (var i = 0; i < panels.Count; i++)
                {
                    Assert.That(Distance(panels[i].Position, expected[i].Position), Is.LessThan(Tolerance), $"lot {lot}: panel {i}");
                    Assert.That(panels[i].LengthScale, Is.EqualTo(expected[i].LengthScale).Within(Tolerance));
                    Assert.That(panels[i].YawDegrees, Is.EqualTo(expected[i].YawDegrees).Within(Tolerance));
                }
            }
        }

        [Test]
        public void LayOut_PutsALinePostBetweenEveryTwoPanelsOfARun()
        {
            foreach (var (lot, runs) in RealFences())
            {
                var linePosts = FenceTiling.LayOut(runs).Where(p => p.Kind == FencePieceKind.LinePost).ToList();
                var expected = new List<GridPoint>();
                foreach (var run in runs)
                {
                    var panels = FenceTiling.PiecesAlong(run);
                    for (var i = 0; i + 1 < panels.Count; i++)
                    {
                        expected.Add(Midpoint(panels[i].Position, panels[i + 1].Position));
                    }
                }

                Assert.That(linePosts.Count, Is.EqualTo(expected.Count), $"lot {lot}: one line post per inner joint");
                AssertSamePoints(linePosts.Select(p => p.Position), expected, $"lot {lot}: line posts");
            }
        }

        [Test]
        public void LayOut_PutsACornerPostWhereTwoRunsMeet_AndAnEndPostWhereAConnectorMeetsTheHouse()
        {
            foreach (var (lot, runs) in RealFences())
            {
                Assert.That(runs.Count, Is.EqualTo(5), $"sanity: lot {lot} has the five-run fence");
                var pieces = FenceTiling.LayOut(runs);
                var corners = pieces.Where(p => p.Kind == FencePieceKind.CornerPost).Select(p => p.Position);
                var ends = pieces.Where(p => p.Kind == FencePieceKind.EndPost).Select(p => p.Position);

                // The four joints between consecutive runs (the side runs' front ends,
                // where the connectors turn in, and the two rear corners).
                AssertSamePoints(corners, runs.Take(runs.Count - 1).Select(r => r.B).ToList(), $"lot {lot}: corner posts");

                // The two connector ends on the house (#783/#979/#829 own where those are).
                AssertSamePoints(ends, new[] { runs[0].A, runs[runs.Count - 1].B }, $"lot {lot}: end posts");
            }
        }

        [Test]
        public void LayOut_StandsExactlyOnePostOnEveryJoint()
        {
            foreach (var (lot, runs) in RealFences())
            {
                var posts = FenceTiling.LayOut(runs).Where(p => p.Kind != FencePieceKind.Panel).ToList();
                var panelCount = runs.Sum(r => FenceTiling.PiecesAlong(r).Count);
                // An open chain of panels has one more joint than it has panels.
                Assert.That(posts.Count, Is.EqualTo(panelCount + 1), $"lot {lot}: posts");
                for (var i = 0; i < posts.Count; i++)
                {
                    for (var j = i + 1; j < posts.Count; j++)
                    {
                        Assert.That(Distance(posts[i].Position, posts[j].Position), Is.GreaterThan(Tolerance),
                            $"lot {lot}: posts {i} and {j} stand on the same spot");
                    }
                }
            }
        }

        [Test]
        public void LayOut_NeverScalesAPost()
        {
            foreach (var (lot, runs) in RealFences())
            {
                foreach (var post in FenceTiling.LayOut(runs).Where(p => p.Kind != FencePieceKind.Panel))
                {
                    Assert.That(post.LengthScale, Is.EqualTo(1f), $"lot {lot}: {post.Kind} is scaled");
                }
            }
        }

        [Test]
        public void LayOut_TurnsEveryPanelAndLinePostsFinishedFaceOutOfTheYard()
        {
            // The finished face (Blender -Y) imports as model-local +Z, which yaw
            // turns to world (sin yaw, cos yaw). "Out of the yard" is away from the
            // middle of the fence's own corners.
            foreach (var (lot, runs) in RealFences())
            {
                var centre = Centroid(runs.SelectMany(r => new[] { r.A, r.B }).ToList());
                foreach (var piece in FenceTiling.LayOut(runs)
                             .Where(p => p.Kind == FencePieceKind.Panel || p.Kind == FencePieceKind.LinePost))
                {
                    var (faceX, faceZ) = LocalPlusZ(piece.YawDegrees);
                    var outward = (piece.Position.X - centre.X) * faceX + (piece.Position.Z - centre.Z) * faceZ;
                    Assert.That(outward, Is.GreaterThan(0f), $"lot {lot}: a {piece.Kind} faces into the yard");
                }
            }
        }

        [Test]
        public void LayOut_PointsEachEndPostsBodyDownItsConnector_AwayFromTheHouse()
        {
            // The end post's body runs along Blender +X from the wall, which imports
            // as model-local -X: world (-cos yaw, sin yaw).
            foreach (var (lot, runs) in RealFences())
            {
                var pieces = FenceTiling.LayOut(runs).Where(p => p.Kind == FencePieceKind.EndPost).ToList();
                var first = runs[0];
                var last = runs[runs.Count - 1];
                foreach (var (end, along) in new[] { (first.A, Direction(first)), (last.B, Negate(Direction(last))) })
                {
                    var post = pieces.Single(p => Distance(p.Position, end) < Tolerance);
                    var (bodyX, bodyZ) = LocalMinusX(post.YawDegrees);
                    Assert.That(bodyX, Is.EqualTo(along.X).Within(Tolerance), $"lot {lot}: end post body X");
                    Assert.That(bodyZ, Is.EqualTo(along.Z).Within(Tolerance), $"lot {lot}: end post body Z");
                }
            }
        }

        [Test]
        public void LayOut_TurnsEachCornerPostWithTheRunThatArrivesAtIt()
        {
            // As the Blender lay-out (dh_fences.lay_runs) does: a corner post keeps its
            // front flush with the line posts of the run that ends at it.
            foreach (var (lot, runs) in RealFences())
            {
                var corners = FenceTiling.LayOut(runs).Where(p => p.Kind == FencePieceKind.CornerPost).ToList();
                for (var i = 0; i + 1 < runs.Count; i++)
                {
                    var post = corners.Single(p => Distance(p.Position, runs[i].B) < Tolerance);
                    Assert.That(post.YawDegrees, Is.EqualTo(FenceTiling.PiecesAlong(runs[i])[0].YawDegrees).Within(Tolerance),
                        $"lot {lot}: corner {i}");
                }
            }
        }

        [Test]
        public void LayOut_OfAnL_HasTwoPanelsPerLegAndPostsAtEveryJoint()
        {
            // A hand-checked case: two 4 m legs meeting at the origin.
            var runs = new[]
            {
                new FenceRun(new GridPoint(0f, 4f), new GridPoint(0f, 0f)),
                new FenceRun(new GridPoint(0f, 0f), new GridPoint(4f, 0f)),
            };
            var pieces = FenceTiling.LayOut(runs);
            Assert.That(pieces.Count(p => p.Kind == FencePieceKind.Panel), Is.EqualTo(4));
            AssertSamePoints(pieces.Where(p => p.Kind == FencePieceKind.LinePost).Select(p => p.Position),
                new[] { new GridPoint(0f, 2f), new GridPoint(2f, 0f) }, "line posts");
            AssertSamePoints(pieces.Where(p => p.Kind == FencePieceKind.CornerPost).Select(p => p.Position),
                new[] { new GridPoint(0f, 0f) }, "corner post");
            AssertSamePoints(pieces.Where(p => p.Kind == FencePieceKind.EndPost).Select(p => p.Position),
                new[] { new GridPoint(0f, 4f), new GridPoint(4f, 0f) }, "end posts");
        }

        [Test]
        public void LayOut_OfNoRuns_IsEmpty()
        {
            Assert.That(FenceTiling.LayOut(Array.Empty<FenceRun>()), Is.Empty);
        }

        /// <summary>Every starting lot's fence, plus every lot at the level that
        /// installs its garage (#783: the garage-side connector ends at the garage).</summary>
        private static IEnumerable<(int Lot, IReadOnlyList<FenceRun> Runs)> RealFences()
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                yield return (lot.HouseId, LotFence.GeometryFor(lot));
            }

            var state = GameState.CreateNew();
            foreach (var house in state.Houses.ToList())
            {
                state.Wallet.Deposit(Doggiehood.Core.Expansion.HouseUpgradeNumbers.CostToReach(
                    HousePieces.LevelAddingPiece(HousePieceType.Garage)));
                Assert.That(state.TryUpgradeHouse(house.Id), Is.True, $"sanity: house {house.Id} gets its garage");
                yield return (house.Id, LotFence.GeometryFor(state.GetHouseLot(house.Id), state));
            }
        }

        private static (float X, float Z) Direction(FenceRun run) =>
            ((run.B.X - run.A.X) / run.Length, (run.B.Z - run.A.Z) / run.Length);

        private static (float X, float Z) Negate((float X, float Z) v) => (-v.X, -v.Z);

        private static (float X, float Z) LocalPlusZ(float yawDegrees)
        {
            var radians = yawDegrees * Math.PI / 180.0;
            return ((float)Math.Sin(radians), (float)Math.Cos(radians));
        }

        private static (float X, float Z) LocalMinusX(float yawDegrees)
        {
            var radians = yawDegrees * Math.PI / 180.0;
            return (-(float)Math.Cos(radians), (float)Math.Sin(radians));
        }

        private static float Distance(GridPoint a, GridPoint b)
        {
            var dx = a.X - b.X;
            var dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static GridPoint Midpoint(GridPoint a, GridPoint b) => new GridPoint((a.X + b.X) / 2f, (a.Z + b.Z) / 2f);

        private static GridPoint Centroid(IReadOnlyList<GridPoint> points) =>
            new GridPoint(points.Average(p => p.X), points.Average(p => p.Z));

        private static void AssertSamePoints(IEnumerable<GridPoint> actual, IReadOnlyList<GridPoint> expected, string message)
        {
            var got = actual.ToList();
            Assert.That(got.Count, Is.EqualTo(expected.Count), message + " (count)");
            foreach (var point in expected)
            {
                Assert.That(got.Any(p => Distance(p, point) < Tolerance), Is.True,
                    $"{message}: nothing at ({point.X}, {point.Z})");
            }
        }

        private static void AssertAtDistanceAlongRun(FenceRun run, GridPoint point, float expectedDistance,
            string message)
        {
            var (dirX, dirZ) = Direction(run);
            var alongDistance = (point.X - run.A.X) * dirX + (point.Z - run.A.Z) * dirZ;
            Assert.That(alongDistance, Is.EqualTo(expectedDistance).Within(Tolerance), message + " (along)");

            var offAxis = (point.X - run.A.X) * dirZ - (point.Z - run.A.Z) * dirX;
            Assert.That(offAxis, Is.EqualTo(0f).Within(Tolerance), message + " (must lie on the fence line)");
        }
    }
}
