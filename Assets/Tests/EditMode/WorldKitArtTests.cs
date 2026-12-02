using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// Kit-art path of the world (#122 houses, toward #6): with the Kenney
    /// City Kit Suburban assets staged under Resources, WorldBuilder must
    /// build each house from its mapped suburban model instead of primitive
    /// walls/roof (the Blender road kit's contract lives in
    /// RoadKitArtTests, #809) —
    /// while the graybox primitive path stays intact as the fallback
    /// (pinned via WorldBuilder.ForcePrimitiveFallback, the EditMode seam
    /// that simulates the assets being absent).
    /// </summary>
    public class WorldKitArtTests
    {
        private GameObject root;

        [SetUp]
        public void BuildWorld()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            WorldBuilder.ForceFencesVisible = false;
            root = WorldBuilder.Build(GameState.CreateNew());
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

        /// <summary>#907: a fresh state with every starter house upgraded to the
        /// level that installs its garage — a fence only ever shows on a house
        /// with a garage, even when forced visible.</summary>
        private static GameState StateWithEveryHouseGaraged()
        {
            var state = GameState.CreateNew();
            var garageLevel = HousePieces.LevelAddingPiece(HousePieceType.Garage);
            foreach (var house in state.Houses.ToList())
            {
                state.Wallet.Deposit(Doggiehood.Core.Expansion.HouseUpgradeNumbers.CostToReach(garageLevel));
                Assert.That(state.TryUpgradeHouse(house.Id), Is.True, $"house {house.Id} gets its garage");
            }

            return state;
        }

        private IEnumerable<Transform> Children()
        {
            return root.transform.Cast<Transform>();
        }

        [Test]
        public void KitAssets_AreStagedAndLoadable()
        {
            // Guard: if staging under .../Resources/ ever breaks, the other
            // tests here must not silently pass through the primitive
            // fallback. Load keys are relative to each Resources folder
            // (the exact mistake fixed in 505278e), so they are bare names.
            foreach (var houseId in new[] { 1, 2, 3, 4 })
            {
                var key = WorldBuilder.HouseModelResourcePath(houseId);
                Assert.That(Resources.Load<GameObject>(key), Is.Not.Null,
                    $"City Kit Suburban model '{key}' (house {houseId}) must be loadable from Resources");
            }

            // #128: the front-walkway paver piece, staged from the same
            // City Kit Suburban kit as the houses.
            Assert.That(Resources.Load<GameObject>(WorldBuilder.WalkwayPieceResource), Is.Not.Null,
                $"City Kit Suburban piece '{WorldBuilder.WalkwayPieceResource}' must be loadable from Resources");

            // #129: the lot-fence piece, from the same kit.
            Assert.That(Resources.Load<GameObject>(WorldBuilder.FencePieceResource), Is.Not.Null,
                $"City Kit Suburban piece '{WorldBuilder.FencePieceResource}' must be loadable from Resources");

            // #170: the two yard landscaping tree pieces, from the same kit
            // (the planter piece was removed in #243).
            foreach (var key in new[]
                     {
                         WorldBuilder.TreeLargeResource, WorldBuilder.TreeSmallResource,
                     })
            {
                Assert.That(Resources.Load<GameObject>(key), Is.Not.Null,
                    $"City Kit Suburban piece '{key}' must be loadable from Resources");
            }
        }

        [Test]
        public void Houses_UseTheirMappedSuburbanModel_InsteadOfPrimitives()
        {
            // #122: each house id renders its mapped City Kit Suburban
            // model; the primitive walls/roof/porch are not built.
            var views = root.GetComponentsInChildren<HouseView>();
            Assert.That(views.Length, Is.EqualTo(4));

            foreach (var view in views)
            {
                var sourceModel = Resources.Load<GameObject>(WorldBuilder.HouseModelResourcePath(view.HouseId));
                var sourceMeshes = sourceModel.GetComponentsInChildren<MeshFilter>()
                    .Select(f => f.sharedMesh)
                    .Where(m => m != null)
                    .ToList();
                Assert.That(sourceMeshes, Is.Not.Empty, "sanity: mapped model has meshes");

                var houseMeshes = view.GetComponentsInChildren<MeshFilter>()
                    .Select(f => f.sharedMesh)
                    .Where(m => m != null)
                    .ToList();
                Assert.That(houseMeshes, Is.Not.Empty, $"house {view.HouseId} renders no mesh");
                Assert.That(houseMeshes, Is.SubsetOf(sourceMeshes),
                    $"house {view.HouseId} must render meshes from {WorldBuilder.HouseModelResourcePath(view.HouseId)}");

                var childNames = view.GetComponentsInChildren<Transform>().Select(t => t.name).ToList();
                Assert.That(childNames, Has.No.Member("Walls"));
                Assert.That(childNames, Has.No.Member("Roof"));
                Assert.That(childNames, Has.No.Member("Porch"));
            }
        }

        [Test]
        public void Houses_WithANonDefaultTintVariant_HaveTheVariantTextureAppliedToEveryRenderer()
        {
            // #64: each house's HouseStyle.TintVariant is applied to the
            // real rendered kit model as a texture swap (never a color
            // multiply — these are hand-painted kit textures, not a white
            // base to tint). Houses left at the kit's own default
            // "Colormap" texture keep whatever material the FBX import
            // gave them, so they are skipped here (nothing to compare
            // against — WorldBuilder never touches their material).
            foreach (var view in root.GetComponentsInChildren<HouseView>())
            {
                var style = HouseStyleTable.ForHouse(view.HouseId);
                if (style.TintVariant == HouseTintVariant.Colormap)
                {
                    continue;
                }

                var expectedTexture = Resources.Load<Texture2D>(WorldBuilder.TintTextureResourceName(style.TintVariant));
                Assert.That(expectedTexture, Is.Not.Null,
                    $"sanity: tint variant texture for house {view.HouseId} ({style.TintVariant}) must be staged");

                var model = view.transform.Find("Model");
                Assert.That(model, Is.Not.Null, $"house {view.HouseId} has no kit model child");

                var renderers = model.GetComponentsInChildren<Renderer>();
                Assert.That(renderers, Is.Not.Empty, $"house {view.HouseId} model renders nothing");

                foreach (var renderer in renderers)
                {
                    Assert.That(renderer.sharedMaterial.mainTexture, Is.EqualTo(expectedTexture),
                        $"house {view.HouseId} renderer {renderer.name} must use its {style.TintVariant} texture");
                }
            }
        }

        [Test]
        public void HouseModels_AllUseTheOneFixedKitScale_NoPerModelNormalization()
        {
            // Decision (Derek, 2026-07-14, #145): one fixed uniform scale
            // — ×7 — for every City Kit house model, replacing the old
            // 8m max-footprint normalization (which gave each model a
            // different scale factor, so houses and their doors read at
            // different sizes). Each house's rendered footprint is now its
            // own catalog footprint times the kit scale: b 12.80×7.98m,
            // g 10.15×8.25m, k 6.45×7.14m, m 10.00×10.00m.
            foreach (var view in root.GetComponentsInChildren<HouseView>())
            {
                var model = view.transform.Find("Model");
                Assert.That(model, Is.Not.Null, $"house {view.HouseId} has no kit model child");

                Assert.That(model.localScale.x, Is.EqualTo(WorldBuilder.HouseKitScale).Within(0.001f),
                    $"house {view.HouseId} must use the fixed kit scale, not a per-model factor");
                Assert.That(model.localScale.y, Is.EqualTo(model.localScale.x).Within(0.001f),
                    $"house {view.HouseId} scale must be uniform");
                Assert.That(model.localScale.z, Is.EqualTo(model.localScale.x).Within(0.001f),
                    $"house {view.HouseId} scale must be uniform");

                var renderers = model.GetComponentsInChildren<Renderer>();
                Assert.That(renderers, Is.Not.Empty, $"house {view.HouseId} model renders nothing");

                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                {
                    bounds.Encapsulate(renderer.bounds);
                }

                // Rotation is cardinal (see the facing test), so the AABB's
                // max horizontal extent is the model's true footprint —
                // the catalog's larger axis at the fixed kit scale.
                var catalog = HouseModelCatalog.ForHouse(view.HouseId);
                var expected = WorldBuilder.HouseKitScale
                    * Mathf.Max(catalog.FootprintX, catalog.FootprintZ);
                var footprint = Mathf.Max(bounds.size.x, bounds.size.z);
                Assert.That(footprint, Is.EqualTo(expected).Within(0.25f),
                    $"house {view.HouseId} footprint should be its catalog footprint at the fixed kit scale");
            }
        }

        [Test]
        public void HouseModels_FaceTheirWalkwayRoad_SquarelyAtACardinalYaw()
        {
            // Derek's Editor feedback on the first kit-house pass: houses
            // yawed diagonally toward the world origin looked scattered,
            // and the assumed model-forward was wrong (the SW house's door
            // faced away from the neighborhood). Each house must now face
            // SQUARELY toward the road its front walkway (#128 — it
            // replaced the driveway stub) attaches to — the WalkNetwork's
            // FrontWalkway edge for the lot is that association, and its B
            // endpoint is the sidewalk attach point.
            // HouseModelYawOffsetDegrees (180, per the screenshot evidence
            // that doors pointed opposite the look direction at 0) is the
            // single art-side correction on top of that logical facing —
            // one flip fixes all four houses if it's still wrong.
            foreach (var view in root.GetComponentsInChildren<HouseView>())
            {
                var lot = NeighborhoodLayout.GetHouseLot(view.HouseId);
                var model = view.transform.Find("Model");
                Assert.That(model, Is.Not.Null, $"house {view.HouseId} has no kit model child");

                // Undo the art-side yaw correction to recover the logical
                // look direction the builder aimed at.
                var look = model.localRotation
                    * Quaternion.Euler(0f, -WorldBuilder.HouseModelYawOffsetDegrees, 0f)
                    * Vector3.forward;

                // Square to the street grid: exactly one horizontal axis.
                Assert.That(Mathf.Abs(look.x) < 0.001f || Mathf.Abs(look.z) < 0.001f, Is.True,
                    $"house {view.HouseId} look direction {look} is not cardinal");
                Assert.That(Mathf.Abs(look.y), Is.LessThan(0.001f),
                    $"house {view.HouseId} look direction {look} is not horizontal");

                // Core's FrontFacing IS the walkway-road association (#128
                // derives it from the same edge), so compare to it directly.
                // The old center-to-attach-point proxy broke once doors
                // gained lateral offsets: the attach point follows the
                // door, so that direction is no longer cardinal.
                var facingPoint = HousePlacement.FrontFacing(lot);
                var facing = new Vector3(facingPoint.X, 0f, facingPoint.Z);

                Assert.That(Vector3.Dot(look, facing), Is.GreaterThan(0.999f),
                    $"house {view.HouseId} must face its walkway road (facing {facing}, look {look})");
            }
        }

        [Test]
        public void FrontWalkways_AreTiledFromKitPathPieces_AlongTheCoreSegment()
        {
            // #128: each house gets a "Walkway - N" container whose
            // children are instantiated City Kit Suburban path pieces,
            // placed exactly where Core's WalkwayTiling says — flat on the
            // ground, tiling the door -> sidewalk walkway edge.
            var source = Resources.Load<GameObject>(WorldBuilder.WalkwayPieceResource);
            Assert.That(source, Is.Not.Null, "sanity: walkway piece staged");
            var sourceMeshes = source.GetComponentsInChildren<MeshFilter>()
                .Select(f => f.sharedMesh)
                .Where(m => m != null)
                .ToList();
            Assert.That(sourceMeshes, Is.Not.Empty, "sanity: walkway piece has meshes");

            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                Assert.That(NeighborhoodLayout.WalkNetwork.TryGetFrontWalkway(lot.HouseId, out var walkway),
                    Is.True, $"house {lot.HouseId} has no front walkway");
                var expected = WalkwayTiling.PiecesAlong(walkway);

                var container = root.transform.Find(WorldBuilder.WalkwayNamePrefix + lot.HouseId);
                Assert.That(container, Is.Not.Null, $"missing walkway container for house {lot.HouseId}");

                var pieces = container.Cast<Transform>().ToList();
                Assert.That(pieces.Count, Is.EqualTo(expected.Count),
                    $"house {lot.HouseId} walkway piece count");

                for (var i = 0; i < pieces.Count; i++)
                {
                    var piece = pieces[i];
                    Assert.That(piece.position.x, Is.EqualTo(expected[i].Position.X).Within(0.001f),
                        $"house {lot.HouseId} piece {i} X");
                    Assert.That(piece.position.z, Is.EqualTo(expected[i].Position.Z).Within(0.001f),
                        $"house {lot.HouseId} piece {i} Z");
                    Assert.That(piece.position.y, Is.EqualTo(0f).Within(0.001f),
                        $"house {lot.HouseId} piece {i} must sit on the ground");

                    var pieceMeshes = piece.GetComponentsInChildren<MeshFilter>()
                        .Select(f => f.sharedMesh)
                        .Where(m => m != null)
                        .ToList();
                    Assert.That(pieceMeshes, Is.Not.Empty, $"house {lot.HouseId} piece {i} renders no mesh");
                    Assert.That(pieceMeshes, Is.SubsetOf(sourceMeshes),
                        $"house {lot.HouseId} piece {i} must render the kit path piece");
                }
            }
        }

        [Test]
        public void LotFences_AreHiddenByDefault_NothingFenceRendersInTheBuiltWorld()
        {
            // #146: fences are defined for every lot but hidden by default
            // (HouseLot.HasFence defaults false; a future quest, #147,
            // purchases them) — the default built world renders NO fences.
            Assert.That(root.GetComponentsInChildren<Transform>()
                    .Any(t => t.name.StartsWith(WorldBuilder.FenceNamePrefix)),
                Is.False, "no fence containers may exist in the default built world");
        }

        [Test]
        public void LotFences_WhenForcedVisible_AreTiledFromKitFencePieces_AlongTheCoreGeometry()
        {
            // #146: with fences force-enabled (the Editor-check/test seam —
            // the same geometry a purchased fence would build), each lot
            // gets a "Fence - N" container whose children are instantiated
            // City Kit Suburban fence pieces, placed exactly where Core's
            // LotFence + FenceTiling say — ground pivots at y=0, yawed down
            // each run, length compressed so runs end precisely on the
            // side-wall anchors and back-yard corners.
            Object.DestroyImmediate(root);
            WorldBuilder.ForceFencesVisible = true;
            var state = StateWithEveryHouseGaraged();
            root = WorldBuilder.Build(state);

            var source = Resources.Load<GameObject>(WorldBuilder.FencePieceResource);
            Assert.That(source, Is.Not.Null, "sanity: fence piece staged");
            var sourceMeshes = source.GetComponentsInChildren<MeshFilter>()
                .Select(f => f.sharedMesh)
                .Where(m => m != null)
                .ToList();
            Assert.That(sourceMeshes, Is.Not.Empty, "sanity: fence piece has meshes");

            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var expected = LotFence.GeometryFor(lot, state)
                    .SelectMany(run => FenceTiling.PiecesAlong(run))
                    .ToList();
                Assert.That(expected, Is.Not.Empty, $"sanity: lot {lot.HouseId} has fence pieces");

                var container = root.transform.Find(WorldBuilder.FenceNamePrefix + lot.HouseId);
                Assert.That(container, Is.Not.Null, $"missing fence container for lot {lot.HouseId}");

                var pieces = container.Cast<Transform>().ToList();
                Assert.That(pieces.Count, Is.EqualTo(expected.Count),
                    $"lot {lot.HouseId} fence piece count");

                for (var i = 0; i < pieces.Count; i++)
                {
                    var piece = pieces[i];
                    Assert.That(piece.position.x, Is.EqualTo(expected[i].Position.X).Within(0.001f),
                        $"lot {lot.HouseId} fence piece {i} X");
                    Assert.That(piece.position.z, Is.EqualTo(expected[i].Position.Z).Within(0.001f),
                        $"lot {lot.HouseId} fence piece {i} Z");
                    Assert.That(piece.position.y, Is.EqualTo(0f).Within(0.001f),
                        $"lot {lot.HouseId} fence piece {i} must sit on the ground");

                    Assert.That(Quaternion.Angle(piece.rotation,
                            Quaternion.Euler(0f, expected[i].YawDegrees, 0f)),
                        Is.LessThan(0.1f), $"lot {lot.HouseId} fence piece {i} yaw");

                    // Length (local X) compressed per Core; height and
                    // thickness at the uniform fence scale.
                    Assert.That(piece.localScale.x, Is.EqualTo(expected[i].LengthScale).Within(0.001f),
                        $"lot {lot.HouseId} fence piece {i} length scale");
                    Assert.That(piece.localScale.y, Is.EqualTo(FenceTiling.Scale).Within(0.001f),
                        $"lot {lot.HouseId} fence piece {i} height scale");
                    Assert.That(piece.localScale.z, Is.EqualTo(FenceTiling.Scale).Within(0.001f),
                        $"lot {lot.HouseId} fence piece {i} thickness scale");

                    var pieceMeshes = piece.GetComponentsInChildren<MeshFilter>()
                        .Select(f => f.sharedMesh)
                        .Where(m => m != null)
                        .ToList();
                    Assert.That(pieceMeshes, Is.Not.Empty, $"lot {lot.HouseId} fence piece {i} renders no mesh");
                    Assert.That(pieceMeshes, Is.SubsetOf(sourceMeshes),
                        $"lot {lot.HouseId} fence piece {i} must render the kit fence piece");
                }
            }
        }

        [Test]
        public void YardLandscaping_IsBuiltFromKitTreeModels_AtCoreSelectedPositions()
        {
            // #170: each lot gets a "Yard - N" container whose children are
            // instantiated tree-large/tree-small kit models, one per pick
            // from Core's YardLandscaping.FrontTreesFor/BackTreesFor (front
            // trees first, then back), ground-pivoted with no yaw (the
            // pieces have no meaningful facing) and scaled uniformly. (#243
            // removed the planter kind — only the two trees remain.)
            var sourceMeshesByKind = new Dictionary<YardTreeKind, List<Mesh>>();
            foreach (var kind in new[] { YardTreeKind.TreeLarge, YardTreeKind.TreeSmall })
            {
                var source = Resources.Load<GameObject>(WorldBuilder.YardTreeResourceName(kind));
                Assert.That(source, Is.Not.Null, $"sanity: {kind} kit piece staged");
                var meshes = source.GetComponentsInChildren<MeshFilter>()
                    .Select(f => f.sharedMesh)
                    .Where(m => m != null)
                    .ToList();
                Assert.That(meshes, Is.Not.Empty, $"sanity: {kind} kit piece has meshes");
                sourceMeshesByKind[kind] = meshes;
            }

            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var expected = YardLandscaping.FrontTreesFor(lot).Concat(YardLandscaping.BackTreesFor(lot)).ToList();
                Assert.That(expected, Is.Not.Empty, $"sanity: lot {lot.HouseId} has yard landscaping picks");

                var container = root.transform.Find(WorldBuilder.YardLandscapingNamePrefix + lot.HouseId);
                Assert.That(container, Is.Not.Null, $"missing yard container for lot {lot.HouseId}");

                var pieces = container.Cast<Transform>().ToList();
                Assert.That(pieces.Count, Is.EqualTo(expected.Count), $"lot {lot.HouseId} yard piece count");

                for (var i = 0; i < pieces.Count; i++)
                {
                    var piece = pieces[i];
                    Assert.That(piece.position.x, Is.EqualTo(expected[i].Position.X).Within(0.001f),
                        $"lot {lot.HouseId} yard piece {i} X");
                    Assert.That(piece.position.z, Is.EqualTo(expected[i].Position.Z).Within(0.001f),
                        $"lot {lot.HouseId} yard piece {i} Z");
                    Assert.That(piece.position.y, Is.EqualTo(0f).Within(0.001f),
                        $"lot {lot.HouseId} yard piece {i} must sit on the ground");

                    // #458: each yard tree renders at UniformScale * its
                    // Core-selected per-tree size multiplier (placement.Scale in
                    // [1.0, MaxTreeScaleVariance]), not a single flat UniformScale.
                    Assert.That(piece.localScale.x,
                        Is.EqualTo(YardLandscaping.UniformScale * expected[i].Scale).Within(0.001f),
                        $"lot {lot.HouseId} yard piece {i} scale");

                    var pieceMeshes = piece.GetComponentsInChildren<MeshFilter>()
                        .Select(f => f.sharedMesh)
                        .Where(m => m != null)
                        .ToList();
                    Assert.That(pieceMeshes, Is.Not.Empty, $"lot {lot.HouseId} yard piece {i} renders no mesh");
                    Assert.That(pieceMeshes, Is.SubsetOf(sourceMeshesByKind[expected[i].Kind]),
                        $"lot {lot.HouseId} yard piece {i} must render its selected kit model ({expected[i].Kind})");
                }
            }
        }

        [Test]
        public void Houses_KeepATapCollider_CoveringTheCameraRigTapPoint()
        {
            // #122: the imported FBX carries no collider, so HouseView's
            // object must get a BoxCollider fitted to the model's renderer
            // bounds — covering position + 1m up, the exact sample point
            // CameraRigTests.TapOnAHouse raycasts through TapRouter.
            Physics.SyncTransforms();

            foreach (var view in root.GetComponentsInChildren<HouseView>())
            {
                var collider = view.GetComponent<BoxCollider>();
                Assert.That(collider, Is.Not.Null, $"house {view.HouseId} lost its tap collider");
                Assert.That(collider.bounds.Contains(view.transform.position + Vector3.up * 1f),
                    Is.True, $"house {view.HouseId} collider misses the tap sample point");
            }
        }

        [Test]
        public void Houses_KeepTheirWindowAnchor_AtTheSameLocalPose()
        {
            // #9 depends on this exact anchor: dogs' window-watching pose
            // renders at (facing*2.1, 1.5, facing*2.1) toward the
            // intersection. The model swap must not move it (fine-tuning to
            // each model's wall is a follow-up).
            foreach (var view in root.GetComponentsInChildren<HouseView>())
            {
                var lot = NeighborhoodLayout.GetHouseLot(view.HouseId);
                var facing = new Vector3(-Mathf.Sign(lot.Position.X), 0f, -Mathf.Sign(lot.Position.Z)).normalized;

                Assert.That(view.WindowAnchor, Is.Not.Null);
                var local = view.WindowAnchor.localPosition;
                Assert.That(local.x, Is.EqualTo(facing.x * 2.1f).Within(0.001f));
                Assert.That(local.y, Is.EqualTo(1.5f).Within(0.001f));
                Assert.That(local.z, Is.EqualTo(facing.z * 2.1f).Within(0.001f));
            }
        }

        [Test]
        public void ForcedPrimitiveFallback_StillBuildsTheFullGrayboxWorld()
        {
            // The fallback when Resources are absent must stay intact. The
            // real absent-asset condition can't be simulated in a project
            // that has the assets imported, so WorldBuilder exposes
            // ForcePrimitiveFallback as the test seam that routes through
            // the same null-model branch. The detailed graybox contract
            // (verges, crosswalk quads, colors, roof shapes) stays pinned
            // in WorldBuilderTests; this covers the switch itself.
            Object.DestroyImmediate(root);
            WorldBuilder.ForcePrimitiveFallback = true;
            root = WorldBuilder.Build(GameState.CreateNew());

            var roadCubes = Children()
                .Where(t => t.name.StartsWith(WorldBuilder.RoadNamePrefix))
                .ToList();
            Assert.That(roadCubes.Count, Is.EqualTo(2));
            Assert.That(roadCubes.All(r => r.GetComponent<MeshRenderer>() != null), Is.True,
                "fallback roads are primitive cubes again");

            Assert.That(root.GetComponentsInChildren<Transform>().Any(
                    t => t.name.StartsWith(WorldBuilder.RoadTileNamePrefix)),
                Is.False, "no kit tiles in the forced fallback");

            foreach (var view in root.GetComponentsInChildren<HouseView>())
            {
                Assert.That(view.transform.Find("Walls"), Is.Not.Null,
                    $"house {view.HouseId} should be primitive walls in the fallback");
            }

            // #128: the front walkways stay in the graybox world too — as
            // one flat primitive strip per house instead of kit pieces.
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var container = root.transform.Find(WorldBuilder.WalkwayNamePrefix + lot.HouseId);
                Assert.That(container, Is.Not.Null,
                    $"missing fallback walkway for house {lot.HouseId}");
                Assert.That(container.GetComponentsInChildren<MeshRenderer>(), Is.Not.Empty,
                    $"house {lot.HouseId} fallback walkway renders nothing");
            }

            // #146: fences are hidden by default in the graybox world too...
            Assert.That(root.GetComponentsInChildren<Transform>().Any(
                    t => t.name.StartsWith(WorldBuilder.FenceNamePrefix)),
                Is.False, "no fence containers in the default fallback world");

            // ...and a force-enabled fence still degrades safely — one thin
            // primitive rail per Core backyard run instead of kit pieces.
            Object.DestroyImmediate(root);
            WorldBuilder.ForceFencesVisible = true;
            var garagedState = StateWithEveryHouseGaraged();
            root = WorldBuilder.Build(garagedState);

            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var container = root.transform.Find(WorldBuilder.FenceNamePrefix + lot.HouseId);
                Assert.That(container, Is.Not.Null,
                    $"missing fallback fence for lot {lot.HouseId}");
                Assert.That(container.GetComponentsInChildren<MeshRenderer>().Length,
                    Is.EqualTo(LotFence.GeometryFor(lot, garagedState).Count),
                    $"lot {lot.HouseId} fallback fence should render one rail per Core run");
            }
        }
    }
}
