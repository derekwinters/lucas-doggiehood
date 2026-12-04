using System;
using System.Linq;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#778: lot envelopes per lot kind, where each house sits on its
    /// lot, and rejecting a piece that would stick out of the lot.</summary>
    public class HouseLotPlacementTests
    {
        private const float Tol = 0.011f;
        private static readonly int[] AllBases = Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count).ToArray();
        private static readonly LotKind[] AllKinds = { LotKind.Starter, LotKind.Zone, LotKind.CulDeSac };

        [Test]
        public void StarterEnvelope_IsDerivedFromTheFenceAndStreetNumbers()
        {
            var e = LotEnvelopes.For(LotKind.Starter);
            Assert.AreEqual(20.25f, e.Width, 0.0001f);
            Assert.AreEqual(LotBounds.StreetCorridorInset, e.FrontDepth, 0.0001f);
            Assert.AreEqual(28f, e.RearDepth, 0.0001f);
            Assert.AreEqual(22.25f, e.Depth, 0.0001f);
        }

        [Test]
        public void ZoneEnvelope_IsTheTightestZoneLot_AndCulDeSacHasNoSideRoad()
        {
            Assert.AreEqual(20.25f, LotEnvelopes.For(LotKind.Zone).Width, 0.0001f);
            Assert.AreEqual(26f, LotEnvelopes.For(LotKind.CulDeSac).Width, 0.0001f);
            Assert.AreEqual(LotEnvelopes.For(LotKind.Starter).RearDepth, LotEnvelopes.For(LotKind.CulDeSac).RearDepth, 0.0001f);
        }

        [Test]
        public void StarterEnvelope_MatchesTheRealFenceOfAStartingLot()
        {
            // The fence's side runs of every starting lot sit exactly at the
            // envelope's width apart (the runs trace the road-aware inset quadrant).
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var runs = LotFence.GeometryFor(lot);
                var facing = HousePlacement.FrontFacing(lot);
                var across = facing.X != 0f ? runs.Select(r => r.A.Z).Concat(runs.Select(r => r.B.Z)) : runs.Select(r => r.A.X).Concat(runs.Select(r => r.B.X));
                Assert.AreEqual(LotEnvelopes.For(LotKind.Starter).Width, across.Max() - across.Min(), 0.001f, $"lot {lot.HouseId}");
            }
        }

        [Test]
        public void StarterEnvelope_MatchesTheBlenderClearances_ForEveryBase()
        {
            var stats = HousePieceFootprintTests.LoadStats();
            foreach (var baseId in AllBases)
            {
                var c = stats.GetProperty(baseId.ToString()).GetProperty("placement_garage_road_side").GetProperty("clearance");
                var cl = HouseLotPlacement.Compute(baseId, false, LotKind.Starter).Clearances;
                // Blender measured the house centred (#778); #978 moves it toward its garage-side
                // fence, so the two side clearances keep Blender's total and only split differently.
                var blenderSides = c.GetProperty("road_side_to_fence").GetSingle() + c.GetProperty("far_side_to_fence").GetSingle();
                Assert.AreEqual(blenderSides, cl.Left + cl.Right, Tol, $"base {baseId} sides");
                Assert.AreEqual(c.GetProperty("front_to_sidewalk").GetSingle(), cl.Front, Tol, $"base {baseId} front");
                Assert.AreEqual(c.GetProperty("rear_to_fence").GetSingle(), cl.Rear, Tol, $"base {baseId} rear");
            }
        }

        [Test]
        public void EveryBaseAtLevel4_FitsEveryLotKind_MirroredOrNot()
        {
            foreach (var kind in AllKinds)
            foreach (var baseId in AllBases)
            foreach (var mirrored in new[] { false, true })
            {
                var p = HouseLotPlacement.Compute(baseId, mirrored, kind);
                Assert.IsTrue(p.Fits, $"base {baseId} mirrored={mirrored} on {kind}: {p.Clearances.Left}/{p.Clearances.Right}/{p.Clearances.Front}/{p.Clearances.Rear}");
            }
        }

        [Test]
        public void Placement_SitsOneMetreFromItsGarageSideFence_FrontLineAtTheSetback()
        {
            Assert.AreEqual(1f, HouseLotPlacement.GarageSideFenceClearance, 0.0001f);
            Assert.AreEqual(3.75f, HouseLotPlacement.FrontSetback, 0.0001f);
            foreach (var kind in AllKinds)
            foreach (var baseId in AllBases)
            foreach (var mirrored in new[] { false, true })
            {
                var p = HouseLotPlacement.Compute(baseId, mirrored, kind);
                var garageSide = mirrored ? p.Clearances.Left : p.Clearances.Right;
                var openSide = mirrored ? p.Clearances.Right : p.Clearances.Left;
                Assert.AreEqual(HouseLotPlacement.GarageSideFenceClearance, garageSide, 0.0001f, $"base {baseId} {kind} mirrored={mirrored}");
                Assert.Greater(openSide, garageSide, $"base {baseId} the open side is the wide one");
                var frontLine = p.PivotDepth + HouseBases.Get(baseId).FrontLineY;
                Assert.AreEqual(LotEnvelopes.For(kind).FrontDepth + HouseLotPlacement.FrontSetback, frontLine, 0.0001f);
            }
        }

        [Test]
        public void Placement_OnARealWiderLot_StillSitsOneMetreFromItsGarageSideFence()
        {
            // #1111: the real envelope, not the kind's worst case, decides where the house stands.
            var wide = new LotEnvelope(26f, LotBounds.StreetCorridorInset, LotEnvelopes.RearFenceDepth);
            foreach (var baseId in AllBases)
            foreach (var mirrored in new[] { false, true })
            {
                var p = HouseLotPlacement.Compute(baseId, mirrored, LotKind.Zone, wide);
                var inLot = p.ToLot(HousePieces.Level4Footprint(baseId, mirrored));
                var garageSideGap = mirrored ? inLot.MinX + wide.Width / 2f : wide.Width / 2f - inLot.MaxX;
                Assert.AreEqual(HouseLotPlacement.GarageSideFenceClearance, garageSideGap, 0.0001f, $"base {baseId} mirrored {mirrored}");
                Assert.That(p.Fits, $"base {baseId} mirrored {mirrored} fits the wide lot");
            }
        }

        [Test]
        public void Placement_OnTheKindsOwnEnvelope_IsThePlacementOfThatKind()
        {
            foreach (var kind in AllKinds)
            foreach (var baseId in AllBases)
            {
                var byKind = HouseLotPlacement.Compute(baseId, false, kind);
                var byEnvelope = HouseLotPlacement.Compute(baseId, false, kind, LotEnvelopes.For(kind));
                Assert.AreEqual(byKind.PivotAcross, byEnvelope.PivotAcross, 0.0001f);
                Assert.AreEqual(byKind.PivotDepth, byEnvelope.PivotDepth, 0.0001f);
            }
        }

        [Test]
        public void FrontSetback_IsTheConceptScenesValue_NotOneOfCoresOwn()
        {
            // #852 invariant: the setback is set once, in the spec; Core and the
            // Blender concept scenes must carry the same number.
            Assert.AreEqual(ReadSceneConstant("FRONT_SETBACK"), HouseLotPlacement.FrontSetback, 0.0001f);
        }

        [Test]
        public void EveryBaseAtLevel4_FrontLineAndFrontMostPoint_MatchTheConceptScene_MirroredOrNot()
        {
            // #852: the front line sits exactly at the setback from the sidewalk's
            // outer edge, and the front-most point (steps, stoop, porch) sits at the
            // concept scene's recorded "Front -> sidewalk" distance, which is also
            // the front walkway's length.
            var stats = HousePieceFootprintTests.LoadStats();
            foreach (var kind in AllKinds)
            foreach (var baseId in AllBases)
            foreach (var mirrored in new[] { false, true })
            {
                var scene = mirrored ? "placement_garage_far_side" : "placement_garage_road_side";
                var recorded = stats.GetProperty(baseId.ToString()).GetProperty(scene)
                    .GetProperty("clearance").GetProperty("front_to_sidewalk").GetSingle();
                var p = HouseLotPlacement.Compute(baseId, mirrored, kind);
                var sidewalkOuterEdge = LotEnvelopes.For(kind).FrontDepth;
                var frontLine = p.PivotDepth + HouseBases.Get(baseId).FrontLineY;
                var label = $"base {baseId} {kind} mirrored={mirrored}";
                Assert.AreEqual(ReadSceneConstant("FRONT_SETBACK"), frontLine - sidewalkOuterEdge, 0.0001f, label + " front line");
                Assert.AreEqual(recorded, p.Clearances.Front, FrontMostTol, label + " front-most point");
            }
        }

        private const float FrontMostTol = 0.01f + 0.0001f;

        /// <summary>A plain numeric module constant (NAME = 1.23) from the concept
        /// scenes' dh_scene.py, so a test can compare it without Blender.</summary>
        private static float ReadSceneConstant(string name)
        {
            var dir = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !System.IO.Directory.Exists(System.IO.Path.Combine(dir.FullName, "art-source")))
            {
                dir = dir.Parent;
            }

            Assert.IsNotNull(dir, "art-source/ not found above the test binaries");
            var path = System.IO.Path.Combine(dir.FullName, "art-source", "blender", "dh_scene.py");
            var match = System.Text.RegularExpressions.Regex.Match(System.IO.File.ReadAllText(path),
                $@"^{name}\s*=\s*([0-9.]+)", System.Text.RegularExpressions.RegexOptions.Multiline);
            Assert.IsTrue(match.Success, $"{name} not found in dh_scene.py");
            return float.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        [Test]
        public void StarterCraftsman_OpenSideIsAboutFiveAndAHalfMetres()
        {
            var p = HouseLotPlacement.Compute(4, false, LotKind.Starter);
            Assert.AreEqual(5.76f, p.Clearances.Left, Tol);
        }

        [Test]
        public void Placement_DoesNotDependOnTheLevel()
        {
            // Nothing moves when a piece is added: placement takes no level.
            foreach (var baseId in AllBases)
            foreach (var mirrored in new[] { false, true })
            {
                var a = HouseLotPlacement.Compute(baseId, mirrored, LotKind.Starter);
                var b = HouseLotPlacement.Compute(baseId, mirrored, LotKind.Starter);
                Assert.AreEqual(a.PivotAcross, b.PivotAcross);
                Assert.AreEqual(a.PivotDepth, b.PivotDepth);
                for (var level = 2; level <= 4; level++)
                {
                    var added = HousePieces.InstalledAt(baseId, level, mirrored).Last();
                    Assert.AreEqual(PieceRejection.None, HousePieceValidator.Check(baseId, mirrored, LotKind.Starter, level - 1, added));
                    Assert.IsTrue(LotEnvelopes.For(LotKind.Starter).Contains(a.ToLot(added.Footprint)));
                }
            }
        }

        [Test]
        public void MirroredPlacement_FlipsThePivotAcross_AndKeepsTheDepth()
        {
            foreach (var baseId in AllBases)
            {
                var a = HouseLotPlacement.Compute(baseId, false, LotKind.Starter);
                var m = HouseLotPlacement.Compute(baseId, true, LotKind.Starter);
                Assert.AreEqual(-a.PivotAcross, m.PivotAcross, 0.0001f);
                Assert.AreEqual(a.PivotDepth, m.PivotDepth, 0.0001f);
            }
        }

        [Test]
        public void PieceSticking_OutOfTheLot_IsRejected_ForEachWay()
        {
            var good = HousePieces.Get(2, HousePieceType.Garage);
            var f = good.Footprint;
            Assert.AreEqual(PieceRejection.None, HousePieceValidator.Check(2, false, LotKind.Starter, 1, good));

            var wide = new HousePiece(2, HousePieceType.Garage, new HouseRect(f.MinX, f.MaxX + 5f, f.MinY, f.MaxY));
            Assert.AreEqual(PieceRejection.OutsideLot, HousePieceValidator.Check(2, false, LotKind.Starter, 1, wide));

            var deepRear = new HousePiece(2, HousePieceType.Garage, new HouseRect(f.MinX, f.MaxX, f.MinY, f.MaxY + 20f));
            Assert.AreEqual(PieceRejection.OutsideLot, HousePieceValidator.Check(2, false, LotKind.Starter, 1, deepRear));

            var overSidewalk = new HousePiece(2, HousePieceType.Garage, new HouseRect(f.MinX, f.MaxX, f.MinY - 6f, f.MaxY));
            Assert.AreEqual(PieceRejection.OutsideLot, HousePieceValidator.Check(2, false, LotKind.Starter, 1, overSidewalk));
        }

        [Test]
        public void PieceCoveringTheFrontWalkway_IsRejected()
        {
            // Base 1's door is centred; a piece parked across the door's strip
            // (inside the lot, in front of the front line) covers the walkway.
            var fl = HouseBases.Get(1).FrontLineY;
            var blocking = new HousePiece(1, HousePieceType.Garage, new HouseRect(-0.5f, 0.5f, fl - 1.5f, fl - 0.5f));
            Assert.AreEqual(PieceRejection.CoversWalkway, HousePieceValidator.Check(1, false, LotKind.Starter, 1, blocking));
        }

        [Test]
        public void AttachPoint_MustExistAndBeFree()
        {
            // The deck needs level 2 installed first? No: the path is fixed, so the
            // validator only refuses a piece that is not the next on the path.
            var deck = HousePieces.Get(1, HousePieceType.Deck);
            Assert.AreEqual(PieceRejection.NotNextOnPath, HousePieceValidator.Check(1, false, LotKind.Starter, 1, deck));
            var garage = HousePieces.Get(1, HousePieceType.Garage);
            Assert.AreEqual(PieceRejection.AttachPointTaken, HousePieceValidator.Check(1, false, LotKind.Starter, 2, garage));
            var patio = HousePieces.Get(1, HousePieceType.Patio);
            Assert.AreEqual(PieceRejection.None, HousePieceValidator.Check(1, false, LotKind.Starter, 3, patio));
        }
    }
}
