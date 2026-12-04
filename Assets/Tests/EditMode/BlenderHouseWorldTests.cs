using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Economy;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #1111: every house in the world draws its stored base's finished Blender
    /// model (base-NN-level1) at its Blender placement — never a Kenney
    /// building-type mesh — and the trees, pool and walkway fitted around it stay
    /// off the house that is actually drawn.
    /// </summary>
    public class BlenderHouseWorldTests
    {
        /// <summary>How far the drawn model's renderer bounds may sit from the site's
        /// outline: the glb's own extents equal bounds_finished to the centimetre.</summary>
        private const float BoundsTolerance = 0.05f;

        /// <summary>Allowance for float rounding on a clearance that is exactly met.</summary>
        private const float ClearanceTolerance = 0.01f;

        /// <summary>One 8-bit colour step, as HouseSchemePainterTests allows.</summary>
        private const float ColourTolerance = 1f / 255f;

        private const string ModelChildName = "Model";
        private const string KenneyMeshPrefix = "building-type-";

        private GameObject root;
        private GameState state;

        [SetUp]
        public void BuildWorld()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            WorldBuilder.ForceFencesVisible = false;

            // The starting houses plus one built zone house whose stored base is
            // not its roll (as a migrated save's would be), each with a pool.
            state = FrontierEditModeWorld.WithFirstTileUnlocked(HouseBuildNumbers.Cost(0));
            var zoneLot = FrontierEditModeWorld.FirstTileLots(state)[0];
            Assert.That(state.TryBuildHouse(zoneLot.HouseId), Is.True, "the zone house builds");
            var rolled = HouseDesignAssignment.For(zoneLot.HouseId).BaseId;
            state.RestoreHouseDesign(zoneLot.HouseId,
                rolled == HouseBases.Count ? HouseBases.FirstBaseId : rolled + 1, HouseBases.FirstSchemeId);
            foreach (var house in state.Houses)
            {
                state.AddPlacedItem(house.Id, ItemCatalog.PoolItemName);
            }

            root = WorldBuilder.Build(state);
        }

        [TearDown]
        public void DestroyWorld()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            WorldBuilder.ForceFencesVisible = false;
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EveryHouse_LoadsItsStoredBasesBlenderModel_NeverAKenneyMesh()
        {
            foreach (var house in state.Houses)
            {
                var model = ModelOf(house.Id);
                var expectedName = HouseBases.Get(house.BaseId).FinishedModelName;
                var expected = Resources.Load<GameObject>(expectedName);
                Assert.That(expected, Is.Not.Null, expectedName + " loads from Resources");

                Assert.That(MeshNames(model), Is.EquivalentTo(MeshNames(expected)),
                    $"house {house.Id} draws {expectedName}");
                Assert.That(MeshNames(model).Any(n => n.StartsWith(KenneyMeshPrefix)), Is.False,
                    $"house {house.Id} loads no {KenneyMeshPrefix}* mesh");
            }
        }

        [Test]
        public void EveryHouse_IsDrawnOnItsSitesOutline_AtBlenderScaleAndYaw_MirroredWhenItsLayoutIs()
        {
            foreach (var house in state.Houses)
            {
                var site = HouseSite.For(state.GetHouseLot(house.Id), state);
                var model = ModelOf(house.Id);

                var drawn = XZBounds(model);
                var outline = site.DrawnOutline;
                Assert.That(drawn.MinX, Is.EqualTo(outline.MinX).Within(BoundsTolerance), $"house {house.Id} min X");
                Assert.That(drawn.MaxX, Is.EqualTo(outline.MaxX).Within(BoundsTolerance), $"house {house.Id} max X");
                Assert.That(drawn.MinZ, Is.EqualTo(outline.MinZ).Within(BoundsTolerance), $"house {house.Id} min Z");
                Assert.That(drawn.MaxZ, Is.EqualTo(outline.MaxZ).Within(BoundsTolerance), $"house {house.Id} max Z");

                Assert.That(model.transform.lossyScale.y, Is.EqualTo(1f).Within(ClearanceTolerance),
                    $"house {house.Id} is drawn 1 : 1");
                Assert.That(Mathf.Sign(model.transform.localScale.x), Is.EqualTo(site.Mirrored ? -1f : 1f),
                    $"house {house.Id} is mirrored exactly when its layout is");
            }
        }

        [Test]
        public void AVacantHouse_KeepsTheGreyVacancyTint()
        {
            var vacant = state.Houses.First(h => h.IsVacant);
            var grey = CoreColors.FromHex(Palette.VacantHouseTintHex);
            var tinted = 0;
            foreach (var material in ModelOf(vacant.Id).GetComponentsInChildren<Renderer>(true)
                         .SelectMany(r => r.sharedMaterials).Where(m => m != null))
            {
                foreach (var property in HouseSchemePainter.ColourProperties.Where(material.HasProperty))
                {
                    var actual = material.GetColor(property);
                    Assert.That(Mathf.Abs(actual.r - grey.r) < ColourTolerance
                        && Mathf.Abs(actual.g - grey.g) < ColourTolerance
                        && Mathf.Abs(actual.b - grey.b) < ColourTolerance, Is.True,
                        $"house {vacant.Id}: {material.name}.{property} is {actual}, the vacancy grey is {grey}");
                    tinted++;
                }
            }

            Assert.That(tinted, Is.GreaterThan(0), $"house {vacant.Id}: its materials carry the vacancy grey");
        }

        [Test]
        public void TreesPoolAndWalkway_NeverOverlapTheDrawnHouse()
        {
            foreach (var house in state.Houses)
            {
                var drawn = XZBounds(ModelOf(house.Id));

                var yard = root.transform.Find(WorldBuilder.YardLandscapingNamePrefix + house.Id);
                Assert.That(yard, Is.Not.Null, $"house {house.Id} has yard trees");
                foreach (Transform tree in yard)
                {
                    Assert.That(drawn.DistanceTo(new GridPoint(tree.position.x, tree.position.z)),
                        Is.GreaterThanOrEqualTo(YardLandscaping.TreeFootprintRadius - ClearanceTolerance),
                        $"house {house.Id}: {tree.name} stands clear of the drawn house");
                }

                var pool = root.transform.Find(PoolView.NamePrefix + house.Id);
                Assert.That(pool, Is.Not.Null, $"house {house.Id} draws its pool");
                Assert.That(drawn.DistanceTo(new GridPoint(pool.position.x, pool.position.z)),
                    Is.GreaterThanOrEqualTo(PoolPlacement.PoolFootprintRadius - ClearanceTolerance),
                    $"house {house.Id}: the pool stands clear of the drawn house");

                var walkway = root.transform.Find(WorldBuilder.WalkwayNamePrefix + house.Id);
                Assert.That(walkway, Is.Not.Null, $"house {house.Id} has a front walkway");
                foreach (Transform piece in walkway)
                {
                    Assert.That(drawn.DistanceTo(new GridPoint(piece.position.x, piece.position.z)),
                        Is.GreaterThan(0f), $"house {house.Id}: walkway {piece.name} runs outside the drawn house");
                }
            }
        }

        private GameObject ModelOf(int houseId)
        {
            var houseRoot = root.transform.Find(WorldBuilder.HouseNamePrefix + houseId);
            Assert.That(houseRoot, Is.Not.Null, $"house {houseId} is built");
            var model = houseRoot.Find(ModelChildName);
            Assert.That(model, Is.Not.Null, $"house {houseId} draws a model, not the graybox");
            return model.gameObject;
        }

        private static List<string> MeshNames(GameObject go)
        {
            return go.GetComponentsInChildren<MeshFilter>(true)
                .Where(f => f.sharedMesh != null).Select(f => f.sharedMesh.name)
                .Concat(go.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Where(r => r.sharedMesh != null).Select(r => r.sharedMesh.name))
                .ToList();
        }

        private static LotRect XZBounds(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers, Is.Not.Empty, model.name + " has renderers");
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            return new LotRect(bounds.min.x, bounds.max.x, bounds.min.z, bounds.max.z);
        }
    }
}
