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
    /// over the rim, a slow loop in the water, a hop back out onto the lawn,
    /// and a shake dry — as a Core state the Unity layer only mirrors.
    /// #926: in the drawn model's own water, round or oval.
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

        private const float ApproachDistance = 12f;

        private static readonly GridPoint Centre = new GridPoint(10f, -20f);

        /// <summary>Each model, turned two ways: steps toward −Z, and a quarter turned.</summary>
        private static readonly PoolWater[] Pools =
        {
            PoolWater.For(PoolShape.Round, Centre, new GridPoint(0f, -1f)),
            PoolWater.For(PoolShape.Oval, Centre, new GridPoint(0f, -1f)),
            PoolWater.For(PoolShape.Oval, Centre, new GridPoint(1f, 0f)),
        };

        private static readonly PoolWater Round = Pools[0];
        private static readonly PoolWater Oval = Pools[1];

        private static Breed[] AllBreeds => (Breed[])Enum.GetValues(typeof(Breed));

        private static readonly float[] ApproachAngles = { 0f, 1f, 2.5f, (float)Math.PI, 4.4f, 5.9f };

        private static GridPoint Approach(PoolWater water, float angle) => new GridPoint(
            water.Centre.X + ApproachDistance * (float)Math.Cos(angle),
            water.Centre.Z + ApproachDistance * (float)Math.Sin(angle));

        private static float Distance(GridPoint a, GridPoint b)
        {
            var dx = a.X - b.X;
            var dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static string Name(PoolWater water) =>
            $"{(water.HalfLength > water.HalfWidth ? "oval" : "round")} along ({water.Axis.X},{water.Axis.Z})";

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

        private static PoolSwim Begin(PoolWater water, Breed breed, float approachAngle) =>
            PoolSwim.Begin(water, breed, PoolSwim.RimSpot(water, breed, Approach(water, approachAngle)));

        [Test]
        public void ThePoolsWater_IsTheModelsOwnRoundedRectangle_AtItsPivot()
        {
            foreach (var shape in new[] { PoolShape.Round, PoolShape.Oval })
            {
                var model = PoolModels.For(shape);
                var water = PoolWater.For(shape, Centre, new GridPoint(0f, -1f));
                Assert.That(water.Centre, Is.EqualTo(Centre), "the water's centre is the model's pivot");
                Assert.That(water.HalfLength, Is.EqualTo(model.WaterHalfLength));
                Assert.That(water.HalfWidth, Is.EqualTo(model.WaterHalfWidth));
                Assert.That(water.CornerRadius, Is.EqualTo(model.WaterCornerRadius));
                Assert.That(water.RimWidth, Is.EqualTo(PoolModels.RimWidth));
                Assert.That(water.SurfaceHeight, Is.EqualTo(PoolPlacement.PoolWaterSurfaceHeight));
                Assert.That(water.RimHeight, Is.EqualTo(PoolPlacement.PoolHeight));
                // The long axis is the model's X: across the way its steps face.
                Assert.That(Math.Abs(water.Axis.X), Is.EqualTo(1f).Within(Tolerance), shape.ToString());
            }

            Assert.That(Round.Water.SignedDistance(new GridPoint(Centre.X + 2.5f, Centre.Z)), Is.EqualTo(0f).Within(Tolerance));
            Assert.That(Round.Rim.SignedDistance(new GridPoint(Centre.X, Centre.Z - 2.605f)), Is.EqualTo(0f).Within(Tolerance),
                "the rim is the water pushed out by the wall and lip");
            Assert.That(Oval.Water.SignedDistance(new GridPoint(Centre.X + 3f, Centre.Z)), Is.EqualTo(0f).Within(Tolerance));
            Assert.That(Oval.Water.SignedDistance(new GridPoint(Centre.X, Centre.Z + 1.5f)), Is.EqualTo(0f).Within(Tolerance));
            var turned = PoolWater.For(PoolShape.Oval, Centre, new GridPoint(1f, 0f));
            Assert.That(turned.Water.SignedDistance(new GridPoint(Centre.X, Centre.Z + 3f)), Is.EqualTo(0f).Within(Tolerance),
                "a quarter-turned oval lies along Z");
        }

        [Test]
        public void PoolWater_ForAHouseWithAPool_IsWhereThePoolModelStands_AndNoneWithout()
        {
            var state = GameState.CreateNew();
            var lot = state.GetHouseLot(state.Dogs[0].HouseId);
            Assert.That(PoolWater.TryFor(lot, state, out _), Is.False, "no pool delivered, no water");

            state.AddPlacedItem(lot.HouseId, ItemCatalog.PoolItemName);
            Assert.That(PoolPlacement.TryPoseFor(lot, state, out var pose), Is.True);
            Assert.That(PoolWater.TryFor(lot, state, out var water), Is.True);
            Assert.That(water.Centre, Is.EqualTo(pose.Position), "the water is at the model's pivot");
            var model = PoolModels.For(pose.Shape);
            Assert.That(water.HalfLength, Is.EqualTo(model.WaterHalfLength), "the drawn model's water");
        }

        [Test]
        public void EveryAdultBreed_FitsBothPoolModels()
        {
            foreach (var water in Pools)
            foreach (var breed in AllBreeds)
            {
                Assert.That(PoolSwim.Fits(water, breed), Is.True, $"{Name(water)}: {breed}");
                Assert.That(PoolSwim.SwimRadius(water, breed), Is.GreaterThan(0f), $"{Name(water)}: {breed}");
            }
        }

        [Test]
        public void APoolTooNarrowForTheDog_IsNoPlaceToSwim()
        {
            var narrow = new PoolWater(Centre, new GridPoint(1f, 0f), 3f, 0.3f, 0.3f, 0.1f, 1f, 1.2f);
            Assert.That(PoolSwim.Fits(narrow, Breed.GoldenRetriever), Is.False, "long, but too narrow across");
        }

        [Test]
        public void TheSwim_HopsIn_Swims_HopsOut_AndShakes_ForItsNamedDurations()
        {
            foreach (var water in Pools)
            {
                var phases = Run(Begin(water, Breed.Beagle, 0f));

                Assert.That(phases.Select(p => p.Phase), Is.EqualTo(new[]
                {
                    PoolSwimPhase.HoppingIn,
                    PoolSwimPhase.Swimming,
                    PoolSwimPhase.HoppingOut,
                    PoolSwimPhase.Shaking,
                    PoolSwimPhase.Done,
                }), Name(water));
                Assert.That(phases[0].Seconds, Is.EqualTo(PoolSwim.HopSeconds).Within(Step * 1.5f));
                Assert.That(phases[1].Seconds, Is.EqualTo(PoolSwim.SwimSeconds).Within(Step * 1.5f));
                Assert.That(phases[2].Seconds, Is.EqualTo(PoolSwim.HopSeconds).Within(Step * 1.5f));
                Assert.That(phases[3].Seconds, Is.EqualTo(PoolSwim.ShakeSeconds).Within(Step * 1.5f));
            }

            Assert.That(PoolSwim.SwimSeconds, Is.EqualTo(10f), "Derek's plan: a swim lasts about 10 seconds");
        }

        [Test]
        public void TheSwim_StartsAndEndsOnTheLawn_AtTheRimSpot()
        {
            foreach (var water in Pools)
            {
                var rim = PoolSwim.RimSpot(water, Breed.Labrador, Approach(water, 2f));
                var swim = PoolSwim.Begin(water, Breed.Labrador, rim);
                Assert.That(Distance(swim.Position, rim), Is.LessThan(Tolerance), Name(water));
                Assert.That(swim.Height, Is.EqualTo(0f));

                Run(swim);

                Assert.That(Distance(swim.Position, rim), Is.LessThan(Tolerance), $"{Name(water)}: out where it got in");
                Assert.That(swim.Height, Is.EqualTo(0f), "back on the lawn");
            }
        }

        [Test]
        public void TheRimSpot_IsJustOutsideTheRim_ClearOfThePoolForTheWholeDog_AtTodaysGap()
        {
            foreach (var water in Pools)
            foreach (var breed in AllBreeds)
            foreach (var angle in ApproachAngles)
            {
                var reach = Math.Max(DogSwimBodies.NoseReach(breed), DogSwimBodies.TailReach(breed)) + PoolSwim.WallMargin;
                var gap = Math.Max(reach, PoolSwim.YardPathReachableGap);
                foreach (var rim in PoolSwim.RimSpots(water, breed, Approach(water, angle)))
                {
                    Assert.That(water.Rim.SignedDistance(rim), Is.EqualTo(gap).Within(Tolerance),
                        $"{Name(water)} {breed}: the same gap outside the rim as before, measured to the outline");
                }
            }
        }

        [Test]
        public void TheFirstRimSpot_IsTheOneNearestWhereTheDogApproachesFrom_ThenTheNextOnesRoundTheOutline()
        {
            foreach (var water in Pools)
            foreach (var angle in ApproachAngles)
            {
                var approach = Approach(water, angle);
                var spots = PoolSwim.RimSpots(water, Breed.Beagle, approach);
                Assert.That(spots.Length, Is.EqualTo(PoolSwim.RimSpotCandidates));
                Assert.That(spots.Distinct().Count(), Is.EqualTo(spots.Length), "each spot tried once");

                var gap = Math.Max(Math.Max(DogSwimBodies.NoseReach(Breed.Beagle), DogSwimBodies.TailReach(Breed.Beagle))
                    + PoolSwim.WallMargin, PoolSwim.YardPathReachableGap);
                var curve = water.Rim.Grown(gap);
                var nearest = Enumerable.Range(0, 2000).Select(i => curve.PointAt(i / 2000f).Point)
                    .Min(p => Distance(p, approach));
                Assert.That(Distance(spots[0], approach), Is.LessThanOrEqualTo(nearest + Tolerance),
                    $"{Name(water)} from {angle}: the spot nearest the approach comes first");
                Assert.That(Distance(spots[1], approach), Is.EqualTo(Distance(spots[2], approach)).Within(0.5f),
                    "then either side of it in turn");
            }
        }

        [Test]
        public void ASwimmingDog_StaysInsideThePoolsWater_AndNeverPassesThroughTheWall()
        {
            // Invariant (#921, #926): a swimming dog stays inside its pool's water every
            // frame and never clips through the wall. Its whole spine, nose to tail tip, is
            // checked every frame against the drawn model's water and rim outlines: over the
            // wall it must be above the rim; while swimming it is all inside the water.
            foreach (var water in Pools)
            foreach (var breed in AllBreeds)
            {
                var nose = DogSwimBodies.NoseReach(breed);
                var tail = DogSwimBodies.TailReach(breed);
                foreach (var angle in ApproachAngles)
                {
                    Run(Begin(water, breed, angle), swim =>
                    {
                        var label = $"{Name(water)} {breed} from {angle} rad, {swim.Phase}";
                        Assert.That(swim.Height, Is.GreaterThanOrEqualTo(0f), label + ": never below the ground");
                        Assert.That(swim.Height, Is.LessThanOrEqualTo(water.RimHeight + MaxHopAboveRim),
                            label + ": a hop over the rim, not a launch");
                        Assert.That(Math.Sqrt(swim.Heading.X * swim.Heading.X + swim.Heading.Z * swim.Heading.Z),
                            Is.EqualTo(1f).Within(Tolerance), label + ": a unit heading");

                        for (var s = 0; s <= SpineSamples; s++)
                        {
                            var along = -tail + (nose + tail) * s / SpineSamples;
                            var point = new GridPoint(
                                swim.Position.X + swim.Heading.X * along,
                                swim.Position.Z + swim.Heading.Z * along);
                            var inWater = water.Water.SignedDistance(point);

                            if (swim.Phase == PoolSwimPhase.Swimming)
                            {
                                Assert.That(inWater, Is.LessThanOrEqualTo(-PoolSwim.WallMargin + Tolerance),
                                    label + ": inside the water, WallMargin from the wall");
                            }

                            if (inWater >= 0f && water.Rim.SignedDistance(point) <= 0f)
                            {
                                Assert.That(swim.Height, Is.GreaterThanOrEqualTo(water.RimHeight),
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
            foreach (var breed in AllBreeds)
            {
                var swam = false;
                Run(Begin(Oval, breed, 0.5f), swim =>
                {
                    if (swim.Phase == PoolSwimPhase.Swimming)
                    {
                        swam = true;
                        Assert.That(swim.Height + DogSwimBodies.WaterLine(breed),
                            Is.EqualTo(Oval.SurfaceHeight).Within(Tolerance), breed.ToString());
                        Assert.That(swim.Height, Is.LessThan(Oval.SurfaceHeight), "body partly under the water");
                    }
                });
                Assert.That(swam, Is.True);
            }
        }

        [Test]
        public void ASwimmingDog_PaddlesALoopFollowingTheWatersOutline_FacingTheWayItSwims()
        {
            foreach (var water in Pools)
            {
                var swim = Begin(water, Breed.Chihuahua, 0f);
                var positions = new List<GridPoint>();
                Run(swim, s =>
                {
                    if (s.Phase == PoolSwimPhase.Swimming)
                    {
                        positions.Add(s.Position);
                    }
                });

                for (var i = 1; i < positions.Count; i++)
                {
                    Assert.That(Distance(positions[i], positions[i - 1]), Is.LessThan(0.05f), $"{Name(water)}: smoothly, no jumps");
                }

                // It follows the outline: as far along the long axis as the water is longer
                // than it is wide, and all the way round.
                float Along(GridPoint p) => (p.X - water.Centre.X) * water.Axis.X + (p.Z - water.Centre.Z) * water.Axis.Z;
                float Across(GridPoint p) => -(p.X - water.Centre.X) * water.Axis.Z + (p.Z - water.Centre.Z) * water.Axis.X;
                var alongSpan = positions.Max(Along) - positions.Min(Along);
                var acrossSpan = positions.Max(Across) - positions.Min(Across);
                var extra = 2f * (water.HalfLength - water.HalfWidth);
                Assert.That(alongSpan - acrossSpan, Is.EqualTo(extra).Within(0.1f), Name(water));
                Assert.That(acrossSpan, Is.GreaterThan(water.HalfWidth), $"{Name(water)}: round the pool, not on the spot");
            }
        }

        [Test]
        public void InTheRoundPool_TheLoopIsTheCircleOfTheRoundPoolsRule()
        {
            // The round pool is the special case: the loop is a circle whose ends are
            // WallMargin inside the water when the dog faces along it.
            foreach (var breed in AllBreeds)
            {
                var half = (DogSwimBodies.NoseReach(breed) + DogSwimBodies.TailReach(breed)) / 2f;
                var room = Round.HalfWidth - PoolSwim.WallMargin;
                Assert.That(PoolSwim.SwimRadius(Round, breed),
                    Is.EqualTo((float)Math.Sqrt(room * room - half * half)).Within(Tolerance), breed.ToString());
                var loop = PoolSwim.SwimLoop(Round, breed);
                Assert.That(loop.CoreHalfLength, Is.EqualTo(0f));
                Assert.That(loop.CoreHalfWidth, Is.EqualTo(0f));
            }
        }

        [Test]
        public void ADog_IsWetOnlyFromLeavingTheWaterUntilItsShakeEnds()
        {
            // Invariant (#921): a dog is never wet unless it just left its pool,
            // and a dog that leaves its pool always shakes before anything else.
            var swim = Begin(Oval, Breed.Puggle, 3f);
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
            var swim = Begin(Round, Breed.Beagle, 0f);
            swim.Advance(PoolSwim.HopSeconds + PoolSwim.SwimSeconds + PoolSwim.HopSeconds + PoolSwim.ShakeSeconds + 1f);
            Assert.That(swim.IsDone, Is.True);
            Assert.That(swim.IsWet, Is.False);
        }
    }
}
