using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Economy;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Dogs
{
    /// <summary>
    /// #921: a dog's time in its pool, once it has walked to the rim — a hop
    /// over the rim, a slow circle in the water, a hop back out onto the lawn,
    /// and a shake dry — as a Core state the Unity layer only mirrors.
    /// </summary>
    public class PoolSwimTests
    {
        private const float Step = 1f / 60f;
        private const int MaxSteps = 100000;
        private const float Tolerance = 0.001f;

        /// <summary>How many points along the dog's spine, nose to tail tip,
        /// each frame is checked at.</summary>
        private const int SpineSamples = 24;

        /// <summary>The highest a hop may carry the dog's paws above the rim.</summary>
        private const float MaxHopAboveRim = 1f;

        private static readonly GridPoint Centre = new GridPoint(10f, -20f);
        private static readonly PoolWater Pool = PoolWater.Graybox(Centre);

        private static Breed[] AllBreeds => (Breed[])Enum.GetValues(typeof(Breed));

        private static readonly float[] EntryAngles = { 0f, 1f, 2.5f, (float)Math.PI, 4.4f, 5.9f };

        private static float Distance(GridPoint a, GridPoint b)
        {
            var dx = a.X - b.X;
            var dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static List<(PoolSwimPhase Phase, float Seconds)> Run(PoolSwim swim, Action<PoolSwim> eachFrame = null)
        {
            var phases = new List<(PoolSwimPhase, float)> { (swim.Phase, 0f) };
            eachFrame?.Invoke(swim);
            for (var i = 0; i < MaxSteps && !swim.IsDone; i++)
            {
                swim.Advance(Step);
                eachFrame?.Invoke(swim);
                var last = phases[phases.Count - 1];
                if (swim.Phase == last.Item1)
                {
                    phases[phases.Count - 1] = (last.Item1, last.Item2 + Step);
                }
                else
                {
                    phases.Add((swim.Phase, 0f));
                }
            }

            return phases;
        }

        [Test]
        public void TheGrayboxPool_IsTheGrayboxsOwnFigures()
        {
            Assert.That(Pool.Centre, Is.EqualTo(Centre));
            Assert.That(Pool.InteriorRadius, Is.EqualTo(PoolPlacement.PoolInnerDiameter / 2f));
            Assert.That(Pool.OuterRadius, Is.EqualTo(PoolPlacement.PoolFootprintRadius));
            Assert.That(Pool.SurfaceHeight, Is.EqualTo(PoolPlacement.PoolWaterSurfaceHeight));
            Assert.That(Pool.RimHeight, Is.EqualTo(PoolPlacement.PoolHeight));
        }

        [Test]
        public void PoolWater_ForAHouseWithAPool_IsWhereThePoolStands_AndNoneWithout()
        {
            var state = GameState.CreateNew();
            var lot = state.GetHouseLot(state.Dogs[0].HouseId);
            Assert.That(PoolWater.TryFor(lot, state, out _), Is.False, "no pool delivered, no water");

            state.AddPlacedItem(lot.HouseId, ItemCatalog.PoolItemName);
            Assert.That(PoolPlacement.TryPositionFor(lot, state, out var placed), Is.True);
            Assert.That(PoolWater.TryFor(lot, state, out var water), Is.True);
            Assert.That(water.Centre, Is.EqualTo(placed), "the water is where the pool view stands");
        }

        [TestCaseSource(nameof(AllBreeds))]
        public void EveryAdultBreed_FitsTheGrayboxPool(Breed breed)
        {
            Assert.That(PoolSwim.Fits(Pool, breed), Is.True);
            Assert.That(PoolSwim.SwimRadius(Pool, breed), Is.GreaterThanOrEqualTo(0f));
        }

        [Test]
        public void APoolTooSmallForTheDog_IsNoPlaceToSwim()
        {
            var tiny = new PoolWater(Centre, 0.3f, 0.4f, 1f, 1.2f);
            Assert.That(PoolSwim.Fits(tiny, Breed.GoldenRetriever), Is.False);
        }

        [Test]
        public void TheSwim_HopsIn_Swims_HopsOut_AndShakes_ForItsNamedDurations()
        {
            var phases = Run(PoolSwim.Begin(Pool, Breed.Beagle, 0f));

            Assert.That(phases.Select(p => p.Phase), Is.EqualTo(new[]
            {
                PoolSwimPhase.HoppingIn,
                PoolSwimPhase.Swimming,
                PoolSwimPhase.HoppingOut,
                PoolSwimPhase.Shaking,
                PoolSwimPhase.Done,
            }));
            Assert.That(phases[0].Seconds, Is.EqualTo(PoolSwim.HopSeconds).Within(Step * 1.5f));
            Assert.That(phases[1].Seconds, Is.EqualTo(PoolSwim.SwimSeconds).Within(Step * 1.5f));
            Assert.That(phases[2].Seconds, Is.EqualTo(PoolSwim.HopSeconds).Within(Step * 1.5f));
            Assert.That(phases[3].Seconds, Is.EqualTo(PoolSwim.ShakeSeconds).Within(Step * 1.5f));
            Assert.That(PoolSwim.SwimSeconds, Is.EqualTo(10f), "Derek's plan: a swim lasts about 10 seconds");
        }

        [Test]
        public void TheSwim_StartsAndEndsOnTheLawn_AtTheRimSpot()
        {
            var swim = PoolSwim.Begin(Pool, Breed.Labrador, 2f);
            var rim = PoolSwim.RimSpot(Pool, Breed.Labrador, 2f);
            Assert.That(Distance(swim.Position, rim), Is.LessThan(Tolerance));
            Assert.That(swim.Height, Is.EqualTo(0f));

            Run(swim);

            Assert.That(Distance(swim.Position, rim), Is.LessThan(Tolerance), "out where it got in");
            Assert.That(swim.Height, Is.EqualTo(0f), "back on the lawn");
        }

        [Test]
        public void TheRimSpot_IsOnTheLawn_ClearOfThePoolForTheWholeDog()
        {
            foreach (var breed in AllBreeds)
            {
                var rim = PoolSwim.RimSpot(Pool, breed, 1f);
                var reach = Math.Max(DogSwimBodies.NoseReach(breed), DogSwimBodies.TailReach(breed));
                Assert.That(Distance(rim, Centre), Is.GreaterThanOrEqualTo(Pool.OuterRadius + reach),
                    $"{breed}: standing at the rim spot, facing either way, it touches no wall");
                Assert.That(Distance(rim, Centre), Is.GreaterThanOrEqualTo(Pool.OuterRadius + YardPath.DogClearance),
                    $"{breed}: a yard path can reach it");
            }
        }

        [Test]
        public void ASwimmingDog_StaysInsideThePoolsInterior_AndNeverPassesThroughTheShellWall()
        {
            // Acceptance (#921): a swimming dog stays inside its pool's interior
            // every frame and never clips through the shell wall. Its whole
            // spine, nose to tail tip, is checked every frame: over the wall it
            // must be above the rim; while swimming it is all inside the water.
            foreach (var breed in AllBreeds)
            {
                var nose = DogSwimBodies.NoseReach(breed);
                var tail = DogSwimBodies.TailReach(breed);
                foreach (var angle in EntryAngles)
                {
                    Run(PoolSwim.Begin(Pool, breed, angle), swim =>
                    {
                        var label = $"{breed} at {angle} rad, {swim.Phase}";
                        Assert.That(swim.Height, Is.GreaterThanOrEqualTo(0f), label + ": never below the ground");
                        Assert.That(swim.Height, Is.LessThanOrEqualTo(Pool.RimHeight + MaxHopAboveRim),
                            label + ": a hop over the rim, not a launch");
                        Assert.That(Math.Sqrt(swim.Heading.X * swim.Heading.X + swim.Heading.Z * swim.Heading.Z),
                            Is.EqualTo(1f).Within(Tolerance), label + ": a unit heading");

                        for (var s = 0; s <= SpineSamples; s++)
                        {
                            var along = -tail + (nose + tail) * s / SpineSamples;
                            var point = new GridPoint(
                                swim.Position.X + swim.Heading.X * along,
                                swim.Position.Z + swim.Heading.Z * along);
                            var d = Distance(point, Centre);

                            if (swim.Phase == PoolSwimPhase.Swimming)
                            {
                                Assert.That(d, Is.LessThanOrEqualTo(Pool.InteriorRadius), label + ": inside the water");
                            }

                            if (d >= Pool.InteriorRadius && d <= Pool.OuterRadius)
                            {
                                Assert.That(swim.Height, Is.GreaterThanOrEqualTo(Pool.RimHeight),
                                    label + ": over the wall, it is above the rim");
                            }
                        }
                    });
                }
            }
        }

        [Test]
        public void ASwimmingDog_SitsWithTheKitsWaterLineOnTheWaterSurface_SoItsHeadStaysAbove()
        {
            // The kit's Swim clip keeps the head and nose above its water line
            // every frame; Core puts that water line on the pool's surface.
            foreach (var breed in AllBreeds)
            {
                var swam = false;
                Run(PoolSwim.Begin(Pool, breed, 0.5f), swim =>
                {
                    if (swim.Phase == PoolSwimPhase.Swimming)
                    {
                        swam = true;
                        Assert.That(swim.Height + DogSwimBodies.WaterLine(breed),
                            Is.EqualTo(Pool.SurfaceHeight).Within(Tolerance), breed.ToString());
                        Assert.That(swim.Height, Is.LessThan(Pool.SurfaceHeight), "body partly under the water");
                    }
                });
                Assert.That(swam, Is.True);
            }
        }

        [Test]
        public void ASwimmingDog_PaddlesARealCircle_FacingTheWayItSwims()
        {
            var swim = PoolSwim.Begin(Pool, Breed.Chihuahua, 0f);
            var positions = new List<GridPoint>();
            Run(swim, s =>
            {
                if (s.Phase == PoolSwimPhase.Swimming)
                {
                    positions.Add(s.Position);
                }
            });

            var spread = positions.Max(p => Distance(p, positions[0]));
            Assert.That(spread, Is.GreaterThan(PoolSwim.SwimRadius(Pool, Breed.Chihuahua)),
                "it moves round the pool, not on the spot");

            for (var i = 1; i < positions.Count; i++)
            {
                Assert.That(Distance(positions[i], positions[i - 1]), Is.LessThan(0.05f), "smoothly, no jumps");
            }
        }

        [Test]
        public void ADog_IsWetOnlyFromLeavingTheWaterUntilItsShakeEnds()
        {
            // Invariant (#921): a dog is never wet unless it just left its pool,
            // and a dog that leaves its pool always shakes before anything else.
            var swim = PoolSwim.Begin(Pool, Breed.Puggle, 3f);
            var sawWet = false;
            Run(swim, s =>
            {
                var leftTheWater = s.Phase == PoolSwimPhase.HoppingOut || s.Phase == PoolSwimPhase.Shaking;
                Assert.That(s.IsWet, Is.EqualTo(leftTheWater), s.Phase.ToString());
                sawWet |= s.IsWet;
            });

            Assert.That(sawWet, Is.True);
            Assert.That(swim.IsWet, Is.False, "the shake dried it");
        }

        [Test]
        public void TimeLeftOverFromOnePhase_CarriesIntoTheNext()
        {
            var swim = PoolSwim.Begin(Pool, Breed.Beagle, 0f);
            swim.Advance(PoolSwim.HopSeconds + PoolSwim.SwimSeconds + PoolSwim.HopSeconds + PoolSwim.ShakeSeconds + 1f);
            Assert.That(swim.IsDone, Is.True);
            Assert.That(swim.IsWet, Is.False);
        }
    }
}
