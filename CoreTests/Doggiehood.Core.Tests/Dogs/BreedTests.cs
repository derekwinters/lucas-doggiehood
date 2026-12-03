using System;
using System.Linq;
using Doggiehood.Core.Dogs;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Dogs
{
    public class BreedTests
    {
        [Test]
        public void Breed_IsAnEnumOfRealBreedNames()
        {
            // #35: Dog data carries a Breed field drawn from an enum/table
            // of real, recognizable breed names (docs/specs/dogs/roster-names.md)
            // rather than a single generic/placeholder value.
            var values = Enum.GetValues(typeof(Breed)).Cast<Breed>().Select(b => b.ToString());

            Assert.That(values, Is.EquivalentTo(new[]
            {
                "GermanShepherd",
                "GoldenRetriever",
                "Labrador",
                "Beagle",
                "Chihuahua",
                "FrenchBulldog",
                "Puggle",
                "Frenchton",
                "Dalmatian",
            }));
        }

        [Test]
        public void Dalmatian_IsTheLastBreed_SoEveryEarlierBreedKeepsItsNumber()
        {
            // #936: the ninth breed is appended, never inserted, so the eight
            // existing values keep their numeric order (saves store breeds by
            // name, but nothing else should shift either).
            var values = (Breed[])Enum.GetValues(typeof(Breed));

            Assert.That(values.Last(), Is.EqualTo(Breed.Dalmatian));
            Assert.That((int)Breed.Frenchton, Is.EqualTo(7));
            Assert.That((int)Breed.Dalmatian, Is.EqualTo(8));
        }

        [Test]
        public void Dog_ExposesTheBreedItWasConstructedWith()
        {
            var dog = new Dog("Zeus", Breed.GermanShepherd, Personality.Brave, 1, false);

            Assert.That(dog.Breed, Is.EqualTo(Breed.GermanShepherd));
        }
    }
}
