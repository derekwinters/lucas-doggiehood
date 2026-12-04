using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #299 drew a zone-built house (id >= 5) from its rolled
    /// <see cref="HouseVariant"/> — a Kenney ladder mesh with a generated palette
    /// tint — and fell back to graybox without a variant. Since #1110/#1111 a
    /// zone house draws like every other house: its stored base's Blender model
    /// (base-NN-level1) at every level, painted in its colour scheme, and its
    /// framing (base-NN-framing) while vacant (#609). The variant is a migration-only record, so a
    /// house without one still draws its base.
    /// </summary>
    public class ZoneHouseArtTests
    {
        /// <summary>One 8-bit colour step, as HouseSchemePainterTests allows.</summary>
        private const float ColourTolerance = 1f / 255f;

        private GameObject container;
        private GameState state;
        private HouseLot lot;

        [SetUp]
        public void SetUp()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            container = new GameObject("ZoneHouseArtTestContainer");
            state = FrontierEditModeWorld.WithFirstTileUnlocked();
            lot = FrontierEditModeWorld.FirstTileLots(state)[0];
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

        private House ZoneHouse(int level, bool isVacant, bool withVariant = true)
        {
            var design = HouseDesignAssignment.For(lot.HouseId);
            return new House(lot.HouseId, lot.Quadrant, isVacant, level,
                withVariant ? HouseVariantAssignment.ForHouse(lot.HouseId) : (HouseVariant?)null,
                design.BaseId, design.SchemeId);
        }

        private GameObject Build(House house)
        {
            return WorldBuilder.BuildHouse(container.transform, house, lot, state);
        }

        private string ExpectedModel => HouseBases.Get(HouseDesignAssignment.For(lot.HouseId).BaseId).FinishedModelName;

        [Test]
        public void BuildHouse_ForAZoneHouse_RendersItsBaseModel_NotGraybox()
        {
            var houseRoot = Build(ZoneHouse(House.InitialLevel, isVacant: false));

            var childNames = houseRoot.GetComponentsInChildren<Transform>().Select(t => t.name).ToList();
            Assert.That(childNames, Does.Contain(WorldBuilder.HouseModelChildName), "a zone house renders its base model");
            Assert.That(childNames, Has.No.Member("Walls"), "a zone house must not use the graybox fallback");
        }

        [Test]
        public void BuildHouse_ForAZoneHouse_AtEveryLevel_RendersItsStoredBase()
        {
            var sourceMeshes = Resources.Load<GameObject>(ExpectedModel)
                .GetComponentsInChildren<MeshFilter>().Select(mf => mf.sharedMesh)
                .Where(m => m != null).ToList();

            for (var level = House.InitialLevel;
                 level <= Doggiehood.Core.Expansion.HouseUpgradeNumbers.MaxLevel;
                 level++)
            {
                var houseRoot = Build(ZoneHouse(level, isVacant: false));

                var model = houseRoot.transform.Find(WorldBuilder.HouseModelChildName);
                Assert.That(model, Is.Not.Null, $"level {level} renders a model");
                var houseMeshes = model.GetComponentsInChildren<MeshFilter>()
                    .Select(mf => mf.sharedMesh).Where(m => m != null).ToList();
                Assert.That(houseMeshes, Is.Not.Empty, $"level {level} renders no mesh");
                Assert.That(houseMeshes, Is.SubsetOf(sourceMeshes), $"level {level} renders {ExpectedModel}");

                Object.DestroyImmediate(houseRoot);
            }
        }

        [Test]
        public void BuildHouse_ForAnOccupiedZoneHouse_PaintsItInItsColourScheme()
        {
            var house = ZoneHouse(House.InitialLevel, isVacant: false);
            var scheme = HouseSchemePainter.Schemes.Get(house.SchemeId);

            var model = Build(house).transform.Find(WorldBuilder.HouseModelChildName);
            Assert.That(model, Is.Not.Null);
            var painted = 0;
            foreach (var material in model.GetComponentsInChildren<Renderer>()
                         .SelectMany(r => r.sharedMaterials).Where(m => m != null))
            {
                if (!scheme.TryGetMaterialHex(material.name, out var hex))
                {
                    continue;
                }

                var expected = CoreColors.FromHex(hex);
                foreach (var property in HouseSchemePainter.ColourProperties.Where(p => material.HasProperty(p)))
                {
                    var color = material.GetColor(property);
                    Assert.That(color.r, Is.EqualTo(expected.r).Within(ColourTolerance), $"{material.name}.{property} R");
                    Assert.That(color.g, Is.EqualTo(expected.g).Within(ColourTolerance), $"{material.name}.{property} G");
                    Assert.That(color.b, Is.EqualTo(expected.b).Within(ColourTolerance), $"{material.name}.{property} B");
                    painted++;
                }
            }

            Assert.That(painted, Is.GreaterThan(0), "the zone house has scheme-painted materials");
        }

        [Test]
        public void BuildHouse_ForAVacantZoneHouse_DrawsItsFraming_NotATint()
        {
            // #609: a vacant zone house draws its stored base's framing model at
            // every level, its materials as exported rather than vacancy grey.
            var framing = HouseBases.Get(HouseDesignAssignment.For(lot.HouseId).BaseId).FramingModelName;
            var sourceMeshes = Resources.Load<GameObject>(framing)
                .GetComponentsInChildren<MeshFilter>().Select(mf => mf.sharedMesh)
                .Where(m => m != null).ToList();
            var grey = CoreColors.FromHex(Palette.VacantHouseTintHex);

            for (var level = House.InitialLevel;
                 level <= Doggiehood.Core.Expansion.HouseUpgradeNumbers.MaxLevel;
                 level++)
            {
                var houseRoot = Build(ZoneHouse(level, isVacant: true));
                var model = houseRoot.transform.Find(WorldBuilder.HouseModelChildName);
                Assert.That(model, Is.Not.Null, $"level {level} renders a model");
                var houseMeshes = model.GetComponentsInChildren<MeshFilter>()
                    .Select(mf => mf.sharedMesh).Where(m => m != null).ToList();
                Assert.That(houseMeshes, Is.Not.Empty, $"level {level} renders a mesh");
                Assert.That(houseMeshes, Is.SubsetOf(sourceMeshes), $"vacant level {level} renders {framing}");

                var colours = model.GetComponentsInChildren<Renderer>()
                    .SelectMany(r => r.sharedMaterials).Where(m => m != null)
                    .SelectMany(m => HouseSchemePainter.ColourProperties.Where(p => m.HasProperty(p)).Select(p => m.GetColor(p)))
                    .ToList();
                Assert.That(colours.Any(c => Mathf.Abs(c.r - grey.r) > ColourTolerance
                        || Mathf.Abs(c.g - grey.g) > ColourTolerance
                        || Mathf.Abs(c.b - grey.b) > ColourTolerance), Is.True,
                    $"vacant level {level} is drawn as exported, not under the vacancy grey");

                Object.DestroyImmediate(houseRoot);
            }
        }

        [Test]
        public void BuildHouse_ForAZoneHouseWithNoVariant_StillDrawsItsBase()
        {
            // The ladder variant is a migration-only record since #1111: a house
            // without one is drawn from its base like any other.
            var houseRoot = Build(ZoneHouse(House.InitialLevel, isVacant: false, withVariant: false));

            var childNames = houseRoot.GetComponentsInChildren<Transform>().Select(t => t.name).ToList();
            Assert.That(childNames, Does.Contain(WorldBuilder.HouseModelChildName), "a variant-less house draws its base");
            Assert.That(childNames, Has.No.Member("Walls"));
        }
    }
}
