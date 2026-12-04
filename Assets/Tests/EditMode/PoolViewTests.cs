using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Economy;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #926: the backyard pool view draws the approved Blender pool (round or
    /// oval, the shape the lot's layout chose) at the pose Core assigned —
    /// its pivot, its yaw, its footprint inside the reserved slot — with no
    /// collider. If the model cannot load it falls back to the #740 graybox: a
    /// gray open-topped shell with a blue water surface inset within it and
    /// sitting slightly below the rim.
    /// </summary>
    public class PoolViewTests
    {
        private const int HouseId = 1;
        private const float Tolerance = 0.001f;

        // The model's drawn extent may differ from Core's footprint figures by
        // the export's float rounding and the mesh importer's, never by more:
        // the same figure the LOD footprint check allows (#1032).
        private const float FootprintTolerance = 0.02f;

        private GameObject parent;
        private GameState state;

        [SetUp]
        public void SetUp()
        {
            PoolView.ForcePrimitiveFallback = false;
            parent = new GameObject("pool-parent");
            state = GameState.CreateNew();
        }

        [TearDown]
        public void Cleanup()
        {
            PoolView.ForcePrimitiveFallback = false;
            Object.DestroyImmediate(parent);
        }

        private PoolPose PoseFor(int houseId)
        {
            Assert.That(PoolPlacement.TryPoseFor(state.GetHouseLot(houseId), state, out var pose), Is.True);
            return pose;
        }

        private PoolView Spawn(int houseId) => PoolView.Spawn(houseId, PoseFor(houseId), parent.transform);

        private static Bounds RenderedBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            Assert.That(renderers, Is.Not.Empty, "the pool draws something");
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1))
            {
                bounds.Encapsulate(renderer.bounds);
            }

            return bounds;
        }

        [Test]
        public void EveryPool_CarriesItsCoreLevelsOfDetail()
        {
            // #975: LOD0 → LOD1 → LOD2 (#1032); a pool is always drawn.
            foreach (var house in state.Houses)
            {
                if (!PoolPlacement.TryPoseFor(state.GetHouseLot(house.Id), state, out var pose))
                {
                    continue;
                }

                var view = PoolView.Spawn(house.Id, pose, parent.transform);
                LodAssert.MatchesCore(view.GetComponent<LODGroup>(), LodFamily.Pool, pose.Shape + " pool");
            }
        }

        [Test]
        public void Spawn_DrawsTheBlenderPoolModel_NotTheGraybox()
        {
            var view = Spawn(HouseId);

            Assert.That(view.transform.Find(PoolView.ModelName), Is.Not.Null, "the approved Blender pool is drawn");
            Assert.That(view.transform.Find(PoolView.ShellName), Is.Null, "no graybox shell beside the model");
            Assert.That(view.transform.Find(PoolView.WaterName), Is.Null, "no graybox water beside the model");
        }

        [Test]
        public void Spawn_StandsThePoolOnTheGround_AtItsCorePivot_TurnedToItsCoreYaw()
        {
            var pose = PoseFor(HouseId);
            var view = Spawn(HouseId);

            Assert.That(view.HouseId, Is.EqualTo(HouseId));
            Assert.That(view.name, Is.EqualTo(PoolView.NamePrefix + HouseId));
            Assert.That(view.Shape, Is.EqualTo(pose.Shape));
            Assert.That(view.transform.position.x, Is.EqualTo(pose.Position.X).Within(Tolerance));
            Assert.That(view.transform.position.z, Is.EqualTo(pose.Position.Z).Within(Tolerance));
            Assert.That(view.transform.position.y, Is.EqualTo(0f).Within(Tolerance), "the pool stands on the lawn");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(view.transform.eulerAngles.y, pose.YawDegrees)),
                Is.LessThan(Tolerance), "turned so its steps face the way Core chose");
        }

        [Test]
        public void EveryStartingYardsPool_IsDrawnInsideItsReservedFootprint()
        {
            // world.md, Backyard pool — invariant: the drawn pool stays inside
            // its reserved slot. Every house of a new game, so both shapes and
            // both slot turns are drawn, not only one yard's.
            var shapes = new System.Collections.Generic.HashSet<PoolShape>();
            foreach (var house in state.Houses)
            {
                var pose = PoseFor(house.Id);
                shapes.Add(pose.Shape);
                var view = PoolView.Spawn(house.Id, pose, parent.transform);
                var model = view.transform.Find(PoolView.ModelName);
                Assert.That(model, Is.Not.Null, $"house {house.Id}: the model loads");

                var bounds = RenderedBounds(model);
                var footprint = pose.Footprint;
                Assert.That(bounds.min.x, Is.GreaterThanOrEqualTo(footprint.MinX - FootprintTolerance), $"house {house.Id}: west edge");
                Assert.That(bounds.max.x, Is.LessThanOrEqualTo(footprint.MaxX + FootprintTolerance), $"house {house.Id}: east edge");
                Assert.That(bounds.min.z, Is.GreaterThanOrEqualTo(footprint.MinZ - FootprintTolerance), $"house {house.Id}: south edge");
                Assert.That(bounds.max.z, Is.LessThanOrEqualTo(footprint.MaxZ + FootprintTolerance), $"house {house.Id}: north edge");
                Assert.That(bounds.size.x, Is.EqualTo(footprint.MaxX - footprint.MinX).Within(FootprintTolerance),
                    $"house {house.Id}: the model fills its footprint across");
                Assert.That(bounds.size.z, Is.EqualTo(footprint.MaxZ - footprint.MinZ).Within(FootprintTolerance),
                    $"house {house.Id}: the model fills its footprint along");
                Assert.That(bounds.max.y, Is.LessThanOrEqualTo(PoolPlacement.PoolHeight + FootprintTolerance),
                    $"house {house.Id}: never taller than the pool height");
            }

            Assert.That(shapes, Is.Not.Empty);
        }

        [Test]
        public void Spawn_IsPurelyDecorative_WithNoCollider()
        {
            // #740 out of scope: no tap target and no physics on the pool. A
            // stray collider on a yard object quietly swallows taps meant for
            // what is underneath it (the #703 delivered-package lesson).
            var view = Spawn(HouseId);
            Assert.That(view.GetComponentsInChildren<Collider>(), Is.Empty);
        }

        [Test]
        public void Spawn_ParentsThePoolToTheWorldRoot()
        {
            var view = Spawn(HouseId);
            Assert.That(view.transform.parent, Is.EqualTo(parent.transform));
            Assert.That(parent.transform.Cast<Transform>().Count(), Is.EqualTo(1));
        }

        [Test]
        public void WorldBuilder_DrawsADeliveredPool_AsTheModel_AtItsCorePose()
        {
            state.AddPlacedItem(HouseId, ItemCatalog.PoolItemName);
            var pose = PoseFor(HouseId);

            WorldBuilder.BuildPool(parent.transform, state.GetHouseLot(HouseId), state);

            var view = parent.GetComponentInChildren<PoolView>();
            Assert.That(view, Is.Not.Null, "a delivered pool is drawn");
            Assert.That(view.transform.Find(PoolView.ModelName), Is.Not.Null);
            Assert.That(view.transform.position.x, Is.EqualTo(pose.Position.X).Within(Tolerance));
            Assert.That(view.transform.position.z, Is.EqualTo(pose.Position.Z).Within(Tolerance));
        }

        // ---- the graybox fallback (#740), when the model cannot load ----

        private PoolView SpawnFallback()
        {
            PoolView.ForcePrimitiveFallback = true;
            return Spawn(HouseId);
        }

        [Test]
        public void Fallback_StandsTheGrayboxAtTheCorePivot_WithNoModel()
        {
            var pose = PoseFor(HouseId);
            var view = SpawnFallback();

            Assert.That(view.transform.Find(PoolView.ModelName), Is.Null);
            Assert.That(view.transform.position.x, Is.EqualTo(pose.Position.X).Within(Tolerance));
            Assert.That(view.transform.position.z, Is.EqualTo(pose.Position.Z).Within(Tolerance));
            Assert.That(view.GetComponentsInChildren<Collider>(), Is.Empty, "the fallback has no collider either");
        }

        [Test]
        public void Fallback_BuildsAGrayShellAboutOneAdultDogTall_AndTwoAdultDogsWide()
        {
            var view = SpawnFallback();
            var shell = view.transform.Find(PoolView.ShellName);
            Assert.That(shell, Is.Not.Null, "the pool has a gray outer shell");

            var bounds = shell.GetComponent<Renderer>().bounds;
            Assert.That(bounds.size.y, Is.EqualTo(PoolPlacement.PoolHeight).Within(Tolerance),
                "the shell stands about one adult dog tall");
            Assert.That(bounds.size.x, Is.EqualTo(PoolPlacement.PoolOuterDiameter).Within(Tolerance),
                "the shell is about two adult dogs wide");
            Assert.That(bounds.size.z, Is.EqualTo(PoolPlacement.PoolOuterDiameter).Within(Tolerance));

            Assert.That(shell.GetComponent<Renderer>().sharedMaterial.color,
                Is.EqualTo(CoreColors.FromHex(Palette.PoolShellHex)));
        }

        [Test]
        public void Fallback_BuildsABlueInterior_InsetWithinTheShell_AndBelowItsRim()
        {
            // Derek: "blue interior that is slightly lower than the rest of the
            // cylinder" — so the pool reads as an open container from the
            // game's fixed camera angle, not a solid gray drum.
            var view = SpawnFallback();
            var water = view.transform.Find(PoolView.WaterName);
            Assert.That(water, Is.Not.Null, "the pool has a blue interior");

            var bounds = water.GetComponent<Renderer>().bounds;
            Assert.That(bounds.size.x, Is.EqualTo(PoolPlacement.PoolInnerDiameter).Within(Tolerance),
                "the water surface is inset within the shell wall");
            Assert.That(bounds.max.y, Is.EqualTo(PoolPlacement.PoolWaterSurfaceHeight).Within(Tolerance));
            Assert.That(bounds.max.y, Is.LessThan(PoolPlacement.PoolHeight - Tolerance),
                "the water sits below the shell rim");

            Assert.That(water.GetComponent<Renderer>().sharedMaterial.color,
                Is.EqualTo(CoreColors.FromHex(Palette.PoolWaterHex)));
        }

        [Test]
        public void Fallback_LeavesTheShellOpenAtTheTop_SoTheWaterIsVisible()
        {
            // A Unity Cylinder primitive is capped, so a gray cylinder would
            // hide the blue interior beneath it entirely. The shell is a
            // generated open-topped ring wall instead (the same reason #602
            // generated GroundRingMesh's annulus): nothing of the shell's mesh
            // spans the middle above the water.
            var view = SpawnFallback();
            var shell = view.transform.Find(PoolView.ShellName);
            var mesh = shell.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh, Is.Not.Null);

            var innerRadius = PoolPlacement.PoolInnerDiameter / 2f;
            var localInnerRadius = innerRadius / PoolPlacement.PoolOuterDiameter;
            foreach (var vertex in mesh.vertices)
            {
                var radius = Mathf.Sqrt(vertex.x * vertex.x + vertex.z * vertex.z);
                Assert.That(radius, Is.GreaterThanOrEqualTo(localInnerRadius - Tolerance),
                    "no shell geometry reaches across the open interior");
            }
        }
    }
}
