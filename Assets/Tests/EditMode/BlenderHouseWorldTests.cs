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
    /// #1111: every house in the world draws its stored base's Blender model at
    /// its Blender placement — never a Kenney building-type mesh — and the trees,
    /// pool and walkway fitted around it stay off the house that is actually
    /// drawn. #609: the model is the one Core resolves, the base's framing
    /// (base-NN-framing) while vacant and its finished model (base-NN-level1)
    /// once occupied, drawn as exported rather than under a vacancy tint, and the
    /// house profile thumbnail draws the same model.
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
        public void EveryHouse_LoadsTheModelCoreResolves_FramingWhileVacant_NeverAKenneyMesh()
        {
            Assert.That(state.Houses.Any(h => h.IsVacant), Is.True, "sanity: the world holds a vacant house");
            Assert.That(state.Houses.Any(h => !h.IsVacant), Is.True, "sanity: the world holds an occupied house");
            foreach (var house in state.Houses)
            {
                var model = ModelOf(house.Id);
                var part = HouseBases.Get(house.BaseId);
                var expectedName = house.IsVacant ? part.FramingModelName : part.FinishedModelName;
                Assert.That(HouseModelResolver.ResolveModelName(house), Is.EqualTo(expectedName),
                    $"house {house.Id}: Core resolves the model the world draws");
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
                if (house.IsVacant)
                {
                    // #609: the framing shares the finished model's footprint and
                    // pivot but has no roof overhang or trim, so it sits inside the
                    // finished outline rather than on it.
                    Assert.That(drawn.MinX, Is.GreaterThanOrEqualTo(outline.MinX - BoundsTolerance), $"house {house.Id} framing min X");
                    Assert.That(drawn.MaxX, Is.LessThanOrEqualTo(outline.MaxX + BoundsTolerance), $"house {house.Id} framing max X");
                    Assert.That(drawn.MinZ, Is.GreaterThanOrEqualTo(outline.MinZ - BoundsTolerance), $"house {house.Id} framing min Z");
                    Assert.That(drawn.MaxZ, Is.LessThanOrEqualTo(outline.MaxZ + BoundsTolerance), $"house {house.Id} framing max Z");
                }
                else
                {
                    Assert.That(drawn.MinX, Is.EqualTo(outline.MinX).Within(BoundsTolerance), $"house {house.Id} min X");
                    Assert.That(drawn.MaxX, Is.EqualTo(outline.MaxX).Within(BoundsTolerance), $"house {house.Id} max X");
                    Assert.That(drawn.MinZ, Is.EqualTo(outline.MinZ).Within(BoundsTolerance), $"house {house.Id} min Z");
                    Assert.That(drawn.MaxZ, Is.EqualTo(outline.MaxZ).Within(BoundsTolerance), $"house {house.Id} max Z");
                }

                Assert.That(model.transform.lossyScale.y, Is.EqualTo(1f).Within(ClearanceTolerance),
                    $"house {house.Id} is drawn 1 : 1");
                Assert.That(Mathf.Sign(model.transform.localScale.x), Is.EqualTo(site.Mirrored ? -1f : 1f),
                    $"house {house.Id} is mirrored exactly when its layout is");
            }
        }

        [Test]
        public void AVacantHouse_DrawsItsFramingAsExported_NeverATint()
        {
            // #609: the framing itself says "not moved in yet"; the old flat
            // vacancy grey (#58) is gone from the model path. Every material slot
            // is either the imported material itself or its scheme-painted copy.
            var vacant = state.Houses.First(h => h.IsVacant);
            AssertDrawnAsExportedInItsScheme(ModelOf(vacant.Id),
                Resources.Load<GameObject>(HouseBases.Get(vacant.BaseId).FramingModelName), vacant.SchemeId,
                $"vacant house {vacant.Id}");
        }

        [Test]
        public void TheProfileThumbnail_DrawsTheSameModelAsTheWorld_FramingWhileVacant()
        {
            // #609: the house profile thumbnail resolves through the same Core
            // source as the world, so a vacant house's thumbnail is its framing.
            foreach (var house in state.Houses)
            {
                var portrait = PortraitSubjects.ForHouse(house);
                try
                {
                    Assert.That(MeshNames(portrait), Is.EquivalentTo(MeshNames(ModelOf(house.Id))),
                        $"house {house.Id}: the thumbnail draws the world's model");
                    if (house.IsVacant)
                    {
                        AssertDrawnAsExportedInItsScheme(portrait,
                            Resources.Load<GameObject>(HouseBases.Get(house.BaseId).FramingModelName), house.SchemeId,
                            $"vacant house {house.Id}'s thumbnail");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(portrait);
                }
            }
        }

        /// <summary>Every material slot under <paramref name="drawn"/> is the
        /// imported material of the same slot in <paramref name="source"/>, or a
        /// copy carrying the scheme's colour for that slot: nothing else tinted it.</summary>
        private static void AssertDrawnAsExportedInItsScheme(GameObject drawn, GameObject source, int schemeId, string what)
        {
            Assert.That(source, Is.Not.Null, what + ": its model loads");
            var scheme = HouseSchemePainter.Schemes.Get(schemeId);
            var drawnRenderers = drawn.GetComponentsInChildren<Renderer>(true);
            var sourceRenderers = source.GetComponentsInChildren<Renderer>(true);
            Assert.That(drawnRenderers.Length, Is.EqualTo(sourceRenderers.Length), what + ": renderer count");
            var slots = 0;
            for (var r = 0; r < drawnRenderers.Length; r++)
            {
                var drawnMaterials = drawnRenderers[r].sharedMaterials;
                var sourceMaterials = sourceRenderers[r].sharedMaterials;
                Assert.That(drawnMaterials.Length, Is.EqualTo(sourceMaterials.Length), what + ": slot count");
                for (var i = 0; i < drawnMaterials.Length; i++)
                {
                    var material = drawnMaterials[i];
                    Assert.That(material, Is.Not.Null, $"{what}: slot {i} has a material");
                    if (scheme.TryGetMaterialHex(material.name, out var hex))
                    {
                        var expected = CoreColors.FromHex(hex);
                        foreach (var property in HouseSchemePainter.ColourProperties.Where(material.HasProperty))
                        {
                            var actual = material.GetColor(property);
                            Assert.That(Mathf.Abs(actual.r - expected.r) < ColourTolerance
                                && Mathf.Abs(actual.g - expected.g) < ColourTolerance
                                && Mathf.Abs(actual.b - expected.b) < ColourTolerance, Is.True,
                                $"{what}: {material.name}.{property} is {actual}, its scheme colour is {expected}");
                        }
                    }
                    else
                    {
                        Assert.That(material, Is.SameAs(sourceMaterials[i]),
                            $"{what}: {material.name} is drawn as exported, not tinted");
                    }

                    slots++;
                }
            }

            Assert.That(slots, Is.GreaterThan(0), what + ": has material slots");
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
