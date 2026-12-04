using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Economy;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#978: one fixed layout per lot, planned as if fully populated.
    /// Every slot is reserved before any tree, and trees take only what is left.</summary>
    public class LotLayoutTests
    {
        private static readonly int[] AllBases = Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count).ToArray();
        private static readonly LotKind[] AllKinds = { LotKind.Starter, LotKind.Zone, LotKind.CulDeSac };
        private static readonly LotSideStreet[] AllSides = { LotSideStreet.None, LotSideStreet.NegativeX, LotSideStreet.PositiveX };
        private const int SeedsPerLot = 12;

        private static IEnumerable<(LotKind kind, int baseId, LotSideStreet side, int seed)> EveryLot()
        {
            foreach (var kind in AllKinds)
            foreach (var baseId in AllBases)
            foreach (var side in AllSides)
            foreach (var seed in Enumerable.Range(0, SeedsPerLot))
            {
                if (kind == LotKind.CulDeSac && side != LotSideStreet.None) continue;
                if (kind != LotKind.CulDeSac && side == LotSideStreet.None && seed != 0) continue;
                yield return (kind, baseId, side, seed);
            }
        }

        private static readonly Dictionary<(LotKind, int, LotSideStreet, int), LotLayout> Cache =
            new Dictionary<(LotKind, int, LotSideStreet, int), LotLayout>();

        // Layouts are pure, so tests that only read one share it.
        private static LotLayout Layout((LotKind kind, int baseId, LotSideStreet side, int seed) lot)
        {
            if (!Cache.TryGetValue(lot, out var layout))
            {
                layout = LotLayout.Compute(lot.kind, lot.baseId, lot.side, lot.seed);
                Cache[lot] = layout;
            }

            return layout;
        }

        private static string Describe((LotKind kind, int baseId, LotSideStreet side, int seed) lot) =>
            $"{lot.kind} base {lot.baseId} side {lot.side} seed {lot.seed}";

        private static string Signature(LotLayout layout)
        {
            var parts = layout.Reservations.Select(r => $"{r.Kind}:{r.Shape}")
                .Concat(layout.Trees.Select(t => $"tree:{t.X},{t.Y},{t.Kind},{t.Scale},{t.IsFront}"))
                .Concat(new[] { $"pool:{layout.PoolSlot.Shape},{layout.PoolSlot.YawDegrees}", $"mirrored:{layout.Mirrored}" });
            return string.Join("|", parts);
        }

        private static bool IsHousePart(LotReservationKind kind) =>
            kind == LotReservationKind.HouseBase || kind == LotReservationKind.Garage
            || kind == LotReservationKind.Deck || kind == LotReservationKind.Patio;

        private static bool IsFence(LotReservationKind kind) =>
            kind == LotReservationKind.FenceLine || kind == LotReservationKind.FenceConnector;

        private static bool IsYardSlot(LotReservationKind kind) =>
            kind == LotReservationKind.ComfortSpot || kind == LotReservationKind.PoolSlot || kind == LotReservationKind.ToySlot;

        // ---- determinism -------------------------------------------------

        [Test]
        public void Layout_IsIdenticalAcrossRepeatedCalls_ForTheSameLotBaseAndSeed()
        {
            foreach (var lot in EveryLot())
            {
                var a = LotLayout.Compute(lot.kind, lot.baseId, lot.side, lot.seed);
                var b = LotLayout.Compute(lot.kind, lot.baseId, lot.side, lot.seed);
                Assert.AreEqual(Signature(a), Signature(b), Describe(lot));
            }
        }

        [Test]
        public void SeedFor_IsAPureFunctionOfTheHouseId_AndDiffersBetweenHouses()
        {
            Assert.AreEqual(LotLayout.SeedFor(7), LotLayout.SeedFor(7));
            Assert.AreNotEqual(LotLayout.SeedFor(7), LotLayout.SeedFor(8));
        }

        // ---- order and overlap -------------------------------------------

        [Test]
        public void Layout_ReservesInOrder_HouseThenYardPathsThenFenceThenComfortPoolAndSixToys()
        {
            var expected = new List<LotReservationKind>
            {
                LotReservationKind.HouseBase, LotReservationKind.Garage, LotReservationKind.Deck, LotReservationKind.Patio,
                LotReservationKind.BackDoorSpot,
                LotReservationKind.Driveway, LotReservationKind.Walkway,
                LotReservationKind.FenceLine, LotReservationKind.FenceLine, LotReservationKind.FenceLine,
                LotReservationKind.FenceConnector, LotReservationKind.FenceConnector,
                LotReservationKind.ComfortSpot, LotReservationKind.PoolSlot,
            };
            expected.AddRange(Enumerable.Repeat(LotReservationKind.ToySlot, LotLayout.ToySlotCount));
            Assert.AreEqual(6, LotLayout.ToySlotCount);

            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                CollectionAssert.AreEqual(expected, layout.Reservations.Select(r => r.Kind).ToList(), Describe(lot));
            }
        }

        [Test]
        public void Reservations_DoNotOverlapEachOther_TheHouseParts_OrTheFenceLine()
        {
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                var all = layout.Reservations;
                for (var i = 0; i < all.Count; i++)
                for (var j = i + 1; j < all.Count; j++)
                {
                    var a = all[i];
                    var b = all[j];
                    // The three fence strips meet at the back corners, and the connectors (#1116) meet
                    // the side strips; they are one fence line.
                    if (IsFence(a.Kind) && IsFence(b.Kind)) continue;
                    // A connector ends at a wall or porch edge (#783), so it runs under the roof
                    // overhang that the house part outlines include, never over a yard slot.
                    if (a.Kind == LotReservationKind.FenceConnector || b.Kind == LotReservationKind.FenceConnector)
                    {
                        var other = a.Kind == LotReservationKind.FenceConnector ? b : a;
                        if (IsYardSlot(other.Kind) || other.Kind == LotReservationKind.BackDoorSpot)
                        {
                            Assert.IsFalse(a.Shape.Overlaps(b.Shape), $"{Describe(lot)}: {a.Kind}[{i}] overlaps {b.Kind}[{j}]");
                        }

                        continue;
                    }

                    var mustBeClear =
                        a.Kind == LotReservationKind.FenceLine || b.Kind == LotReservationKind.FenceLine
                        || IsYardSlot(a.Kind) || IsYardSlot(b.Kind)
                        || (a.Kind == LotReservationKind.Driveway && b.Kind == LotReservationKind.Walkway);
                    // The comfort spot sits ON the patio (#967): it uses no extra yard space.
                    var comfortOnPatio =
                        (a.Kind == LotReservationKind.ComfortSpot && b.Kind == LotReservationKind.Patio)
                        || (b.Kind == LotReservationKind.ComfortSpot && a.Kind == LotReservationKind.Patio);
                    if (!mustBeClear || comfortOnPatio) continue;
                    Assert.IsFalse(a.Shape.Overlaps(b.Shape), $"{Describe(lot)}: {a.Kind}[{i}] overlaps {b.Kind}[{j}]");
                }
            }
        }

        [Test]
        public void YardTrees_NeverOverlapAnyInstallablePiece_AndTheFrontWalkwayNeverCrossesOne()
        {
            // #783: the pieces are drawn, so whatever level a house is at, its trees and
            // its front walkway already keep clear of every piece it can ever have.
            var pieceTypes = new[] { HousePieceType.Garage, HousePieceType.Deck, HousePieceType.Patio };
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                var pieces = pieceTypes
                    .Select(t => LotShape.Rect(layout.Placement.ToLot(HousePieces.Get(layout.BaseId, t, layout.Mirrored).Footprint)))
                    .ToList();
                var walkway = layout.Reservations.Single(r => r.Kind == LotReservationKind.Walkway).Shape;
                foreach (var piece in pieces)
                {
                    Assert.IsFalse(walkway.Overlaps(piece), $"{Describe(lot)}: the front walkway crosses a piece at {piece}");
                    foreach (var tree in layout.Trees)
                    {
                        Assert.IsFalse(LotShape.Circle(tree.X, tree.Y, YardLandscaping.TreeFootprintRadius).Overlaps(piece),
                            $"{Describe(lot)}: tree at ({tree.X},{tree.Y}) overlaps a piece at {piece}");
                    }
                }
            }
        }

        [Test]
        public void ComfortSpot_SitsInsideThePatio()
        {
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                var patio = layout.Reservations.First(r => r.Kind == LotReservationKind.Patio).Shape.Bounds;
                var spot = layout.Reservations.First(r => r.Kind == LotReservationKind.ComfortSpot).Shape.Bounds;
                Assert.IsTrue(patio.Contains(spot), Describe(lot));
            }
        }

        /// <summary>#967: <b>Invariant — a comfort item never overlaps the house, its pieces,
        /// or the deck-stair landing.</b> Each comfort item, at its own size with its long
        /// side across the patio, lies wholly on the patio, flush in the reserved corner,
        /// inside the reservation, and clear of the base, garage (back step included), deck,
        /// stair landing, back-door spot and fence connectors, on every base, mirror state
        /// and seed. Nothing is shrunk or moved to make this pass.</summary>
        [Test]
        public void EveryComfortItem_LiesOnThePatio_ClearOfTheHouseItsPiecesAndTheStairLanding()
        {
            var failures = new List<string>();
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                var patio = Part(layout, LotReservationKind.Patio);
                var reserve = Part(layout, LotReservationKind.ComfortSpot);
                var landing = layout.Placement.ToLot(HousePieces.StairLanding(lot.baseId, layout.Mirrored));
                var keepOff = layout.Reservations
                    .Where(r => r.Kind == LotReservationKind.HouseBase || r.Kind == LotReservationKind.Garage
                        || r.Kind == LotReservationKind.Deck || r.Kind == LotReservationKind.BackDoorSpot
                        || r.Kind == LotReservationKind.FenceConnector)
                    .Append(new LotReservation(LotReservationKind.Patio, LotShape.Rect(landing)))
                    .ToList();

                foreach (var model in Doggiehood.Core.Art.ComfortItemModels.All)
                {
                    var spot = layout.ComfortSpotFor(model.ItemName);
                    var at = $"{Describe(lot)} {model.ItemName}";
                    Assert.AreEqual(model.FootprintX, spot.MaxX - spot.MinX, 0.0001f, at + ": long side across the patio");
                    Assert.AreEqual(model.FootprintZ, spot.MaxY - spot.MinY, 0.0001f, at);
                    if (!patio.Contains(spot)) failures.Add(at + " leaves the patio");
                    if (!reserve.Contains(spot)) failures.Add(at + " leaves the reserved comfort spot");
                    foreach (var other in keepOff.Where(o => o.Shape.Overlaps(LotShape.Rect(spot))))
                    {
                        failures.Add($"{at} overlaps {(other.Shape.Bounds.Equals(landing) ? "the stair landing" : other.Kind.ToString())}");
                    }
                }
            }

            Assert.IsEmpty(failures, string.Join("; ", failures.Take(10)));
        }

        /// <summary>#967: the comfort spot is in the patio corner next to the house: every
        /// item sits flush against the patio's house-side edge and one of its ends, in the
        /// same corner as the reservation, which is as big as the largest item.</summary>
        [Test]
        public void TheComfortSpot_IsFlushInThePatioCornerNextToTheHouse_SizedToTheLargestItem()
        {
            Assert.AreEqual(Doggiehood.Core.Art.ComfortItemModels.All.Max(m => m.FootprintX), LotLayout.ComfortReserveWidth, 0.0001f);
            Assert.AreEqual(Doggiehood.Core.Art.ComfortItemModels.All.Max(m => m.FootprintZ), LotLayout.ComfortReserveDepth, 0.0001f);
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                var patio = Part(layout, LotReservationKind.Patio);
                var baseRect = Part(layout, LotReservationKind.HouseBase);
                var reserve = Part(layout, LotReservationKind.ComfortSpot);
                var houseSideX = Math.Abs(patio.MinX - baseRect.CenterX) < Math.Abs(patio.MaxX - baseRect.CenterX)
                    ? patio.MinX : patio.MaxX;
                foreach (var spot in Doggiehood.Core.Art.ComfortItemModels.All
                    .Select(m => layout.ComfortSpotFor(m.ItemName)).Append(reserve))
                {
                    var flushX = Math.Abs(spot.MinX - houseSideX) < 0.0001f || Math.Abs(spot.MaxX - houseSideX) < 0.0001f;
                    Assert.IsTrue(flushX, $"{Describe(lot)}: on the patio's house-side edge");
                    var flushMinY = Math.Abs(spot.MinY - patio.MinY) < 0.0001f;
                    var flushMaxY = Math.Abs(spot.MaxY - patio.MaxY) < 0.0001f;
                    Assert.IsTrue(flushMinY || flushMaxY, $"{Describe(lot)}: against an end of the patio");
                    Assert.AreEqual(Math.Abs(reserve.MinY - patio.MinY) < 0.0001f, flushMinY, $"{Describe(lot)}: the reserved corner");
                }
            }
        }

        private static HouseRect Part(LotLayout layout, LotReservationKind kind) =>
            layout.Reservations.First(r => r.Kind == kind).Shape.Bounds;

        [Test]
        public void ToySlots_AreSixClearCirclesOneAndAHalfMetresAcross()
        {
            Assert.AreEqual(1.5f, LotLayout.ToySlotDiameter, 0.0001f);
            foreach (var lot in EveryLot())
            {
                var toys = Layout(lot)
                    .Reservations.Where(r => r.Kind == LotReservationKind.ToySlot).ToList();
                Assert.AreEqual(LotLayout.ToySlotCount, toys.Count, Describe(lot));
                foreach (var toy in toys)
                {
                    Assert.IsTrue(toy.Shape.IsCircle, Describe(lot));
                    Assert.AreEqual(LotLayout.ToySlotDiameter / 2f, toy.Shape.Radius, 0.0001f);
                }
            }
        }

        // ---- the back-door spot (#1116) -----------------------------------

        [Test]
        public void BackDoorSpot_IsReserved_AndNoTreePoolToyOrComfortSlotOverlapsIt_OnEveryBaseMirrorAndSeed()
        {
            var mirrorsSeen = new HashSet<bool>();
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                mirrorsSeen.Add(layout.Mirrored);

                var reserved = layout.Reservations.Where(r => r.Kind == LotReservationKind.BackDoorSpot).ToList();
                Assert.AreEqual(1, reserved.Count, Describe(lot));
                var spot = reserved[0].Shape;
                Assert.IsTrue(spot.IsCircle, Describe(lot));
                Assert.AreEqual(layout.BackDoorSpot.X, spot.CenterX, 0.0001f, Describe(lot));
                Assert.AreEqual(layout.BackDoorSpot.Z, spot.CenterY, 0.0001f, Describe(lot));
                Assert.AreEqual(LotLayout.BackDoorSpotRadius, spot.Radius, 0.0001f, Describe(lot));

                foreach (var slot in layout.Reservations.Where(r => IsYardSlot(r.Kind)))
                {
                    Assert.IsFalse(slot.Shape.Overlaps(spot), $"{Describe(lot)}: {slot.Kind} overlaps the back-door spot");
                }

                foreach (var tree in layout.Trees)
                {
                    var canopy = LotShape.Circle(tree.X, tree.Y, YardLandscaping.TreeFootprintRadius);
                    Assert.IsFalse(canopy.Overlaps(spot), $"{Describe(lot)}: tree at ({tree.X},{tree.Y}) overlaps the back-door spot");
                }
            }

            CollectionAssert.AreEquivalent(new[] { false, true }, mirrorsSeen.ToList(), "both mirror states are covered");
        }

        // ---- the fence connectors (#1116) ----------------------------------

        [Test]
        public void FenceConnectors_AreReservedFromTheFencedHousesOutlineToTheSideFences_AndNoTreeOrSlotOverlapsThem()
        {
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                var half = layout.Envelope.Width / 2f;
                var baseRect = layout.Reservations.First(r => r.Kind == LotReservationKind.HouseBase).Shape.Bounds;
                var connectors = layout.Reservations.Where(r => r.Kind == LotReservationKind.FenceConnector)
                    .Select(r => r.Shape).OrderBy(s => s.CenterX).ToList();
                Assert.AreEqual(2, connectors.Count, Describe(lot));

                // #783: a fenced house always has its garage, so the connectors run from the side
                // fences to its level-4 fence outline: the garage's outer wall and the far side
                // wall or porch edge.
                var outline = layout.Placement.ToLot(
                    HousePieces.FenceOutline(layout.BaseId, HousePieces.LastPieceLevel, layout.Mirrored));
                var low = connectors[0].Bounds;
                var high = connectors[1].Bounds;
                Assert.AreEqual(-half, low.MinX, 0.0001f, Describe(lot));
                Assert.AreEqual(outline.MinX, low.MaxX, 0.0001f, Describe(lot));
                Assert.AreEqual(outline.MaxX, high.MinX, 0.0001f, Describe(lot));
                Assert.AreEqual(half, high.MaxX, 0.0001f, Describe(lot));
                foreach (var c in new[] { low, high })
                {
                    var midDepth = (baseRect.MinY + baseRect.MaxY) / 2f;
                    Assert.AreEqual(midDepth - LotLayout.FenceLineClearance, c.MinY, 0.0001f, Describe(lot));
                    Assert.AreEqual(midDepth + LotLayout.FenceLineClearance, c.MaxY, 0.0001f, Describe(lot));
                }

                foreach (var connector in connectors)
                {
                    foreach (var slot in layout.Reservations.Where(r => IsYardSlot(r.Kind) || r.Kind == LotReservationKind.BackDoorSpot))
                    {
                        Assert.IsFalse(slot.Shape.Overlaps(connector), $"{Describe(lot)}: {slot.Kind} overlaps a fence connector");
                    }

                    foreach (var tree in layout.Trees)
                    {
                        Assert.IsFalse(LotShape.Circle(tree.X, tree.Y, YardLandscaping.TreeFootprintRadius).Overlaps(connector),
                            $"{Describe(lot)}: tree at ({tree.X},{tree.Y}) overlaps a fence connector");
                    }
                }
            }
        }

        // ---- walking from the back door (#1116) -------------------------

        /// <summary>The four ways a lot can lie under the world's walk grid: YardPath anchors
        /// its grid at the back yard's world min corner, which is one of the lot's four corners.</summary>
        private static readonly (float sx, float sy)[] GridAnchors = { (1f, 1f), (-1f, 1f), (1f, -1f), (-1f, -1f) };

        private const int PoolEntryAngles = PoolVisit.EntryAngleCandidates;

        private static GridPoint Flip(float x, float y, (float sx, float sy) a) => new GridPoint(a.sx * x, a.sy * y);

        private static LotRect Flip(HouseRect r, (float sx, float sy) a) => new LotRect(
            Math.Min(a.sx * r.MinX, a.sx * r.MaxX), Math.Max(a.sx * r.MinX, a.sx * r.MaxX),
            Math.Min(a.sy * r.MinY, a.sy * r.MaxY), Math.Max(a.sy * r.MinY, a.sy * r.MaxY));

        /// <summary>The back yard a dog walks in, as YardPath.RegionFor builds it in the world,
        /// in lot space flipped to <paramref name="a"/>: the house parts, the fence (side runs,
        /// rear run and the two connectors), the back trees and the pool.</summary>
        private static BackYardRegion RegionInLotSpace(LotLayout layout, (float sx, float sy) a)
        {
            var half = layout.Envelope.Width / 2f;
            var rear = layout.Envelope.RearDepth;
            var parts = layout.Reservations.Where(r => IsHousePart(r.Kind)).Select(r => r.Shape.Bounds).ToList();
            var baseRect = parts[0];
            var midDepth = (baseRect.MinY + baseRect.MaxY) / 2f;
            var fence = new[]
            {
                new FenceRun(Flip(baseRect.MinX, midDepth, a), Flip(-half, midDepth, a)),
                new FenceRun(Flip(-half, midDepth, a), Flip(-half, rear, a)),
                new FenceRun(Flip(-half, rear, a), Flip(half, rear, a)),
                new FenceRun(Flip(half, rear, a), Flip(half, midDepth, a)),
                new FenceRun(Flip(half, midDepth, a), Flip(baseRect.MaxX, midDepth, a)),
            };
            var obstacles = layout.Trees.Where(t => !t.IsFront)
                .Select(t => new YardObstacle(Flip(t.X, t.Y, a), YardLandscaping.TreeFootprintRadius))
                .ToList();
            // #926: the pool as its drawn model's whole footprint rectangle, steps included.
            var pool = new[] { Flip(layout.PoolSlot.Footprint, a) };
            var yard = Flip(new HouseRect(-half + LotLayout.FenceLineClearance, half - LotLayout.FenceLineClearance,
                layout.BackYardMinY, rear - LotLayout.FenceLineClearance), a);
            return new BackYardRegion(yard, parts.Select(p => Flip(p, a)).ToList(), fence, obstacles, pool,
                Flip(layout.BackDoorSpot.X, layout.BackDoorSpot.Z, a));
        }

        [Test]
        public void FromTheBackDoor_TheDogCanWalkToItsPoolEveryToySlotAndTheComfortSpot_OnEveryLayoutAndGrid()
        {
            var failures = new List<string>();
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                foreach (var a in GridAnchors)
                {
                    var region = RegionInLotSpace(layout, a);
                    var reach = YardPath.ReachFrom(region, region.BackDoor);

                    // Every adult that fits the pool reaches one of the rim spots round the drawn
                    // model's real water (#926), as PoolVisit tries them.
                    var slot = layout.PoolSlot;
                    var water = PoolWater.For(slot.Shape, Flip(slot.Pivot.X, slot.Pivot.Z, a),
                        Flip(slot.StepsDirection.X, slot.StepsDirection.Z, a));
                    foreach (Breed breed in Enum.GetValues(typeof(Breed)))
                    {
                        if (!PoolSwim.Fits(water, breed)) continue;
                        var spots = PoolSwim.RimSpots(water, breed, region.BackDoor);
                        Assert.AreEqual(PoolEntryAngles, spots.Length);
                        var swims = spots.Any(reach.CanReach);
                        if (!swims) failures.Add($"{Describe(lot)} grid {a}: no rim spot of the pool for a {breed}");
                    }

                    foreach (var toy in layout.Reservations.Where(r => r.Kind == LotReservationKind.ToySlot))
                    {
                        if (!reach.CanReach(Flip(toy.Shape.CenterX, toy.Shape.CenterY, a)))
                            failures.Add($"{Describe(lot)} grid {a}: toy slot ({toy.Shape.CenterX},{toy.Shape.CenterY})");
                    }

                    if (!layout.ComfortApproaches.Any(p => reach.CanReach(Flip(p.X, p.Z, a))))
                        failures.Add($"{Describe(lot)} grid {a}: the comfort spot");
                }
            }

            Assert.IsEmpty(failures, $"{failures.Count} unreachable: " + string.Join("; ", failures.Take(10)));
        }

        [Test]
        public void ComfortApproaches_StandJustOffThePatioBesideTheComfortSpot()
        {
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                var comfort = layout.Reservations.Single(r => r.Kind == LotReservationKind.ComfortSpot).Shape;
                var patio = layout.Reservations.Single(r => r.Kind == LotReservationKind.Patio).Shape.Bounds;
                Assert.AreEqual(2, layout.ComfortApproaches.Count, Describe(lot));
                foreach (var p in layout.ComfortApproaches)
                {
                    // #967: straight out from the spot's centre line, ComfortApproachGap off the patio.
                    var offX = Math.Min(Math.Abs(p.X - patio.MinX), Math.Abs(p.X - patio.MaxX));
                    var offY = Math.Min(Math.Abs(p.Z - patio.MinY), Math.Abs(p.Z - patio.MaxY));
                    var acrossX = Math.Abs(p.Z - comfort.CenterY) < 0.0001f;
                    var acrossY = Math.Abs(p.X - comfort.CenterX) < 0.0001f;
                    Assert.IsTrue(acrossX || acrossY, $"{Describe(lot)}: approach {p} is straight out from the spot");
                    Assert.AreEqual(LotLayout.ComfortApproachGap, acrossX ? offX : offY, 0.0001f, Describe(lot));
                    var outside = p.X < patio.MinX || p.X > patio.MaxX || p.Z < patio.MinY || p.Z > patio.MaxY;
                    Assert.IsTrue(outside, $"{Describe(lot)}: approach {p} is off the patio");
                }
            }
        }

        [Test]
        public void BackDoorSpot_KeepsTheYardPathsStartingCellOpen_ClearOfEveryBackTree()
        {
            // The dog's yard path starts in the grid cell the spot falls in; that cell's centre
            // is at most half a cell diagonal from the spot and must keep CellClearance from a tree.
            Assert.GreaterOrEqual(LotLayout.BackDoorSpotRadius, YardPath.CellClearance + YardPath.CellHalfDiagonal);
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                foreach (var tree in layout.Trees.Where(t => !t.IsFront))
                {
                    var dx = tree.X - layout.BackDoorSpot.X;
                    var dy = tree.Y - layout.BackDoorSpot.Z;
                    var distance = (float)Math.Sqrt(dx * dx + dy * dy);
                    Assert.GreaterOrEqual(distance + 0.0001f,
                        YardLandscaping.TreeFootprintRadius + YardPath.CellClearance + YardPath.CellHalfDiagonal,
                        $"{Describe(lot)}: tree at ({tree.X},{tree.Y}) closes the back door's grid cell");
                }
            }
        }

        // ---- trees -------------------------------------------------------

        [Test]
        public void Trees_NeverOverlapAReservedSlot_TheDrivewayOrTheWalkway_FilledOrEmpty()
        {
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                foreach (var tree in layout.Trees)
                {
                    var canopy = LotShape.Circle(tree.X, tree.Y, YardLandscaping.TreeFootprintRadius);
                    foreach (var reservation in layout.Reservations)
                    {
                        Assert.IsFalse(canopy.Overlaps(reservation.Shape),
                            $"{Describe(lot)}: tree at ({tree.X},{tree.Y}) overlaps {reservation.Kind}");
                    }
                }
            }
        }

        [Test]
        public void Trees_StayInsideTheLot_KeepTheirSpacing_AndTheirCounts()
        {
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                var envelope = LotEnvelopes.For(lot.kind);
                var front = layout.Trees.Count(t => t.IsFront);
                var back = layout.Trees.Count(t => !t.IsFront);
                Assert.That(front, Is.InRange(YardLandscaping.FrontSelectMin, YardLandscaping.FrontSelectMax), Describe(lot));
                Assert.That(back, Is.InRange(YardLandscaping.BackSelectMin, YardLandscaping.BackSelectMax), Describe(lot));
                foreach (var tree in layout.Trees)
                {
                    Assert.That(tree.Scale, Is.InRange(YardTreePlacement.BaselineScale, YardLandscaping.MaxTreeScaleVariance));
                    Assert.IsTrue(envelope.Contains(new HouseRect(
                        tree.X - YardLandscaping.TreeFootprintRadius, tree.X + YardLandscaping.TreeFootprintRadius,
                        tree.Y - YardLandscaping.TreeFootprintRadius, tree.Y + YardLandscaping.TreeFootprintRadius)), Describe(lot));
                }

                for (var i = 0; i < layout.Trees.Count; i++)
                for (var j = i + 1; j < layout.Trees.Count; j++)
                {
                    var dx = layout.Trees[i].X - layout.Trees[j].X;
                    var dy = layout.Trees[i].Y - layout.Trees[j].Y;
                    Assert.GreaterOrEqual(Math.Sqrt(dx * dx + dy * dy), YardLandscaping.MinSpacing - 0.0001, Describe(lot));
                }
            }
        }

        [Test]
        public void Trees_AreIdenticalBeforeAndAfterTheHouseIsBuiltAndUpgraded()
        {
            // The walkway and driveway are reserved whether or not a house exists (#719).
            var state = GameState.CreateNew();
            var house = state.Houses.First();
            var before = Signature(LotLayout.For(state, house.Id, LotSideStreet.PositiveX));

            house.MarkVacant();
            house.MarkOccupied();
            while (house.Level < 4) house.RaiseLevel();
            var after = Signature(LotLayout.For(state, house.Id, LotSideStreet.PositiveX));

            Assert.AreEqual(before, after);
        }

        // ---- fit ---------------------------------------------------------

        [Test]
        public void EveryBaseOnEveryLotKind_HoldsItsWholeLayout_NothingShrunkOrMoved()
        {
            var shapesSeen = new HashSet<PoolShape>();
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                shapesSeen.Add(layout.PoolSlot.Shape);

                var model = PoolModels.For(layout.PoolSlot.Shape);
                var footprint = layout.PoolSlot.Footprint;
                var yawQuarter = Math.Abs(layout.PoolSlot.YawDegrees % 180f) > 1f;
                var wantWidth = yawQuarter ? model.FootprintDepth : model.FootprintWidth;
                var wantDepth = yawQuarter ? model.FootprintWidth : model.FootprintDepth;
                Assert.AreEqual(wantWidth, footprint.MaxX - footprint.MinX, 0.0001f, Describe(lot));
                Assert.AreEqual(wantDepth, footprint.MaxY - footprint.MinY, 0.0001f, Describe(lot));

                var envelope = LotEnvelopes.For(lot.kind);
                foreach (var r in layout.Reservations.Where(r => IsYardSlot(r.Kind)))
                {
                    Assert.IsTrue(envelope.Contains(r.Shape.Bounds), $"{Describe(lot)}: {r.Kind} outside the lot");
                    Assert.GreaterOrEqual(r.Shape.Bounds.MinY, layout.BackYardMinY - 0.0001f, $"{Describe(lot)}: {r.Kind} not in the back yard");
                }
            }

            Assert.Contains(PoolShape.Round, shapesSeen.ToList());
            Assert.Contains(PoolShape.Oval, shapesSeen.ToList());
        }

        // ---- the pool slot ---------------------------------------------

        [Test]
        public void PoolModels_HaveTheApprovedFootprints()
        {
            Assert.AreEqual(5.21f, PoolModels.For(PoolShape.Round).FootprintWidth, 0.0001f);
            // #926: the exports' own figures (pool_<shape>_stats.json), not rounded.
            Assert.AreEqual(5.9921f, PoolModels.For(PoolShape.Round).FootprintDepth, 0.0001f);
            Assert.AreEqual(6.21f, PoolModels.For(PoolShape.Oval).FootprintWidth, 0.0001f);
            Assert.AreEqual(3.965f, PoolModels.For(PoolShape.Oval).FootprintDepth, 0.0001f);
        }

        [Test]
        public void PoolShape_IsDecidedByTheLayoutSeed_NotAtDelivery()
        {
            var shapes = Enumerable.Range(0, 40)
                .Select(seed => LotLayout.Compute(LotKind.Starter, 4, LotSideStreet.PositiveX, seed).PoolSlot.Shape)
                .Distinct().ToList();
            CollectionAssert.AreEquivalent(new[] { PoolShape.Round, PoolShape.Oval }, shapes);

            var a = LotLayout.Compute(LotKind.Starter, 4, LotSideStreet.PositiveX, 3).PoolSlot;
            var b = LotLayout.Compute(LotKind.Starter, 4, LotSideStreet.PositiveX, 3).PoolSlot;
            Assert.AreEqual(a.Shape, b.Shape);
        }

        [Test]
        public void PoolPlacement_ReturnsTheSlotsPositionAndShape_NotASearchResult()
        {
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                var placement = PoolPlacement.SlotFor(layout);
                Assert.AreEqual(layout.PoolSlot.Shape, placement.Shape, Describe(lot));
                Assert.AreEqual(layout.PoolSlot.CenterX, placement.CenterX, 0.0001f, Describe(lot));
                Assert.AreEqual(layout.PoolSlot.CenterY, placement.CenterY, 0.0001f, Describe(lot));
                Assert.AreEqual(layout.PoolSlot.YawDegrees, placement.YawDegrees, 0.0001f, Describe(lot));
            }
        }

        // ---- the pool model in its slot (#926) ---------------------------

        [Test]
        public void ThePoolModel_IsDrawnInsideItsSlot_ItsFootprintCentredOnIt()
        {
            // Invariant (#926): the drawn pool stays inside its reserved slot. The model's
            // footprint, steps included, measured from its pivot and the way its steps face,
            // is exactly the slot's footprint.
            var turnedSeen = false;
            foreach (var lot in EveryLot())
            {
                var slot = Layout(lot).PoolSlot;
                var model = PoolModels.For(slot.Shape);
                var steps = slot.StepsDirection;
                var across = new GridPoint(-steps.Z, steps.X);
                var corners = new List<GridPoint>();
                foreach (var along in new[] { model.StepsReach, -model.BackReach })
                foreach (var side in new[] { model.FootprintWidth / 2f, -model.FootprintWidth / 2f })
                {
                    corners.Add(new GridPoint(
                        slot.Pivot.X + steps.X * along + across.X * side,
                        slot.Pivot.Z + steps.Z * along + across.Z * side));
                }

                Assert.AreEqual(slot.Footprint.MinX, corners.Min(c => c.X), 0.0005f, Describe(lot));
                Assert.AreEqual(slot.Footprint.MaxX, corners.Max(c => c.X), 0.0005f, Describe(lot));
                Assert.AreEqual(slot.Footprint.MinY, corners.Min(c => c.Z), 0.0005f, Describe(lot));
                Assert.AreEqual(slot.Footprint.MaxY, corners.Max(c => c.Z), 0.0005f, Describe(lot));
                Assert.AreEqual(model.PivotOffsetFromCentre,
                    (float)Math.Sqrt(Math.Pow(slot.Pivot.X - slot.CenterX, 2) + Math.Pow(slot.Pivot.Z - slot.CenterY, 2)),
                    0.0005f, $"{Describe(lot)}: the pivot is off the slot's centre by the steps' overhang");
                turnedSeen |= Math.Abs(slot.YawDegrees) > 1f;
            }

            Assert.IsTrue(turnedSeen, "some lot turns its pool a quarter");
        }

        [Test]
        public void ThePoolSlot_SkipsASpotThatWouldLeaveFewerThanSixReachableToySlots()
        {
            // #926: with the oval's real footprint as the walk obstacle, its best spot on these
            // lots leaves room for only 4-5 reachable toy slots; the layout takes the next best.
            var tight = new[]
            {
                (LotKind.Starter, 7, LotSideStreet.None, 0),
                (LotKind.Starter, 7, LotSideStreet.NegativeX, 2),
                (LotKind.Zone, 7, LotSideStreet.PositiveX, 7),
                (LotKind.Zone, 10, LotSideStreet.PositiveX, 10),
                (LotKind.Zone, 4, LotSideStreet.PositiveX, 5),
            };
            foreach (var lot in tight)
            {
                LotLayout layout = null;
                Assert.DoesNotThrow(() => layout = Layout(lot), Describe(lot));
                Assert.AreEqual(PoolShape.Oval, layout.PoolSlot.Shape, Describe(lot));
                Assert.AreEqual(LotLayout.ToySlotCount,
                    layout.Reservations.Count(r => r.Kind == LotReservationKind.ToySlot), Describe(lot));
            }
        }

        [Test]
        public void ThePoolsSteps_FaceTheStreetSideAtYawZero_AndTheHouseInAQuarterTurnedSlot()
        {
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                var slot = layout.PoolSlot;
                var steps = slot.StepsDirection;
                if (Math.Abs(slot.YawDegrees) < 1f)
                {
                    Assert.AreEqual(0f, steps.X, 0.0001f, Describe(lot));
                    Assert.AreEqual(-1f, steps.Z, 0.0001f, $"{Describe(lot)}: drawn as authored, steps toward the street side");
                    continue;
                }

                var house = layout.Reservations.First(r => r.Kind == LotReservationKind.HouseBase).Shape.Bounds;
                Assert.AreEqual(0f, steps.Z, 0.0001f, Describe(lot));
                Assert.AreEqual(Math.Sign(house.CenterX - slot.CenterX) >= 0 ? 1f : -1f, steps.X, 0.0001f,
                    $"{Describe(lot)}: a quarter-turned pool's steps face the house");
                Assert.AreEqual(steps.X > 0f ? 90f : -90f, slot.YawDegrees, 0.0001f, Describe(lot));
            }
        }

        // ---- garage side -------------------------------------------------

        [Test]
        public void Garage_IsOnTheNeighbourSide_AwayFromTheSideStreet_OnZoneLots()
        {
            // Starter lots are the exception: they are never mirrored (#1034).
            foreach (var kind in new[] { LotKind.Zone })
            foreach (var baseId in AllBases)
            {
                var sideStreetNegative = LotLayout.Compute(kind, baseId, LotSideStreet.NegativeX, 0);
                var garage = sideStreetNegative.Reservations.First(r => r.Kind == LotReservationKind.Garage).Shape.Bounds;
                var baseRect = sideStreetNegative.Reservations.First(r => r.Kind == LotReservationKind.HouseBase).Shape.Bounds;
                Assert.IsFalse(sideStreetNegative.Mirrored, $"base {baseId}: garage on +X, away from a -X side street");
                Assert.Greater(garage.CenterX, baseRect.CenterX);

                var sideStreetPositive = LotLayout.Compute(kind, baseId, LotSideStreet.PositiveX, 0);
                var garage2 = sideStreetPositive.Reservations.First(r => r.Kind == LotReservationKind.Garage).Shape.Bounds;
                var base2 = sideStreetPositive.Reservations.First(r => r.Kind == LotReservationKind.HouseBase).Shape.Bounds;
                Assert.IsTrue(sideStreetPositive.Mirrored, $"base {baseId}: garage on -X, away from a +X side street");
                Assert.Less(garage2.CenterX, base2.CenterX);
            }
        }

        // The four starter lots: lot n holds base n. Lots 1 (north-east) and 4 (south-west)
        // have their side street on the +X side, lots 2 and 3 on the -X side (#1034).
        private static readonly (int baseId, LotSideStreet side)[] StarterLots =
        {
            (1, LotSideStreet.PositiveX),
            (2, LotSideStreet.NegativeX),
            (3, LotSideStreet.NegativeX),
            (4, LotSideStreet.PositiveX),
        };

        [Test]
        public void AStarterHouse_IsNeverMirrored_WhicheverSideItsSideStreetIsOn()
        {
            // Invariant (#1034): a starter house is never mirrored.
            foreach (var (baseId, side) in StarterLots)
            {
                Assert.IsFalse(LotLayout.Compute(LotKind.Starter, baseId, side, 0).Mirrored,
                    $"starter lot {baseId}, side street {side}");
            }

            foreach (var baseId in AllBases)
            foreach (var side in AllSides)
            foreach (var seed in Enumerable.Range(0, SeedsPerLot))
            {
                Assert.IsFalse(LotLayout.Compute(LotKind.Starter, baseId, side, seed).Mirrored,
                    $"starter base {baseId}, side street {side}, seed {seed}");
            }
        }

        [Test]
        public void TheFourStarterLayouts_FitWithTheirPiecesOnTheModelledSide_AndThePoolOnTheOther()
        {
            foreach (var (baseId, side) in StarterLots)
            foreach (var seed in Enumerable.Range(0, SeedsPerLot))
            {
                var at = $"starter lot {baseId}, side street {side}, seed {seed}";
                LotLayout layout = null;
                Assert.DoesNotThrow(() => layout = LotLayout.Compute(LotKind.Starter, baseId, side, seed), at);

                var kinds = layout.Reservations.Select(r => r.Kind).ToList();
                foreach (LotReservationKind kind in Enum.GetValues(typeof(LotReservationKind)))
                {
                    CollectionAssert.Contains(kinds, kind, at);
                }

                Assert.AreEqual(LotLayout.ToySlotCount, kinds.Count(k => k == LotReservationKind.ToySlot), at);
                Assert.IsTrue(layout.Trees.Any(t => t.IsFront), at);
                Assert.IsTrue(layout.Trees.Any(t => !t.IsFront), at);

                // Modelled side is +X: garage and driveway right of the base, the pool's open side left.
                var baseRect = layout.Reservations.First(r => r.Kind == LotReservationKind.HouseBase).Shape.Bounds;
                var garage = layout.Reservations.First(r => r.Kind == LotReservationKind.Garage).Shape.Bounds;
                var driveway = layout.Reservations.First(r => r.Kind == LotReservationKind.Driveway).Shape.Bounds;
                Assert.Greater(garage.CenterX, baseRect.CenterX, at);
                Assert.Greater(driveway.CenterX, baseRect.CenterX, at);
                Assert.Less(layout.PoolSlot.CenterX, garage.CenterX, at);
            }
        }

        [Test]
        public void ZoneAndCulDeSacMirrors_AreUnchangedByTheStarterRule()
        {
            // #1034 changes starter lots only. Zone lots still take the side street's side
            // (seeded with none), cul-de-sac lots the seeded tie-break; #980 owns the zone roll.
            foreach (var kind in new[] { LotKind.Zone, LotKind.CulDeSac })
            foreach (var baseId in AllBases)
            foreach (var side in AllSides)
            foreach (var seed in Enumerable.Range(0, SeedsPerLot))
            {
                if (kind == LotKind.CulDeSac && side != LotSideStreet.None) continue;
                var layout = LotLayout.Compute(kind, baseId, side, seed);
                var tieBreak = LotLayout.Compute(LotKind.CulDeSac, baseId, LotSideStreet.None, seed).Mirrored;
                var expected = side == LotSideStreet.PositiveX || (side == LotSideStreet.None && tieBreak);
                Assert.AreEqual(expected, layout.Mirrored, $"{kind} base {baseId} side {side} seed {seed}");
            }
        }

        [Test]
        public void WithNoSideStreet_TheGarageSideIsASeededTieBreak_BothSidesOccur()
        {
            var mirrored = Enumerable.Range(0, 40)
                .Select(seed => LotLayout.Compute(LotKind.CulDeSac, 1, LotSideStreet.None, seed).Mirrored)
                .Distinct().ToList();
            CollectionAssert.AreEquivalent(new[] { false, true }, mirrored);
            Assert.AreEqual(
                LotLayout.Compute(LotKind.CulDeSac, 1, LotSideStreet.None, 5).Mirrored,
                LotLayout.Compute(LotKind.CulDeSac, 1, LotSideStreet.None, 5).Mirrored);
        }

        [Test]
        public void TheLevel4House_SitsOneMetreFromItsGarageSideFence()
        {
            foreach (var lot in EveryLot())
            {
                var layout = Layout(lot);
                var half = LotEnvelopes.For(lot.kind).Width / 2f;
                var parts = layout.Reservations.Where(r => IsHousePart(r.Kind)).Select(r => r.Shape.Bounds).ToList();
                var clearance = layout.Mirrored
                    ? parts.Min(p => p.MinX) + half
                    : half - parts.Max(p => p.MaxX);
                Assert.AreEqual(HouseLotPlacement.GarageSideFenceClearance, clearance, 0.0001f, Describe(lot));
            }
        }

        [Test]
        public void OnARealWiderLot_TheLayoutUsesThatLotsWidth_AndKeepsTheOneMetreGarageSide()
        {
            // #1111: a zone lot between two neighbours is 26 m wide, not the 20.25 m worst case.
            var wide = new LotEnvelope(26f, LotBounds.StreetCorridorInset, LotEnvelopes.RearFenceDepth);
            foreach (var baseId in AllBases)
            foreach (var side in new[] { LotSideStreet.NegativeX, LotSideStreet.PositiveX })
            {
                var layout = LotLayout.Compute(LotKind.Zone, wide, baseId, side, 0);
                Assert.That(layout.Envelope.Width, Is.EqualTo(wide.Width));
                var parts = layout.Reservations.Where(r => IsHousePart(r.Kind)).Select(r => r.Shape.Bounds).ToList();
                var clearance = layout.Mirrored
                    ? parts.Min(p => p.MinX) + wide.Width / 2f
                    : wide.Width / 2f - parts.Max(p => p.MaxX);
                Assert.AreEqual(HouseLotPlacement.GarageSideFenceClearance, clearance, 0.0001f, $"base {baseId} side {side}");
                Assert.That(layout.Reservations.Where(r => r.Kind == LotReservationKind.FenceLine)
                    .Max(r => r.Shape.Bounds.MaxX), Is.EqualTo(wide.Width / 2f).Within(0.0001f), "the fence line is the real side fence");
            }
        }

        [Test]
        public void OnTheKindsOwnEnvelope_TheLayoutIsTheKindsLayout()
        {
            foreach (var lot in EveryLot().Where(l => l.seed < 2))
            {
                var byEnvelope = LotLayout.Compute(lot.kind, LotEnvelopes.For(lot.kind), lot.baseId, lot.side, lot.seed);
                Assert.AreEqual(Signature(Layout(lot)), Signature(byEnvelope), Describe(lot));
            }
        }

        // ---- limits and saves -------------------------------------------

        [Test]
        public void TheToyCap_NeverExceedsTheToySlotCount_AndKeepsThreeSpares()
        {
            Assert.LessOrEqual(ItemCategoryLimits.ToysPerHouse, LotLayout.ToySlotCount);
            Assert.AreEqual(3, LotLayout.ToySlotCount - ItemCategoryLimits.ToysPerHouse);
        }

        [Test]
        public void AnExistingSave_LoadsWithTheLayoutComputedFresh_AndWritesNoLayoutLines()
        {
            var state = GameState.CreateNew();
            var house = state.Houses.First();
            var text = SaveCodec.Save(state);
            StringAssert.DoesNotContain("layout", text.ToLowerInvariant());

            var loaded = SaveCodec.Load(text);
            var fresh = LotLayout.For(state, house.Id, LotSideStreet.NegativeX);
            var fromLoad = LotLayout.For(loaded, house.Id, LotSideStreet.NegativeX);
            Assert.AreEqual(Signature(fresh), Signature(fromLoad));
            Assert.AreEqual(text, SaveCodec.Save(loaded), "loading and computing the layout adds nothing to the save");
        }
    }
}
