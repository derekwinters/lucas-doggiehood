using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #810: the approved P1 concrete in the world. Every placed road tile draws its sidewalk,
    /// every house its front walkway and every garaged house its driveway as one mesh of Core's
    /// slabs (<see cref="SidewalkSlabLayout"/>, <see cref="LotPaving"/>) with the staged P1
    /// material; no Kenney path piece or graybox sidewalk strip draws in the art path, and a
    /// garage installed mid-session moves its tile's sidewalk joints to the new driveway. The
    /// slab layout itself is pinned against the Blender paving set in the Core suite.
    /// </summary>
    public class PavingWorldTests
    {
        /// <summary>How far (m) a drawn vertex may sit from Core's (float vs double).</summary>
        private const float PositionTolerance = 0.001f;

        /// <summary>How far a drawn UV or tone may sit from Core's.</summary>
        private const float UvTolerance = 0.0001f;

        /// <summary>A face pointing up has a normal at least this close to straight up.</summary>
        private const float UpNormalMinY = 0.99f;

        private static readonly TileCoordinate Origin = new TileCoordinate(0, 0);
        private static readonly TileCoordinate OffMapCoordinate = new TileCoordinate(1, -2);
        private static readonly TileCoordinate TeeCoordinate = new TileCoordinate(0, 1);

        private GameObject root;
        private GameObject host;

        [SetUp]
        public void Reset()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
        }

        [TearDown]
        public void DestroyWorld()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }

            if (host != null)
            {
                Object.DestroyImmediate(host);
            }
        }

        private static IEnumerable<TileType> RoadTypes()
        {
            return System.Enum.GetValues(typeof(TileType)).Cast<TileType>()
                .Where(t => TileCatalog.Get(t).RoadEdges.Count > 0);
        }

        private static string PavingName(TileCoordinate coordinate)
        {
            return WorldBuilder.PavingNamePrefix + coordinate.Col + "," + coordinate.Row;
        }

        /// <summary>#839 invariant: a dog's walking height on a paved surface equals the top of
        /// the model drawn there. The imported P1 export and the sidewalk the world actually
        /// draws must both top out at <see cref="WorldDimensions.SidewalkSurfaceHeight"/>, so
        /// the art or the constant changing alone fails here.</summary>
        [Test]
        public void TheDogsWalkingHeight_IsTheTopOfTheImportedAndDrawnPaving()
        {
            var model = Resources.Load<GameObject>(PavingArt.MaterialModelResource);
            Assert.That(model, Is.Not.Null, $"'{PavingArt.MaterialModelResource}' must load from Resources");
            Assert.That(TopOf(model), Is.EqualTo(WorldDimensions.SidewalkSurfaceHeight).Within(PositionTolerance),
                "the imported P1 paving's top is the dogs' walking height");

            host = new GameObject("paving-host");
            var type = RoadTypes().First();
            var layout = SidewalkSlabLayout.For(type, OffMapCoordinate, new PavingPoint[0]);
            var paving = WorldBuilder.BuildSidewalkPaving(host.transform, OffMapCoordinate, layout);
            Assert.That(paving, Is.Not.Null, $"{type}: no sidewalk drawn");
            Assert.That(TopOf(paving), Is.EqualTo(WorldDimensions.SidewalkSurfaceHeight).Within(PositionTolerance),
                "the drawn sidewalk's top is the dogs' walking height");
        }

        /// <summary>The highest world Y of any mesh under <paramref name="go"/>, from each mesh's
        /// bounds (an imported mesh need not be CPU-readable).</summary>
        private static float TopOf(GameObject go)
        {
            var filters = go.GetComponentsInChildren<MeshFilter>();
            Assert.That(filters, Is.Not.Empty, $"{go.name}: no mesh");
            return filters.Where(f => f.sharedMesh != null).Max(f =>
            {
                var bounds = f.sharedMesh.bounds;
                return Mathf.Max(f.transform.TransformPoint(bounds.min).y, f.transform.TransformPoint(bounds.max).y);
            });
        }

        [Test]
        public void ThePavingMaterial_LoadsFromTheStagedP1Export()
        {
            var material = WorldBuilder.LoadPavingMaterial();
            Assert.That(material, Is.Not.Null, $"'{PavingArt.MaterialModelResource}' must load from Resources");
            Assert.That(material.name, Does.StartWith(PavingArt.MaterialName));
            Assert.That(material.mainTexture, Is.Not.Null, "the concrete colour atlas resolves");
        }

        [Test]
        public void EveryRoadTileType_BuildsItsSidewalk_FromTheCoreSlabs_WithTheP1Material()
        {
            var material = WorldBuilder.LoadPavingMaterial();
            Assert.That(material, Is.Not.Null, "sanity: the P1 material loads");
            var types = RoadTypes().ToList();
            Assert.That(types, Has.Count.EqualTo(15));
            host = new GameObject("paving-host");
            foreach (var type in types)
            {
                var layout = SidewalkSlabLayout.For(type, OffMapCoordinate, new PavingPoint[0]);
                var paving = WorldBuilder.BuildSidewalkPaving(host.transform, OffMapCoordinate, layout);
                Assert.That(paving, Is.Not.Null, $"{type}: no sidewalk drawn");
                Assert.That(paving.name, Is.EqualTo(PavingName(OffMapCoordinate)), type.ToString());
                Assert.That(paving.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(material),
                    $"{type}: the sidewalk draws with the P1 material");
                AssertDrawsSlabs(paving, layout.Slabs, type.ToString());
                Object.DestroyImmediate(paving);
            }
        }

        [Test]
        public void TheBuiltWorld_DrawsTheOriginAndEachUnlockedTilesSidewalk_WithItsLotsJoints()
        {
            var state = WithTeeTileUnlocked();
            root = WorldBuilder.Build(state);
            foreach (var coordinate in new[] { Origin, TeeCoordinate })
            {
                var paving = root.transform.Find(PavingName(coordinate));
                Assert.That(paving, Is.Not.Null, $"tile {coordinate.Col},{coordinate.Row} draws its sidewalk");
                AssertDrawsSlabs(paving.gameObject, TilePaving.SidewalkFor(state, coordinate).Slabs,
                    $"tile {coordinate.Col},{coordinate.Row}");
            }
        }

        [Test]
        public void ATileUnlockedMidSession_DrawsItsSidewalk()
        {
            var state = GameState.CreateNew();
            root = WorldBuilder.Build(state);
            Assert.That(root.transform.Find(PavingName(TeeCoordinate)), Is.Null, "sanity: not unlocked yet");

            var target = new TileMap(Origin, TileType.FourWay);
            target.Place(TeeCoordinate, TileType.TeeSouth);
            state.SetTargetMap(target);
            state.Wallet.Deposit(TileUnlock.Cost(state.Map.Tiles.Count));
            Assert.That(state.TryUnlockTile(TeeCoordinate), Is.True, "sanity: the Tee unlocks");
            WorldBuilder.RenderUnlockedTile(root.transform, state, TeeCoordinate);

            var paving = root.transform.Find(PavingName(TeeCoordinate));
            Assert.That(paving, Is.Not.Null, "the unlocked tile draws its sidewalk");
            AssertDrawsSlabs(paving.gameObject, TilePaving.SidewalkFor(state, TeeCoordinate).Slabs, "unlocked Tee");
        }

        [Test]
        public void FrontWalkways_AreTheLotsConcreteSlabs_NotKitPathPieces()
        {
            var state = GameState.CreateNew();
            root = WorldBuilder.Build(state);
            var material = WorldBuilder.LoadPavingMaterial();
            foreach (var house in state.Houses)
            {
                var walkway = root.transform.Find(WorldBuilder.WalkwayNamePrefix + house.Id);
                Assert.That(walkway, Is.Not.Null, $"house {house.Id} has a front walkway");
                var filters = walkway.GetComponentsInChildren<MeshFilter>();
                Assert.That(filters.Length, Is.EqualTo(1), $"house {house.Id}: one concrete mesh, no paver pieces");
                Assert.That(filters[0].GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(material),
                    $"house {house.Id}: the walkway draws with the P1 material");
                AssertDrawsSlabs(filters[0].gameObject, LotPaving.For(state, house.Id).WalkwaySlabs,
                    $"house {house.Id} walkway");
            }
        }

        [Test]
        public void AHouseWithoutAGarage_HasNoDriveway_AndAGaragedHouseDrawsItsDriveway()
        {
            var state = GameState.CreateNew();
            root = WorldBuilder.Build(state);
            foreach (var house in state.Houses)
            {
                Assert.That(root.transform.Find(WorldBuilder.DrivewayNamePrefix + house.Id), Is.Null,
                    $"house {house.Id} has no garage, so no driveway");
            }

            Object.DestroyImmediate(root);
            var garaged = GameState.CreateNew();
            var garageLevel = HousePieces.LevelAddingPiece(HousePieceType.Garage);
            foreach (var house in garaged.Houses.ToList())
            {
                garaged.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(garageLevel));
                Assert.That(garaged.TryUpgradeHouse(house.Id), Is.True, $"sanity: house {house.Id} gets its garage");
            }

            root = WorldBuilder.Build(garaged);
            foreach (var house in garaged.Houses)
            {
                var driveway = root.transform.Find(WorldBuilder.DrivewayNamePrefix + house.Id);
                Assert.That(driveway, Is.Not.Null, $"garaged house {house.Id} draws its driveway");
                AssertDrawsSlabs(driveway.gameObject, LotPaving.For(garaged, house.Id).DrivewaySlabs,
                    $"house {house.Id} driveway");
            }

            AssertDrawsSlabs(root.transform.Find(PavingName(Origin)).gameObject,
                TilePaving.SidewalkFor(garaged, Origin).Slabs, "garaged origin sidewalk");
        }

        [Test]
        public void AGarageInstalledMidSession_AddsItsDriveway_AndMovesItsTilesJointsToIt()
        {
            var state = GameState.CreateNew();
            root = WorldBuilder.Build(state);
            var directorHost = new GameObject("house-upgrade-director-host");
            directorHost.transform.SetParent(root.transform);
            var director = directorHost.AddComponent<HouseUpgradeDirector>();
            director.Init(state, root.transform, _ => { });

            var house = state.Houses[0];
            var before = TilePaving.SidewalkFor(state, Origin).Slabs;
            state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(HousePieces.LevelAddingPiece(HousePieceType.Garage)));
            Assert.That(state.TryUpgradeHouse(house.Id), Is.True, "sanity: the garage is installed in Core");
            var after = TilePaving.SidewalkFor(state, Origin).Slabs;
            Assert.That(after.Count, Is.Not.EqualTo(before.Count), "sanity: the driveway adds sidewalk joints");

            director.RefreshHouse(house.Id);

            var driveway = root.transform.Find(WorldBuilder.DrivewayNamePrefix + house.Id);
            Assert.That(driveway, Is.Not.Null, "the new garage gets its driveway");
            AssertDrawsSlabs(driveway.gameObject, LotPaving.For(state, house.Id).DrivewaySlabs, "new driveway");
            var pavings = root.transform.Cast<Transform>().Where(t => t.name == PavingName(Origin)).ToList();
            Assert.That(pavings, Has.Count.EqualTo(1), "the tile keeps one sidewalk");
            AssertDrawsSlabs(pavings[0].gameObject, after, "the sidewalk after the garage");
        }

        [Test]
        public void TheForcedFallback_BuildsNoPaving_AndKeepsTheWalkwayStrip()
        {
            WorldBuilder.ForcePrimitiveFallback = true;
            Assert.That(WorldBuilder.LoadPavingMaterial(), Is.Null, "the fallback loads no paving art");
            var state = GameState.CreateNew();
            root = WorldBuilder.Build(state);
            Assert.That(root.GetComponentsInChildren<Transform>().Any(t => t.name.StartsWith(WorldBuilder.PavingNamePrefix)),
                Is.False, "no concrete sidewalk in the fallback");
            foreach (var house in state.Houses)
            {
                var walkway = root.transform.Find(WorldBuilder.WalkwayNamePrefix + house.Id);
                Assert.That(walkway, Is.Not.Null, $"house {house.Id} keeps its fallback walkway");
                Assert.That(walkway.Find(WorldBuilder.WalkwayStripName), Is.Not.Null,
                    $"house {house.Id}: the fallback walkway is the graybox strip");
            }
        }

        /// <summary>The drawn mesh is exactly Core's slabs: the same vertices on the ground at the
        /// concrete height, the same upward triangles, atlas UVs and tones.</summary>
        private static void AssertDrawsSlabs(GameObject drawn, IReadOnlyList<PavingSlab> slabs, string what)
        {
            var filter = drawn.GetComponent<MeshFilter>();
            Assert.That(filter, Is.Not.Null, $"{what}: no mesh");
            var mesh = filter.sharedMesh;
            var expected = PavingMeshData.For(slabs);
            Assert.That(mesh.vertexCount, Is.EqualTo(expected.Positions.Count), $"{what}: vertex count");
            Assert.That(mesh.triangles, Is.EqualTo(expected.Triangles.ToArray()), $"{what}: triangles");

            var vertices = mesh.vertices;
            var uvs = mesh.uv;
            var colors = mesh.colors;
            var normals = mesh.normals;
            for (var i = 0; i < vertices.Length; i++)
            {
                var world = drawn.transform.TransformPoint(vertices[i]);
                Assert.That(world.x, Is.EqualTo((float)expected.Positions[i].X).Within(PositionTolerance), $"{what}: vertex {i} X");
                Assert.That(world.z, Is.EqualTo((float)expected.Positions[i].Z).Within(PositionTolerance), $"{what}: vertex {i} Z");
                Assert.That(world.y, Is.EqualTo(PavingNumbers.SurfaceHeight).Within(PositionTolerance),
                    $"{what}: vertex {i} sits at the concrete height");
                Assert.That(uvs[i].x, Is.EqualTo((float)expected.Uvs[i].U).Within(UvTolerance), $"{what}: uv {i} U");
                Assert.That(uvs[i].y, Is.EqualTo((float)expected.Uvs[i].V).Within(UvTolerance), $"{what}: uv {i} V");
                Assert.That(colors[i].r, Is.EqualTo((float)expected.Tones[i]).Within(UvTolerance), $"{what}: tone {i}");
                Assert.That(normals[i].y, Is.GreaterThan(UpNormalMinY), $"{what}: vertex {i} faces up");
            }
        }

        /// <summary>A game with a <c>TeeSouth</c> tile unlocked north of the origin.</summary>
        private static GameState WithTeeTileUnlocked()
        {
            var target = new TileMap(Origin, TileType.FourWay);
            target.Place(TeeCoordinate, TileType.TeeSouth);
            var state = GameState.CreateNew();
            state.SetTargetMap(target);
            state.Wallet.Deposit(TileUnlock.Cost(state.Map.Tiles.Count));
            Assert.That(state.TryUnlockTile(TeeCoordinate), Is.True, "the test needs the Tee tile unlocked");
            return state;
        }
    }
}
