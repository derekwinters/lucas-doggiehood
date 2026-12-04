using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #812: the world draws every street prop Core lays out (<see cref="StreetPropLayout"/>),
    /// from the six in-use models, on every placed road tile; it redraws them when a tile unlocks
    /// or a house is built, and a relaunch draws the same props from the save. The lantern's
    /// glass is drawn with its emission off.
    /// </summary>
    public class StreetPropWorldTests
    {
        /// <summary>How far (m) a drawn prop may sit from Core's spot (float vs double).</summary>
        private const float PositionTolerance = 0.001f;

        /// <summary>How far (degrees) a drawn prop's yaw may sit from Core's.</summary>
        private const float YawTolerance = 0.01f;

        private const float FullTurn = 360f;

        private static readonly TileCoordinate Origin = new TileCoordinate(0, 0);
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

        [Test]
        public void EveryInUseModel_LoadsFromResources()
        {
            foreach (var kind in StreetPropModels.All)
            {
                Assert.That(Resources.Load<GameObject>(StreetPropModels.ResourcePath(kind)), Is.Not.Null,
                    $"'{StreetPropModels.ResourcePath(kind)}' must load from Resources");
            }
        }

        [Test]
        public void TheWorld_DrawsEveryPropCoreLaysOut_FromItsModel_AtItsSpotAndYaw()
        {
            var state = WithTeeTileUnlockedAndBuilt();
            root = WorldBuilder.Build(state);
            AssertDrawsCoresProps(root, state, expectModels: true);
            Assert.That(StreetPropLayout.For(state).Select(p => p.Tile).Distinct(), Has.Member(TeeCoordinate),
                "sanity: the unlocked tile has props");
        }

        [Test]
        public void UnlockingATile_DrawsItsProps_AndBuildingAHouse_AddsItsMailbox()
        {
            var state = WithTeeTileTarget();
            root = WorldBuilder.Build(state);
            Assert.That(state.TryUnlockTile(TeeCoordinate), Is.True, "sanity: the tee unlocks");
            WorldBuilder.RenderUnlockedTile(root.transform, state, TeeCoordinate);
            AssertDrawsCoresProps(root, state, expectModels: true);

            var lot = state.LotsForUnlockedTile(TeeCoordinate).First();
            state.RestoreBuiltHouse(lot.HouseId, House.InitialLevel, isVacant: false,
                HouseVariantAssignment.ForHouse(lot.HouseId));
            var container = root.transform.Find(StreetPropBuilder.ContainerName);
            WorldBuilder.RefreshTilePaving(root.transform, state);
            Assert.That(root.transform.Find(StreetPropBuilder.ContainerName), Is.SameAs(container),
                "the props are redrawn in place, not as a second container");
            AssertDrawsCoresProps(root, state, expectModels: true);
        }

        [Test]
        public void ARelaunch_DrawsTheSameProps_FromTheSave()
        {
            var state = WithTeeTileUnlockedAndBuilt();
            root = WorldBuilder.Build(state);
            var before = Drawn(root);
            Object.DestroyImmediate(root);

            // As WorldBootstrap launches: the save, then the authored target map, then the build.
            var reloaded = SaveCodec.Load(SaveCodec.Save(state));
            reloaded.SetTargetMap(state.TargetMap);
            root = WorldBuilder.Build(reloaded);
            Assert.That(Drawn(root), Is.EqualTo(before), "the same props at the same spots after a relaunch");
        }

        [Test]
        public void TheLanternsGlass_IsDrawnWithItsEmissionOff()
        {
            var state = WithTeeTileUnlockedAndBuilt();
            root = WorldBuilder.Build(state);
            var lamps = Container(root).Cast<Transform>()
                .Where(t => t.name.StartsWith(StreetPropBuilder.PropNamePrefix + StreetPropKind.LampPost))
                .ToList();
            Assert.That(lamps, Is.Not.Empty, "sanity: lamps are drawn");
            foreach (var lamp in lamps)
            {
                var glass = lamp.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials)
                    .Where(m => m != null && m.name.StartsWith(StreetPropModels.LampGlassMaterialName))
                    .ToList();
                Assert.That(glass, Is.Not.Empty, $"{lamp.name}: the lantern has its glass");
                foreach (var material in glass)
                {
                    Assert.That(StreetPropBuilder.IsEmissive(material), Is.False, $"{lamp.name}: the glass is unlit");
                }
            }
        }

        [Test]
        public void EveryProp_HasTheLodGroupItsCoreFamilyGives()
        {
            // #975: the lamp LOD0 → LOD1 → LOD2, never hidden; the hydrant LOD0 → LOD1 → hidden;
            // the stop sign, mailbox, bench and newspaper box LOD0 → hidden (Core's ModelLod).
            var state = WithTeeTileUnlockedAndBuilt();
            root = WorldBuilder.Build(state);
            var props = StreetPropLayout.For(state);
            var drawn = Container(root).Cast<Transform>().ToList();
            Assert.That(props, Is.Not.Empty, "sanity: props are laid out");
            for (var i = 0; i < props.Count; i++)
            {
                var family = ModelLod.ForStreetProp(props[i].Kind);
                LodAssert.MatchesCore(drawn[i].GetComponent<LODGroup>(), family, drawn[i].name);
                Assert.That(drawn[i].GetComponentsInChildren<LODGroup>(true).Length, Is.EqualTo(1), drawn[i].name);
            }
        }

        [Test]
        public void TheForcedFallback_DrawsAGrayboxBlockPerProp_WithNoCollider()
        {
            WorldBuilder.ForcePrimitiveFallback = true;
            var state = WithTeeTileUnlockedAndBuilt();
            root = WorldBuilder.Build(state);
            AssertDrawsCoresProps(root, state, expectModels: false);
            Assert.That(Container(root).GetComponentsInChildren<Collider>(true), Is.Empty,
                "a prop never catches a tap meant for the ground or a house");
        }

        private static Transform Container(GameObject world)
        {
            var container = world.transform.Find(StreetPropBuilder.ContainerName);
            Assert.That(container, Is.Not.Null, "the world has its street props");
            return container;
        }

        private static void AssertDrawsCoresProps(GameObject world, GameState state, bool expectModels)
        {
            var props = StreetPropLayout.For(state);
            var drawn = Container(world).Cast<Transform>().ToList();
            Assert.That(drawn, Has.Count.EqualTo(props.Count), "one drawn prop per Core prop");
            for (var i = 0; i < props.Count; i++)
            {
                var prop = props[i];
                var view = drawn[i];
                var at = $"{prop}";
                Assert.That(view.name, Does.StartWith(StreetPropBuilder.PropNamePrefix + prop.Kind), at);
                Assert.That(view.position.x, Is.EqualTo((float)prop.Position.X).Within(PositionTolerance), at);
                Assert.That(view.position.z, Is.EqualTo((float)prop.Position.Z).Within(PositionTolerance), at);
                var yaw = Mathf.Repeat((float)prop.YawDegrees, FullTurn);
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(view.eulerAngles.y, yaw)), Is.LessThan(YawTolerance), at);
                Assert.That(view.GetComponentsInChildren<Renderer>(), Is.Not.Empty, $"{at}: something is drawn");
                Assert.That(view.Find(StreetPropBuilder.ModelChildName) != null, Is.EqualTo(expectModels),
                    $"{at}: {(expectModels ? "the model is drawn" : "no model in the fallback")}");
                Assert.That(view.Find(StreetPropBuilder.BlockChildName) != null, Is.EqualTo(!expectModels),
                    $"{at}: {(expectModels ? "no graybox block" : "a graybox block")}");
            }
        }

        private static List<string> Drawn(GameObject world) => Container(world).Cast<Transform>()
            .Select(t => $"{t.name}@{t.position.x:F3},{t.position.z:F3}/{t.eulerAngles.y:F1}")
            .ToList();

        /// <summary>A game whose target map has a <c>TeeSouth</c> north of the origin.</summary>
        private static GameState WithTeeTileTarget()
        {
            var target = new TileMap(Origin, TileType.FourWay);
            target.Place(TeeCoordinate, TileType.TeeSouth);
            var state = GameState.CreateNew();
            state.SetTargetMap(target);
            state.Wallet.Deposit(TileUnlock.Cost(state.Map.Tiles.Count));
            return state;
        }

        /// <summary>The tee unlocked, with a house on each of its lots.</summary>
        private static GameState WithTeeTileUnlockedAndBuilt()
        {
            var state = WithTeeTileTarget();
            Assert.That(state.TryUnlockTile(TeeCoordinate), Is.True, "the test needs the Tee tile unlocked");
            foreach (var lot in state.LotsForUnlockedTile(TeeCoordinate))
            {
                state.RestoreBuiltHouse(lot.HouseId, House.InitialLevel, isVacant: false,
                    HouseVariantAssignment.ForHouse(lot.HouseId));
            }

            return state;
        }
    }
}
