using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Economy;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #929: a delivered toy, ball or chew bone stands in its kind's toy slot in
    /// the dog's back yard, drawn as its approved model in its owner's design
    /// or colour, with no collider; it appears once the parcel's beat ends; and
    /// the house's dogs go and play with it.
    /// </summary>
    public class ToyViewTests
    {
        private const int HouseId = 4;
        private const string Owner = "Waffles";
        private const float Tolerance = 0.001f;
        private const float Step = 0.05f;
        private const int MaxSteps = 40000;
        private const int SchedulerTicks = 4000;
        private static readonly string[] AllToys =
            { ItemCatalog.ToyItemName, ItemCatalog.BallItemName, ItemCatalog.ChewBoneItemName };

        private GameObject parent;
        private GameState state;

        [SetUp]
        public void SetUp()
        {
            ToyView.ForcePrimitiveFallback = false;
            RoadCrossingGate.Shared.Clear();
            parent = new GameObject("toy-parent");
            state = GameState.CreateNew();
        }

        [TearDown]
        public void Cleanup()
        {
            ToyView.ForcePrimitiveFallback = false;
            Object.DestroyImmediate(parent);
        }

        private void GiveAllToys()
        {
            foreach (var toy in AllToys)
            {
                state.AddPlacedItem(HouseId, toy, Owner);
            }
        }

        private DeliveredToy ToyOf(string itemName) =>
            ToyPlacement.ToysFor(state.GetHouseLot(HouseId), state).Single(t => t.ItemName == itemName);

        [Test]
        public void EveryToyKind_HasTheLodGroupItsCoreFamilyGives()
        {
            // #975: a toy or ball LOD0 → LOD1 → hidden below 12 px; the chew bone (exempt)
            // LOD0 → hidden.
            GiveAllToys();
            foreach (var itemName in AllToys)
            {
                var view = ToyView.Spawn(ToyOf(itemName), parent.transform);
                LodAssert.MatchesCore(view.GetComponent<LODGroup>(), ModelLod.ForItem(itemName), itemName);
            }
        }

        [Test]
        public void EveryToyKind_DrawsItsModel_InItsOwnersDesign_AtItsSlot_WithNoCollider()
        {
            GiveAllToys();
            foreach (var itemName in AllToys)
            {
                var toy = ToyOf(itemName);
                var view = ToyView.Spawn(toy, parent.transform);
                var variant = PlayItemModels.DeliveredModelFor(itemName, Owner);

                Assert.That(view.HouseId, Is.EqualTo(HouseId));
                Assert.That(view.ItemName, Is.EqualTo(itemName));
                var model = view.transform.Find(ToyView.ModelName);
                Assert.That(model, Is.Not.Null, itemName + " draws its model");
                Assert.That(model.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials)
                        .Select(m => m.name),
                    Has.Some.StartsWith(variant.MaterialName), itemName + " in its owner's design or colour");
                Assert.That(view.transform.position.x, Is.EqualTo(toy.Position.X).Within(Tolerance));
                Assert.That(view.transform.position.z, Is.EqualTo(toy.Position.Z).Within(Tolerance));
                Assert.That(view.transform.position.y, Is.EqualTo(0f).Within(Tolerance), "on the lawn");
                Assert.That(view.transform.localScale, Is.EqualTo(Vector3.one), "at scale 1");
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(view.transform.eulerAngles.y, toy.YawDegrees)),
                    Is.LessThan(Tolerance));
                Assert.That(view.GetComponentsInChildren<Collider>(), Is.Empty, itemName + " never swallows a tap");
            }
        }

        [Test]
        public void AModelThatCannotLoad_FallsBackToASmallSphere_WithNoCollider()
        {
            GiveAllToys();
            ToyView.ForcePrimitiveFallback = true;
            var view = ToyView.Spawn(ToyOf(ItemCatalog.BallItemName), parent.transform);

            Assert.That(view.transform.Find(ToyView.ModelName), Is.Null);
            Assert.That(view.transform.Find(ToyView.FallbackName), Is.Not.Null);
            Assert.That(view.GetComponentsInChildren<Collider>(), Is.Empty);
        }

        [Test]
        public void TheChewBoneModel_Loads()
        {
            Assert.That(Resources.Load<GameObject>(PlayItemModels.ChewBone.ResourcePath), Is.Not.Null,
                PlayItemModels.ChewBone.AssetPath);
        }

        [Test]
        public void TheWorldBuild_DrawsEveryOwnedToy_FromTheSavedItems()
        {
            GiveAllToys();
            var world = WorldBuilder.Build(state);
            try
            {
                var views = world.GetComponentsInChildren<ToyView>();
                Assert.That(views.Select(v => v.ItemName), Is.EquivalentTo(AllToys));
                Assert.That(views.All(v => v.HouseId == HouseId), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(world);
            }
        }

        [Test]
        public void ADeliveredToy_AppearsInTheYard_OnlyOnceItsParcelsBeatEnds()
        {
            var world = WorldBuilder.Build(state);
            try
            {
                var host = new GameObject("quest-director-host");
                host.transform.SetParent(world.transform);
                var director = host.AddComponent<QuestDirector>();
                director.Init(state, world.transform);

                state.AddPlacedItem(HouseId, ItemCatalog.BallItemName, Owner);
                director.ToyArrivals.Begin(HouseId, ItemCatalog.BallItemName);
                director.RefreshToys();
                Assert.That(world.GetComponentsInChildren<ToyView>(), Is.Empty, "the parcel is still at the door");

                director.TickToyArrivals(DeliveredPackageLifetime.VisibleSeconds);
                Assert.That(world.GetComponentsInChildren<ToyView>().Select(v => v.ItemName),
                    Is.EqualTo(new[] { ItemCatalog.BallItemName }));

                director.RefreshToys();
                Assert.That(world.GetComponentsInChildren<ToyView>().Length, Is.EqualTo(1), "idempotent");
            }
            finally
            {
                Object.DestroyImmediate(world);
            }
        }

        [Test]
        public void ADogSentToPlay_PlaysBesideTheToy_ThenComesBackOut()
        {
            state.AddPlacedItem(1, ItemCatalog.BallItemName, "Zeus");
            var world = WorldBuilder.Build(state);
            try
            {
                DogSpawner.SpawnDogs(state, world.transform);
                var view = world.GetComponentsInChildren<DogView>()
                    .First(v => v.Dog.HouseId == 1 && !v.Dog.IsPuppy && v.Dog.WantsToWander);
                var toys = ToyPlacement.ToysFor(state.GetHouseLot(1), state);

                Assert.That(view.TryBeginToyVisit(state, toys, new System.Random(1)), Is.True);
                Assert.That(view.IsOnToyVisit, Is.True);
                Assert.That(view.Dog.WantsToWander, Is.False, "the visit, not wander, moves the dog");

                for (var i = 0; i < MaxSteps && !view.IsPlayingWithToy; i++)
                {
                    view.TickToyVisit(Step);
                    view.TickAnimation(Step, false);
                }

                Assert.That(view.IsPlayingWithToy, Is.True);
                view.TickAnimation(Step, false);
                Assert.That(view.CurrentAnimationClipName, Is.EqualTo(DogClips.Name(DogClip.PlayBow)));

                for (var i = 0; i < MaxSteps && view.IsOnToyVisit; i++)
                {
                    view.TickToyVisit(Step);
                    view.TickAnimation(Step, false);
                }

                Assert.That(view.IsOnToyVisit, Is.False);
                Assert.That(view.Dog.IsOnBackYardTrip, Is.False, "handed back to the street");
            }
            finally
            {
                Object.DestroyImmediate(world);
            }
        }

        [Test]
        public void TheScheduler_SendsAToyDogToPlay_OnItsOwn()
        {
            state.AddPlacedItem(1, ItemCatalog.ChewBoneItemName, "Zeus");
            var world = WorldBuilder.Build(state);
            try
            {
                DogSpawner.SpawnDogs(state, world.transform);
                var host = new GameObject("quest-director-host");
                host.transform.SetParent(world.transform);
                var director = host.AddComponent<QuestDirector>();
                director.Init(state, world.transform);

                var views = world.GetComponentsInChildren<DogView>();
                var sent = false;
                for (var tick = 0; tick < SchedulerTicks && !sent; tick++)
                {
                    director.TickRestApproaches();
                    Assert.That(views.Where(v => v.IsOnToyVisit).All(v => v.Dog.HouseId == 1), Is.True,
                        "only a dog of the house with the toy plays");
                    sent = views.Any(v => v.IsOnToyVisit);
                }

                Assert.That(sent, Is.True, "a dog with a toy goes to play on its own");
            }
            finally
            {
                Object.DestroyImmediate(world);
            }
        }
    }
}
