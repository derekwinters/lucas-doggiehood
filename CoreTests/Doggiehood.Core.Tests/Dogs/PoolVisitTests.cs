using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Economy;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Dogs
{
    /// <summary>
    /// #921: a dog with a delivered pool, on its own, goes into its back yard
    /// (#937), swims in its own pool, shakes dry and comes back out — sharing
    /// the autonomous scheduler with resting on a comfort item. Who swims, the
    /// whole sequence, and that none of it is saved.
    /// </summary>
    public class PoolVisitTests
    {
        private const float Step = 1f / 30f;
        private const float Speed = 2f;
        private const int MaxSteps = 200000;
        private const float Tolerance = 0.001f;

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

        // #929: a delivered pool is saved with the dog that asked for it.
        private static void GivePool(GameState state, int houseId) =>
            state.AddPlacedItem(houseId, ItemCatalog.PoolItemName,
                state.Dogs.First(d => d.HouseId == houseId && !d.IsPuppy).Name);

        private static void GiveComfortItem(GameState state, int houseId) =>
            state.AddDecoration(new Decoration("bed", houseId, YardPlacement.PositionFor(houseId, 0)));

        private static float Distance(GridPoint a, GridPoint b)
        {
            var dx = a.X - b.X;
            var dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        // -------------------------------------------------------------
        // Who swims.
        // -------------------------------------------------------------

        [Test]
        public void OnlyADogWhoseOwnHouseHasAPool_Swims()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            Assert.That(SwimBehavior.CanSwim(dog, state), Is.False, "no pool, no swim");

            GivePool(state, 2);
            Assert.That(SwimBehavior.CanSwim(dog, state), Is.False, "a neighbour's pool is not this dog's");
            Assert.That(PoolVisit.TryPlan(state, dog, SidewalkAttach(state, 1), out _), Is.False);

            GivePool(state, 1);
            Assert.That(SwimBehavior.CanSwim(dog, state), Is.True);
        }

        [Test]
        public void PuppiesNeverSwim()
        {
            var state = GameState.CreateNew();
            var puppy = state.Dogs.First(d => d.IsPuppy);
            GivePool(state, puppy.HouseId);

            Assert.That(SwimBehavior.CanSwim(puppy, state), Is.False);
            Assert.That(PoolVisit.TryPlan(state, puppy, SidewalkAttach(state, puppy.HouseId), out _), Is.False);
        }

        [Test]
        public void ADogOnAQuestWalkHome_OrWaitingForADelivery_NeverLeavesToSwim()
        {
            var state = GameState.CreateNew();
            var walking = AdultAt(state, 1);
            var waiting = AdultAt(state, 2);
            GivePool(state, 1);
            GivePool(state, 2);

            walking.BeginDelivery();
            Assert.That(SwimBehavior.CanSwim(walking, state), Is.False, "walking home for a delivery");

            Assert.That(waiting.TrySit(buyQuestAccepted: true, isAtHome: true), Is.True);
            Assert.That(SwimBehavior.CanSwim(waiting, state), Is.False, "sitting, waiting for the truck");

            for (var i = 0; i < 100; i++)
            {
                Assert.That(AutonomousActivities.Choose(walking, state, new ScriptedRandom(0.0, 0.0)),
                    Is.EqualTo(AutonomousActivity.None));
                Assert.That(AutonomousActivities.Choose(waiting, state, new ScriptedRandom(0.0, 0.0)),
                    Is.EqualTo(AutonomousActivity.None));
            }
        }

        [Test]
        public void ADogAlreadyAwayInItsBackYard_OrResting_DoesNotSetOffToSwim()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            GivePool(state, 1);

            dog.BeginBackYardTrip();
            Assert.That(SwimBehavior.CanSwim(dog, state), Is.False);
            dog.PlaceOnStreet();

            Assert.That(dog.TryRest(comfortDecorationSelected: true), Is.True);
            Assert.That(SwimBehavior.CanSwim(dog, state), Is.False);
        }

        // -------------------------------------------------------------
        // One scheduler for swimming and resting.
        // -------------------------------------------------------------

        [Test]
        public void TheScheduler_SendsAPoolDogSwimming_OnTheSameRollAsResting()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            GivePool(state, 1);

            Assert.That(AutonomousActivities.Choose(dog, state, new ScriptedRandom(RestBehavior.RestChancePerTick)),
                Is.EqualTo(AutonomousActivity.None), "a failed roll sends it nowhere");
            Assert.That(AutonomousActivities.Choose(dog, state, new ScriptedRandom(0.0)),
                Is.EqualTo(AutonomousActivity.Swim));
        }

        [Test]
        public void TheScheduler_SendsAComfortDogToRest_AsBefore()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            GiveComfortItem(state, 1);

            Assert.That(AutonomousActivities.Choose(dog, state, new ScriptedRandom(0.0)),
                Is.EqualTo(AutonomousActivity.Rest));
        }

        [Test]
        public void ADogWithBoth_DoesOneOrTheOther_OnOneRoll()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            GivePool(state, 1);
            GiveComfortItem(state, 1);

            Assert.That(AutonomousActivities.Choose(dog, state, new ScriptedRandom(0.0, 0.0)),
                Is.EqualTo(AutonomousActivity.Rest));
            Assert.That(AutonomousActivities.Choose(dog, state, new ScriptedRandom(0.0, 0.99)),
                Is.EqualTo(AutonomousActivity.Swim));
        }

        [Test]
        public void APuppyWithAPoolAndAComfortItem_OnlyEverRests()
        {
            var state = GameState.CreateNew();
            var puppy = state.Dogs.First(d => d.IsPuppy);
            GivePool(state, puppy.HouseId);
            GiveComfortItem(state, puppy.HouseId);

            Assert.That(AutonomousActivities.Choose(puppy, state, new ScriptedRandom(0.0, 0.99)),
                Is.EqualTo(AutonomousActivity.Rest));
        }

        [Test]
        public void ADogWithNeither_IsNeverSent()
        {
            var state = GameState.CreateNew();
            Assert.That(AutonomousActivities.Choose(AdultAt(state, 1), state, new ScriptedRandom(0.0, 0.0)),
                Is.EqualTo(AutonomousActivity.None));
        }

        // -------------------------------------------------------------
        // The visit.
        // -------------------------------------------------------------

        private static List<string> RunVisit(PoolVisit visit, Action<PoolVisit> eachFrame = null)
        {
            var stages = new List<string>();
            void Note()
            {
                var stage = visit.SwimPhase.HasValue ? "Swim." + visit.SwimPhase.Value : "Trip." + visit.Trip.Phase;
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
        public void AVisit_GoesIntoTheYard_Swims_HopsOut_Shakes_ThenComesBackOut()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            GivePool(state, 1);

            Assert.That(PoolVisit.TryPlan(state, dog, SidewalkAttach(state, 1), out var visit), Is.True);
            var stages = RunVisit(visit);

            Assert.That(stages, Is.EqualTo(new[]
            {
                "Trip.WalkingToFrontDoor",
                "Trip.FadingOutAtFrontDoor",
                "Trip.InsideHouse",
                "Trip.FadingInAtBackDoor",
                "Trip.WalkingToYardTarget",
                "Swim.HoppingIn",
                "Swim.Swimming",
                "Swim.HoppingOut",
                "Swim.Shaking",
                "Trip.WalkingToBackDoor",
                "Trip.FadingOutAtBackDoor",
                "Trip.InsideHouseReturning",
                "Trip.FadingInAtFrontDoor",
                "Trip.Finished",
            }));
            Assert.That(visit.IsFinished, Is.True);
        }

        [Test]
        public void ADogIsWetOnlyFromLeavingItsPoolUntilItsShakeEnds_AndShakesBeforeAnythingElse()
        {
            // Invariant (#921): a dog is never wet unless it just left its pool,
            // and a dog that leaves its pool always shakes before it does
            // anything else.
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            GivePool(state, 1);
            Assert.That(PoolVisit.TryPlan(state, dog, SidewalkAttach(state, 1), out var visit), Is.True);

            var stages = RunVisit(visit, v =>
            {
                var leftTheWater = v.SwimPhase == PoolSwimPhase.HoppingOut || v.SwimPhase == PoolSwimPhase.Shaking;
                Assert.That(v.IsWet, Is.EqualTo(leftTheWater));
            });

            var hopOut = stages.IndexOf("Swim.HoppingOut");
            Assert.That(stages[hopOut + 1], Is.EqualTo("Swim.Shaking"), "out of the water, the shake comes next");
            Assert.That(visit.IsWet, Is.False);
        }

        [Test]
        public void EveryAdultDog_SwimsInItsOwnPool_NeverAnotherDogs()
        {
            var state = GameState.CreateNew();
            foreach (var lot in state.Dogs.Select(d => d.HouseId).Distinct())
            {
                GivePool(state, lot);
            }

            foreach (var dog in state.Dogs.Where(d => !d.IsPuppy && d.State == DogState.IdleWander))
            {
                Assert.That(PoolWater.TryFor(state.GetHouseLot(dog.HouseId), state, out var own), Is.True);
                Assert.That(PoolVisit.TryPlan(state, dog, SidewalkAttach(state, dog.HouseId), out var visit),
                    Is.True, dog.Name);
                Assert.That(visit.Water.Centre, Is.EqualTo(own.Centre), $"{dog.Name}: its own pool");

                var swam = false;
                RunVisit(visit, v =>
                {
                    if (v.SwimPhase == PoolSwimPhase.Swimming)
                    {
                        swam = true;
                        Assert.That(own.Water.SignedDistance(v.Position), Is.LessThan(0f),
                            $"{dog.Name}: in its own pool's water");
                        Assert.That(v.Height, Is.Not.Null);
                    }
                });
                Assert.That(swam, Is.True, dog.Name);
                Assert.That(visit.IsFinished, Is.True, dog.Name);
            }
        }

        [Test]
        public void AVisit_WalksToTheRimOverTheYardPath_NeverTeleportingIn()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            GivePool(state, 1);
            Assert.That(PoolVisit.TryPlan(state, dog, SidewalkAttach(state, 1), out var visit), Is.True);

            Assert.That(visit.SwimPhase, Is.Null, "it starts on the sidewalk, not in the water");
            Assert.That(visit.Trip.HasYardPath, Is.True, "a yard path reaches the rim");

            var last = visit.Position;
            RunVisit(visit, v =>
            {
                if (v.Visibility >= 1f && v.Trip.Phase != BackYardTripPhase.FadingInAtBackDoor
                    && v.Trip.Phase != BackYardTripPhase.FadingInAtFrontDoor)
                {
                    Assert.That(Distance(v.Position, last), Is.LessThan(0.5f), "seen, it never jumps");
                }

                last = v.Position;
            });
        }

        [Test]
        public void NothingAboutASwimIsSaved_ALoadNeverStartsADogWetOrInTheWater()
        {
            var state = GameState.CreateNew();
            var dog = AdultAt(state, 1);
            GivePool(state, 1);
            Assert.That(PoolVisit.TryPlan(state, dog, SidewalkAttach(state, 1), out var visit), Is.True);
            dog.BeginBackYardTrip();
            while (visit.SwimPhase != PoolSwimPhase.HoppingOut)
            {
                visit.Advance(Step, Speed);
            }

            Assert.That(visit.IsWet, Is.True);

            var loaded = SaveCodec.Load(SaveCodec.Save(state));
            var reloaded = loaded.Dogs.First(d => d.Name == dog.Name);
            Assert.That(reloaded.IsOnBackYardTrip, Is.False, "back on the sidewalks");
            Assert.That(reloaded.WantsToWander, Is.True);
            Assert.That(SaveCodec.Save(loaded), Is.EqualTo(SaveCodec.Save(GameStateWithPool())),
                "the save holds nothing about the swim");
        }

        private static GameState GameStateWithPool()
        {
            var state = GameState.CreateNew();
            GivePool(state, 1);
            return state;
        }
    }
}
