using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// The Blender road kit in the world (#809): every road tile type loads its
    /// own look-A kit model, the imported model's road footprint matches Core's
    /// tile geometry at the yaw <see cref="RoadTileArt"/> gives it, every placed
    /// tile (the starting intersection and tiles unlocked later) draws its kit
    /// model, and no Kenney road mesh loads any more. The kit's stop lines and
    /// cross-sections are checked in plain Python (art-source/blender/environment/roads).
    /// </summary>
    public class RoadKitArtTests
    {
        private const string RoadKitAssetFolder = "Assets/Art/World/roads/";
        private const string RetiredKenneyRoadFolder = "Assets/Art/Roads";

        /// <summary>The Kenney City Kit Roads keys the world loaded before #809.</summary>
        private static readonly string[] RetiredKenneyRoadKeys =
        {
            "road-straight", "road-crossing", "road-crossroad-path",
            "road-intersection-path", "road-bend", "road-end-round",
        };

        /// <summary>How close (m) to a tile edge a vertex must be to count as
        /// reaching it, and the slack on the cross-section's width.</summary>
        private const float EdgeToleranceMetres = 0.01f;

        private static readonly TileCoordinate TeeCoordinate = new TileCoordinate(0, 1);

        private GameObject root;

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
        }

        private static IEnumerable<TileType> RoadTypes()
        {
            return System.Enum.GetValues(typeof(TileType)).Cast<TileType>()
                .Where(t => TileCatalog.Get(t).RoadEdges.Count > 0);
        }

        [Test]
        public void EveryRoadTileType_LoadsItsKitModel()
        {
            var types = RoadTypes().ToList();
            Assert.That(types, Has.Count.EqualTo(15));
            foreach (var type in types)
            {
                Assert.That(RoadTileArt.TryGetPiece(type, out var piece), Is.True, type.ToString());
                var model = Resources.Load<GameObject>(piece.ResourceKey);
                Assert.That(model, Is.Not.Null, $"{type}: kit model '{piece.ResourceKey}' must load from Resources");
                Assert.That(model.GetComponentsInChildren<MeshFilter>().Any(f => f.sharedMesh != null), Is.True,
                    $"{type}: kit model carries no mesh");
            }
        }

        [Test]
        public void EveryRoadTileType_FootprintMatchesCoreGeometry_AtItsYaw()
        {
            var problems = new List<string>();
            foreach (var type in RoadTypes())
            {
                problems.AddRange(FootprintProblems(type));
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        /// <summary>Everything wrong with one type's placed kit footprint: it
        /// stays inside the tile, its road reaches exactly the catalog's road
        /// edges, and where it crosses a tile edge the asphalt (with its flush
        /// curb) is the road width, never reaching the sidewalk.</summary>
        private static List<string> FootprintProblems(TileType type)
        {
            var problems = new List<string>();
            RoadTileArt.TryGetPiece(type, out var piece);
            var model = Resources.Load<GameObject>(piece.ResourceKey);
            if (model == null)
            {
                problems.Add(type + ": does not load");
                return problems;
            }

            var instance = Object.Instantiate(model);
            try
            {
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, piece.YawDegrees, 0f));
                instance.transform.localScale = Vector3.one;
                var world = instance.GetComponentsInChildren<MeshFilter>()
                    .Where(f => f.sharedMesh != null)
                    .SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v)))
                    .ToList();

                var half = WorldDimensions.TileSize / 2f;
                var roadHalf = WorldDimensions.RoadWidth / 2f;
                var vergeOuter = roadHalf + WorldDimensions.GrassVergeWidth;

                if (world.Any(v => Mathf.Abs(v.x) > half + EdgeToleranceMetres
                                   || Mathf.Abs(v.z) > half + EdgeToleranceMetres))
                {
                    problems.Add(type + ": mesh reaches outside its tile");
                }

                var declared = TileCatalog.Get(type);
                foreach (TileEdge edge in System.Enum.GetValues(typeof(TileEdge)))
                {
                    var atEdge = world.Where(v => Along(v, edge) >= half - EdgeToleranceMetres)
                        .Select(v => Lateral(v, edge)).ToList();
                    if (!declared.HasRoadOn(edge))
                    {
                        if (atEdge.Count > 0)
                        {
                            problems.Add($"{type}: road reaches {edge}, which the catalog leaves closed");
                        }

                        continue;
                    }

                    if (atEdge.Count == 0)
                    {
                        problems.Add($"{type}: no road reaches its {edge} edge");
                        continue;
                    }

                    var low = atEdge.Min();
                    var high = atEdge.Max();
                    if (high < roadHalf - EdgeToleranceMetres || high > vergeOuter
                        || low > -roadHalf + EdgeToleranceMetres || low < -vergeOuter)
                    {
                        problems.Add($"{type}: {edge} cross-section [{low:F2}, {high:F2}] is not the "
                                     + $"{WorldDimensions.RoadWidth} m road inside the verge");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            return problems;
        }

        private static float Along(Vector3 v, TileEdge edge)
        {
            switch (edge)
            {
                case TileEdge.North: return v.z;
                case TileEdge.South: return -v.z;
                case TileEdge.East: return v.x;
                default: return -v.x;
            }
        }

        private static float Lateral(Vector3 v, TileEdge edge)
        {
            return edge == TileEdge.North || edge == TileEdge.South ? v.x : v.z;
        }

        [Test]
        public void StartingIntersection_DrawsTheKitFourWay()
        {
            root = WorldBuilder.Build(GameState.CreateNew());

            var tile = root.transform.Find(WorldBuilder.IntersectionTileName);
            Assert.That(tile, Is.Not.Null, "the starting intersection draws a kit tile");
            Assert.That(tile.position.x, Is.EqualTo(NeighborhoodLayout.Intersection.X).Within(EdgeToleranceMetres));
            Assert.That(tile.position.z, Is.EqualTo(NeighborhoodLayout.Intersection.Z).Within(EdgeToleranceMetres));
            Assert.That(tile.localScale, Is.EqualTo(Vector3.one), "kit models are real metres");
            RoadTileArt.TryGetPiece(TileType.FourWay, out var piece);
            Assert.That(Quaternion.Angle(tile.rotation, Quaternion.Euler(0f, piece.YawDegrees, 0f)), Is.LessThan(0.1f));
            AssertDrawsKitMeshes(tile);
        }

        [Test]
        public void UnlockedTile_DrawsItsKitModelAtItsCentre()
        {
            root = WorldBuilder.Build(WithTeeTileUnlocked(TeeCoordinate));

            var container = root.transform.Find(
                WorldBuilder.ZoneRoadNamePrefix + TeeCoordinate.Col + "," + TeeCoordinate.Row);
            Assert.That(container, Is.Not.Null);
            var tiles = container.Cast<Transform>().ToList();
            Assert.That(tiles.Select(t => t.name), Is.EqualTo(new[] { WorldBuilder.RoadTileNamePrefix + TileType.TeeSouth }),
                "one whole-tile kit model, no composed pieces");

            var centre = TileGeometry.CenterOf(TeeCoordinate);
            Assert.That(tiles[0].position.x, Is.EqualTo(centre.X).Within(EdgeToleranceMetres));
            Assert.That(tiles[0].position.z, Is.EqualTo(centre.Z).Within(EdgeToleranceMetres));
            RoadTileArt.TryGetPiece(TileType.TeeSouth, out var piece);
            Assert.That(Quaternion.Angle(tiles[0].rotation, Quaternion.Euler(0f, piece.YawDegrees, 0f)), Is.LessThan(0.1f));
            AssertDrawsKitMeshes(tiles[0]);
        }

        [Test]
        public void KitPath_BuildsNoPrimitiveRoadPaintOrStrips()
        {
            // The kit model paints its own crosswalks; the graybox crosswalk
            // quads, verges and sidewalk strips belong to the fallback only.
            root = WorldBuilder.Build(WithTeeTileUnlocked(TeeCoordinate));
            var strips = root.transform.Cast<Transform>().Where(t =>
                    t.name.StartsWith(WorldBuilder.VergeNamePrefix)
                    || t.name.StartsWith(WorldBuilder.SidewalkNamePrefix)
                    || t.name.StartsWith(WorldBuilder.CrosswalkNamePrefix)
                    || t.name.StartsWith(WorldBuilder.RoadNamePrefix))
                .Select(t => t.name)
                .ToList();
            Assert.That(strips, Is.Empty);
        }

        [Test]
        public void NoRoadTile_LoadsAKenneyRoadMesh()
        {
            foreach (var key in RetiredKenneyRoadKeys)
            {
                Assert.That(Resources.Load<GameObject>(key), Is.Null, $"Kenney road '{key}' is retired");
            }

            Assert.That(AssetDatabase.IsValidFolder(RetiredKenneyRoadFolder), Is.False,
                "the Kenney road kit folder is removed");

            root = WorldBuilder.Build(WithTeeTileUnlocked(TeeCoordinate));
            var roadTiles = root.GetComponentsInChildren<Transform>()
                .Where(t => t.name.StartsWith(WorldBuilder.RoadTileNamePrefix))
                .ToList();
            Assert.That(roadTiles, Is.Not.Empty);
            foreach (var tile in roadTiles)
            {
                AssertDrawsKitMeshes(tile);
            }
        }

        private static void AssertDrawsKitMeshes(Transform tile)
        {
            var meshes = tile.GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh).ToList();
            Assert.That(meshes, Is.Not.Empty, $"{tile.name} draws no mesh");
            foreach (var mesh in meshes)
            {
                Assert.That(mesh, Is.Not.Null, $"{tile.name} has an empty mesh filter");
                Assert.That(AssetDatabase.GetAssetPath(mesh), Does.StartWith(RoadKitAssetFolder),
                    $"{tile.name} draws '{mesh.name}', which is not from the Blender road kit");
            }
        }

        /// <summary>A game with a <c>TeeSouth</c> tile unlocked north of the
        /// origin: its south road meets the origin FourWay's north edge.</summary>
        private static GameState WithTeeTileUnlocked(TileCoordinate coordinate)
        {
            var target = new TileMap(new TileCoordinate(0, 0), TileType.FourWay);
            target.Place(coordinate, TileType.TeeSouth);

            var state = GameState.CreateNew();
            state.SetTargetMap(target);
            state.Wallet.Deposit(TileUnlock.Cost(state.Map.Tiles.Count));
            Assert.That(state.TryUnlockTile(coordinate), Is.True, "the test needs the Tee tile unlocked");
            return state;
        }
    }
}
