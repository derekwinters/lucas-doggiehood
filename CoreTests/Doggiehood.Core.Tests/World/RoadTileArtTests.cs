using System;
using System.Linq;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #809: every road tile type renders one whole-tile model from the Blender
    /// road kit (look A, #802), loaded from
    /// <c>Assets/Art/World/roads/Resources/exports/</c>. Each kit model is built
    /// in its own tile type's orientation (Blender x east, y north = Core X, Z),
    /// so one fixed yaw undoes the glTF import's ground mapping for all of them
    /// (Blender (x, y) lands at Unity (-x, -y), docs/engineering/blender-pipeline.md).
    /// The empirical check against the imported meshes is the EditMode
    /// <c>RoadKitArtTests</c>.
    /// </summary>
    public class RoadTileArtTests
    {
        private static TileType[] RoadTypes() =>
            Enum.GetValues(typeof(TileType)).Cast<TileType>().Where(t => t != TileType.GreenSpace).ToArray();

        [TestCaseSource(nameof(RoadTypes))]
        public void EveryRoadTileType_LoadsItsOwnLookAKitModel(TileType type)
        {
            Assert.That(RoadTileArt.TryGetPiece(type, out var piece), Is.True);
            Assert.That(piece.ResourceKey, Is.EqualTo("exports/road_a_" + type));
        }

        [Test]
        public void TheFifteenRoadTypes_LoadFifteenDistinctModels()
        {
            var keys = RoadTypes().Select(t =>
            {
                RoadTileArt.TryGetPiece(t, out var piece);
                return piece.ResourceKey;
            }).ToList();
            Assert.That(keys, Has.Count.EqualTo(15));
            Assert.That(keys, Is.Unique);
        }

        [Test]
        public void GreenSpace_HasNoRoadModel()
        {
            Assert.That(RoadTileArt.TryGetPiece(TileType.GreenSpace, out _), Is.False);
        }

        [TestCaseSource(nameof(RoadTypes))]
        public void TheYaw_PutsEveryKitPointBackWhereCoreHasIt(TileType type)
        {
            // Blender (x, y) imports at model-local (-x, -y); the piece's yaw (a
            // clockwise turn about +Y, as Unity's Quaternion.Euler(0, yaw, 0)
            // rotates the ground) must bring it back to Core (x, y).
            RoadTileArt.TryGetPiece(type, out var piece);
            var radians = piece.YawDegrees * Math.PI / 180.0;
            const double x = 12.0, y = -7.0;
            double localX = -x, localZ = -y;
            var worldX = localX * Math.Cos(radians) + localZ * Math.Sin(radians);
            var worldZ = -localX * Math.Sin(radians) + localZ * Math.Cos(radians);
            Assert.That(worldX, Is.EqualTo(x).Within(1e-6));
            Assert.That(worldZ, Is.EqualTo(y).Within(1e-6));
        }

        [TestCase(TileType.FourWay)]
        [TestCase(TileType.TeeNorth)]
        [TestCase(TileType.TeeSouth)]
        [TestCase(TileType.TeeEast)]
        [TestCase(TileType.TeeWest)]
        public void Intersections_BakeTheirCrosswalks(TileType type)
        {
            Assert.That(RoadTileArt.TryGetPiece(type, out var piece), Is.True);
            Assert.That(piece.HasBakedCrosswalks, Is.True);
        }

        [TestCase(TileType.StraightNS)]
        [TestCase(TileType.StraightEW)]
        [TestCase(TileType.TurnNE)]
        [TestCase(TileType.TurnSW)]
        [TestCase(TileType.CulDeSacNorth)]
        [TestCase(TileType.CulDeSacWest)]
        public void NonIntersections_HaveNoCrosswalks(TileType type)
        {
            Assert.That(RoadTileArt.TryGetPiece(type, out var piece), Is.True);
            Assert.That(piece.HasBakedCrosswalks, Is.False);
        }
    }
}
