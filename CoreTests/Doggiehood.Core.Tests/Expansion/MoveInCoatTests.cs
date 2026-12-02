using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Expansion;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Expansion
{
    /// <summary>#922: a dog that moves in rolls one of its own breed's coats
    /// (saved in the existing <see cref="Dog.Coat"/>), deterministically from
    /// the move-in seed. Easter-egg dogs keep their fixed coats.</summary>
    public class MoveInCoatTests
    {
        private const int Seeds = 2000;

        private static List<Dog> MoveIn(int seed, MoveInSystem system = null)
        {
            system = system ?? new MoveInSystem(Array.Empty<string>(), Array.Empty<Breed>());
            var rng = new ForcedFirstSampleRandom(0.0, new Random(seed));
            return system.OnQuestCompleted(new VacantHouses(new[] { 1 }), Array.Empty<Dog>(), rng).ToList();
        }

        [Test]
        public void EveryMovedInDog_GetsACoatFromItsOwnBreedOnly()
        {
            for (var seed = 0; seed < Seeds; seed++)
            {
                foreach (var dog in MoveIn(seed))
                {
                    Assert.That(DogModelCatalog.Coats(dog.Breed), Does.Contain(dog.Coat),
                        $"seed {seed}: {dog.Breed} has no {dog.Coat} coat");
                }
            }
        }

        [Test]
        public void TheCoatRollIsDeterministicPerSeed()
        {
            for (var seed = 0; seed < 200; seed++)
            {
                var first = MoveIn(seed).Select(d => d.Name + ":" + d.Coat).ToList();
                var second = MoveIn(seed).Select(d => d.Name + ":" + d.Coat).ToList();
                Assert.That(second, Is.EqualTo(first), $"seed {seed}");
            }
        }

        [Test]
        public void EveryCoatOfAMultiCoatBreed_ActuallyComesUp()
        {
            var seen = new HashSet<(Breed, CoatColor)>();
            for (var seed = 0; seed < Seeds; seed++)
            {
                foreach (var dog in MoveIn(seed))
                {
                    seen.Add((dog.Breed, dog.Coat));
                }
            }

            foreach (Breed breed in Enum.GetValues(typeof(Breed)))
            {
                if (!seen.Any(s => s.Item1 == breed))
                {
                    continue;
                }

                foreach (var coat in DogModelCatalog.Coats(breed))
                {
                    Assert.That(seen, Does.Contain((breed, coat)), $"{breed} never rolled {coat}");
                }
            }
        }

        [Test]
        public void EasterEggDogs_KeepTheirFixedCoat()
        {
            for (var seed = 0; seed < 300; seed++)
            {
                var system = new MoveInSystem();
                var household = system.OnQuestCompleted(
                    new VacantHouses(new[] { 1 }), Array.Empty<Dog>(), new SequenceRandom(0.0));
                var head = household[0];
                Assert.That(EasterEggDogs.IsReserved(head.Name), Is.True);
                Assert.That(head.Coat, Is.EqualTo(EasterEggDogs.Resolve(head.Name).Coat), head.Name);
            }
        }
    }
}
