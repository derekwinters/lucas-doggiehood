using System;
using System.Collections.Generic;
using Doggiehood.Core.Dogs;

namespace Doggiehood.Core.Art
{
    /// <summary>
    /// Where each breed's Blender model lives (#922). Every breed's kit
    /// exports are copied into <c>Assets/Art/Dogs/&lt;folder&gt;/Resources/&lt;folder&gt;/</c>
    /// (its own subfolder, because every breed's textures share file names
    /// and Resources.Load merges all Resources folders), so a load path is
    /// <c>&lt;folder&gt;/exports/&lt;stem&gt;_&lt;kit coat&gt;</c>. A saved
    /// <see cref="CoatColor"/> maps onto the breed's own kit coats; a coat the
    /// breed doesn't have falls back to its default.
    /// </summary>
    public static class DogModelCatalog
    {
        /// <summary>The kit's export subfolder for the models.</summary>
        public const string ExportsFolder = "exports";

        /// <summary>The kit's export subfolder for the motion clips.</summary>
        public const string MotionExportsFolder = "motion/exports";

        /// <summary>The kit's texture subfolder.</summary>
        public const string TexturesFolder = "textures";

        /// <summary>The kit's name for the low-detail model's suffix.</summary>
        public const string LodSuffix = "lod1";

        private sealed class Entry
        {
            public readonly string Folder;
            public readonly string Stem;
            public readonly KeyValuePair<CoatColor, string>[] Coats;

            public Entry(string folder, string stem, params KeyValuePair<CoatColor, string>[] coats)
            {
                Folder = folder;
                Stem = stem;
                Coats = coats;
            }
        }

        private static KeyValuePair<CoatColor, string> C(CoatColor coat, string kit) =>
            new KeyValuePair<CoatColor, string>(coat, kit);

        // The kit's COATS per breed (art-source/blender/dogs/<folder>/breed.py),
        // default first. The kit coat names already follow CoatColor except
        // the Labrador's (yellow, black, chocolate).
        private static readonly Dictionary<Breed, Entry> Entries = new Dictionary<Breed, Entry>
        {
            { Breed.GoldenRetriever, new Entry("golden-retriever", "dog_golden",
                C(CoatColor.Default, "default"), C(CoatColor.Light, "light"), C(CoatColor.Dark, "dark")) },
            { Breed.Labrador, new Entry("labrador", "dog_labrador",
                C(CoatColor.Default, "yellow"), C(CoatColor.Black, "black"), C(CoatColor.Dark, "chocolate")) },
            { Breed.GermanShepherd, new Entry("german-shepherd", "dog_shepherd",
                C(CoatColor.Default, "default"), C(CoatColor.Black, "black")) },
            { Breed.Beagle, new Entry("beagle", "dog_beagle",
                C(CoatColor.Default, "default"), C(CoatColor.Light, "light")) },
            { Breed.FrenchBulldog, new Entry("french-bulldog", "dog_frenchie",
                C(CoatColor.Default, "default")) },
            { Breed.Puggle, new Entry("puggle", "dog_puggle",
                C(CoatColor.Default, "default"), C(CoatColor.Black, "black"), C(CoatColor.Light, "light")) },
            { Breed.Chihuahua, new Entry("chihuahua", "dog_chihuahua",
                C(CoatColor.Default, "default"), C(CoatColor.Black, "black")) },
            { Breed.Frenchton, new Entry("frenchton", "dog_frenchton",
                C(CoatColor.Default, "default"), C(CoatColor.Dark, "dark"), C(CoatColor.Light, "light")) },
            // #936: one black-spotted coat (Derek, 2026-12-01).
            { Breed.Dalmatian, new Entry("dalmatian", "dog_dalmatian",
                C(CoatColor.Default, "default")) },
        };

        private static Entry For(Breed breed)
        {
            if (!Entries.TryGetValue(breed, out var entry))
            {
                throw new ArgumentOutOfRangeException(nameof(breed), breed, "no model for this breed");
            }

            return entry;
        }

        /// <summary>The breed's kit folder (art-source/blender/dogs/&lt;folder&gt;).</summary>
        public static string Folder(Breed breed) => For(breed).Folder;

        /// <summary>The breed's file and object name stem (its breed.py NAME).</summary>
        public static string FileStem(Breed breed) => For(breed).Stem;

        /// <summary>The breed's coats, default first.</summary>
        public static IReadOnlyList<CoatColor> Coats(Breed breed)
        {
            var coats = For(breed).Coats;
            var result = new CoatColor[coats.Length];
            for (var i = 0; i < coats.Length; i++)
            {
                result[i] = coats[i].Key;
            }

            return result;
        }

        /// <summary>The coat the model renders: the saved coat when the breed
        /// has it, otherwise <see cref="CoatColor.Default"/>.</summary>
        public static CoatColor ModelCoat(Breed breed, CoatColor coat)
        {
            foreach (var pair in For(breed).Coats)
            {
                if (pair.Key == coat)
                {
                    return coat;
                }
            }

            return CoatColor.Default;
        }

        /// <summary>The kit's name for the coat the model renders.</summary>
        public static string KitCoat(Breed breed, CoatColor coat)
        {
            var model = ModelCoat(breed, coat);
            foreach (var pair in For(breed).Coats)
            {
                if (pair.Key == model)
                {
                    return pair.Value;
                }
            }

            return For(breed).Coats[0].Value;
        }

        /// <summary>The full model for this breed and coat.</summary>
        public static string ModelResourcePath(Breed breed, CoatColor coat) =>
            Folder(breed) + "/" + ExportsFolder + "/" + FileStem(breed) + "_" + KitCoat(breed, coat);

        /// <summary>The low-detail model (exported in the default coat).</summary>
        public static string LodResourcePath(Breed breed) =>
            Folder(breed) + "/" + ExportsFolder + "/" + FileStem(breed) + "_" + LodSuffix;

        /// <summary>The kit's prefix of a level's suffix: <c>lod1</c>, <c>lod2</c>.</summary>
        public const string LevelSuffixPrefix = "lod";

        /// <summary>#975: the model a dog of this coat shows at <paramref name="level"/>: the coat's
        /// own model at 0, the breed's LOD1 or LOD2 (#971, exported in the default coat) above.</summary>
        public static string LevelResourcePath(Breed breed, CoatColor coat, int level) =>
            level == 0
                ? ModelResourcePath(breed, coat)
                : Folder(breed) + "/" + ExportsFolder + "/" + FileStem(breed) + "_" + LevelSuffixPrefix + level;

        /// <summary>#975: a level's fur colour texture for a coat (each level bakes its own atlas).</summary>
        public static string LevelColorTextureName(Breed breed, CoatColor coat, int level) =>
            "dog_fur_" + LevelSuffixPrefix + level + "_" + KitCoat(breed, coat) + "_color";

        /// <summary>The Resources path of <see cref="LevelColorTextureName"/>.</summary>
        public static string LevelColorTextureResourcePath(Breed breed, CoatColor coat, int level) =>
            Folder(breed) + "/" + TexturesFolder + "/" + LevelColorTextureName(breed, coat, level);

        /// <summary>The breed's motion clips file.</summary>
        public static string AnimationResourcePath(Breed breed) =>
            Folder(breed) + "/" + MotionExportsFolder + "/" + FileStem(breed) + "_anim";

        /// <summary>The model's root node: the clips' curve paths start here.</summary>
        public static string ArmatureName(Breed breed) => FileStem(breed) + "_armature";

        /// <summary>The low-detail fur colour texture for a coat. The LOD file
        /// carries only the default coat's, so another coat swaps it in.</summary>
        public static string LodColorTextureName(Breed breed, CoatColor coat) =>
            "dog_fur_" + LodSuffix + "_" + KitCoat(breed, coat) + "_color";

        /// <summary>The Resources path of <see cref="LodColorTextureName"/>.</summary>
        public static string LodColorTextureResourcePath(Breed breed, CoatColor coat) =>
            Folder(breed) + "/" + TexturesFolder + "/" + LodColorTextureName(breed, coat);
    }
}
