using System;
using System.Collections.Generic;
using System.Linq;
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
                LotReservationKind.Driveway, LotReservationKind.Walkway,
                LotReservationKind.FenceLine, LotReservationKind.FenceLine, LotReservationKind.FenceLine,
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
                    // The three fence strips meet at the back corners; they are one fence line.
                    if (a.Kind == LotReservationKind.FenceLine && b.Kind == LotReservationKind.FenceLine) continue;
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
            Assert.AreEqual(5.99f, PoolModels.For(PoolShape.Round).FootprintDepth, 0.0001f);
            Assert.AreEqual(6.21f, PoolModels.For(PoolShape.Oval).FootprintWidth, 0.0001f);
            Assert.AreEqual(3.97f, PoolModels.For(PoolShape.Oval).FootprintDepth, 0.0001f);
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
