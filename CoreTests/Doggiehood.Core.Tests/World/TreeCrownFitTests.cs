using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#811: each tree is fitted by its own model's crown (widest horizontal size × drawn
    /// scale). A crown never hangs over a pool slot, the street or sidewalk, the house's level-4
    /// footprint or another crown, and stays inside its own lot; a tree with no spot becomes a
    /// columnar tree at the same size, then a young columnar one
    /// (docs/specs/world/world.md#yard-landscaping).</summary>
    public class TreeCrownFitTests
    {
        private const int SweepSeeds = 200;
        private const int OpenSpaceSweepRadiusInTiles = 7;
        private const float Rounding = 0.001f;

        private static readonly int[] AllBases = Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count).ToArray();
        private static readonly LotKind[] AllKinds = { LotKind.Starter, LotKind.Zone, LotKind.CulDeSac };
        private static readonly LotSideStreet[] AllSides = { LotSideStreet.None, LotSideStreet.NegativeX, LotSideStreet.PositiveX };

        // ---- the fallback ------------------------------------------------

        private static readonly GridPoint[] OneSpot = { new GridPoint(0f, 0f) };

        private static float Radius(TreeSpecies species, YardTreeKind size) =>
            TreeModels.CrownRadius(species, size, YardTreePlacement.BaselineScale);

        [Test]
        public void ARolledTreeThatFits_KeepsItsModel()
        {
            Assert.IsTrue(TreeCrownFit.TryPlace(OneSpot, TreeSpecies.Cherry, YardTreeKind.TreeLarge,
                YardTreePlacement.BaselineScale, (_, r) => true, out var tree));
            Assert.AreEqual(TreeSpecies.Cherry, tree.Species);
            Assert.AreEqual(YardTreeKind.TreeLarge, tree.Size);
            Assert.That(tree.CrownRadius, Is.EqualTo(Radius(TreeSpecies.Cherry, YardTreeKind.TreeLarge)).Within(Rounding));
        }

        [Test]
        public void ATreeWhoseRolledModelFitsNowhere_BecomesColumnarAtTheSameSize()
        {
            var limit = Radius(TreeSpecies.Columnar, YardTreeKind.TreeLarge);
            Assert.IsTrue(TreeCrownFit.TryPlace(OneSpot, TreeSpecies.Maple, YardTreeKind.TreeLarge,
                YardTreePlacement.BaselineScale, (_, r) => r <= limit + Rounding, out var tree));
            Assert.AreEqual(TreeSpecies.Columnar, tree.Species);
            Assert.AreEqual(YardTreeKind.TreeLarge, tree.Size);
        }

        [Test]
        public void ATreeWhoseColumnarFitsNowhereEither_BecomesAYoungColumnar_KeepingItsDrawnScale()
        {
            const float scale = 1.2f;
            var limit = TreeModels.CrownRadius(TreeSpecies.Columnar, YardTreeKind.TreeSmall, scale);
            Assert.IsTrue(TreeCrownFit.TryPlace(OneSpot, TreeSpecies.Spruce, YardTreeKind.TreeLarge,
                scale, (_, r) => r <= limit + Rounding, out var tree));
            Assert.AreEqual(TreeSpecies.Columnar, tree.Species);
            Assert.AreEqual(YardTreeKind.TreeSmall, tree.Size);
            Assert.AreEqual(scale, tree.Scale, "never a smaller-than-drawn tree");
        }

        [Test]
        public void ATreeThatFitsNowhere_IsNotPlaced()
        {
            var limit = Radius(TreeSpecies.Columnar, YardTreeKind.TreeSmall) / 2f;
            Assert.IsFalse(TreeCrownFit.TryPlace(OneSpot, TreeSpecies.Maple, YardTreeKind.TreeSmall,
                YardTreePlacement.BaselineScale, (_, r) => r <= limit, out _));
        }

        [Test]
        public void ATreeTakesTheFirstSpotInOrderWhereItsCrownFits()
        {
            var spots = new[] { new GridPoint(0f, 0f), new GridPoint(1f, 0f), new GridPoint(2f, 0f) };
            Assert.IsTrue(TreeCrownFit.TryPlace(spots, TreeSpecies.Maple, YardTreeKind.TreeSmall,
                YardTreePlacement.BaselineScale, (p, _) => p.X > 0.5f, out var tree));
            Assert.AreEqual(1f, tree.Trunk.X);
            Assert.AreEqual(TreeSpecies.Maple, tree.Species, "the rolled model is tried at every spot before a fallback");
        }

        // ---- a yard steps its earlier trees down -----------------------------

        /// <summary>Each tree may stand only at its own spots; a crown fits when it overlaps no
        /// crown already planted.</summary>
        private static bool ClearOfPlanted(GridPoint trunk, float radius, IReadOnlyList<CrownedTree> planted) =>
            planted.All(t => Distance(t.Trunk, trunk) >= t.CrownRadius + radius - Rounding);

        [Test]
        public void WhenALaterTreeFitsNowhere_TheEarlierTreeStepsDown_AndTheYardRetries()
        {
            // Tree 0 (a large maple) takes the only spot near tree 1's, whose crown then fits
            // nowhere, even as a young columnar. Tree 0 steps down to a large columnar, and then
            // tree 1 fits as a large columnar.
            const float gap = 3f;
            var spots = new[] { new[] { new GridPoint(0f, 0f) }, new[] { new GridPoint(gap, 0f) } };
            var rolls = new[]
            {
                new TreeRoll(TreeSpecies.Maple, YardTreeKind.TreeLarge, YardTreePlacement.BaselineScale),
                new TreeRoll(TreeSpecies.Maple, YardTreeKind.TreeLarge, YardTreePlacement.BaselineScale),
            };

            Assert.IsTrue(TreeCrownFit.TryPlantYard(rolls, i => spots[i], (i, p, r, placed) => ClearOfPlanted(p, r, placed),
                out var planted));
            Assert.AreEqual((TreeSpecies.Columnar, YardTreeKind.TreeLarge), (planted[0].Species, planted[0].Size));
            Assert.AreEqual((TreeSpecies.Columnar, YardTreeKind.TreeLarge), (planted[1].Species, planted[1].Size));
        }

        [Test]
        public void TheEarlierTreeWithTheLargestCrown_StepsDownFirst()
        {
            const float gap = 3f;
            const float farAway = -20f;
            var spots = new[]
            {
                new[] { new GridPoint(farAway, 0f) },
                new[] { new GridPoint(0f, 0f) },
                new[] { new GridPoint(gap, 0f) },
            };
            var rolls = new[]
            {
                new TreeRoll(TreeSpecies.Spruce, YardTreeKind.TreeSmall, YardTreePlacement.BaselineScale),
                new TreeRoll(TreeSpecies.Maple, YardTreeKind.TreeLarge, YardTreePlacement.BaselineScale),
                new TreeRoll(TreeSpecies.Maple, YardTreeKind.TreeSmall, YardTreePlacement.BaselineScale),
            };

            Assert.IsTrue(TreeCrownFit.TryPlantYard(rolls, i => spots[i], (i, p, r, placed) => ClearOfPlanted(p, r, placed),
                out var planted));
            Assert.AreEqual((TreeSpecies.Spruce, YardTreeKind.TreeSmall), (planted[0].Species, planted[0].Size),
                "the smaller earlier tree keeps its model");
            Assert.AreEqual((TreeSpecies.Columnar, YardTreeKind.TreeLarge), (planted[1].Species, planted[1].Size));
            Assert.AreEqual((TreeSpecies.Columnar, YardTreeKind.TreeSmall), (planted[2].Species, planted[2].Size));
            Assert.AreEqual(YardTreePlacement.BaselineScale, planted[1].Scale, "never smaller than drawn");
        }

        [Test]
        public void AYardWhoseEarlierTreesCannotStepDownFurther_DoesNotFit()
        {
            var spots = new[] { new[] { new GridPoint(0f, 0f) }, new[] { new GridPoint(0f, 0f) } };
            var rolls = new[]
            {
                new TreeRoll(TreeSpecies.Maple, YardTreeKind.TreeLarge, YardTreePlacement.BaselineScale),
                new TreeRoll(TreeSpecies.Cherry, YardTreeKind.TreeSmall, YardTreePlacement.BaselineScale),
            };

            Assert.IsFalse(TreeCrownFit.TryPlantYard(rolls, i => spots[i], (i, p, r, placed) => ClearOfPlanted(p, r, placed),
                out _));
        }

        // ---- yard trees: the invariants over every lot ---------------------

        private static readonly bool[] BothMirrors = { false, true };

        /// <summary>Every base × lot kind × mirror state × side street (the side whose sidewalk
        /// the lot's intersection bench stands behind, #812; a cul-de-sac has none) × seed. A
        /// starter house is never mirrored (#1034).</summary>
        private static IEnumerable<(LotKind kind, int baseId, bool mirrored, LotSideStreet side, int seed)> EveryLot()
        {
            foreach (var kind in AllKinds)
            foreach (var baseId in AllBases)
            foreach (var mirrored in BothMirrors)
            foreach (var side in AllSides)
            {
                if (kind == LotKind.Starter && mirrored) continue;
                if (kind == LotKind.CulDeSac && side != LotSideStreet.None) continue;
                for (var seed = 0; seed < SweepSeeds; seed++) yield return (kind, baseId, mirrored, side, seed);
            }
        }

        private static string Describe((LotKind kind, int baseId, bool mirrored, LotSideStreet side, int seed) lot) =>
            $"{lot.kind} base {lot.baseId} mirrored {lot.mirrored} side {lot.side} seed {lot.seed}";

        private static LotLayout Compute((LotKind kind, int baseId, bool mirrored, LotSideStreet side, int seed) lot) =>
            LotLayout.Compute(lot.kind, LotEnvelopes.For(lot.kind), lot.baseId, lot.mirrored, lot.seed, lot.side);

        private static bool IsHousePart(LotReservationKind kind) =>
            kind == LotReservationKind.HouseBase || kind == LotReservationKind.Garage
            || kind == LotReservationKind.Deck || kind == LotReservationKind.Patio;

        private static LotShape Crown(LotTree tree) =>
            LotShape.Circle(tree.X, tree.Y, TreeModels.CrownRadius(tree.Species, tree.Kind, tree.Scale));

        [Test]
        public void OnEveryLot_EveryCrownStaysClearOfThePoolTheHouseAndEachOther_InsideItsLot_AndEveryTrunkClearOfEverySlot()
        {
            var speciesSeen = new HashSet<TreeSpecies>();
            var mixedYards = 0;
            var misfits = new List<string>();
            int layouts = 0, trees = 0, columnar = 0, reRolled = 0;

            // Layouts are pure and planned under a lock, so the sweep plans them in parallel.
            var lots = EveryLot().ToArray();
            var planned = new (LotLayout Layout, string Misfit)[lots.Length];
            System.Threading.Tasks.Parallel.For(0, lots.Length, i =>
            {
                try
                {
                    planned[i] = (Compute(lots[i]), null);
                }
                catch (LotLayoutMisfitException e)
                {
                    planned[i] = (null, $"{Describe(lots[i])}: {e.Message}");
                }
            });

            for (var n = 0; n < lots.Length; n++)
            {
                var lot = lots[n];
                layouts++;
                var layout = planned[n].Layout;
                if (layout == null)
                {
                    misfits.Add(planned[n].Misfit);
                    continue;
                }

                trees += layout.Trees.Count;
                columnar += layout.Trees.Count(t => t.Species == TreeSpecies.Columnar);
                if (layout.TreeSeed != layout.Seed) reRolled++;
                Assert.That(layout.TreeSeed - layout.Seed, Is.InRange(0, LotLayout.TreeSeedAttempts - 1),
                    $"{Describe(lot)}: the trees use the lot's seed or one of its next {LotLayout.TreeSeedAttempts - 1}");

                var envelope = layout.Envelope;
                var front = layout.Trees.Count(t => t.IsFront);
                var back = layout.Trees.Count(t => !t.IsFront);
                Assert.That(front, Is.InRange(YardLandscaping.FrontSelectMin, YardLandscaping.FrontSelectMax), Describe(lot));
                Assert.That(back, Is.InRange(YardLandscaping.BackSelectMin, YardLandscaping.BackSelectMax), Describe(lot));

                var keepOff = layout.Reservations
                    .Where(r => IsHousePart(r.Kind) || r.Kind == LotReservationKind.PoolSlot).ToList();
                foreach (var tree in layout.Trees)
                {
                    CollectionAssert.Contains(TreeModels.InUseSpecies, tree.Species, Describe(lot));
                    speciesSeen.Add(tree.Species);
                    var crown = Crown(tree);

                    // Inside its own lot: within the side fences, behind the sidewalk's outer edge
                    // (so never over the sidewalk or the street) and in front of the rear fence.
                    Assert.That(crown.Bounds.MinX, Is.GreaterThanOrEqualTo(-envelope.Width / 2f - Rounding), $"{Describe(lot)}: {crown} leaves the lot");
                    Assert.That(crown.Bounds.MaxX, Is.LessThanOrEqualTo(envelope.Width / 2f + Rounding), $"{Describe(lot)}: {crown} leaves the lot");
                    Assert.That(crown.Bounds.MinY, Is.GreaterThanOrEqualTo(envelope.FrontDepth - Rounding), $"{Describe(lot)}: {crown} reaches the sidewalk");
                    Assert.That(crown.Bounds.MaxY, Is.LessThanOrEqualTo(envelope.RearDepth + Rounding), $"{Describe(lot)}: {crown} leaves the lot");

                    foreach (var r in keepOff)
                    {
                        Assert.IsFalse(crown.Overlaps(r.Shape), $"{Describe(lot)}: {crown} hangs over the {r.Kind} {r.Shape}");
                    }

                    var trunk = LotShape.Circle(tree.X, tree.Y, YardLandscaping.TreeFootprintRadius);
                    foreach (var r in layout.Reservations)
                    {
                        Assert.IsFalse(trunk.Overlaps(r.Shape), $"{Describe(lot)}: the trunk at ({tree.X},{tree.Y}) stands in the {r.Kind}");
                    }
                }

                for (var i = 0; i < layout.Trees.Count; i++)
                for (var j = i + 1; j < layout.Trees.Count; j++)
                {
                    Assert.IsFalse(Crown(layout.Trees[i]).Overlaps(Crown(layout.Trees[j])),
                        $"{Describe(lot)}: crowns {Crown(layout.Trees[i])} and {Crown(layout.Trees[j])} overlap");
                }

                if (layout.Trees.Select(t => t.Species).Distinct().Count() > 1) mixedYards++;
            }

            TestContext.Out.WriteLine(
                $"#811 sweep: {layouts} layouts, {misfits.Count} misfits, {trees} trees, "
                + $"{columnar} columnar ({100.0 * columnar / Math.Max(1, trees):0.0}%), {reRolled} yards re-rolled");
            Assert.That(misfits, Is.Empty,
                $"{misfits.Count} of {layouts} layouts misfit; flag to Derek:\n" + string.Join("\n", misfits.Take(20)));
            CollectionAssert.AreEquivalent(TreeModels.InUseSpecies, speciesSeen, "every in-use species appears in some yard");
            Assert.That(mixedYards, Is.GreaterThan(0), "one yard can mix species");
        }

        [Test]
        public void ALotsTrees_CarryTheirSpeciesIntoTheWorld()
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var site = HouseSite.For(lot);
                for (var i = 0; i < site.Layout.Trees.Count; i++)
                {
                    var t = site.Layout.Trees[i];
                    var placed = site.Trees.Single(p => Math.Abs(p.Scale - t.Scale) < Rounding / 10f
                        && p.Kind == t.Kind && Math.Abs(p.Position.X - site.Frame.ToWorld(t.X, t.Y).X) < Rounding
                        && Math.Abs(p.Position.Z - site.Frame.ToWorld(t.X, t.Y).Z) < Rounding);
                    Assert.AreEqual(t.Species, placed.Species, $"lot {lot.HouseId} tree {i}");
                }
            }
        }

        // ---- open-space clusters -----------------------------------------

        private static IEnumerable<TileType> TreeQuadrantTypes =>
            ((TileType[])Enum.GetValues(typeof(TileType))).Where(t => TileLotCatalog.TreeQuadrantsFor(t).Count > 0);

        private static float Distance(GridPoint a, GridPoint b)
        {
            var dx = a.X - b.X;
            var dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        [TestCaseSource(nameof(TreeQuadrantTypes))]
        public void OpenSpaceCrowns_StayOnTheirQuadrantsGrass_OffEveryRoadAndSidewalk_AndOffEachOther(TileType type)
        {
            var deadEnd = TileCatalog.Get(type).RoadEdges.Count == 1;
            var hasCurve = TileLotCatalog.TryGetCuppedCorner(type, out var cupped);
            var signX = cupped == Quadrant.NorthEast || cupped == Quadrant.SouthEast ? 1f : -1f;
            var signZ = cupped == Quadrant.NorthEast || cupped == Quadrant.NorthWest ? 1f : -1f;
            var curveOuter = WorldDimensions.RoadBendCornerRadius + LotBounds.StreetCorridorInset;

            for (var col = -OpenSpaceSweepRadiusInTiles; col <= OpenSpaceSweepRadiusInTiles; col++)
            for (var row = -OpenSpaceSweepRadiusInTiles; row <= OpenSpaceSweepRadiusInTiles; row++)
            {
                var coordinate = new TileCoordinate(col, row);
                var centre = TileGeometry.CenterOf(coordinate);
                foreach (var quadrant in TileLotCatalog.TreeQuadrantsFor(type).Keys)
                {
                    var where = $"{type} at {col},{row} {quadrant}";
                    var trees = TileGeometry.OpenSpaceTreesFor(type, coordinate, quadrant);
                    Assert.That(trees.Count, Is.InRange(YardLandscaping.OpenSpaceSelectMin, YardLandscaping.OpenSpaceSelectMax), where);
                    var grass = TileGeometry.OpenSpaceGrassFor(type, coordinate, quadrant);

                    foreach (var tree in trees)
                    {
                        CollectionAssert.Contains(TreeModels.InUseSpecies, tree.Species, where);
                        var r = TreeModels.CrownRadius(tree.Species, tree.Kind, tree.Scale);
                        var p = tree.Position;
                        Assert.That(p.X - r >= grass.MinX - Rounding && p.X + r <= grass.MaxX + Rounding
                            && p.Z - r >= grass.MinZ - Rounding && p.Z + r <= grass.MaxZ + Rounding, Is.True,
                            $"{where}: the crown at {p} r{r} leaves the quadrant's road-cleared grass");
                        if (deadEnd)
                        {
                            Assert.That(Distance(centre, p), Is.GreaterThanOrEqualTo(WorldDimensions.CulDeSacBulbRadius + r - Rounding),
                                $"{where}: the crown at {p} hangs over the cul-de-sac's bulb");
                        }

                        if (hasCurve)
                        {
                            var arc = new GridPoint(centre.X + signX * WorldDimensions.RoadBendCornerRadius,
                                centre.Z + signZ * WorldDimensions.RoadBendCornerRadius);
                            var sector = new PavementSector(arc, curveOuter, signX, signZ);
                            Assert.That(sector.DistanceTo(p), Is.GreaterThanOrEqualTo(r - Rounding),
                                $"{where}: the crown at {p} hangs over the bend's curved road or sidewalk");
                        }
                    }

                    for (var i = 0; i < trees.Count; i++)
                    for (var j = i + 1; j < trees.Count; j++)
                    {
                        var reach = TreeModels.CrownRadius(trees[i].Species, trees[i].Kind, trees[i].Scale)
                            + TreeModels.CrownRadius(trees[j].Species, trees[j].Kind, trees[j].Scale);
                        Assert.That(Distance(trees[i].Position, trees[j].Position), Is.GreaterThanOrEqualTo(reach - Rounding),
                            $"{where}: two crowns overlap");
                    }
                }
            }
        }

        [Test]
        public void OpenSpaceTrees_AreTheSameForTheSameTileAndQuadrant_IncludingTheirSpecies()
        {
            var coordinate = new TileCoordinate(3, -2);
            var a = TileGeometry.TreeWorldPositionsFor(TileType.TurnNE, coordinate);
            var b = TileGeometry.TreeWorldPositionsFor(TileType.TurnNE, coordinate);
            CollectionAssert.AreEqual(
                a.Select(t => $"{t.Position.X},{t.Position.Z},{t.Species},{t.Kind},{t.Scale}"),
                b.Select(t => $"{t.Position.X},{t.Position.Z},{t.Species},{t.Kind},{t.Scale}"));
        }

        [Test]
        public void AnOpenSpaceQuadrantWithNoCleanGrass_PlantsNothing()
        {
            var collapsed = new LotRect(0f, 0f, 0f, 30f);
            Assert.That(YardLandscaping.PlantOpenSpace(collapsed, Array.Empty<LotRect>(), Array.Empty<PavementSector>(), 1, 2),
                Is.Empty);
        }
    }
}
