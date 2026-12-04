using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #810: Core cuts each road tile's sidewalk into the approved P1 concrete slabs exactly as
    /// the paving set does (dh_paving_geom.sidewalk_slabs). The reference is
    /// art-source/blender/environment/paving/slab_layout.json, written by that set's
    /// dump_layout.py from the Python layout itself: every tile type with no lots, and a few
    /// cases with a lot's walkway and driveway joints on the sidewalk. Core must match it slab for
    /// slab: the same joints, each slab's shape (centre and area), atlas slot and tone.
    /// </summary>
    public class SidewalkSlabLayoutTests
    {
        private const double StationTolerance = 1e-6;
        private const double CentreMatch = 1e-4;
        private const double AreaTolerance = 1e-6;
        private const double ToneTolerance = 1e-6;
        private const double MinRunSlab = 0.75;

        /// <summary>A centre this close to a half centimetre is on the hash's rounding knife edge.</summary>
        private const double KnifeEdge = 1e-9;
        private const double KnifeEdgeNudge = 1e-6;

        private static bool OnAHalfCentimetre(double metres)
        {
            var cm = metres * PavingNumbers.HashStepsPerMetre;
            return Math.Abs(cm - Math.Floor(cm) - 0.5) < KnifeEdge * PavingNumbers.HashStepsPerMetre;
        }

        private static JsonElement reference;

        private static JsonElement Reference()
        {
            if (reference.ValueKind != JsonValueKind.Undefined) return reference;
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "art-source")))
            {
                dir = dir.Parent;
            }

            Assert.IsNotNull(dir, "art-source/ not found above the test binaries");
            var path = Path.Combine(dir.FullName, "art-source", "blender", "environment", "paving", "slab_layout.json");
            reference = JsonDocument.Parse(File.ReadAllText(path)).RootElement;
            return reference;
        }

        private static IEnumerable<TileType> RoadTypes() =>
            Enum.GetValues(typeof(TileType)).Cast<TileType>().Where(t => TileCatalog.Get(t).RoadEdges.Count > 0);

        [Test]
        public void TheReferenceUsesTheP1SpacingAndHashSeed()
        {
            Assert.That(Reference().GetProperty("spacing").GetDouble(), Is.EqualTo(PavingNumbers.JointSpacing));
            Assert.That(Reference().GetProperty("seed").GetInt32(), Is.EqualTo(PavingNumbers.HashSeed));
        }

        [Test]
        public void EveryRoadTileType_HasAReferenceLayout()
        {
            var tiles = Reference().GetProperty("tiles");
            foreach (var type in RoadTypes())
            {
                Assert.That(tiles.TryGetProperty(type.ToString(), out _), Is.True, type.ToString());
            }
        }

        [TestCaseSource(nameof(RoadTypes))]
        public void WithNoLots_TheSlabLayoutMatchesThePythonLayout_SlabForSlab(TileType type)
        {
            var expected = Reference().GetProperty("tiles").GetProperty(type.ToString());
            var layout = SidewalkSlabLayout.For(type, 0.0, 0.0, Array.Empty<PavingPoint>());
            AssertMatches(expected, layout, type.ToString());
        }

        [Test]
        public void WithALotsWalkwayAndDrivewayJoints_TheSlabLayoutMatchesThePythonLayout()
        {
            foreach (var row in Reference().GetProperty("frontage").EnumerateArray())
            {
                var type = (TileType)Enum.Parse(typeof(TileType), row.GetProperty("type").GetString());
                var points = row.GetProperty("points").EnumerateArray()
                    .Select(p => new PavingPoint(p[0].GetDouble(), p[1].GetDouble())).ToList();
                var layout = SidewalkSlabLayout.For(type, 0.0, 0.0, points);
                AssertMatches(row, layout, type + " with frontage");
            }
        }

        [TestCaseSource(nameof(RoadTypes))]
        public void WithNoLots_NoRunSlabIsShorterThanHalfTheJointSpacing(TileType type)
        {
            var layout = SidewalkSlabLayout.For(type, 0.0, 0.0, Array.Empty<PavingPoint>());
            foreach (var slab in layout.Slabs.Where(s => s.Mode == PavingSlabMode.Run))
            {
                Assert.That(slab.S1 - slab.S0, Is.GreaterThanOrEqualTo(MinRunSlab - StationTolerance), type.ToString());
            }
        }

        [TestCaseSource(nameof(RoadTypes))]
        public void EveryTileEdge_IsAJoint_SoNoSlabStraddlesTwoTiles(TileType type)
        {
            var half = WorldDimensions.TileSize / 2.0;
            var layout = SidewalkSlabLayout.For(type, 0.0, 0.0, Array.Empty<PavingPoint>());
            foreach (var slab in layout.Slabs)
            {
                foreach (var p in slab.Outline)
                {
                    Assert.That(Math.Abs(p.X), Is.LessThanOrEqualTo(half + StationTolerance), type.ToString());
                    Assert.That(Math.Abs(p.Z), Is.LessThanOrEqualTo(half + StationTolerance), type.ToString());
                }
            }

            foreach (var run in layout.Runs)
            {
                Assert.That(run.Intervals.First().S0, Is.EqualTo(0.0).Within(StationTolerance), type.ToString());
                Assert.That(run.Intervals.Last().S1, Is.EqualTo(run.Length).Within(StationTolerance), type.ToString());
            }
        }

        [Test]
        public void TheSlabHash_ReadsTheSlabsWorldCentre_SoTheSameTileElsewhereVaries()
        {
            var here = SidewalkSlabLayout.For(TileType.StraightEW, 0.0, 0.0, Array.Empty<PavingPoint>());
            var there = SidewalkSlabLayout.For(TileType.StraightEW, WorldDimensions.TileSize, 0.0,
                Array.Empty<PavingPoint>());
            Assert.That(there.Slabs.Select(s => s.Slot), Is.Not.EqualTo(here.Slabs.Select(s => s.Slot)));
            Assert.That(there.Slabs.Sum(s => s.Area), Is.EqualTo(here.Slabs.Sum(s => s.Area)).Within(AreaTolerance));
        }

        [Test]
        public void TheSlabHash_IsTheSeededCrc32OfTheCentimetreCentre()
        {
            // dh_paving_geom.slab_hash(1.234, -5.678): crc32("803,123,-568").
            var (slot, tone) = PavingSlabHash.For(1.234, -5.678);
            var crc = PavingSlabHash.Crc32(System.Text.Encoding.ASCII.GetBytes("803,123,-568"));
            Assert.That(slot, Is.EqualTo((int)(crc % PavingNumbers.VariantCount)));
            Assert.That(tone, Is.EqualTo(PavingNumbers.ToneMin
                + (PavingNumbers.ToneMax - PavingNumbers.ToneMin) * ((crc >> 8) & 0xFF) / 255.0).Within(ToneTolerance));
            Assert.That(PavingSlabHash.Crc32(System.Text.Encoding.ASCII.GetBytes("123456789")), Is.EqualTo(0xCBF43926u));
        }

        private static void AssertMatches(JsonElement expected, SidewalkSlabLayout layout, string label)
        {
            var runs = expected.GetProperty("runs").EnumerateArray().ToList();
            Assert.That(layout.Runs.Count, Is.EqualTo(runs.Count), label + ": runs");
            for (var i = 0; i < runs.Count; i++)
            {
                Assert.That(layout.Runs[i].Length, Is.EqualTo(runs[i].GetProperty("length").GetDouble()).Within(StationTolerance),
                    $"{label}: run {i} length");
                var intervals = runs[i].GetProperty("intervals").EnumerateArray().ToList();
                Assert.That(layout.Runs[i].Intervals.Count, Is.EqualTo(intervals.Count), $"{label}: run {i} joints");
                for (var k = 0; k < intervals.Count; k++)
                {
                    var got = layout.Runs[i].Intervals[k];
                    Assert.That(got.S0, Is.EqualTo(intervals[k][0].GetDouble()).Within(StationTolerance), $"{label}: run {i} joint {k}");
                    Assert.That(got.S1, Is.EqualTo(intervals[k][1].GetDouble()).Within(StationTolerance), $"{label}: run {i} joint {k}");
                    Assert.That(got.IsBox, Is.EqualTo(intervals[k][2].GetString() == "box"), $"{label}: run {i} joint {k}");
                }
            }

            var slabs = expected.GetProperty("slabs").EnumerateArray().ToList();
            Assert.That(layout.Slabs.Count, Is.EqualTo(slabs.Count), label + ": slabs");
            var unmatched = layout.Slabs.ToList();
            foreach (var want in slabs)
            {
                var cx = want.GetProperty("cx").GetDouble();
                var cz = want.GetProperty("cy").GetDouble();
                var got = unmatched.OrderBy(s => Math.Abs(s.CentroidX - cx) + Math.Abs(s.CentroidZ - cz)).First();
                var where = $"{label}: slab at ({cx}, {cz})";
                Assert.That(got.CentroidX, Is.EqualTo(cx).Within(CentreMatch), where);
                Assert.That(got.CentroidZ, Is.EqualTo(cz).Within(CentreMatch), where);
                unmatched.Remove(got);
                Assert.That(got.Area, Is.EqualTo(want.GetProperty("area").GetDouble()).Within(AreaTolerance), where + " area");
                Assert.That(got.Mode, Is.EqualTo(want.GetProperty("mode").GetString() == "box" ? PavingSlabMode.Box : PavingSlabMode.Run),
                    where + " mode");
                if (got.Mode == PavingSlabMode.Run)
                {
                    Assert.That(got.RunIndex, Is.EqualTo(want.GetProperty("run").GetInt32()), where + " run");
                    Assert.That(got.S0, Is.EqualTo(want.GetProperty("s0").GetDouble()).Within(StationTolerance), where + " s0");
                    Assert.That(got.S1, Is.EqualTo(want.GetProperty("s1").GetDouble()).Within(StationTolerance), where + " s1");
                }

                if (OnAHalfCentimetre(cx) || OnAHalfCentimetre(cz))
                {
                    // The centre sits exactly on a half centimetre, where the last bit of float
                    // summation decides which way it rounds: either neighbour is the same slab.
                    var either = new[] { -KnifeEdgeNudge, KnifeEdgeNudge }
                        .SelectMany(dx => new[] { -KnifeEdgeNudge, KnifeEdgeNudge }
                            .Select(dz => PavingSlabHash.For(cx + dx, cz + dz).Slot))
                        .ToList();
                    Assert.That(either, Has.Member(got.Slot), where + " slot");
                    continue;
                }

                Assert.That(got.Slot, Is.EqualTo(want.GetProperty("slot").GetInt32()), where + " slot");
                Assert.That(got.Tone, Is.EqualTo(want.GetProperty("tone").GetDouble()).Within(ToneTolerance), where + " tone");
            }
        }
    }
}
