using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#778: the fixed upgrade path, each piece's attach point and its
    /// fitted per-base footprint. The footprints are pinned to the numbers in
    /// art-source/blender/bases_stats.json so Core and Blender cannot drift.</summary>
    public class HousePieceFootprintTests
    {
        private const float JsonTolerance = 0.011f; // the JSON rounds to 0.01 m
        private static readonly int[] AllBases = Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count).ToArray();

        internal static JsonElement LoadStats()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "art-source")))
            {
                dir = dir.Parent;
            }

            Assert.IsNotNull(dir, "art-source/ not found above the test binaries");
            var path = Path.Combine(dir.FullName, "art-source", "blender", "bases_stats.json");
            return JsonDocument.Parse(File.ReadAllText(path)).RootElement;
        }

        [Test]
        public void ThePathIsGarageThenDeckThenPatio()
        {
            Assert.AreEqual(HousePieceType.Garage, HousePieces.PieceAddedAtLevel(2));
            Assert.AreEqual(HousePieceType.Deck, HousePieces.PieceAddedAtLevel(3));
            Assert.AreEqual(HousePieceType.Patio, HousePieces.PieceAddedAtLevel(4));
            Assert.Throws<ArgumentOutOfRangeException>(() => HousePieces.PieceAddedAtLevel(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => HousePieces.PieceAddedAtLevel(5));
        }

        [Test]
        public void ALevelNHouseHasTheFirstNMinusOnePieces_OnEveryBase()
        {
            var order = new[] { HousePieceType.Garage, HousePieceType.Deck, HousePieceType.Patio };
            foreach (var baseId in AllBases)
            {
                for (var level = 1; level <= 4; level++)
                {
                    var installed = HousePieces.InstalledAt(baseId, level).Select(p => p.Type).ToArray();
                    CollectionAssert.AreEqual(order.Take(level - 1).ToArray(), installed, $"base {baseId} level {level}");
                }
            }
        }

        [Test]
        public void EveryBaseDeclaresSideAndBack_AndTheGarageDeclaresPatio()
        {
            foreach (var baseId in AllBases)
            {
                Assert.IsTrue(HousePieces.BaseDeclares(baseId, HouseAttachKind.Side), $"base {baseId} Side");
                Assert.IsTrue(HousePieces.BaseDeclares(baseId, HouseAttachKind.Back), $"base {baseId} Back");
                Assert.IsFalse(HousePieces.BaseDeclares(baseId, HouseAttachKind.Patio), $"base {baseId} must not declare Patio");
                Assert.AreEqual(HouseAttachKind.Patio, HousePieces.Get(baseId, HousePieceType.Garage).Declares);
                Assert.IsNull(HousePieces.Get(baseId, HousePieceType.Deck).Declares);
            }
        }

        [Test]
        public void PiecesUseTheirNamedAttachPoint_OnEveryBase()
        {
            foreach (var baseId in AllBases)
            {
                Assert.AreEqual(HouseAttachKind.Side, HousePieces.Get(baseId, HousePieceType.Garage).Attach);
                Assert.AreEqual(HouseAttachKind.Back, HousePieces.Get(baseId, HousePieceType.Deck).Attach);
                Assert.AreEqual(HouseAttachKind.Patio, HousePieces.Get(baseId, HousePieceType.Patio).Attach);
            }
        }

        [Test]
        public void EachPieceHasOneModelPerBase()
        {
            foreach (var baseId in AllBases)
            {
                Assert.AreEqual($"piece-garage-base-{baseId:00}", HousePieces.Get(baseId, HousePieceType.Garage).ModelName);
                Assert.AreEqual($"piece-deck-base-{baseId:00}", HousePieces.Get(baseId, HousePieceType.Deck).ModelName);
                Assert.AreEqual($"piece-patio-base-{baseId:00}", HousePieces.Get(baseId, HousePieceType.Patio).ModelName);
            }
        }

        [Test]
        public void PatioAttachPoint_IsTheGarageSlabBackEdge()
        {
            foreach (var baseId in AllBases)
            {
                var side = HouseBases.Get(baseId).Side;
                var patio = HousePieces.AttachPoint(baseId, HouseAttachKind.Patio);
                Assert.AreEqual(side.X + HousePieces.GarageWidth / 2f + HousePieces.SlabOverhang, patio.X, 0.001f);
                Assert.AreEqual(side.Y + HousePieces.GarageDepth / 2f + HousePieces.SlabOverhang, patio.Y, 0.001f);
            }
        }

        [Test]
        public void Level4Footprint_MatchesTheBlenderCompositeBounds_OnEveryBase()
        {
            var stats = LoadStats();
            foreach (var baseId in AllBases)
            {
                var c = stats.GetProperty(baseId.ToString()).GetProperty("placement_garage_road_side")
                    .GetProperty("composite").EnumerateArray().Select(e => e.GetSingle()).ToArray();
                var fp = HousePieces.Level4Footprint(baseId);
                Assert.AreEqual(c[0], fp.MinX, JsonTolerance, $"base {baseId} minX");
                Assert.AreEqual(c[1], fp.MaxX, JsonTolerance, $"base {baseId} maxX");
                Assert.AreEqual(c[2], fp.MinY, JsonTolerance, $"base {baseId} minY");
                Assert.AreEqual(c[3], fp.MaxY, JsonTolerance, $"base {baseId} maxY");
            }
        }

        [Test]
        public void BaseFootprints_MatchBoundsFinished_AndPieceNumbersMatchTheJson()
        {
            var stats = LoadStats();
            foreach (var baseId in AllBases)
            {
                var b = stats.GetProperty(baseId.ToString());
                var bf = b.GetProperty("bounds_finished").EnumerateArray().Select(e => e.GetSingle()).ToArray();
                var fp = HousePieces.BaseFootprint(baseId);
                Assert.AreEqual(bf[0], fp.MinX, JsonTolerance);
                Assert.AreEqual(bf[1], fp.MaxX, JsonTolerance);
                Assert.AreEqual(bf[2], fp.MinY, JsonTolerance);
                Assert.AreEqual(bf[3], fp.MaxY, JsonTolerance);

                var pieces = b.GetProperty("pieces");
                Assert.AreEqual(pieces.GetProperty("garage").GetProperty("width").GetSingle(), HousePieces.GarageWidth, JsonTolerance);
                Assert.AreEqual(pieces.GetProperty("garage").GetProperty("depth").GetSingle(), HousePieces.GarageDepth, JsonTolerance);
                Assert.AreEqual(pieces.GetProperty("garage").GetProperty("apron").GetSingle(), HousePieces.GarageApron, JsonTolerance);
                Assert.AreEqual(pieces.GetProperty("deck").GetProperty("width").GetSingle(), HousePieces.DeckWidth, JsonTolerance);
                Assert.AreEqual(pieces.GetProperty("deck").GetProperty("depth").GetSingle(), HousePieces.DeckDepth, JsonTolerance);
                Assert.AreEqual(pieces.GetProperty("deck").GetProperty("stair_gap").GetSingle(), HousePieces.DeckStairGap, JsonTolerance);
                Assert.AreEqual(pieces.GetProperty("patio").GetProperty("width").GetSingle(), HousePieces.PatioWidth, JsonTolerance);
                Assert.AreEqual(pieces.GetProperty("patio").GetProperty("depth").GetSingle(), HousePieces.PatioDepth, JsonTolerance);

                var attach = b.GetProperty("attach");
                var side = attach.GetProperty("ATTACH_ADDITION").EnumerateArray().Select(e => e.GetSingle()).ToArray();
                var back = attach.GetProperty("ATTACH_DECK").EnumerateArray().Select(e => e.GetSingle()).ToArray();
                Assert.AreEqual(side[0], HousePieces.AttachPoint(baseId, HouseAttachKind.Side).X, JsonTolerance);
                Assert.AreEqual(side[1], HousePieces.AttachPoint(baseId, HouseAttachKind.Side).Y, JsonTolerance);
                Assert.AreEqual(back[0], HousePieces.AttachPoint(baseId, HouseAttachKind.Back).X, JsonTolerance);
                Assert.AreEqual(back[1], HousePieces.AttachPoint(baseId, HouseAttachKind.Back).Y, JsonTolerance);
            }
        }

        [Test]
        public void Mirrored_AttachPointsAndFootprint_AreTheUnmirroredOnesWithXFlipped()
        {
            foreach (var baseId in AllBases)
            {
                foreach (HouseAttachKind kind in Enum.GetValues(typeof(HouseAttachKind)))
                {
                    var a = HousePieces.AttachPoint(baseId, kind);
                    var m = HousePieces.AttachPoint(baseId, kind, mirrored: true);
                    Assert.AreEqual(-a.X, m.X, 0.0001f);
                    Assert.AreEqual(a.Y, m.Y, 0.0001f);
                }

                var f = HousePieces.Level4Footprint(baseId);
                var fm = HousePieces.Level4Footprint(baseId, mirrored: true);
                Assert.AreEqual(-f.MaxX, fm.MinX, 0.0001f);
                Assert.AreEqual(-f.MinX, fm.MaxX, 0.0001f);
                Assert.AreEqual(f.MinY, fm.MinY, 0.0001f);
                Assert.AreEqual(f.MaxY, fm.MaxY, 0.0001f);
                Assert.AreEqual(-HousePieces.FrontDoorX(baseId), HousePieces.FrontDoorX(baseId, mirrored: true), 0.0001f);

                foreach (HousePieceType type in Enum.GetValues(typeof(HousePieceType)))
                {
                    var p = HousePieces.Get(baseId, type).Footprint;
                    var pm = HousePieces.Get(baseId, type, mirrored: true).Footprint;
                    Assert.AreEqual(-p.MaxX, pm.MinX, 0.0001f);
                    Assert.AreEqual(-p.MinX, pm.MaxX, 0.0001f);
                }
            }
        }

        [Test]
        public void UnknownBase_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => HousePieces.Get(0, HousePieceType.Garage));
            Assert.Throws<ArgumentOutOfRangeException>(() => HousePieces.Level4Footprint(11));
        }
    }
}
