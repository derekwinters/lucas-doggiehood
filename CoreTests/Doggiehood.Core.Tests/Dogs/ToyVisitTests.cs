using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Economy;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Dogs
{
    /// <summary>
    /// #929: a dog whose house owns a delivered toy goes, on its own and on the
    /// shared autonomous roll, through its back yard to a spot beside one of
    /// its house's toys, plays there for a named time and comes home
    /// (docs/specs/dogs/behavior.md#playing-with-toys).
    /// </summary>
    public class ToyVisitTests
    {
        private const float Step = 1f / 30f;
        private const float Speed = 2f;
        private const int MaxSteps = 200000;
        private const float Tolerance = 0.01f;
        private static readonly string[] AllToys =
            { ItemCatalog.ToyItemName, ItemCatalog.BallItemName, ItemCatalog.ChewBoneItemName };

        /// <summary>A Random whose NextDouble and Next return scripted values.</summary>
        private sealed class ScriptedRandom : Random
        {
            private readonly Queue<double> values;

            public ScriptedRandom(params double[] doubles)
            {
                values = new Queue<double>(doubles);
            }

            public override double NextDouble() => values.Dequeue();

            public override int Next(int maxValue) => (int)(values.Dequeue() * maxValue);
        }

        private static GridPoint SidewalkAttach(GameState state, int houseId)
        {
            Assert.That(state.WalkNetwork.TryGetFrontWalkway(houseId, out var walkway), Is.True);
            return walkway.B;
        }

        private static Dog AdultAt(GameState state, int houseId) =>
            state.Dogs.First(d => d.HouseId == houseId && !d.IsPuppy && d.State == DogState.IdleWander);

        private static void GiveToy(GameState state, int houseId, string item) =>
            state.AddPlacedItem(houseId, item, state.Dogs.First(d => d.HouseId == houseId).Name);

        private static IReadOnlyList<DeliveredToy> ToysOf(GameState state, int houseId) =>
            ToyPlacement.ToysFor(state.GetHouseLot(houseId), state);

        private static float Distance(GridPoint a, GridPoint b) =>
            (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

        // -------------------------------------------------------------
        // Who plays.
        // -------------------------------------------------------------

        [Test]
        public void OnlyADogWhoseOwnHouseOwnsAToy_Plays()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            Assert.That(PlayBehavior.CanPlay(dog, state), Is.False, "no toy, no play");

            GiveToy(state, 2, ItemCatalog.BallItemName);
            Assert.That(PlayBehavior.CanPlay(dog, state), Is.False, "a neighbour's toy is not this dog's");
            Assert.That(ToyVisit.TryPlan(state, dog, SidewalkAttach(state, 1), ToysOf(state, 2), new Random(1), out _),
                Is.False, "never another house's toy");

            GiveToy(state, 1, ItemCatalog.BallItemName);
            Assert.That(PlayBehavior.CanPlay(dog, state), Is.True);
        }

        [Test]
        public void PuppiesPlayToo()
        {
            var state = GameState.CreateNew();
            var puppy = state.Dogs.First(d => d.IsPuppy);
            GiveToy(state, puppy.HouseId, ItemCatalog.ToyItemName);

            Assert.That(PlayBehavior.CanPlay(puppy, state), Is.True);
            Assert.That(ToyVisit.TryPlan(state, puppy, SidewalkAttach(state, puppy.HouseId),
                ToysOf(state, puppy.HouseId), new Random(1), out _), Is.True);
        }

        [Test]
        public void ADogWithAQuest_DeliveringOrAway_NeverLeavesToPlay()
        {
            var state = GameState.CreateNew();
            GiveToy(state, 1, ItemCatalog.BallItemName);
            GiveToy(state, 2, ItemCatalog.BallItemName);
            GiveToy(state, 4, ItemCatalog.BallItemName);

            var questDog = AdultAt(state, 1);
            questDog.GiveQuest();
            Assert.That(PlayBehavior.CanPlay(questDog, state), Is.False, "has a quest");
            Assert.That(AutonomousActivities.Choose(questDog, state, new ScriptedRandom(0.0, 0.0)),
                Is.EqualTo(AutonomousActivity.None));

            var walking = AdultAt(state, 2);
            walking.BeginDelivery();
            Assert.That(PlayBehavior.CanPlay(walking, state), Is.False, "walking home for a delivery");

            var away = AdultAt(state, 4);
            away.BeginBackYardTrip();
            Assert.That(PlayBehavior.CanPlay(away, state), Is.False, "already in its back yard");
            away.PlaceOnStreet();
            Assert.That(away.TryRest(comfortDecorationSelected: true), Is.True);
            Assert.That(PlayBehavior.CanPlay(away, state), Is.False, "resting");
        }

        [Test]
        public void AToyStillWaitingOutItsParcelsBeat_IsNotPlayedWith()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            GiveToy(state, 1, ItemCatalog.BallItemName);
            var arrivals = new ToyArrivals();
            arrivals.Begin(1, ItemCatalog.BallItemName);

            Assert.That(PlayBehavior.CanPlay(dog, state, arrivals), Is.False);
            arrivals.Advance(DeliveredPackageLifetime.VisibleSeconds);
            Assert.That(PlayBehavior.CanPlay(dog, state, arrivals), Is.True);
        }

        // -------------------------------------------------------------
        // One scheduler for resting, swimming and playing.
        // -------------------------------------------------------------

        [Test]
        public void TheScheduler_SendsAToyDogToPlay_OnTheSharedRoll()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            GiveToy(state, 1, ItemCatalog.ChewBoneItemName);

            Assert.That(AutonomousActivities.Choose(dog, state, new ScriptedRandom(RestBehavior.RestChancePerTick)),
                Is.EqualTo(AutonomousActivity.None), "a failed roll sends it nowhere");
            Assert.That(AutonomousActivities.Choose(dog, state, new ScriptedRandom(0.0)),
                Is.EqualTo(AutonomousActivity.Play));
        }

        [Test]
        public void ADogThatCouldDoAllThree_PicksOneAtEvenOdds()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            state.AddPlacedItem(1, ItemCatalog.PoolItemName, dog.Name);
            state.AddDecoration(new Decoration("bed", 1, YardPlacement.PositionFor(1, 0)));
            GiveToy(state, 1, ItemCatalog.BallItemName);

            Assert.That(AutonomousActivities.Choose(dog, state, new ScriptedRandom(0.0, 0.0)),
                Is.EqualTo(AutonomousActivity.Rest));
            Assert.That(AutonomousActivities.Choose(dog, state, new ScriptedRandom(0.0, 0.5)),
                Is.EqualTo(AutonomousActivity.Swim));
            Assert.That(AutonomousActivities.Choose(dog, state, new ScriptedRandom(0.0, 0.99)),
                Is.EqualTo(AutonomousActivity.Play));
        }

        // -------------------------------------------------------------
        // The visit.
        // -------------------------------------------------------------

        private static List<string> RunVisit(ToyVisit visit, Action<ToyVisit> eachFrame = null)
        {
            var stages = new List<string>();
            void Note()
            {
                var stage = visit.IsPlaying ? "Playing" : "Trip." + visit.Trip.Phase;
                if (stages.Count == 0 || stages[stages.Count - 1] != stage)
                {
                    stages.Add(stage);
                }

                eachFrame?.Invoke(visit);
            }

            Note();
            for (var i = 0; i < MaxSteps && !visit.IsFinished; i++)
            {
                visit.Advance(Step, Speed);
                Note();
            }

            return stages;
        }

        [Test]
        public void AVisit_GoesIntoTheYard_PlaysBesideTheToy_ThenComesBackOut()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            GiveToy(state, 1, ItemCatalog.BallItemName);

            Assert.That(ToyVisit.TryPlan(state, dog, SidewalkAttach(state, 1), ToysOf(state, 1), new Random(1),
                out var visit), Is.True);
            var played = 0f;
            var stages = RunVisit(visit, v =>
            {
                if (!v.IsPlaying)
                {
                    return;
                }

                played += Step;
                Assert.That(Distance(v.Position, v.Toy.Position),
                    Is.EqualTo(ToyVisit.StandDistance(dog.Breed, dog.IsPuppy)).Within(Tolerance), "beside the toy");
                Assert.That(v.Heading.HasValue, Is.True);
                var toward = new GridPoint(v.Toy.Position.X - v.Position.X, v.Toy.Position.Z - v.Position.Z);
                Assert.That(v.Heading.Value.X * toward.Z - v.Heading.Value.Z * toward.X, Is.EqualTo(0f).Within(Tolerance));
                Assert.That(v.Heading.Value.X * toward.X + v.Heading.Value.Z * toward.Z, Is.GreaterThan(0f), "facing it");
            });

            Assert.That(stages, Is.EqualTo(new[]
            {
                "Trip.WalkingToFrontDoor",
                "Trip.FadingOutAtFrontDoor",
                "Trip.InsideHouse",
                "Trip.FadingInAtBackDoor",
                "Trip.WalkingToYardTarget",
                "Playing",
                "Trip.WalkingToBackDoor",
                "Trip.FadingOutAtBackDoor",
                "Trip.InsideHouseReturning",
                "Trip.FadingInAtFrontDoor",
                "Trip.Finished",
            }));
            Assert.That(played, Is.EqualTo(ToyVisit.PlaySeconds).Within(Step * 2f));
        }

        [Test]
        public void EveryDog_CanReachAPlaySpot_BesideEveryToy_InItsOwnBackYard()
        {
            var state = GameState.CreateNew();
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                foreach (var toy in AllToys)
                {
                    GiveToy(state, lot.HouseId, toy);
                }

                state.AddPlacedItem(lot.HouseId, ItemCatalog.PoolItemName, AdultAt(state, lot.HouseId).Name);
            }

            foreach (var dog in state.Dogs.Where(d => d.State == DogState.IdleWander))
            {
                var site = HouseSite.For(state.GetHouseLot(dog.HouseId), state);
                foreach (var toy in ToysOf(state, dog.HouseId))
                {
                    Assert.That(ToyVisit.TryPlan(state, dog, SidewalkAttach(state, dog.HouseId), new[] { toy },
                        new Random(1), out var visit), Is.True, dog.Name + " at its " + toy.ItemName);
                    Assert.That(visit.Trip.HasYardPath, Is.True);
                    var spot = visit.PlaySpot;
                    Assert.That(spot.X, Is.InRange(site.BackYard.MinX, site.BackYard.MaxX), dog.Name);
                    Assert.That(spot.Z, Is.InRange(site.BackYard.MinZ, site.BackYard.MaxZ), dog.Name);
                }
            }
        }

        [Test]
        public void TheToyPlayedWith_IsPickedAtRandomFromTheHousesShowingToys()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            foreach (var toy in AllToys)
            {
                GiveToy(state, 1, toy);
            }

            var toys = ToysOf(state, 1);
            var picked = new HashSet<string>();
            foreach (var roll in new[] { 0.0, 0.5, 0.99 })
            {
                Assert.That(ToyVisit.TryPlan(state, dog, SidewalkAttach(state, 1), toys, new ScriptedRandom(roll),
                    out var visit), Is.True);
                picked.Add(visit.Toy.ItemName);
            }

            Assert.That(picked, Is.EquivalentTo(AllToys));
        }

        [Test]
        public void ThePlayClips_ArePlayBowThenTailWag_OrSittingBesideTheChewBone()
        {
            Assert.That(DogClips.ForToyPlay(ItemCatalog.BallItemName, DogClip.Walk, false), Is.EqualTo(DogClip.PlayBow));
            Assert.That(DogClips.ForToyPlay(ItemCatalog.BallItemName, DogClip.PlayBow, false), Is.EqualTo(DogClip.PlayBow));
            Assert.That(DogClips.ForToyPlay(ItemCatalog.ToyItemName, DogClip.PlayBow, true), Is.EqualTo(DogClip.TailWag));
            Assert.That(DogClips.ForToyPlay(ItemCatalog.ToyItemName, DogClip.TailWag, true), Is.EqualTo(DogClip.TailWag));
            Assert.That(DogClips.ForToyPlay(ItemCatalog.ChewBoneItemName, DogClip.Walk, false), Is.EqualTo(DogClip.SitDown));
            Assert.That(DogClips.ForToyPlay(ItemCatalog.ChewBoneItemName, DogClip.SitDown, true), Is.EqualTo(DogClip.SitIdle));
        }

        [Test]
        public void TheStandDistance_KeepsTheNoseJustShortOfTheToy()
        {
            Assert.That(ToyVisit.StandDistance(Breed.GoldenRetriever, false),
                Is.EqualTo(DogSwimBodies.NoseReach(Breed.GoldenRetriever) + ToyVisit.NoseGap).Within(0.0001f));
            Assert.That(ToyVisit.StandDistance(Breed.GoldenRetriever, true),
                Is.LessThan(ToyVisit.StandDistance(Breed.GoldenRetriever, false)), "a puppy stands closer");
        }
    }
}
