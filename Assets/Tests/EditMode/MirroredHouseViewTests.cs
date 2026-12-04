using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #981: a mirrored house is drawn as the mirror image of its model, with its
    /// pieces on the flipped side, in the world and in the house profile thumbnail.
    /// The flip is a negative X scale on the base's frame, so Unity reverses the
    /// triangle winding with it and no face turns inside out
    /// (docs/specs/world/house-design.md, The drawn house).
    /// </summary>
    public class MirroredHouseViewTests
    {
        /// <summary>Transforms are set exactly; this only absorbs float rounding.</summary>
        private const float PositionTolerance = 0.001f;

        /// <summary>How far a drawn piece's renderer bounds may sit outside its Core
        /// footprint: the glb extents match bases_stats.json to a few centimetres.</summary>
        private const float BoundsTolerance = 0.06f;

        /// <summary>A triangle whose winding and normals are this close to edge-on
        /// is degenerate and says nothing about which way it faces.</summary>
        private const float FacingEpsilon = 1e-8f;

        private const int ExtraCoins = 100000000;

        private GameObject root;
        private GameState state;
        private House mirroredHouse;
        private House plainHouse;

        [SetUp]
        public void BuildWorld()
        {
            // SceneContractTests leaves Main.unity loaded: reset the statics this reads.
            WorldBuilder.ForcePrimitiveFallback = false;
            WorldBuilder.ForceFencesVisible = false;

            // Two zone houses at level 4, one mirrored and one not.
            state = FrontierEditModeWorld.WithFirstTileUnlocked(ExtraCoins);
            var lots = FrontierEditModeWorld.FirstTileLots(state);
            Assert.That(lots.Count, Is.GreaterThanOrEqualTo(2), "the first tile has two lots");
            foreach (var lot in lots.Take(2))
            {
                Assert.That(state.TryBuildHouse(lot.HouseId), Is.True, $"house {lot.HouseId} builds");
                for (var level = House.InitialLevel + 1; level <= HouseUpgradeNumbers.MaxLevel; level++)
                {
                    Assert.That(state.TryUpgradeHouse(lot.HouseId), Is.True, $"house {lot.HouseId} upgrades to level {level}");
                }
            }

            state.RestoreHouseMirror(lots[0].HouseId, true);
            state.RestoreHouseMirror(lots[1].HouseId, false);
            mirroredHouse = state.Houses.Single(h => h.Id == lots[0].HouseId);
            plainHouse = state.Houses.Single(h => h.Id == lots[1].HouseId);
            Assert.That(SiteOf(mirroredHouse).Mirrored, Is.True, "the first house is mirrored");
            Assert.That(SiteOf(plainHouse).Mirrored, Is.False, "the second house is not");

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
        public void AMirroredHouse_DrawsEachPieceOnItsFlippedFootprint_InTheWorld()
        {
            foreach (var house in new[] { mirroredHouse, plainHouse })
            {
                var site = SiteOf(house);
                var pieces = HouseRoot(house).Find(WorldBuilder.HousePiecesChildName);
                Assert.That(pieces, Is.Not.Null, $"house {house.Id} draws its pieces");

                var types = new[] { HousePieceType.Garage, HousePieceType.Deck, HousePieceType.Patio };
                for (var i = 0; i < types.Length; i++)
                {
                    var piece = HousePieces.Get(house.BaseId, types[i], site.Mirrored);
                    var drawn = pieces.Find(piece.ModelName);
                    Assert.That(drawn, Is.Not.Null, $"house {house.Id} draws {piece.ModelName}");

                    // Level4Parts: base, garage, deck, patio, on the side the mirror puts them.
                    var footprint = site.Level4Parts[i + 1];
                    var center = XZBounds(drawn.gameObject).Center;
                    var what = $"house {house.Id} (mirrored {site.Mirrored}) {types[i]}";
                    Assert.That(center.X, Is.InRange(footprint.MinX - BoundsTolerance, footprint.MaxX + BoundsTolerance),
                        what + " stands on its footprint (X)");
                    Assert.That(center.Z, Is.InRange(footprint.MinZ - BoundsTolerance, footprint.MaxZ + BoundsTolerance),
                        what + " stands on its footprint (Z)");
                }
            }
        }

        [Test]
        public void TheProfileThumbnail_OfAMirroredHouse_IsMirrored_WithItsPiecesOnTheFlippedSide()
        {
            foreach (var house in new[] { mirroredHouse, plainHouse })
            {
                var mirrored = SiteOf(house).Mirrored;
                var portrait = PortraitSubjects.ForHouse(house);
                try
                {
                    var what = $"house {house.Id} (mirrored {mirrored}) thumbnail";
                    Assert.That(portrait.transform.localScale.x,
                        Is.EqualTo(mirrored ? WorldBuilder.MirroredHouseModelScaleX : WorldBuilder.BlenderHouseModelScale),
                        what + ": flipped on X exactly when the world's house is");
                    // The portrait's own position and turn, but not its scale: in this
                    // frame a mirrored house's pieces stand at minus their modelled X.
                    var unscaled = Matrix4x4.TRS(portrait.transform.position, portrait.transform.rotation, Vector3.one).inverse;
                    var sign = mirrored ? -1f : 1f;
                    var pieces = HouseModelResolver.ResolvePieceModels(house);
                    Assert.That(pieces, Is.Not.Empty, what + ": a level-4 house has pieces");
                    foreach (var piece in pieces)
                    {
                        var drawn = FindDeep(portrait.transform, piece.ModelName);
                        Assert.That(drawn, Is.Not.Null, $"{what} draws {piece.ModelName}");
                        var at = unscaled.MultiplyPoint3x4(drawn.position);
                        Assert.That(at.x, Is.EqualTo(sign * piece.ModelLocal.X).Within(PositionTolerance),
                            $"{what}: {piece.ModelName} on the {(mirrored ? "flipped" : "modelled")} side");
                        Assert.That(at.z, Is.EqualTo(piece.ModelLocal.Z).Within(PositionTolerance),
                            $"{what}: {piece.ModelName} depth");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(portrait);
                }
            }
        }

        [Test]
        public void AMirroredHousesRenderers_HaveANegativeXScaleParent_AndNoInsideOutFaces()
        {
            var checkedTriangles = 0;
            foreach (var house in new[] { mirroredHouse, plainHouse })
            {
                var mirrored = SiteOf(house).Mirrored;
                var houseRoot = HouseRoot(house);
                var frames = new[]
                {
                    houseRoot.Find(WorldBuilder.HouseModelChildName),
                    houseRoot.Find(WorldBuilder.HousePiecesChildName),
                };

                foreach (var frame in frames)
                {
                    Assert.That(frame, Is.Not.Null, $"house {house.Id} draws its model and pieces");
                    var what = $"house {house.Id} (mirrored {mirrored}) {frame.name}";
                    Assert.That(frame.localScale.x,
                        Is.EqualTo(mirrored ? WorldBuilder.MirroredHouseModelScaleX : WorldBuilder.BlenderHouseModelScale),
                        what + ": its frame is flipped on X exactly when the house is mirrored");
                    checkedTriangles += AssertFacesFlipWithTheFrame(frame, mirrored, what);
                }

                var portrait = PortraitSubjects.ForHouse(house);
                try
                {
                    checkedTriangles += AssertFacesFlipWithTheFrame(portrait.transform, mirrored,
                        $"house {house.Id} (mirrored {mirrored}) thumbnail");
                }
                finally
                {
                    Object.DestroyImmediate(portrait);
                }
            }

            Assert.That(checkedTriangles, Is.GreaterThan(0), "some faces were checked");
        }

        /// <summary>Asserts <paramref name="frame"/> is mirrored in the world exactly when
        /// the house is (a negative determinant), and that no triangle under it faces differently in the world
        /// than in its mesh: Unity reverses the winding for a negative-determinant
        /// transform, so a face whose normals agree with its winding in the mesh still
        /// does on screen. Returns how many triangles were checked.</summary>
        private static int AssertFacesFlipWithTheFrame(Transform frame, bool mirrored, string what)
        {
            var filters = frame.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToList();
            Assert.That(filters, Is.Not.Empty, what + " has meshes");

            var checkedTriangles = 0;
            foreach (var filter in filters)
            {
                var toWorld = filter.transform.localToWorldMatrix;
                Assert.That(Mathf.Sign(frame.localToWorldMatrix.determinant), Is.EqualTo(mirrored ? -1f : 1f),
                    $"{what}: the frame is flipped in the world exactly when the house is mirrored");

                var mesh = filter.sharedMesh;
                var vertices = mesh.vertices;
                var normals = mesh.normals;
                if (normals.Length != vertices.Length)
                {
                    continue;
                }

                var normalToWorld = toWorld.inverse.transpose;
                var cullFlipped = toWorld.determinant < 0f;
                var triangles = mesh.triangles;
                var insideOut = 0;
                for (var t = 0; t < triangles.Length; t += 3)
                {
                    int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                    var normal = normals[a] + normals[b] + normals[c];
                    var local = Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]), normal);
                    if (Mathf.Abs(local) < FacingEpsilon)
                    {
                        continue;
                    }

                    var wa = toWorld.MultiplyPoint3x4(vertices[a]);
                    var wb = toWorld.MultiplyPoint3x4(vertices[b]);
                    var wc = toWorld.MultiplyPoint3x4(vertices[c]);
                    var world = Vector3.Dot(Vector3.Cross(wb - wa, wc - wa), normalToWorld.MultiplyVector(normal));
                    var frontInWorld = (world > 0f) != cullFlipped;
                    if (frontInWorld != local > 0f)
                    {
                        insideOut++;
                    }

                    checkedTriangles++;
                }

                Assert.That(insideOut, Is.Zero, $"{what} {filter.name}: no face turns inside out");
            }

            return checkedTriangles;
        }

        private HouseSite SiteOf(House house) => HouseSite.For(state.GetHouseLot(house.Id), state);

        private Transform HouseRoot(House house)
        {
            var houseRoot = root.transform.Find(WorldBuilder.HouseNamePrefix + house.Id);
            Assert.That(houseRoot, Is.Not.Null, $"house {house.Id} is built");
            return houseRoot;
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            return parent.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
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
