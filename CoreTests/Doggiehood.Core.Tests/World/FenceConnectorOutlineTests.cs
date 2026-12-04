using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #783: a fence connector ends exactly at the house's current outline, never
    /// inside it and never short of it (docs/specs/world/house-design.md). A fenced
    /// house always has a garage (#907), so its piece-side connector ends at the
    /// garage's outer wall; the other ends at the side wall. Both stay on the depth
    /// line they used before #783 (the middle of the base's finished outline),
    /// except that #979 moves a connector back to the side wall just behind a side
    /// porch, so it never ends partway along one (the farmhouse's wrap porch).
    /// #829 widens that to an outside chimney: on the Colonial (base 3) and the
    /// Dutch colonial (base 5) the connector meets the side wall just behind the
    /// chimney, so the chimney sits outside the back yard.
    /// Expected numbers come from art-source/blender/bases_stats.json and the base
    /// scripts so Core and Blender cannot drift.
    /// </summary>
    public class FenceConnectorOutlineTests
    {
        private const float JsonTolerance = 0.011f; // the JSON rounds to 0.01 m
        private const float Epsilon = 0.001f;
        private const int GarageLevel = 2;
        private const int CottageBaseId = 1;
        private const int FarmhouseBaseId = 7;
        private static readonly int[] AllBases = Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count).ToArray();

        /// <summary>#829 (Derek, 2026-11-29): the bases whose non-piece-side connector
        /// would land on the outside chimney, the Colonial and the Dutch colonial.</summary>
        private static readonly int[] ChimneyConnectorBases = { 3, 5 };

        // An outside chimney's footing in a base script: a concrete box from the -X
        // wall (x0) out, at ground level. Its depth ends are numbers or cy +/- n.
        private static readonly Regex ChimneyFooting = new Regex(
            @"m\.box\(\(x0 - (?<out>[\d.]+), (?<front>[^,]+), 0\), \(x0, (?<rear>[^,]+), K\.SLAB_TOP\)");

        private static readonly Regex ChimneyYDim = new Regex(@"""chimney_y"":\s*(?<y>-?[\d.]+)");

        /// <summary>The outside-chimney footings a base's Blender script builds,
        /// house-local and unmirrored (all on the −X wall).</summary>
        private static List<HouseRect> ChimneyFootingsFromSource(int baseId)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "art-source")))
            {
                dir = dir.Parent;
            }

            Assert.IsNotNull(dir, "art-source/ not found above the test binaries");
            var source = File.ReadAllText(Path.Combine(dir.FullName, "art-source", "blender", $"base_house_{baseId}.py"));
            var cy = ChimneyYDim.Match(source);
            float Eval(string expr)
            {
                expr = expr.Trim();
                if (expr.StartsWith("cy", StringComparison.Ordinal))
                {
                    Assert.That(cy.Success, Is.True, $"base {baseId}: the footing uses cy, so DIMS declares chimney_y");
                    var y = float.Parse(cy.Groups["y"].Value, CultureInfo.InvariantCulture);
                    var rest = expr.Substring(2).Replace(" ", "");
                    return rest.Length == 0 ? y : y + float.Parse(rest, CultureInfo.InvariantCulture);
                }

                return float.Parse(expr, CultureInfo.InvariantCulture);
            }

            var halfWidth = HouseBases.Get(baseId).FootprintWidth / 2f;
            return ChimneyFooting.Matches(source).Cast<Match>().Select(m => new HouseRect(
                -halfWidth - float.Parse(m.Groups["out"].Value, CultureInfo.InvariantCulture), -halfWidth,
                Eval(m.Groups["front"].Value), Eval(m.Groups["rear"].Value))).ToList();
        }

        /// <summary>What the connector must end behind on the non-piece side, from the
        /// Blender source: the farmhouse's side porch (#979) or, on the bases Derek
        /// named, the outside chimney's footing (#829); null elsewhere.</summary>
        private static HouseRect? SideObstructionFromSource(JsonElement stats, int baseId)
        {
            var porch = SidePorchFromStats(stats, baseId);
            if (!ChimneyConnectorBases.Contains(baseId))
            {
                return porch;
            }

            Assert.That(porch.HasValue, Is.False, $"base {baseId}: a chimney base has no side porch");
            var footings = ChimneyFootingsFromSource(baseId);
            Assert.That(footings.Count, Is.EqualTo(1), $"base {baseId}: builds one outside chimney");
            return footings[0];
        }

        /// <summary>What the stats say the connectors meet on one base, house-local and unmirrored.</summary>
        private readonly struct Expected
        {
            public readonly float GarageOuterWallX;
            public readonly float PieceSideWallX;
            public readonly float OtherEndX;
            public readonly float DepthLineY;
            public readonly float OtherEndY;

            public Expected(float garageOuterWallX, float pieceSideWallX, float otherEndX, float depthLineY, float otherEndY)
            {
                GarageOuterWallX = garageOuterWallX;
                PieceSideWallX = pieceSideWallX;
                OtherEndX = otherEndX;
                DepthLineY = depthLineY;
                OtherEndY = otherEndY;
            }
        }

        /// <summary>The side leg of a base's wrap porch, house-local and unmirrored, from
        /// the Blender source (porch_depth, wrap_back_gap); null when the base has none.</summary>
        private static HouseRect? SidePorchFromStats(JsonElement stats, int baseId)
        {
            var dims = stats.GetProperty(baseId.ToString()).GetProperty("dims");
            if (!dims.TryGetProperty("wrap_back_gap", out var wrapBackGap))
            {
                return null;
            }

            var halfWidth = dims.GetProperty("width").GetSingle() / 2f;
            var halfDepth = dims.GetProperty("depth").GetSingle() / 2f;
            var porchDepth = dims.GetProperty("porch_depth").GetSingle();
            return new HouseRect(-halfWidth - porchDepth, -halfWidth, -halfDepth, halfDepth - wrapBackGap.GetSingle());
        }

        private static Expected ExpectedFor(JsonElement stats, int baseId)
        {
            var b = stats.GetProperty(baseId.ToString());
            var dims = b.GetProperty("dims");
            var halfWidth = dims.GetProperty("width").GetSingle() / 2f;
            var halfDepth = dims.GetProperty("depth").GetSingle() / 2f;
            var finished = b.GetProperty("bounds_finished");
            var depthLine = (finished[2].GetSingle() + finished[3].GetSingle()) / 2f;
            var side = b.GetProperty("attach").GetProperty("ATTACH_ADDITION");
            var garage = b.GetProperty("pieces").GetProperty("garage");
            var garageHalfDepth = garage.GetProperty("depth").GetSingle() / 2f;

            // Never short: the depth line must actually meet the garage's end wall.
            Assert.That(depthLine, Is.InRange(side[1].GetSingle() - garageHalfDepth, side[1].GetSingle() + garageHalfDepth),
                $"base {baseId}: the depth line meets the garage's outer wall");
            Assert.That(depthLine, Is.InRange(-halfDepth, halfDepth), $"base {baseId}: the depth line meets the side wall");

            var otherEndY = depthLine;
            var obstruction = SideObstructionFromSource(stats, baseId);
            if (obstruction.HasValue)
            {
                // #979 / #829: a side porch or outside chimney stands in the connector's
                // way, so the connector moves back to the side wall just behind it.
                Assert.That(depthLine, Is.LessThan(obstruction.Value.MaxY),
                    $"base {baseId}: the depth line is not already behind the obstruction");
                if (SidePorchFromStats(stats, baseId).HasValue)
                {
                    Assert.That(depthLine, Is.InRange(obstruction.Value.MinY, obstruction.Value.MaxY),
                        $"base {baseId}: the depth line would cross the side porch");
                }

                otherEndY = obstruction.Value.MaxY;
            }

            return new Expected(side[0].GetSingle() + garage.GetProperty("width").GetSingle(), halfWidth, -halfWidth,
                depthLine, otherEndY);
        }

        [Test]
        public void TheBaseCatalog_DeclaresTheSidePorch_OfEveryBaseThatHasOne_AsTheBlenderSourceBuildsIt()
        {
            var stats = HousePieceFootprintTests.LoadStats();
            foreach (var baseId in AllBases)
            {
                var expected = SidePorchFromStats(stats, baseId);
                foreach (var mirrored in new[] { false, true })
                {
                    var what = $"base {baseId} mirrored {mirrored}";
                    var porch = HousePieces.SidePorch(baseId, mirrored);
                    Assert.That(porch.HasValue, Is.EqualTo(expected.HasValue), what + ": declares a side porch iff Blender builds one");
                    if (!expected.HasValue)
                    {
                        continue;
                    }

                    var e = mirrored ? expected.Value.MirroredX() : expected.Value;
                    Assert.That(porch.Value.MinX, Is.EqualTo(e.MinX).Within(JsonTolerance), what + ": porch outer/inner X");
                    Assert.That(porch.Value.MaxX, Is.EqualTo(e.MaxX).Within(JsonTolerance), what + ": porch outer/inner X");
                    Assert.That(porch.Value.MinY, Is.EqualTo(e.MinY).Within(JsonTolerance), what + ": porch front end");
                    Assert.That(porch.Value.MaxY, Is.EqualTo(e.MaxY).Within(JsonTolerance), what + ": porch rear end");
                }
            }

            Assert.That(AllBases.Where(id => HousePieces.SidePorch(id).HasValue), Is.EqualTo(new[] { FarmhouseBaseId }),
                "only the farmhouse has a side porch today");
        }

        [Test]
        public void TheBaseCatalog_DeclaresTheOutsideChimney_TheConnectorMeets_AsTheBlenderSourceBuildsIt()
        {
            // #829: the Colonial and the Dutch colonial declare their outside chimney's
            // footing (its rear end is where the connector meets the side wall).
            foreach (var baseId in AllBases)
            foreach (var mirrored in new[] { false, true })
            {
                var what = $"base {baseId} mirrored {mirrored}";
                var chimney = HousePieces.SideChimney(baseId, mirrored);
                Assert.That(chimney.HasValue, Is.EqualTo(ChimneyConnectorBases.Contains(baseId)),
                    what + ": declares the chimney the connector meets iff it is base 3 or 5");
                if (!chimney.HasValue)
                {
                    continue;
                }

                var footings = ChimneyFootingsFromSource(baseId);
                Assert.That(footings.Count, Is.EqualTo(1), what + ": builds one outside chimney");
                var e = mirrored ? footings[0].MirroredX() : footings[0];
                Assert.That(chimney.Value.MinX, Is.EqualTo(e.MinX).Within(Epsilon), what + ": footing X");
                Assert.That(chimney.Value.MaxX, Is.EqualTo(e.MaxX).Within(Epsilon), what + ": footing X");
                Assert.That(chimney.Value.MinY, Is.EqualTo(e.MinY).Within(Epsilon), what + ": footing front end");
                Assert.That(chimney.Value.MaxY, Is.EqualTo(e.MaxY).Within(Epsilon), what + ": footing rear end");
            }
        }

        [Test]
        public void EveryOutsideChimney_StandsOnTheNonPieceSide_OfItsBase()
        {
            // #829 diagnosis: the models put the garage on +X, so an outside chimney is
            // always on the connector's non-piece side (and mirrors with it).
            var withChimneys = AllBases.Where(id => ChimneyFootingsFromSource(id).Count > 0).ToList();
            Assert.That(withChimneys, Is.SupersetOf(ChimneyConnectorBases));
            Assert.That(withChimneys, Does.Contain(CottageBaseId));
            foreach (var baseId in withChimneys)
            foreach (var footing in ChimneyFootingsFromSource(baseId))
            {
                Assert.That(footing.MaxX, Is.LessThanOrEqualTo(-HouseBases.Get(baseId).FootprintWidth / 2f + Epsilon),
                    $"base {baseId}: the chimney is on the -X wall");
            }
        }

        [Test]
        public void TheConnectorEnds_AtEveryLevel_MatchTheStats_OnEveryBase_MirroredOrNot()
        {
            var stats = HousePieceFootprintTests.LoadStats();
            foreach (var baseId in AllBases)
            {
                var expected = ExpectedFor(stats, baseId);
                for (var level = House.InitialLevel; level <= HousePieces.LastPieceLevel; level++)
                {
                    var pieceSide = level >= GarageLevel ? expected.GarageOuterWallX : expected.PieceSideWallX;
                    foreach (var mirrored in new[] { false, true })
                    {
                        var (low, high) = HousePieces.FenceConnectorEnds(baseId, level, mirrored);
                        var what = $"base {baseId} level {level} mirrored {mirrored}";
                        var (pieceEnd, otherEnd) = mirrored ? (low, high) : (high, low);
                        var sign = mirrored ? -1f : 1f;
                        Assert.That(pieceEnd.X, Is.EqualTo(sign * pieceSide).Within(JsonTolerance), what + ": piece-side end X");
                        Assert.That(pieceEnd.Y, Is.EqualTo(expected.DepthLineY).Within(JsonTolerance),
                            what + ": the piece side keeps the depth line it had before #783");
                        Assert.That(otherEnd.X, Is.EqualTo(sign * expected.OtherEndX).Within(JsonTolerance),
                            what + ": the other end is at the side wall");
                        Assert.That(otherEnd.Y, Is.EqualTo(expected.OtherEndY).Within(JsonTolerance),
                            what + ": the other end's depth");
                    }
                }
            }
        }

        [Test]
        public void EveryBaseWithoutASidePorchOrAChimneyInTheWay_KeepsBothConnectorsOnTheMiddleOfItsFinishedOutline()
        {
            // #829: the cottage's chimney stands behind its connector, so it keeps its depth.
            var unchanged = AllBases.Where(id => id != FarmhouseBaseId && !ChimneyConnectorBases.Contains(id)).ToList();
            Assert.That(unchanged, Does.Contain(CottageBaseId));
            foreach (var baseId in unchanged)
            {
                var finished = HousePieces.BaseFootprint(baseId);
                var middle = (finished.MinY + finished.MaxY) / 2f;
                for (var level = House.InitialLevel; level <= HousePieces.LastPieceLevel; level++)
                foreach (var mirrored in new[] { false, true })
                {
                    var (low, high) = HousePieces.FenceConnectorEnds(baseId, level, mirrored);
                    Assert.That(new[] { low.Y, high.Y }, Has.All.EqualTo(middle).Within(Epsilon),
                        $"base {baseId} level {level} mirrored {mirrored}: unchanged by #979 and #829");
                }
            }
        }

        [Test]
        public void NoConnector_EndsPartwayAlongAPorch_OnEveryBase_MirroredOrNot()
        {
            // #979 invariant: a fence connector never ends partway along a porch. Ending
            // at a porch's corner (where it meets the wall) is fine; anywhere else on or
            // inside the porch is not.
            var stats = HousePieceFootprintTests.LoadStats();
            foreach (var baseId in AllBases)
            {
                var porch = SidePorchFromStats(stats, baseId);
                if (!porch.HasValue)
                {
                    continue;
                }

                for (var level = House.InitialLevel; level <= HousePieces.LastPieceLevel; level++)
                foreach (var mirrored in new[] { false, true })
                {
                    var p = mirrored ? porch.Value.MirroredX() : porch.Value;
                    var (low, high) = HousePieces.FenceConnectorEnds(baseId, level, mirrored);
                    foreach (var end in new[] { low, high })
                    {
                        Assert.That(EndsPartwayAlong(end, p), Is.False,
                            $"base {baseId} level {level} mirrored {mirrored}: the connector ending at ({end.X}, {end.Y}) ends partway along the porch");
                    }
                }
            }
        }

        [Test]
        public void OnTheFarmhouse_ThePorchSideConnector_EndsAtTheSideWallBehindThePorch_AndThePorchIsOutsideTheBackyard()
        {
            Assert.That(HousePieces.SidePorch(FarmhouseBaseId).HasValue, Is.True, "the farmhouse declares its side porch");
            AssertEndsBehind_AndOutsideTheBackyard(FarmhouseBaseId, m => HousePieces.SidePorch(FarmhouseBaseId, m).Value,
                "side porch");
        }

        [Test]
        public void OnTheColonialAndDutchColonial_TheChimneySideConnector_EndsAtTheSideWallBehindTheChimney_AndTheChimneyIsOutsideTheBackyard()
        {
            // #829 (Derek, 2026-11-29): the connector moves back and meets the side wall at
            // the chimney's back edge, so the chimney sits outside the back yard. The
            // chimney is taken from the Blender source, not the catalog.
            foreach (var baseId in ChimneyConnectorBases)
            {
                var footing = ChimneyFootingsFromSource(baseId).Single();
                AssertEndsBehind_AndOutsideTheBackyard(baseId, m => m ? footing.MirroredX() : footing, "outside chimney");
            }
        }

        [Test]
        public void NoFenceRun_CrossesTheHouse_ItsPieces_APorch_OrAChimney_OnEveryBase_MirroredOrNot()
        {
            // #829 invariant: a fence never passes through the house, its installed pieces,
            // a side porch or an outside chimney (touching an edge, where a connector meets
            // a wall, is fine). Chimneys come from the Blender source for every base.
            var stats = HousePieceFootprintTests.LoadStats();
            foreach (var baseId in AllBases)
            {
                var part = HouseBases.Get(baseId);
                var walls = new HouseRect(-part.FootprintWidth / 2f, part.FootprintWidth / 2f,
                    -part.FootprintDepth / 2f, part.FootprintDepth / 2f);
                var side = HousePieces.AttachPoint(baseId, HouseAttachKind.Side);
                var garageWalls = new HouseRect(side.X, side.X + HousePieces.GarageWidth,
                    side.Y - HousePieces.GarageDepth / 2f, side.Y + HousePieces.GarageDepth / 2f);
                var obstacles = new List<(string Name, HouseRect Rect, int FromLevel)> { ("house walls", walls, House.InitialLevel) };
                obstacles.Add(("garage walls", garageWalls, HousePieces.LevelAddingPiece(HousePieceType.Garage)));
                obstacles.Add(("deck", HousePieces.Get(baseId, HousePieceType.Deck).Footprint,
                    HousePieces.LevelAddingPiece(HousePieceType.Deck)));
                obstacles.Add(("patio", HousePieces.Get(baseId, HousePieceType.Patio).Footprint,
                    HousePieces.LevelAddingPiece(HousePieceType.Patio)));
                var porch = SidePorchFromStats(stats, baseId);
                if (porch.HasValue)
                {
                    obstacles.Add(("side porch", porch.Value, House.InitialLevel));
                }

                obstacles.AddRange(ChimneyFootingsFromSource(baseId).Select(c => ("outside chimney", c, House.InitialLevel)));

                foreach (var lot in NeighborhoodLayout.HouseLots)
                foreach (var (kind, mirrored) in new[] { (LotKind.Starter, false), (LotKind.Zone, false), (LotKind.Zone, true) })
                {
                    var site = HouseSite.Resolve(lot, baseId, mirrored, kind, NeighborhoodLayout.Roads,
                        HousePlacement.FrontFacing(lot));
                    var placement = site.Layout.Placement;
                    for (var level = HousePieces.FirstPieceLevel; level <= HousePieces.LastPieceLevel; level++)
                    {
                        var (low, high) = site.FenceConnectorEnds(level);
                        var runs = LotFence.BackyardRuns(LotBounds.QuadrantBounds(lot), low, high, site.Frame.Facing,
                            NeighborhoodLayout.Roads);
                        foreach (var (name, rect, fromLevel) in obstacles.Where(o => o.FromLevel <= level))
                        {
                            var world = site.Frame.ToWorld(placement.ToLot(site.Mirrored ? rect.MirroredX() : rect));
                            foreach (var run in runs)
                            {
                                Assert.That(CrossesInterior(run, world), Is.False,
                                    $"base {baseId} on lot {lot.HouseId} ({kind}, mirrored {site.Mirrored}) level {level}: " +
                                    $"the run ({run.A}) -> ({run.B}) passes through the {name}");
                            }
                        }
                    }
                }
            }
        }

        /// <summary>On every lot, mirrored or not, one connector ends exactly at the side
        /// wall at the obstruction's rear end, and the whole obstruction lies on the
        /// street side of that connector, outside the backyard.</summary>
        private static void AssertEndsBehind_AndOutsideTheBackyard(int baseId, Func<bool, HouseRect> obstructionLocal,
            string name)
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            foreach (var (kind, mirrored) in new[] { (LotKind.Starter, false), (LotKind.Zone, false), (LotKind.Zone, true) })
            {
                var site = HouseSite.Resolve(lot, baseId, mirrored, kind, NeighborhoodLayout.Roads,
                    HousePlacement.FrontFacing(lot));
                var what = $"base {baseId} on lot {lot.HouseId} ({kind}, mirrored {site.Mirrored})";
                var placement = site.Layout.Placement;
                var local = obstructionLocal(site.Mirrored);
                var obstruction = site.Frame.ToWorld(placement.ToLot(local));
                var sideWallX = site.Mirrored ? HouseBases.Get(baseId).FootprintWidth / 2f
                    : -HouseBases.Get(baseId).FootprintWidth / 2f;
                var expectedEnd = site.Frame.ToWorld(placement.PivotAcross + sideWallX, placement.PivotDepth + local.MaxY);

                var (low, high) = site.FenceConnectorEnds(GarageLevel);
                var runs = LotFence.BackyardRuns(LotBounds.QuadrantBounds(lot), low, high, site.Frame.Facing,
                    NeighborhoodLayout.Roads);
                var end = new[] { runs[0].A, runs[4].B }.Where(e => Near(e, expectedEnd)).ToList();
                Assert.That(end.Count, Is.EqualTo(1),
                    $"{what}: one connector ends exactly at the side wall, at the {name}'s rear end");

                // The backyard lies behind the connector (away from the street): every
                // corner is on the street side of it, so the whole obstruction is outside.
                var facing = site.Frame.Facing;
                var connectorAlong = Dot(end[0], facing);
                foreach (var corner in new[]
                         {
                             new GridPoint(obstruction.MinX, obstruction.MinZ), new GridPoint(obstruction.MinX, obstruction.MaxZ),
                             new GridPoint(obstruction.MaxX, obstruction.MinZ), new GridPoint(obstruction.MaxX, obstruction.MaxZ),
                         })
                {
                    Assert.That(Dot(corner, facing), Is.GreaterThanOrEqualTo(connectorAlong - Epsilon),
                        $"{what}: {name} corner {corner} is outside the backyard");
                }
            }
        }

        /// <summary>Whether an axis-aligned run passes through the inside of a rectangle
        /// (running along or ending on its edge does not count).</summary>
        private static bool CrossesInterior(FenceRun run, LotRect rect)
        {
            float lo, hi, at, min, max, acrossMin, acrossMax;
            if (Math.Abs(run.A.Z - run.B.Z) < Epsilon)
            {
                (lo, hi, at) = (Math.Min(run.A.X, run.B.X), Math.Max(run.A.X, run.B.X), run.A.Z);
                (min, max, acrossMin, acrossMax) = (rect.MinX, rect.MaxX, rect.MinZ, rect.MaxZ);
            }
            else
            {
                Assert.That(Math.Abs(run.A.X - run.B.X), Is.LessThan(Epsilon), "fence runs are axis-aligned");
                (lo, hi, at) = (Math.Min(run.A.Z, run.B.Z), Math.Max(run.A.Z, run.B.Z), run.A.X);
                (min, max, acrossMin, acrossMax) = (rect.MinZ, rect.MaxZ, rect.MinX, rect.MaxX);
            }

            return at > acrossMin + Epsilon && at < acrossMax - Epsilon && hi > min + Epsilon && lo < max - Epsilon;
        }

        [Test]
        public void AFencedHousesConnectors_EndAtTheGaragesOuterWall_AndTheSideWall_OnEveryBase()
        {
            var stats = HousePieceFootprintTests.LoadStats();
            foreach (var baseId in AllBases)
            {
                var expected = ExpectedFor(stats, baseId);
                foreach (var lot in NeighborhoodLayout.HouseLots)
                foreach (var (kind, mirrored) in new[] { (LotKind.Starter, false), (LotKind.Zone, false), (LotKind.Zone, true) })
                {
                    // #980: a zone house takes its rolled mirror, so both mirror states are covered.
                    var site = HouseSite.Resolve(lot, baseId, mirrored, kind, NeighborhoodLayout.Roads,
                        HousePlacement.FrontFacing(lot));
                    var (low, high) = site.FenceConnectorEnds(GarageLevel);
                    var runs = LotFence.BackyardRuns(LotBounds.QuadrantBounds(lot), low, high,
                        site.Frame.Facing, NeighborhoodLayout.Roads);
                    var what = $"base {baseId} on lot {lot.HouseId} ({kind}, mirrored {site.Mirrored})";

                    var sign = site.Mirrored ? -1f : 1f;
                    var placement = site.Layout.Placement;
                    var garageEnd = site.Frame.ToWorld(placement.PivotAcross + sign * expected.GarageOuterWallX,
                        placement.PivotDepth + expected.DepthLineY);
                    var otherEnd = site.Frame.ToWorld(placement.PivotAcross + sign * expected.OtherEndX,
                        placement.PivotDepth + expected.OtherEndY);

                    var ends = new[] { runs[0].A, runs[4].B };
                    Assert.That(ends.Count(e => Near(e, garageEnd)), Is.EqualTo(1),
                        $"{what}: one connector ends exactly at the garage's outer wall");
                    Assert.That(ends.Count(e => Near(e, otherEnd)), Is.EqualTo(1),
                        $"{what}: the other ends exactly at the side wall");
                }
            }
        }

        [Test]
        public void TheLiveFence_OfAFencedStarterHouse_EndsAtItsGarage_AndMovesOutWhenTheGarageIsInstalled()
        {
            var state = GameState.CreateNew();
            var lot = NeighborhoodLayout.HouseLots[0];
            var site = HouseSite.For(lot, state);
            var levelOne = OpenEnds(LotFence.GeometryFor(lot, state));
            AssertEndsOn(levelOne, site.FenceConnectorEnds(House.InitialLevel), "level 1: the base's side walls");

            state.Wallet.Deposit(Doggiehood.Core.Expansion.HouseUpgradeNumbers.CostToReach(GarageLevel));
            Assert.That(state.TryUpgradeHouse(lot.HouseId), Is.True, "the garage is installed");
            var withGarage = OpenEnds(LotFence.GeometryFor(lot, state));
            AssertEndsOn(withGarage, site.FenceConnectorEnds(GarageLevel), "level 2: the garage's outer wall");

            Assert.That(withGarage.Count(e => levelOne.Any(b => Near(e, b))), Is.EqualTo(1),
                "only the piece-side connector moves when the garage goes in");
        }

        [Test]
        public void TheLotLayout_ReservesTheConnectorsTheFencedHouseDraws()
        {
            // world.md: the layout's connector strips are "the same runs the world's
            // fence draws"; a fenced house always has a garage, so the layout reserves
            // them out to the garage's outer wall and the far side wall (#979: behind a
            // side porch).
            foreach (var baseId in AllBases)
            foreach (var mirrored in new[] { false, true })
            {
                var layout = LotLayout.Compute(LotKind.CulDeSac, baseId, mirrored, LotLayout.SeedFor(baseId));
                Assume.That(layout.Mirrored, Is.EqualTo(mirrored));
                var (low, high) = HousePieces.FenceConnectorEnds(baseId, HousePieces.LastPieceLevel, mirrored);
                var placement = layout.Placement;
                var half = layout.Envelope.Width / 2f;
                var connectors = layout.Reservations.Where(r => r.Kind == LotReservationKind.FenceConnector)
                    .Select(r => r.Shape.Bounds).ToList();
                var what = $"base {baseId} mirrored {mirrored}";
                Assert.That(connectors.Any(c => Math.Abs(c.MinX + half) < Epsilon
                                                && Math.Abs(c.MaxX - (placement.PivotAcross + low.X)) < Epsilon
                                                && Math.Abs((c.MinY + c.MaxY) / 2f - (placement.PivotDepth + low.Y)) < Epsilon),
                    Is.True, what + ": the -X connector runs from its fence to the house, on its depth");
                Assert.That(connectors.Any(c => Math.Abs(c.MinX - (placement.PivotAcross + high.X)) < Epsilon
                                                && Math.Abs(c.MaxX - half) < Epsilon
                                                && Math.Abs((c.MinY + c.MaxY) / 2f - (placement.PivotDepth + high.Y)) < Epsilon),
                    Is.True, what + ": the +X connector runs from the house to its fence, on its depth");
            }
        }

        private static bool EndsPartwayAlong(HouseAttachPoint end, HouseRect porch)
        {
            var onOrInside = end.X >= porch.MinX - Epsilon && end.X <= porch.MaxX + Epsilon
                             && end.Y >= porch.MinY - Epsilon && end.Y <= porch.MaxY + Epsilon;
            if (!onOrInside)
            {
                return false;
            }

            var atCornerX = Math.Abs(end.X - porch.MinX) < Epsilon || Math.Abs(end.X - porch.MaxX) < Epsilon;
            var atCornerY = Math.Abs(end.Y - porch.MinY) < Epsilon || Math.Abs(end.Y - porch.MaxY) < Epsilon;
            return !(atCornerX && atCornerY);
        }

        private static float Dot(GridPoint a, GridPoint b) => a.X * b.X + a.Z * b.Z;

        private static List<GridPoint> OpenEnds(IReadOnlyList<FenceRun> runs) => new List<GridPoint> { runs[0].A, runs[4].B };

        private static void AssertEndsOn(List<GridPoint> ends, (GridPoint Low, GridPoint High) expected, string what)
        {
            Assert.That(ends.Count(e => Near(e, expected.Low)), Is.EqualTo(1), what + ": one end on the low connector end");
            Assert.That(ends.Count(e => Near(e, expected.High)), Is.EqualTo(1), what + ": one end on the high connector end");
        }

        private static bool Near(GridPoint a, GridPoint b) =>
            Math.Abs(a.X - b.X) < JsonTolerance && Math.Abs(a.Z - b.Z) < JsonTolerance;
    }
}
