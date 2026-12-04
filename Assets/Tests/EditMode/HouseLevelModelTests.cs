using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #59 rendered a house's current level from the Kenney
    /// HouseLevelModelTable ladder, and #454 re-aligned the house visual per
    /// level. Since #1111 every house draws its stored base's Blender model
    /// (base-NN-level1) at every level, at one fixed placement: an upgrade
    /// changes neither the base mesh nor where the house stands (the pieces it
    /// adds draw beside it, #783). #789 removed the ladder table and its meshes.
    /// The LOT (property) itself never resizes or moves.
    /// </summary>
    public class HouseLevelModelTests
    {
        private GameObject container;

        [SetUp]
        public void SetUp()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            container = new GameObject("HouseLevelModelTestContainer");
        }

        [TearDown]
        public void TearDown()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            if (container != null)
            {
                Object.DestroyImmediate(container);
            }
        }

        [Test]
        public void BuildHouse_FallsBackToGraybox_OnlyWhenItsModelCannotLoad()
        {
            // #1111: every house has a base, so no house id lacks a model (the old
            // "no ladder, so graybox" case is gone). The graybox "Walls" fallback is
            // reached only when the model itself can't load — simulated by the seam.
            var lot = NeighborhoodLayout.HouseLots.First();
            var house = new House(lot.HouseId, lot.Quadrant, isVacant: false);
            WorldBuilder.ForcePrimitiveFallback = true;

            var houseRoot = WorldBuilder.BuildHouse(container.transform, house, lot);

            var childNames = houseRoot.GetComponentsInChildren<Transform>().Select(t => t.name).ToList();
            Assert.That(childNames, Does.Contain("Walls"), "a house whose model can't load falls back to graybox");
            Assert.That(childNames, Has.No.Member(WorldBuilder.HouseModelChildName),
                "a house whose model can't load renders no model");
        }

        [Test]
        public void BuildHouse_AtEveryLevel_RendersItsBaseModel()
        {
            // #1111: levels 1..4 all render the house's base-NN-level1 model —
            // never the graybox "Walls" fallback, and never a different base mesh.
            // #783: beside it, exactly the pieces the level has installed.
            var lot = NeighborhoodLayout.HouseLots.First();
            string[] levelOneMeshes = null;

            for (var level = House.InitialLevel;
                 level <= Doggiehood.Core.Expansion.HouseUpgradeNumbers.MaxLevel;
                 level++)
            {
                var house = new House(lot.HouseId, lot.Quadrant, isVacant: false, level: level,
                    baseId: HouseDesignAssignment.For(lot.HouseId).BaseId);
                var houseRoot = WorldBuilder.BuildHouse(container.transform, house);

                var childNames = houseRoot.GetComponentsInChildren<Transform>().Select(t => t.name).ToList();
                Assert.That(childNames, Does.Contain(WorldBuilder.HouseModelChildName), $"level {level} renders its model");
                Assert.That(childNames, Has.No.Member("Walls"), $"level {level} should not use the graybox fallback");

                // #783: the base model is the same at every level; the pieces an
                // upgrade adds draw beside it under their own child, checked below.
                var model = houseRoot.transform.Find(WorldBuilder.HouseModelChildName);
                var meshes = model.GetComponentsInChildren<MeshFilter>()
                    .Where(f => f.sharedMesh != null).Select(f => f.sharedMesh.name).OrderBy(n => n).ToArray();
                if (levelOneMeshes == null)
                {
                    levelOneMeshes = meshes;
                }

                Assert.That(meshes, Is.EqualTo(levelOneMeshes), $"level {level} draws the same base as level 1");

                var expectedPieces = HouseModelResolver.ResolvePieceModels(house).Select(p => p.ModelName).ToArray();
                var pieces = houseRoot.transform.Find(WorldBuilder.HousePiecesChildName);
                var drawnPieces = pieces == null
                    ? new string[0]
                    : pieces.Cast<Transform>().Select(t => t.name).ToArray();
                Assert.That(drawnPieces, Is.EqualTo(expectedPieces), $"level {level} draws its installed pieces");
                if (level >= HousePieces.LevelAddingPiece(HousePieceType.Garage))
                {
                    Assert.That(drawnPieces,
                        Does.Contain(HousePieces.Get(house.BaseId, HousePieceType.Garage).ModelName),
                        $"level {level} adds the garage");
                }

                Object.DestroyImmediate(houseRoot);
            }
        }

        [Test]
        public void UpgradingAHouse_NeverMovesIt_NorResizesTheLot()
        {
            // #454 moved the Kenney house to each level's front-setback pivot.
            // Since #1111 the house stands at its site's pivot at every level
            // ("nothing moves when a piece is added"), and the LOT (property)
            // bounds never move or resize.
            var lot = NeighborhoodLayout.HouseLots.First();
            var levelOneBounds = LotBounds.QuadrantBounds(lot);
            var baseId = HouseDesignAssignment.For(lot.HouseId).BaseId;
            var expected = HouseSite.For(lot).Position;

            for (var level = House.InitialLevel;
                 level <= Doggiehood.Core.Expansion.HouseUpgradeNumbers.MaxLevel;
                 level++)
            {
                var house = new House(lot.HouseId, lot.Quadrant, isVacant: false, level: level, baseId: baseId);
                var houseRoot = WorldBuilder.BuildHouse(container.transform, house);

                Assert.That(houseRoot.transform.position.x, Is.EqualTo(expected.X).Within(0.001f),
                    $"level {level} house sits at its site's X");
                Assert.That(houseRoot.transform.position.z, Is.EqualTo(expected.Z).Within(0.001f),
                    $"level {level} house sits at its site's Z");

                var bounds = LotBounds.QuadrantBounds(lot);
                Assert.That(bounds.MinX, Is.EqualTo(levelOneBounds.MinX).Within(0.0001f), $"level {level} lot MinX");
                Assert.That(bounds.MaxX, Is.EqualTo(levelOneBounds.MaxX).Within(0.0001f), $"level {level} lot MaxX");
                Assert.That(bounds.MinZ, Is.EqualTo(levelOneBounds.MinZ).Within(0.0001f), $"level {level} lot MinZ");
                Assert.That(bounds.MaxZ, Is.EqualTo(levelOneBounds.MaxZ).Within(0.0001f), $"level {level} lot MaxZ");

                Object.DestroyImmediate(houseRoot);
            }
        }
    }
}
