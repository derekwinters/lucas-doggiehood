using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.Tests.World;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Expansion
{
    /// <summary>
    /// #936: the Dalmatian is the ninth breed. It is not in the starting
    /// roster, so it arrives only through move-ins: it joins the count-weighted
    /// roll (docs/specs/expansion.md, Move-in system) after the reserved French
    /// Bulldog and Puggle, and it is saved by name like every other breed.
    /// </summary>
    public class DalmatianMoveInTests
    {
        private const int Trials = 4000;
        private const int ReservedTrials = 200;

        [Test]
        public void TheStartingRoster_HasNoDalmatian()
        {
            Assert.That(DogRoster.CreateStartingDogs().Select(d => d.Breed), Has.None.EqualTo(Breed.Dalmatian));
        }

        [Test]
        public void WithNoneInTheNeighborhood_TheWeightedRollPicksTheDalmatianMoreThanAnyBreedAlreadyThere()
        {
            var roster = DogRoster.CreateStartingDogs();
            var counts = new Dictionary<Breed, int>();
            for (var seed = 0; seed < Trials; seed++)
            {
                var picked = BreedWeighting.PickWeighted(roster, new Random(seed));
                counts[picked] = counts.TryGetValue(picked, out var c) ? c + 1 : 1;
            }

            var dalmatians = counts.GetValueOrDefault(Breed.Dalmatian);
            Assert.That(dalmatians, Is.GreaterThan(0), "move-ins can produce a Dalmatian");
            foreach (var present in roster.Select(d => d.Breed).Distinct())
            {
                Assert.That(dalmatians, Is.GreaterThan(counts.GetValueOrDefault(present)),
                    "a breed with no dogs outweighs " + present + ", which already lives here");
            }
        }

        [Test]
        public void TheReservedFrenchBulldogAndPuggle_StillArriveBeforeAnyDalmatian()
        {
            var dalmatianThird = false;
            for (var seed = 0; seed < ReservedTrials; seed++)
            {
                var system = new MoveInSystem(Array.Empty<string>(), new[] { Breed.FrenchBulldog, Breed.Puggle });
                var active = new List<Dog>(DogRoster.CreateStartingDogs());
                var heads = new List<Breed>();
                for (var houseId = 100; heads.Count < 3; houseId++)
                {
                    var household = system.OnQuestCompleted(new VacantHouses(new[] { houseId }), active,
                        new ForcedFirstSampleRandom(0.0, new Random(seed * 1000 + houseId)));
                    heads.Add(household[0].Breed);
                    active.AddRange(household);
                }

                Assert.That(heads.Take(2), Is.EquivalentTo(new[] { Breed.FrenchBulldog, Breed.Puggle }), "seed " + seed);
                dalmatianThird |= heads[2] == Breed.Dalmatian;
            }

            Assert.That(dalmatianThird, Is.True, "once the reserve is used up, the roll can bring a Dalmatian");
        }

        [Test]
        public void ADalmatian_OnADogLineAndInTheMoveInReserve_RoundTripsThroughTheSave()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked(HouseBuildNumbers.BaseCost);
            Assert.That(state.TryBuildHouse(FrontierTestWorld.FirstLotId), Is.True, "precondition: the house builds");
            state.Houses.First(h => h.Id == FrontierTestWorld.FirstLotId).MarkOccupied();
            state.AddDog(new Dog("Domino", Breed.Dalmatian, Personality.Athletic,
                FrontierTestWorld.FirstLotId, isPuppy: false, CoatColor.Default));
            state.RestoreMoveInState(2, Array.Empty<string>(), new[] { Breed.Dalmatian });

            var saved = SaveCodec.Save(state);
            Assert.That(saved, Does.Contain("|Dalmatian|"), "the dog line stores the breed by name");
            Assert.That(saved, Does.Contain("moveIn=2||Dalmatian"), "the reserve stores the breed by name");

            var reloaded = SaveCodec.Load(saved);
            var domino = reloaded.Dogs.Single(d => d.Name == "Domino");
            Assert.That(domino.Breed, Is.EqualTo(Breed.Dalmatian));
            Assert.That(domino.Coat, Is.EqualTo(CoatColor.Default));
            Assert.That(reloaded.MoveInRemainingReservedBreeds, Is.EqualTo(new[] { Breed.Dalmatian }));
        }

        [Test]
        public void AnExistingSaveWithoutADalmatian_LoadsUnchanged()
        {
            // Written by a build that knew only the eight breeds.
            var dogLine = "dog=" + FrontierTestWorld.FirstLotId + "|Puggle|Shy|1|Light|Crumb";
            const string moveInLine = "moveIn=3|Ziggy|FrenchBulldog";
            var save = string.Join("\n", new[]
            {
                "version=1",
                "coins=250",
                "onboarded=1",
                "tile=0|1|CulDeSacSouth",
                "house=" + FrontierTestWorld.FirstLotId + "|2|0|1|4",
                dogLine,
                moveInLine,
                string.Empty,
            });

            var state = SaveCodec.Load(save);

            var crumb = state.Dogs.Single(d => d.Name == "Crumb");
            Assert.That(crumb.Breed, Is.EqualTo(Breed.Puggle));
            Assert.That(crumb.Coat, Is.EqualTo(CoatColor.Light));
            Assert.That(state.MoveInRemainingReservedBreeds, Is.EqualTo(new[] { Breed.FrenchBulldog }));
            Assert.That(state.Dogs.Select(d => d.Breed), Has.None.EqualTo(Breed.Dalmatian));
            var resaved = SaveCodec.Save(state).Split('\n');
            Assert.That(resaved, Does.Contain(dogLine));
            Assert.That(resaved, Does.Contain(moveInLine));
        }
    }
}
