using System;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Dogs;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>#922 invariant: dog sizes keep their breed order, and the
    /// smallest adult breed is never less than 80% of the tallest's height.
    /// The per-breed game scale is one named Core table.</summary>
    public class DogSizesTests
    {
        private const float Tolerance = 1e-4f;

        private static Breed[] AllBreeds => (Breed[])Enum.GetValues(typeof(Breed));

        [Test]
        public void ScaledHeightsKeepTheBuiltBreedOrder()
        {
            foreach (var a in AllBreeds)
            {
                foreach (var b in AllBreeds)
                {
                    if (DogSizes.BuiltBackHeight(a) < DogSizes.BuiltBackHeight(b))
                    {
                        Assert.That(DogSizes.AdultBackHeight(a), Is.LessThan(DogSizes.AdultBackHeight(b)),
                            a + " is built shorter than " + b + " and must stay shorter");
                    }
                }
            }
        }

        [Test]
        public void TheSmallestAdultIsAtLeastEightyPercentOfTheTallest()
        {
            var heights = AllBreeds.Select(DogSizes.AdultBackHeight).ToList();
            Assert.That(heights.Min(), Is.GreaterThanOrEqualTo(0.8f * heights.Max() - Tolerance));
            Assert.That(DogSizes.MinHeightRatio, Is.EqualTo(0.8f));
        }

        [Test]
        public void TheTallestBreedStaysAsBuilt_AndTheChihuahuaGrowsAboutOnePointEightTimes()
        {
            Assert.That(DogSizes.AdultScale(Breed.GermanShepherd), Is.EqualTo(1f).Within(Tolerance));
            Assert.That(DogSizes.AdultScale(Breed.Chihuahua), Is.EqualTo(1.78f).Within(0.01f));
            Assert.That(DogSizes.AdultScale(Breed.Labrador), Is.EqualTo(1f).Within(0.02f));
        }

        [Test]
        public void APuppyIsPointFiveFiveOfItsOwnBreedsAdult()
        {
            foreach (var breed in AllBreeds)
            {
                Assert.That(DogSizes.Scale(breed, isPuppy: true),
                    Is.EqualTo(0.55f * DogSizes.Scale(breed, isPuppy: false)).Within(Tolerance), breed.ToString());
            }

            Assert.That(DogSizes.PuppyScale, Is.EqualTo(0.55f));
        }
    }
}
