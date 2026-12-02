using System.Linq;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Economy;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #921: the scene side of a dog swimming in its own pool. Core
    /// (<see cref="PoolVisit"/>) owns every step; the view mirrors it, plays
    /// Swim in the water and Shake on the lawn, darkens and glosses the coat
    /// while the dog is wet, and throws a splash going in and droplets on the
    /// shake.
    /// </summary>
    public class PoolVisitViewTests
    {
        private const float Step = 0.05f;
        private const int MaxSteps = 40000;
        private const int SchedulerTicks = 4000;

        private GameObject worldRoot;
        private GameState state;

        [SetUp]
        public void BuildWorldWithAPool()
        {
            RoadCrossingGate.Shared.Clear();
            state = GameState.CreateNew();
            state.AddPlacedItem(1, ItemCatalog.PoolItemName);
            worldRoot = WorldBuilder.Build(state);
            DogSpawner.SpawnDogs(state, worldRoot.transform);
        }

        [TearDown]
        public void Cleanup()
        {
            Object.DestroyImmediate(worldRoot);
        }

        private DogView AdultView(int houseId) =>
            worldRoot.GetComponentsInChildren<DogView>()
                .First(v => v.Dog.HouseId == houseId && !v.Dog.IsPuppy && v.Dog.WantsToWander);

        private static void TickUntil(DogView view, System.Func<bool> done)
        {
            for (var i = 0; i < MaxSteps && !done(); i++)
            {
                view.TickPoolVisit(Step);
                view.TickAnimation(Step, false);
            }

            Assert.That(done(), Is.True, "the visit reached the expected point");
        }

        [Test]
        public void ADogSentSwimming_SwimsInItsPool_ShakesDry_AndComesBackOut()
        {
            var view = AdultView(1);
            Assert.That(view.TryBeginPoolVisit(state), Is.True);
            Assert.That(view.IsOnPoolVisit, Is.True);
            Assert.That(view.Dog.WantsToWander, Is.False, "the visit, not wander, moves the dog");
            Assert.That(PoolWater.TryFor(state.GetHouseLot(1), state, out var water), Is.True);

            TickUntil(view, () => view.PoolSwimPhase == PoolSwimPhase.Swimming);
            view.TickAnimation(Step, false);
            Assert.That(view.CurrentAnimationClipName, Is.EqualTo(DogClips.Name(DogClip.Swim)));
            var flat = new Vector2(view.transform.position.x - water.Centre.X, view.transform.position.z - water.Centre.Z);
            Assert.That(flat.magnitude, Is.LessThan(water.InteriorRadius), "it is in its own pool's water");
            Assert.That(view.transform.position.y, Is.GreaterThan(0f), "floating, not on the pool floor");
            Assert.That(worldRoot.GetComponentsInChildren<ParticleSystem>(true)
                .Any(p => p.name == WaterBurst.SplashName), Is.True, "a splash going in");
            Assert.That(view.IsWet, Is.False, "not wet while still in the water");

            TickUntil(view, () => view.PoolSwimPhase == PoolSwimPhase.Shaking);
            view.TickAnimation(Step, false);
            Assert.That(view.IsWet, Is.True, "wet out of the water until the shake ends");
            Assert.That(view.CurrentAnimationClipName, Is.EqualTo(DogClips.Name(DogClip.Shake)));
            Assert.That(WetCoatView.IsShowingWet(view.gameObject), Is.True, "the coat looks wet");
            Assert.That(view.GetComponentsInChildren<ParticleSystem>(true)
                .Any(p => p.name == WaterBurst.DropletsName), Is.True, "droplets fly off on the shake");

            TickUntil(view, () => !view.IsOnPoolVisit);
            Assert.That(view.IsWet, Is.False);
            Assert.That(WetCoatView.IsShowingWet(view.gameObject), Is.False, "dry again");
            Assert.That(view.Dog.IsOnBackYardTrip, Is.False, "handed back to the street");
            Assert.That(state.WalkNetwork.TryGetFrontWalkway(1, out var walkway), Is.True);
            Assert.That(view.transform.position.x, Is.EqualTo(walkway.A.X).Within(0.01f), "out of its own front door");
            Assert.That(view.transform.position.z, Is.EqualTo(walkway.A.Z).Within(0.01f));
        }

        [Test]
        public void ADogWithoutAPool_IsNeverSentSwimming()
        {
            var view = AdultView(2);
            Assert.That(view.TryBeginPoolVisit(state), Is.False);
            Assert.That(view.IsOnPoolVisit, Is.False);
        }

        [Test]
        public void TheScheduler_SendsAPoolDogSwimming_OnItsOwn()
        {
            var host = new GameObject("quest-director-host");
            host.transform.SetParent(worldRoot.transform);
            var director = host.AddComponent<QuestDirector>();
            director.Init(state, worldRoot.transform);

            var views = worldRoot.GetComponentsInChildren<DogView>();
            var sent = false;
            for (var tick = 0; tick < SchedulerTicks && !sent; tick++)
            {
                director.TickRestApproaches();
                Assert.That(views.Where(v => v.IsOnPoolVisit).All(v => v.Dog.HouseId == 1 && !v.Dog.IsPuppy),
                    Is.True, "only an adult dog of the house with the pool swims");
                sent = views.Any(v => v.IsOnPoolVisit);
            }

            Assert.That(sent, Is.True, "a dog with a pool goes swimming on its own");
        }
    }
}
