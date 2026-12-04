using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.Quests;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #436: a live move-in must be reflected on screen the instant Core reports
    /// it. <see cref="QuestDirector"/> subscribes to
    /// <see cref="QuestManager.MoveInOccurred"/> and (a) spawns a
    /// <see cref="DogView"/> for each new resident via the shared
    /// <see cref="DogSpawner.SpawnDog"/> — bound to the filled house, tappable
    /// and wandering — without touching or duplicating any existing DogView, and
    /// (b) swaps the filled house's framing (#609) for its finished model in
    /// place, on the same <see cref="HouseView"/>, through
    /// <see cref="HouseUpgradeDirector.RefreshHouseModel"/> — no world rebuild —
    /// painted in the house's colour scheme (#1111).
    /// </summary>
    public class MoveInReflectionTests
    {
        // The move-in pity counter (MoveInNumbers) rises by its per-quest
        // increment on every completion without a move-in, so it reaches 100%
        // by this many completions — a vacant house is then guaranteed filled.
        // #625 made the increment population-scaled; the LATE increment is its
        // minimum across all populations, so basing the bound on it is the safe
        // worst case (a smaller neighborhood fills even sooner). The loop is
        // deterministic in that it always terminates with a move-in; only WHICH
        // completion triggers it (and the household drawn) is random.
        private static readonly int MaxCompletionsToGuaranteeMoveIn =
            (int)System.Math.Ceiling(1.0 / MoveInNumbers.MoveInChanceIncrementPerQuest) + 1;

        private const int StartingDogCount = 8;

        private GameState state;
        private GameObject worldRoot;
        private int vacantHouseId;
        private QuestDirector questDirector;
        private HouseUpgradeDirector upgradeDirector;

        [SetUp]
        public void SetUp()
        {
            WorldBuilder.ForcePrimitiveFallback = false;

            // A game with exactly one vacant house — a freshly built (never
            // occupied) zone lot — so a completed quest's move-in roll has
            // somewhere to land, unlike the always-occupied starting houses.
            state = GameState.CreateNew();
            state.Wallet.Deposit(100_000);
            state.SetTargetMap(FrontierEditModeWorld.LoadTargetMap());
            Assert.That(state.TryUnlockTile(FrontierEditModeWorld.FirstTile), Is.True);
            vacantHouseId = state.LotsForUnlockedTile(FrontierEditModeWorld.FirstTile)[0].HouseId;
            Assert.That(state.TryBuildHouse(vacantHouseId), Is.True);
            Assert.That(state.Houses.Single(h => h.Id == vacantHouseId).IsVacant, Is.True,
                "the freshly built zone house starts vacant");

            worldRoot = WorldBuilder.Build(state);
            DogSpawner.SpawnDogs(state, worldRoot.transform);

            // Mirror WorldBootstrap's wiring order (#436): the upgrade
            // re-renderer exists first so the QuestDirector can reuse it to drop
            // the vacancy tint on a move-in.
            upgradeDirector = new GameObject("upgrade-director").AddComponent<HouseUpgradeDirector>();
            upgradeDirector.transform.SetParent(worldRoot.transform);
            upgradeDirector.Init(state, worldRoot.transform, _ => { });

            questDirector = new GameObject("quest-director").AddComponent<QuestDirector>();
            questDirector.transform.SetParent(worldRoot.transform);
            questDirector.Init(state, worldRoot.transform, upgradeDirector);
        }

        [TearDown]
        public void Cleanup()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            foreach (var presenter in Object.FindObjectsByType<ConversationPresenter>(FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(presenter.gameObject);
            }

            if (worldRoot != null)
            {
                Object.DestroyImmediate(worldRoot);
            }
        }

        /// <summary>Completes quests through the live QuestManager — firing
        /// MoveInOccurred into the wired QuestDirector — until the one vacant
        /// house fills. Returns the newly moved-in household.</summary>
        private IReadOnlyList<Dog> TriggerMoveIn()
        {
            var dog = state.Dogs.First(d => d.HouseId != vacantHouseId && !d.HasActiveQuest);
            for (var i = 0; i < MaxCompletionsToGuaranteeMoveIn; i++)
            {
                var before = state.Dogs.Count;
                var quest = state.Quests.GiveQuestTo(dog, QuestType.PestControl, new System.Random(i));
                Assert.That(state.Quests.Accept(quest), Is.True);
                Assert.That(state.Quests.SprayHouse(quest.TargetHouseId.Value), Is.True);
                if (state.Dogs.Count > before)
                {
                    return state.Dogs.Skip(before).ToList();
                }
            }

            Assert.Fail("no move-in occurred within the guaranteed completion bound");
            return null;
        }

        private HouseView HouseViewFor(int houseId)
        {
            return Object.FindObjectsByType<HouseView>(FindObjectsSortMode.None)
                .SingleOrDefault(h => h.HouseId == houseId);
        }

        [Test]
        public void OnMoveIn_SpawnsATappableDogViewForEachNewResident_BoundToTheFilledHouse_NoDuplicates()
        {
            var viewsBefore = Object.FindObjectsByType<DogView>(FindObjectsSortMode.None);
            Assert.That(viewsBefore.Length, Is.EqualTo(StartingDogCount),
                "the starting dogs are shown before any move-in");
            var namesBefore = viewsBefore.Select(v => v.Dog.Name).ToList();

            var household = TriggerMoveIn();
            Assert.That(household, Is.Not.Empty);

            var viewsAfter = Object.FindObjectsByType<DogView>(FindObjectsSortMode.None);
            Assert.That(viewsAfter.Length, Is.EqualTo(viewsBefore.Length + household.Count),
                "exactly one new DogView per moved-in dog — existing views untouched, none duplicated");
            Assert.That(viewsAfter.Select(v => v.Dog.Name).Distinct().Count(), Is.EqualTo(viewsAfter.Length),
                "no dog is shown by two DogViews");

            foreach (var name in namesBefore)
            {
                Assert.That(viewsAfter.Any(v => v.Dog.Name == name), Is.True,
                    $"{name}'s pre-existing DogView must survive the move-in");
            }

            foreach (var dog in household)
            {
                var view = viewsAfter.SingleOrDefault(v => v.Dog.Name == dog.Name);
                Assert.That(view, Is.Not.Null, $"{dog.Name} moved in but got no DogView");
                Assert.That(view.Dog.HouseId, Is.EqualTo(vacantHouseId),
                    "the new dog's view is bound to the filled house");
                Assert.That(view.GetComponentsInChildren<Collider>(), Is.Not.Empty,
                    "the new dog is tappable (has a tap collider), like every spawned dog");
            }
        }

        [Test]
        public void SpawnDog_ProducesTheSameWiringAsTheBulkSpawnDogsLoop()
        {
            // Refactor guard (#436): the extracted single-dog entry point must
            // place and wire a dog identically to the bulk build-time loop, so
            // the live move-in path and build path never diverge.
            var bulkState = GameState.CreateNew();
            var bulkRoot = WorldBuilder.Build(bulkState);
            DogSpawner.SpawnDogs(bulkState, bulkRoot.transform);
            var bulkDog = bulkState.Dogs[0]; // first dog => index 0 at its house
            var bulkView = bulkRoot.GetComponentsInChildren<DogView>().Single(v => v.Dog.Name == bulkDog.Name);
            var bulkPosition = bulkView.transform.position;
            var bulkHasCollider = bulkView.GetComponentsInChildren<Collider>().Any();

            var singleState = GameState.CreateNew();
            var singleRoot = WorldBuilder.Build(singleState);
            var singleDog = singleState.Dogs[0];

            try
            {
                DogSpawner.SpawnDog(singleState, singleRoot.transform, singleDog, 0);
                var singleView = singleRoot.GetComponentsInChildren<DogView>()
                    .Single(v => v.Dog.Name == singleDog.Name);

                Assert.That(singleView.transform.position, Is.EqualTo(bulkPosition),
                    "SpawnDog anchors/staggers the dog to the same spot as the bulk loop");
                Assert.That(singleView.transform.parent, Is.EqualTo(singleRoot.transform),
                    "SpawnDog parents the dog under the world root, like the bulk loop");
                Assert.That(singleView.Dog.HouseId, Is.EqualTo(singleDog.HouseId),
                    "SpawnDog binds the dog to its own house");
                Assert.That(singleView.GetComponentsInChildren<Collider>().Any(), Is.EqualTo(bulkHasCollider),
                    "SpawnDog gives the dog the same tap-collider wiring as the bulk loop");
            }
            finally
            {
                Object.DestroyImmediate(bulkRoot);
                Object.DestroyImmediate(singleRoot);
            }
        }

        [Test]
        public void OnMoveIn_SwapsTheSameHouseViewFromFraming_ToItsFinishedModel_WithoutAWorldRebuild()
        {
            // #609: a vacant house shows its framing; the moment a household moves
            // in, that same HouseView swaps its model to the finished house in
            // place. No other house, walkway or fence is rebuilt.
            var part = HouseBases.Get(state.Houses.Single(h => h.Id == vacantHouseId).BaseId);
            var view = HouseViewFor(vacantHouseId);
            Assert.That(view, Is.Not.Null);
            Assert.That(MeshNamesOf(view.transform.Find(WorldBuilder.HouseModelChildName)),
                Is.EquivalentTo(MeshNamesOf(Resources.Load<GameObject>(part.FramingModelName).transform)),
                "sanity: the vacant house shows its framing");
            var otherViews = Object.FindObjectsByType<HouseView>(FindObjectsSortMode.None)
                .Where(v => v.HouseId != vacantHouseId).ToList();
            var otherIds = otherViews.Select(v => v.HouseId).ToList();
            var otherModels = otherViews.Select(v => v.transform.Find(WorldBuilder.HouseModelChildName)).ToList();
            var walkway = worldRoot.transform.Find(WorldBuilder.WalkwayNamePrefix + vacantHouseId);
            Assert.That(walkway, Is.Not.Null, "sanity: the vacant house has a walkway");
            var fences = worldRoot.transform.Cast<Transform>()
                .Where(t => t.name.StartsWith(WorldBuilder.FenceNamePrefix)).ToList();

            TriggerMoveIn();

            Assert.That(view != null, Is.True, "the filled house keeps the same HouseView");
            Assert.That(HouseViewFor(vacantHouseId), Is.SameAs(view), "no second HouseView appears");
            var models = view.transform.Cast<Transform>()
                .Where(t => t.name == WorldBuilder.HouseModelChildName).ToList();
            Assert.That(models.Count, Is.EqualTo(1), "the view holds exactly one model after the swap");
            Assert.That(MeshNamesOf(models[0]),
                Is.EquivalentTo(MeshNamesOf(Resources.Load<GameObject>(part.FinishedModelName).transform)),
                "the filled house now shows its finished model");

            var colliders = view.GetComponents<BoxCollider>();
            Assert.That(colliders.Length, Is.EqualTo(1), "one tap collider, refitted to the finished model");
            var bounds = models[0].GetComponentsInChildren<Renderer>()
                .Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            Assert.That(Vector3.Distance(colliders[0].size, bounds.size), Is.LessThan(ColliderTolerance),
                "the tap collider fits the finished model");

            for (var i = 0; i < otherViews.Count; i++)
            {
                Assert.That(otherViews[i] != null, Is.True, $"house {otherIds[i]}'s view is not rebuilt");
                Assert.That(otherViews[i].transform.Find(WorldBuilder.HouseModelChildName), Is.SameAs(otherModels[i]),
                    $"house {otherIds[i]}'s model is not rebuilt");
            }

            Assert.That(walkway != null, Is.True, "the filled house's walkway is not rebuilt");
            Assert.That(fences.All(f => f != null), Is.True, "no fence is rebuilt");
        }

        private const float ColliderTolerance = 0.01f;

        private static List<string> MeshNamesOf(Transform model)
        {
            Assert.That(model, Is.Not.Null, "a model is drawn");
            return model.GetComponentsInChildren<MeshFilter>(true)
                .Where(f => f.sharedMesh != null).Select(f => f.sharedMesh.name).ToList();
        }

        [Test]
        public void OnMoveIn_TheRebuiltHouseKeepsItsColourScheme()
        {
            // #299 kept a rolled variant's palette tint across the move-in
            // rebuild. Since #1111 a house is painted in its stored colour
            // scheme instead, and the rebuild must keep that scheme.
            var schemeId = state.Houses.Single(h => h.Id == vacantHouseId).SchemeId;
            var scheme = HouseSchemePainter.Schemes.Get(schemeId);

            TriggerMoveIn();

            var model = HouseViewFor(vacantHouseId).transform.Find(WorldBuilder.HouseModelChildName);
            Assert.That(model, Is.Not.Null);
            var painted = 0;
            foreach (var slot in ColoursOf(model))
            {
                if (!scheme.TryGetMaterialHex(slot.Material, out var hex))
                {
                    continue;
                }

                var expected = CoreColors.FromHex(hex);
                Assert.That(ColorApproximately(slot.Colour, expected), Is.True,
                    $"{slot.Material} keeps its scheme colour after move-in");
                painted++;
            }

            Assert.That(painted, Is.GreaterThan(0), "the filled house carries scheme-painted materials");
        }

        /// <summary>Every colour property of every material slot under the
        /// model — the painter sets all of them (#1111).</summary>
        private static IEnumerable<(string Material, Color Colour)> ColoursOf(Transform model)
        {
            foreach (var material in model.GetComponentsInChildren<Renderer>()
                         .SelectMany(r => r.sharedMaterials).Where(m => m != null))
            {
                foreach (var property in HouseSchemePainter.ColourProperties.Where(p => material.HasProperty(p)))
                {
                    yield return (material.name, material.GetColor(property));
                }
            }
        }

        private static bool ColorApproximately(Color a, Color b)
        {
            const float Tolerance = 0.01f;
            return Mathf.Abs(a.r - b.r) < Tolerance
                && Mathf.Abs(a.g - b.g) < Tolerance
                && Mathf.Abs(a.b - b.b) < Tolerance;
        }
    }
}
