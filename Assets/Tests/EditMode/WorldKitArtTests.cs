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
    /// Kit-art path of the world (#122 houses, toward #6): with the art staged
    /// under Resources, WorldBuilder must build each house from its stored
    /// base's Blender model (since #1111; the Kenney house meshes are no longer
    /// loaded) instead of primitive walls/roof, and the walkways, fences and
    /// trees from their kit pieces (the Blender road kit's contract lives in
    /// RoadKitArtTests, #809) —
    /// while the graybox primitive path stays intact as the fallback
    /// (pinned via WorldBuilder.ForcePrimitiveFallback, the EditMode seam
    /// that simulates the assets being absent).
    /// </summary>
    public class WorldKitArtTests
    {
        /// <summary>One 8-bit colour step, as HouseSchemePainterTests allows.</summary>
        private const float ColourTolerance = 1f / 255f;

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
            // #1111: every house draws a Blender base, so every base model must load.
            foreach (var part in HouseBases.All)
            {
                Assert.That(Resources.Load<GameObject>(part.FinishedModelName), Is.Not.Null,
                    $"Blender base model '{part.FinishedModelName}' must be loadable from Resources");
            }

            // #128: the front-walkway paver piece, staged from the same
            // City Kit Suburban kit as the houses.
            Assert.That(Resources.Load<GameObject>(WorldBuilder.WalkwayPieceResource), Is.Not.Null,
                $"City Kit Suburban piece '{WorldBuilder.WalkwayPieceResource}' must be loadable from Resources");

            // #813: every fence style's in-use Blender pieces.
            foreach (var style in FenceStyles.All)
            {
                foreach (var kind in FenceKinds)
                {
                    var key = FenceStyles.ResourcePath(style, kind);
                    Assert.That(Resources.Load<GameObject>(key), Is.Not.Null,
                        $"Blender fence piece '{key}' must be loadable from Resources");
                }
            }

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
        public void Houses_UseTheirStoredBasesBlenderModel_InsteadOfPrimitives()
        {
            // #122, since #1111: each house renders its stored base's Blender
            // model (base-NN-level1), not a City Kit Suburban mesh; the primitive
            // walls/roof/porch are not built.
            var views = root.GetComponentsInChildren<HouseView>();
            Assert.That(views.Length, Is.EqualTo(4));

            foreach (var view in views)
            {
                var modelName = HouseBases.Get(HouseDesignAssignment.For(view.HouseId).BaseId).FinishedModelName;
                var sourceModel = Resources.Load<GameObject>(modelName);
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
                    $"house {view.HouseId} must render meshes from {modelName}");

                var childNames = view.GetComponentsInChildren<Transform>().Select(t => t.name).ToList();
                Assert.That(childNames, Has.No.Member("Walls"));
                Assert.That(childNames, Has.No.Member("Roof"));
                Assert.That(childNames, Has.No.Member("Porch"));
            }
        }

        [Test]
        public void Houses_ArePaintedInTheirColourScheme_WhileOccupied()
        {
            // #64's per-house kit texture swap is gone since #1111: a house's look
            // is its colour scheme (#906), painted by HouseSchemePainter. Every
            // scheme-slot material of an occupied house carries its scheme colour.
            var state = GameState.CreateNew();
            var checkedOne = false;
            foreach (var view in root.GetComponentsInChildren<HouseView>())
            {
                var house = state.Houses.Single(h => h.Id == view.HouseId);
                if (house.IsVacant)
                {
                    continue;
                }

                var model = view.transform.Find(WorldBuilder.HouseModelChildName);
                Assert.That(model, Is.Not.Null, $"house {view.HouseId} has no model child");

                var scheme = HouseSchemePainter.Schemes.Get(house.SchemeId);
                foreach (var material in model.GetComponentsInChildren<Renderer>()
                             .SelectMany(r => r.sharedMaterials).Where(m => m != null))
                {
                    if (!scheme.TryGetMaterialHex(material.name, out var hex))
                    {
                        continue;
                    }

                    var expected = CoreColors.FromHex(hex);
                    foreach (var property in HouseSchemePainter.ColourProperties.Where(material.HasProperty))
                    {
                        var actual = material.GetColor(property);
                        Assert.That(Mathf.Abs(actual.r - expected.r) < ColourTolerance
                            && Mathf.Abs(actual.g - expected.g) < ColourTolerance
                            && Mathf.Abs(actual.b - expected.b) < ColourTolerance, Is.True,
                            $"house {view.HouseId}: {material.name}.{property} is {actual}, scheme says {expected}");
                        checkedOne = true;
                    }
                }
            }

            Assert.That(checkedOne, Is.True, "sanity: some occupied house has a scheme-painted material");
        }

        [Test]
        public void HouseModels_AreDrawnAtBlenderScale_NoKitScale()
        {
            // #145 drew every City Kit house at ×7. Since #1111 the Blender bases
            // are exported in metres and drawn 1 : 1 (mirrored houses flip X only).
            foreach (var view in root.GetComponentsInChildren<HouseView>())
            {
                var model = view.transform.Find(WorldBuilder.HouseModelChildName);
                Assert.That(model, Is.Not.Null, $"house {view.HouseId} has no model child");

                Assert.That(Mathf.Abs(model.localScale.x), Is.EqualTo(WorldBuilder.BlenderHouseModelScale).Within(0.001f),
                    $"house {view.HouseId} is drawn 1 : 1 across");
                Assert.That(model.localScale.y, Is.EqualTo(WorldBuilder.BlenderHouseModelScale).Within(0.001f),
                    $"house {view.HouseId} is drawn 1 : 1 tall");
                Assert.That(model.localScale.z, Is.EqualTo(WorldBuilder.BlenderHouseModelScale).Within(0.001f),
                    $"house {view.HouseId} is drawn 1 : 1 deep");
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
            // #1111: a Blender base faces model-local +Z (BlenderModelAxes), so
            // the model's own forward is the look direction — no 180 kit flip.
            foreach (var view in root.GetComponentsInChildren<HouseView>())
            {
                var lot = NeighborhoodLayout.GetHouseLot(view.HouseId);
                var model = view.transform.Find(WorldBuilder.HouseModelChildName);
                Assert.That(model, Is.Not.Null, $"house {view.HouseId} has no model child");

                var look = model.localRotation
                    * Quaternion.Euler(0f, BlenderModelAxes.YawOffsetDegrees, 0f)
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
                var facingPoint = HouseSite.For(lot).Frame.Facing;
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
        public void LotFences_WhenForcedVisible_DrawTheLotsStyleFromTheBlenderPieces_AlongTheCoreGeometry()
        {
            // #813: with fences force-enabled (the Editor-check/test seam — the
            // same geometry a purchased fence would build), each lot gets a
            // "Fence - N" container whose children are the lot's style's Blender
            // pieces (FenceStyles.ForHouse), every one loaded (no graybox rail),
            // exactly where Core's FenceTiling.LayOut puts them: ground pivots at
            // y=0, Core's yaw, scale 1 but for a panel's compressed length.
            Object.DestroyImmediate(root);
            WorldBuilder.ForceFencesVisible = true;
            var state = StateWithEveryHouseGaraged();
            root = WorldBuilder.Build(state);

            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var runs = LotFence.GeometryFor(lot, state);
                AssertFenceDrawsCoreLayOut(lot.HouseId, runs, FenceStyles.ForHouse(lot.HouseId));
            }
        }

        [Test]
        public void LotFences_PanelEnds_MatchTheCoreRunEnds()
        {
            // #813: the drawn panels of each run span exactly from its A end to its
            // B end (measured on the panels' rendered bounds, along the run), so the
            // fence meets the house and its own corners with no gap or overhang.
            Object.DestroyImmediate(root);
            WorldBuilder.ForceFencesVisible = true;
            var state = StateWithEveryHouseGaraged();
            root = WorldBuilder.Build(state);

            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var container = root.transform.Find(WorldBuilder.FenceNamePrefix + lot.HouseId);
                Assert.That(container, Is.Not.Null, $"missing fence container for lot {lot.HouseId}");
                AssertPanelsSpanEveryRun(lot.HouseId, container, LotFence.GeometryFor(lot, state));
            }
        }

        [Test]
        public void RebuildFences_AfterAnUpgrade_KeepsTheLotsStyle_AndReLaysThePiecesAlongTheNewRuns()
        {
            // #813: an upgrade rebuilds the fence (RebuildFences) along the house's
            // current connector ends (#783); the style comes from the lot's seed, so
            // it never changes (world-art.md invariant).
            Object.DestroyImmediate(root);
            WorldBuilder.ForceFencesVisible = true;
            var state = StateWithEveryHouseGaraged();
            root = WorldBuilder.Build(state);
            var lot = state.GetHouseLot(state.Houses.First().Id);
            var style = FenceStyles.ForHouse(lot.HouseId);
            AssertFenceDrawsCoreLayOut(lot.HouseId, LotFence.GeometryFor(lot, state), style);

            state.Wallet.Deposit(Doggiehood.Core.Expansion.HouseUpgradeNumbers.CostToReach(
                state.GetHouseLevel(lot.HouseId) + 1));
            Assert.That(state.TryUpgradeHouse(lot.HouseId), Is.True, $"sanity: house {lot.HouseId} upgrades again");
            WorldBuilder.RebuildFences(root.transform, state);

            Assert.That(FenceStyles.ForHouse(lot.HouseId), Is.EqualTo(style), "the lot keeps its style");
            var runs = LotFence.GeometryFor(lot, state);
            AssertFenceDrawsCoreLayOut(lot.HouseId, runs, style);
            AssertPanelsSpanEveryRun(lot.HouseId, root.transform.Find(WorldBuilder.FenceNamePrefix + lot.HouseId), runs);
        }

        [Test]
        public void LotFences_WhenAPieceCantLoad_FallBackToOneGrayboxRailPerRun_AtTheStylesHeight()
        {
            // #813: the graybox-rail fallback stays for a missing piece.
            Object.DestroyImmediate(root);
            WorldBuilder.ForceFencesVisible = true;
            WorldBuilder.ForcePrimitiveFallback = true;
            var state = StateWithEveryHouseGaraged();
            root = WorldBuilder.Build(state);

            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var container = root.transform.Find(WorldBuilder.FenceNamePrefix + lot.HouseId);
                Assert.That(container, Is.Not.Null, $"missing fence container for lot {lot.HouseId}");
                var rails = container.Cast<Transform>().ToList();
                Assert.That(rails.Count, Is.EqualTo(LotFence.GeometryFor(lot, state).Count), $"lot {lot.HouseId}: one rail per run");
                foreach (var rail in rails)
                {
                    Assert.That(rail.name, Does.StartWith(WorldBuilder.FenceRailNamePrefix));
                    Assert.That(rail.localScale.y, Is.EqualTo(FenceStyles.Height(FenceStyles.ForHouse(lot.HouseId))).Within(0.001f),
                        $"lot {lot.HouseId}: rail height");
                }
            }
        }

        private static readonly FencePieceKind[] FenceKinds =
        {
            FencePieceKind.Panel, FencePieceKind.LinePost, FencePieceKind.CornerPost, FencePieceKind.EndPost,
        };

        private static List<Mesh> MeshesOf(GameObject go)
        {
            return go.GetComponentsInChildren<MeshFilter>()
                .Select(f => f.sharedMesh)
                .Where(m => m != null)
                .ToList();
        }

        private void AssertFenceDrawsCoreLayOut(int houseId, IReadOnlyList<FenceRun> runs, FenceStyle style)
        {
            var expected = FenceTiling.LayOut(runs);
            Assert.That(expected, Is.Not.Empty, $"sanity: lot {houseId} has fence pieces");

            var sources = new Dictionary<FencePieceKind, List<Mesh>>();
            foreach (var kind in FenceKinds)
            {
                var source = Resources.Load<GameObject>(FenceStyles.ResourcePath(style, kind));
                Assert.That(source, Is.Not.Null, $"sanity: {style} {kind} staged");
                sources[kind] = MeshesOf(source);
                Assert.That(sources[kind], Is.Not.Empty, $"sanity: {style} {kind} has meshes");
            }

            var container = root.transform.Find(WorldBuilder.FenceNamePrefix + houseId);
            Assert.That(container, Is.Not.Null, $"missing fence container for lot {houseId}");

            var pieces = container.Cast<Transform>().ToList();
            Assert.That(pieces.Count, Is.EqualTo(expected.Count), $"lot {houseId} fence piece count");
            Assert.That(pieces.Any(p => p.name.StartsWith(WorldBuilder.FenceRailNamePrefix)), Is.False,
                $"lot {houseId}: no graybox rail when every piece loads");

            for (var i = 0; i < pieces.Count; i++)
            {
                var piece = pieces[i];
                var want = expected[i];
                var label = $"lot {houseId} fence piece {i} ({want.Kind})";
                Assert.That(piece.position.x, Is.EqualTo(want.Position.X).Within(0.001f), label + " X");
                Assert.That(piece.position.z, Is.EqualTo(want.Position.Z).Within(0.001f), label + " Z");
                Assert.That(piece.position.y, Is.EqualTo(0f).Within(0.001f), label + " must sit on the ground");
                Assert.That(Quaternion.Angle(piece.rotation, Quaternion.Euler(0f, want.YawDegrees, 0f)),
                    Is.LessThan(0.1f), label + " yaw");

                // Scale 1 (the models are in metres); only a panel's length compresses.
                Assert.That(piece.localScale.x, Is.EqualTo(want.LengthScale).Within(0.001f), label + " length scale");
                Assert.That(piece.localScale.y, Is.EqualTo(WorldBuilder.FenceModelScale).Within(0.001f), label + " height scale");
                Assert.That(piece.localScale.z, Is.EqualTo(WorldBuilder.FenceModelScale).Within(0.001f), label + " thickness scale");

                var pieceMeshes = MeshesOf(piece.gameObject);
                Assert.That(pieceMeshes, Is.Not.Empty, label + " renders no mesh");
                Assert.That(pieceMeshes, Is.SubsetOf(sources[want.Kind]), label + $" must render the {style} {want.Kind}");
            }
        }

        private static void AssertPanelsSpanEveryRun(int houseId, Transform container, IReadOnlyList<FenceRun> runs)
        {
            const float endTolerance = 0.005f;
            var panels = FenceTiling.LayOut(runs)
                .Select((p, i) => (Placement: p, Piece: container.GetChild(i)))
                .Where(x => x.Placement.Kind == FencePieceKind.Panel)
                .ToList();

            foreach (var run in runs)
            {
                // Fence runs are axis-aligned (houses face a cardinal street direction).
                var alongX = Mathf.Abs(run.A.Z - run.B.Z) < 0.01f;
                var onRun = panels.Where(x => OnRun(run, x.Placement.Position)).ToList();
                Assert.That(onRun, Is.Not.Empty, $"lot {houseId}: a run has no panels");

                var min = float.PositiveInfinity;
                var max = float.NegativeInfinity;
                foreach (var renderer in onRun.SelectMany(x => x.Piece.GetComponentsInChildren<Renderer>()))
                {
                    min = Mathf.Min(min, alongX ? renderer.bounds.min.x : renderer.bounds.min.z);
                    max = Mathf.Max(max, alongX ? renderer.bounds.max.x : renderer.bounds.max.z);
                }

                var a = alongX ? run.A.X : run.A.Z;
                var b = alongX ? run.B.X : run.B.Z;
                Assert.That(min, Is.EqualTo(Mathf.Min(a, b)).Within(endTolerance), $"lot {houseId}: panels start at the run's end");
                Assert.That(max, Is.EqualTo(Mathf.Max(a, b)).Within(endTolerance), $"lot {houseId}: panels stop at the run's end");
            }
        }

        private static bool OnRun(FenceRun run, GridPoint point)
        {
            const float onLine = 0.01f;
            var dirX = (run.B.X - run.A.X) / run.Length;
            var dirZ = (run.B.Z - run.A.Z) / run.Length;
            var along = (point.X - run.A.X) * dirX + (point.Z - run.A.Z) * dirZ;
            var off = (point.X - run.A.X) * dirZ - (point.Z - run.A.Z) * dirX;
            return Mathf.Abs(off) < onLine && along > 0f && along < run.Length;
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
