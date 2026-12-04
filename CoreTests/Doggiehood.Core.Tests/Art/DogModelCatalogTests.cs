using System;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Dogs;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>#922: each breed renders its own Blender model. The catalog
    /// maps a <see cref="Breed"/> to its kit folder and file stem, a saved
    /// <see cref="CoatColor"/> to the breed's kit coat, and both to the
    /// Resources paths the Unity layer loads.</summary>
    public class DogModelCatalogTests
    {
        private static Breed[] AllBreeds => (Breed[])Enum.GetValues(typeof(Breed));

        [TestCase(Breed.GoldenRetriever, "golden-retriever", "dog_golden")]
        [TestCase(Breed.Labrador, "labrador", "dog_labrador")]
        [TestCase(Breed.GermanShepherd, "german-shepherd", "dog_shepherd")]
        [TestCase(Breed.Beagle, "beagle", "dog_beagle")]
        [TestCase(Breed.FrenchBulldog, "french-bulldog", "dog_frenchie")]
        [TestCase(Breed.Puggle, "puggle", "dog_puggle")]
        [TestCase(Breed.Chihuahua, "chihuahua", "dog_chihuahua")]
        [TestCase(Breed.Frenchton, "frenchton", "dog_frenchton")]
        [TestCase(Breed.Dalmatian, "dalmatian", "dog_dalmatian")]
        public void EachBreedMapsToItsKitFolderAndFileStem(Breed breed, string folder, string stem)
        {
            Assert.That(DogModelCatalog.Folder(breed), Is.EqualTo(folder));
            Assert.That(DogModelCatalog.FileStem(breed), Is.EqualTo(stem));
        }

        [Test]
        public void EveryBreedHasAModelFolder_AndNoTwoBreedsShareOne()
        {
            var folders = AllBreeds.Select(DogModelCatalog.Folder).ToList();
            Assert.That(folders, Is.Unique);
            Assert.That(folders, Has.None.Null.Or.Empty);
        }

        [TestCase(Breed.GoldenRetriever, new[] { CoatColor.Default, CoatColor.Light, CoatColor.Dark })]
        [TestCase(Breed.Labrador, new[] { CoatColor.Default, CoatColor.Black, CoatColor.Dark })]
        [TestCase(Breed.GermanShepherd, new[] { CoatColor.Default, CoatColor.Black })]
        [TestCase(Breed.Beagle, new[] { CoatColor.Default, CoatColor.Light })]
        [TestCase(Breed.FrenchBulldog, new[] { CoatColor.Default })]
        [TestCase(Breed.Puggle, new[] { CoatColor.Default, CoatColor.Black, CoatColor.Light })]
        [TestCase(Breed.Chihuahua, new[] { CoatColor.Default, CoatColor.Black })]
        [TestCase(Breed.Frenchton, new[] { CoatColor.Default, CoatColor.Dark, CoatColor.Light })]
        [TestCase(Breed.Dalmatian, new[] { CoatColor.Default })]
        public void EachBreedOffersExactlyItsKitCoats_DefaultFirst(Breed breed, CoatColor[] coats)
        {
            Assert.That(DogModelCatalog.Coats(breed), Is.EqualTo(coats));
        }

        [TestCase(Breed.Labrador, CoatColor.Default, "yellow")]
        [TestCase(Breed.Labrador, CoatColor.Black, "black")]
        [TestCase(Breed.Labrador, CoatColor.Dark, "chocolate")]
        [TestCase(Breed.GoldenRetriever, CoatColor.Default, "default")]
        [TestCase(Breed.GoldenRetriever, CoatColor.Light, "light")]
        [TestCase(Breed.GoldenRetriever, CoatColor.Dark, "dark")]
        [TestCase(Breed.GermanShepherd, CoatColor.Default, "default")]
        [TestCase(Breed.GermanShepherd, CoatColor.Black, "black")]
        [TestCase(Breed.Beagle, CoatColor.Default, "default")]
        [TestCase(Breed.Beagle, CoatColor.Light, "light")]
        [TestCase(Breed.FrenchBulldog, CoatColor.Default, "default")]
        [TestCase(Breed.Puggle, CoatColor.Default, "default")]
        [TestCase(Breed.Puggle, CoatColor.Black, "black")]
        [TestCase(Breed.Puggle, CoatColor.Light, "light")]
        [TestCase(Breed.Chihuahua, CoatColor.Default, "default")]
        [TestCase(Breed.Chihuahua, CoatColor.Black, "black")]
        [TestCase(Breed.Frenchton, CoatColor.Default, "default")]
        [TestCase(Breed.Frenchton, CoatColor.Dark, "dark")]
        [TestCase(Breed.Frenchton, CoatColor.Light, "light")]
        [TestCase(Breed.Dalmatian, CoatColor.Default, "default")]
        public void EachSavedCoatMapsToTheBreedsKitCoat(Breed breed, CoatColor coat, string kitCoat)
        {
            Assert.That(DogModelCatalog.KitCoat(breed, coat), Is.EqualTo(kitCoat));
        }

        // #936: the Dalmatian has one black-spotted coat (Derek, 2026-12-01).
        [TestCase(Breed.FrenchBulldog)]
        [TestCase(Breed.Dalmatian)]
        public void ABreedWithOneCoat_AlwaysGetsDefault(Breed breed)
        {
            foreach (CoatColor coat in Enum.GetValues(typeof(CoatColor)))
            {
                Assert.That(DogModelCatalog.ModelCoat(breed, coat), Is.EqualTo(CoatColor.Default), coat.ToString());
                Assert.That(DogModelCatalog.KitCoat(breed, coat), Is.EqualTo("default"), coat.ToString());
            }
        }

        [Test]
        public void ACoatTheBreedDoesNotHave_FallsBackToDefault()
        {
            Assert.That(DogModelCatalog.ModelCoat(Breed.Labrador, CoatColor.Light), Is.EqualTo(CoatColor.Default));
            Assert.That(DogModelCatalog.KitCoat(Breed.Labrador, CoatColor.Light), Is.EqualTo("yellow"));
            Assert.That(DogModelCatalog.ModelCoat(Breed.Beagle, CoatColor.Black), Is.EqualTo(CoatColor.Default));
        }

        [Test]
        public void EasterEggCoatsAreAllRealKitCoats()
        {
            foreach (var name in EasterEggDogs.ReservedNames)
            {
                var look = EasterEggDogs.Resolve(name);
                Assert.That(DogModelCatalog.Coats(look.Breed), Does.Contain(look.Coat), name);
            }
        }

        [Test]
        public void ResourcePaths_SitUnderTheBreedsOwnFolder()
        {
            Assert.That(DogModelCatalog.ModelResourcePath(Breed.Labrador, CoatColor.Dark),
                Is.EqualTo("labrador/exports/dog_labrador_chocolate"));
            Assert.That(DogModelCatalog.LodResourcePath(Breed.Labrador),
                Is.EqualTo("labrador/exports/dog_labrador_lod1"));
            Assert.That(DogModelCatalog.AnimationResourcePath(Breed.GermanShepherd),
                Is.EqualTo("german-shepherd/motion/exports/dog_shepherd_anim"));
            Assert.That(DogModelCatalog.ArmatureName(Breed.FrenchBulldog),
                Is.EqualTo("dog_frenchie_armature"));
        }

        [Test]
        public void LodColourTextures_FollowTheCoat_AndTheLodFileCarriesTheDefaultOne()
        {
            Assert.That(DogModelCatalog.LodColorTextureName(Breed.Labrador, CoatColor.Default),
                Is.EqualTo("dog_fur_lod1_yellow_color"));
            Assert.That(DogModelCatalog.LodColorTextureName(Breed.Labrador, CoatColor.Black),
                Is.EqualTo("dog_fur_lod1_black_color"));
            Assert.That(DogModelCatalog.LodColorTextureResourcePath(Breed.Puggle, CoatColor.Light),
                Is.EqualTo("puggle/textures/dog_fur_lod1_light_color"));
        }

        [Test]
        public void EachLevelHasItsOwnModelAndCoatTexture()
        {
            // #975: LOD2 (#971) sits beside LOD1, named the same way; level 0 is the coat's model.
            Assert.That(DogModelCatalog.LevelResourcePath(Breed.Labrador, CoatColor.Dark, 0),
                Is.EqualTo("labrador/exports/dog_labrador_chocolate"));
            Assert.That(DogModelCatalog.LevelResourcePath(Breed.Labrador, CoatColor.Dark, 1),
                Is.EqualTo("labrador/exports/dog_labrador_lod1"));
            Assert.That(DogModelCatalog.LevelResourcePath(Breed.Labrador, CoatColor.Dark, 2),
                Is.EqualTo("labrador/exports/dog_labrador_lod2"));
            Assert.That(DogModelCatalog.LevelColorTextureName(Breed.Labrador, CoatColor.Black, 2),
                Is.EqualTo("dog_fur_lod2_black_color"));
            Assert.That(DogModelCatalog.LevelColorTextureResourcePath(Breed.Puggle, CoatColor.Light, 2),
                Is.EqualTo("puggle/textures/dog_fur_lod2_light_color"));
            Assert.That(DogModelCatalog.LevelColorTextureName(Breed.Labrador, CoatColor.Black, 1),
                Is.EqualTo(DogModelCatalog.LodColorTextureName(Breed.Labrador, CoatColor.Black)));
        }

        [Test]
        public void AllResourcePathsAreUniqueAcrossBreeds()
        {
            // Resources.Load merges every Resources folder, so two breeds
            // must never share a load path (every breed's textures share
            // file names, which is why each breed sits in its own subfolder).
            var paths = AllBreeds.SelectMany(b =>
                DogModelCatalog.Coats(b).SelectMany(c => new[]
                {
                    DogModelCatalog.ModelResourcePath(b, c),
                    DogModelCatalog.LodColorTextureResourcePath(b, c),
                }).Concat(new[] { DogModelCatalog.LodResourcePath(b), DogModelCatalog.AnimationResourcePath(b) })).ToList();
            Assert.That(paths, Is.Unique);
        }
    }
}
