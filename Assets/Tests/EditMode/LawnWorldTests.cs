using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Debugging;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #808: the approved lawn (#801, look C with edge set 1) in the world. The ground is one lawn
    /// plane per tile, built from Core (<see cref="LawnGround"/>, <see cref="LawnMeshData"/>) with
    /// the lawn material (the lawn shader, the 8-cell atlas and the macro tint); a tile unlocked
    /// later gets its own. The lawn lies flat under the paving, which stands
    /// <see cref="PavingNumbers.SurfaceHeight"/> above it, and runs right up to the fence posts.
    /// Every lot's stripes are set on its tile's lawn, all at strength 0.
    /// </summary>
    public class LawnWorldTests
    {
        private const float PositionTolerance = 0.001f;
        private const float CoverageTolerance = 0.01f;

        private GameObject root;
        private bool fencesAtStart;
        private bool debugColorsAtStart;

        [SetUp]
        public void Reset()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            fencesAtStart = WorldBuilder.ForceFencesVisible;
            debugColorsAtStart = WorldBuilder.ShowDebugElementColors;
            WorldBuilder.ForceFencesVisible = false;
            WorldBuilder.ShowDebugElementColors = false;
        }

        [TearDown]
        public void DestroyWorld()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            WorldBuilder.ForceFencesVisible = fencesAtStart;
            WorldBuilder.ShowDebugElementColors = debugColorsAtStart;
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }
        }

        private static string LawnName(TileCoordinate coordinate)
        {
            return WorldBuilder.LawnNamePrefix + coordinate.Col + "," + coordinate.Row;
        }

        private List<Transform> Lawns()
        {
            var ground = root.transform.Find(WorldBuilder.GroundName);
            Assert.That(ground, Is.Not.Null, "the world has its ground");
            return ground.Cast<Transform>().Where(t => t.name.StartsWith(WorldBuilder.LawnNamePrefix)).ToList();
        }

        [Test]
        public void TheLawnMaterial_IsTheLawnShader_WithTheAtlasAndTheMacroTint()
        {
            var material = WorldBuilder.LoadLawnMaterial();
            Assert.That(material, Is.Not.Null, "the lawn shader, the staged ground export and the macro tint must load");
            Assert.That(material.shader.name, Is.EqualTo(LawnArt.ShaderName));
            Assert.That(material.GetTexture(LawnBuilder.AtlasProperty), Is.Not.Null, "the colour atlas resolves");
            Assert.That(material.GetTexture(LawnBuilder.AtlasProperty).name, Does.StartWith(LawnArt.ColorTextureName));
            Assert.That(material.GetTexture(LawnBuilder.NormalProperty), Is.Not.Null, "the normal atlas resolves");
            Assert.That(material.GetTexture(LawnBuilder.NormalProperty).name, Does.StartWith(LawnArt.NormalTextureName));
            Assert.That(material.GetTexture(LawnBuilder.MacroProperty), Is.Not.Null, "the macro tint resolves");
            Assert.That(material.GetFloat(LawnBuilder.MacroPeriodProperty), Is.EqualTo(LawnNumbers.MacroPeriod));
        }

        [Test]
        public void EveryPlacedTile_IncludingOneUnlockedLater_HasExactlyOneLawnPlane_WithTheLawnMaterial()
        {
            var state = FrontierEditModeWorld.WithTargetMap();
            root = WorldBuilder.Build(state);
            state.Wallet.Deposit(TileUnlock.Cost(state.Map.Tiles.Count));
            Assert.That(state.TryUnlockTile(FrontierEditModeWorld.FirstTile), Is.True, "sanity: the first tile unlocks");
            WorldBuilder.RenderUnlockedTile(root.transform, state, FrontierEditModeWorld.FirstTile);

            var material = WorldBuilder.LoadLawnMaterial();
            Assert.That(material, Is.Not.Null, "sanity: the lawn material loads");
            var lawns = Lawns();
            Assert.That(lawns.Select(l => l.name).Distinct().Count(), Is.EqualTo(lawns.Count), "one lawn per tile");
            foreach (var tile in state.Map.Tiles.Select(t => t.Key))
            {
                var mine = lawns.Where(l => l.name == LawnName(tile)).ToList();
                Assert.That(mine, Has.Count.EqualTo(1), $"tile {tile} has exactly one lawn plane");
                var renderer = mine[0].GetComponent<MeshRenderer>();
                Assert.That(renderer.sharedMaterial, Is.SameAs(material), $"tile {tile} draws with the lawn material");

                var centre = TileGeometry.CenterOf(tile);
                var half = WorldDimensions.TileSize / 2f;
                var bounds = renderer.bounds;
                Assert.That(bounds.min.x, Is.EqualTo(centre.X - half).Within(PositionTolerance), $"tile {tile} west");
                Assert.That(bounds.max.x, Is.EqualTo(centre.X + half).Within(PositionTolerance), $"tile {tile} east");
                Assert.That(bounds.min.z, Is.EqualTo(centre.Z - half).Within(PositionTolerance), $"tile {tile} south");
                Assert.That(bounds.max.z, Is.EqualTo(centre.Z + half).Within(PositionTolerance), $"tile {tile} north");
            }

            Assert.That(lawns.Count, Is.EqualTo(LawnGround.For(state.Map).Count),
                "the open space and margin around the tiles are the same lawn");
        }

        [Test]
        public void EachLawn_IsCoresMeshForItsTile()
        {
            var state = GameState.CreateNew();
            root = WorldBuilder.Build(state);
            var origin = new TileCoordinate(0, 0);
            var filter = root.transform.Find(WorldBuilder.GroundName + "/" + LawnName(origin)).GetComponent<MeshFilter>();
            var data = LawnMeshData.ForTile(origin);
            var mesh = filter.sharedMesh;
            Assert.That(mesh.vertexCount, Is.EqualTo(data.Positions.Count));
            Assert.That(mesh.triangles, Is.EqualTo(data.Triangles.ToArray()));
            var vertices = mesh.vertices;
            var uvs = mesh.uv;
            for (var i = 0; i < vertices.Length; i++)
            {
                var world = filter.transform.TransformPoint(vertices[i]);
                Assert.That(world.x, Is.EqualTo((float)data.Positions[i].X).Within(PositionTolerance));
                Assert.That(world.z, Is.EqualTo((float)data.Positions[i].Z).Within(PositionTolerance));
                Assert.That(world.y, Is.EqualTo(LawnNumbers.SurfaceHeight).Within(PositionTolerance));
                Assert.That(uvs[i].x, Is.EqualTo((float)data.Uvs[i].U).Within(PositionTolerance));
                Assert.That(uvs[i].y, Is.EqualTo((float)data.Uvs[i].V).Within(PositionTolerance));
            }
        }

        [Test]
        public void TheLawn_MeetsThePavingFlush()
        {
            // Edge set 1: the lawn lies flat and runs on under every concrete surface, which
            // stands PavingNumbers.SurfaceHeight above it, so no lawn shows through the paving and
            // no gap opens beside it.
            var state = GameState.CreateNew();
            root = WorldBuilder.Build(state);
            var lawns = Lawns();
            var paving = root.transform.Cast<Transform>()
                .Where(t => t.name.StartsWith(WorldBuilder.PavingNamePrefix) || t.name.StartsWith(WorldBuilder.WalkwayNamePrefix))
                .SelectMany(t => t.GetComponentsInChildren<MeshRenderer>())
                .ToList();
            Assert.That(paving, Is.Not.Empty, "sanity: the world draws its sidewalk and walkways");

            foreach (var lawn in lawns)
            {
                var bounds = lawn.GetComponent<MeshRenderer>().bounds;
                Assert.That(bounds.max.y, Is.EqualTo(LawnNumbers.SurfaceHeight).Within(PositionTolerance), $"{lawn.name} is flat");
                Assert.That(bounds.min.y, Is.EqualTo(LawnNumbers.SurfaceHeight).Within(PositionTolerance), $"{lawn.name} is flat");
            }

            foreach (var surface in paving)
            {
                var bounds = surface.bounds;
                Assert.That(bounds.max.y - LawnNumbers.SurfaceHeight,
                    Is.EqualTo(PavingNumbers.SurfaceHeight).Within(PositionTolerance), $"{surface.name} stands flush on the lawn");
                Assert.That(CoveredByLawn(lawns, bounds.min.x, bounds.min.z) && CoveredByLawn(lawns, bounds.max.x, bounds.max.z),
                    Is.True, $"{surface.name}: the lawn runs on under it");
            }
        }

        [Test]
        public void TheLawn_ReachesTheFencePosts()
        {
            // Edge set 1: no mulch or mow strip under a fence; every post stands on the lawn.
            WorldBuilder.ForceFencesVisible = true;
            var state = GameState.CreateNew();
            foreach (var house in state.Houses.ToList())
            {
                state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(HousePieces.LevelAddingPiece(HousePieceType.Garage)));
                Assert.That(state.TryUpgradeHouse(house.Id), Is.True, $"sanity: house {house.Id} gets its garage");
            }

            root = WorldBuilder.Build(state);
            var lawns = Lawns();
            var posts = root.transform.Cast<Transform>()
                .Where(t => t.name.StartsWith(WorldBuilder.FenceNamePrefix))
                .SelectMany(t => t.Cast<Transform>())
                .Where(t => t.name.StartsWith(WorldBuilder.FencePieceNamePrefix) && !t.name.Contains(FencePieceKind.Panel.ToString()))
                .ToList();
            Assert.That(posts, Is.Not.Empty, "sanity: the garaged houses are fenced");
            foreach (var post in posts)
            {
                Assert.That(post.position.y, Is.EqualTo(LawnNumbers.SurfaceHeight).Within(PositionTolerance),
                    $"{post.name} stands on the lawn");
                Assert.That(CoveredByLawn(lawns, post.position.x, post.position.z), Is.True, $"{post.name}: lawn under it");
            }

            var fenceGround = root.transform.Cast<Transform>()
                .Where(t => t.name.StartsWith(WorldBuilder.FenceNamePrefix))
                .SelectMany(t => t.Cast<Transform>())
                .Where(t => !t.name.StartsWith(WorldBuilder.FencePieceNamePrefix));
            Assert.That(fenceGround, Is.Empty, "nothing but fence pieces: no strip between the lawn and the posts");
        }

        [Test]
        public void EveryLotsStripes_AreSetOnItsTilesLawn_AtStrengthZero()
        {
            var state = FrontierEditModeWorld.WithFirstTileUnlocked();
            root = WorldBuilder.Build(state);
            foreach (var tile in state.Map.Tiles.Select(t => t.Key))
            {
                var lawn = root.transform.Find(WorldBuilder.GroundName + "/" + LawnName(tile));
                var block = new MaterialPropertyBlock();
                lawn.GetComponent<MeshRenderer>().GetPropertyBlock(block);
                var stripes = LawnStripes.ForTile(state, tile);
                Assert.That(block.GetFloat(LawnBuilder.StripeLotCountProperty), Is.EqualTo(stripes.Count), $"tile {tile}");
                if (stripes.Count == 0)
                {
                    continue;
                }

                var rects = block.GetVectorArray(LawnBuilder.StripeRectProperty);
                var waves = block.GetVectorArray(LawnBuilder.StripeWaveProperty);
                for (var i = 0; i < stripes.Count; i++)
                {
                    Assert.That(rects[i].x, Is.EqualTo((float)stripes[i].CentreX).Within(PositionTolerance));
                    Assert.That(rects[i].y, Is.EqualTo((float)stripes[i].CentreZ).Within(PositionTolerance));
                    Assert.That(rects[i].z, Is.EqualTo((float)stripes[i].HalfX).Within(PositionTolerance));
                    Assert.That(rects[i].w, Is.EqualTo((float)stripes[i].HalfZ).Within(PositionTolerance));
                    Assert.That(waves[i].z, Is.EqualTo((float)LawnNumbers.StripeWidth).Within(PositionTolerance));
                    Assert.That(waves[i].w, Is.EqualTo(0f), $"tile {tile} lot {i}: unmowed until the mowing chore (#820)");
                }
            }
        }

        [Test]
        public void TheDebugToggle_PaintsEveryLawnTheDebugColour_AndBack()
        {
            var state = GameState.CreateNew();
            root = WorldBuilder.Build(state);
            var material = WorldBuilder.LoadLawnMaterial();

            WorldBuilder.ShowDebugElementColors = true;
            WorldBuilder.RepaintGround(root.transform);
            foreach (var lawn in Lawns())
            {
                Assert.That(lawn.GetComponent<MeshRenderer>().sharedMaterial.color,
                    Is.EqualTo(CoreColors.FromHex(DebugElementColors.GroundDebugHex)), lawn.name);
            }

            WorldBuilder.ShowDebugElementColors = false;
            WorldBuilder.RepaintGround(root.transform);
            foreach (var lawn in Lawns())
            {
                Assert.That(lawn.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(material), lawn.name);
            }
        }

        [Test]
        public void WithoutTheLawnArt_TheLawnPlanesFallBackToTheFlatGrassColour()
        {
            WorldBuilder.ForcePrimitiveFallback = true;
            var state = GameState.CreateNew();
            root = WorldBuilder.Build(state);
            var lawns = Lawns();
            Assert.That(lawns, Is.Not.Empty, "the lawn planes are Core geometry, drawn either way");
            foreach (var lawn in lawns)
            {
                Assert.That(lawn.GetComponent<MeshRenderer>().sharedMaterial.color,
                    Is.EqualTo(CoreColors.FromHex(Doggiehood.Core.Art.Palette.GrassHex)), lawn.name);
            }
        }

        private static bool CoveredByLawn(IEnumerable<Transform> lawns, float x, float z)
        {
            return lawns.Select(l => l.GetComponent<MeshRenderer>().bounds).Any(b =>
                x >= b.min.x - CoverageTolerance && x <= b.max.x + CoverageTolerance
                && z >= b.min.z - CoverageTolerance && z <= b.max.z + CoverageTolerance);
        }
    }
}
