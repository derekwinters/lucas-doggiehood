using System;
using System.Collections.Generic;
using Doggiehood.Core.Art;

namespace Doggiehood.Core.Dogs
{
    /// <summary>
    /// #921: what a swimming dog's body needs to know about its breed. The
    /// kit's Swim clip is checked against a breed-relative water line (the
    /// head and nose stay above it every frame), so a swimming dog's pivot
    /// sits that far below the water surface. The nose and tail reach — how
    /// far the model extends forward and back from its pivot — keep the whole
    /// dog inside the pool's interior. All figures are as built, in metres,
    /// mirrored from each breed's exports (and checked against them by a Core
    /// test); the in-game figures scale with <see cref="DogSizes"/>.
    /// </summary>
    public static class DogSwimBodies
    {
        // art-source/blender/dogs/<folder>/motion/exports/*_anim_clips.json
        // (clips.Swim.water_line_m).
        private static readonly Dictionary<Breed, float> BuiltWaterLines = new Dictionary<Breed, float>
        {
            { Breed.GermanShepherd, 0.96f },
            { Breed.GoldenRetriever, 0.96f },
            { Breed.Labrador, 0.96f },
            { Breed.Dalmatian, 0.96f },
            { Breed.Beagle, 0.648f },
            { Breed.Puggle, 0.5886f },
            { Breed.Frenchton, 0.5886f },
            { Breed.FrenchBulldog, 0.522f },
            { Breed.Chihuahua, 0.452f },
        };

        // The largest and smallest Z (glTF: front +Z) of any vertex of the
        // breed's default-coat model, art-source/blender/dogs/<folder>/exports.
        private static readonly Dictionary<Breed, float> BuiltNoseReaches = new Dictionary<Breed, float>
        {
            { Breed.GermanShepherd, 0.7567f },
            { Breed.GoldenRetriever, 0.7406f },
            { Breed.Labrador, 0.7159f },
            { Breed.Dalmatian, 0.7395f },
            { Breed.Beagle, 0.5719f },
            { Breed.Puggle, 0.494f },
            { Breed.Frenchton, 0.4903f },
            { Breed.FrenchBulldog, 0.4248f },
            { Breed.Chihuahua, 0.3866f },
        };

        private static readonly Dictionary<Breed, float> BuiltTailReaches = new Dictionary<Breed, float>
        {
            { Breed.GermanShepherd, 1.0665f },
            { Breed.GoldenRetriever, 1.1859f },
            { Breed.Labrador, 1.1161f },
            { Breed.Dalmatian, 1.185f },
            { Breed.Beagle, 0.7042f },
            { Breed.Puggle, 0.5801f },
            { Breed.Frenchton, 0.6045f },
            { Breed.FrenchBulldog, 0.4756f },
            { Breed.Chihuahua, 0.3933f },
        };

        /// <summary>The Swim clip's water line above the pivot, as built.</summary>
        public static float BuiltWaterLine(Breed breed) => Lookup(BuiltWaterLines, breed);

        /// <summary>How far the model reaches forward of its pivot, as built.</summary>
        public static float BuiltNoseReach(Breed breed) => Lookup(BuiltNoseReaches, breed);

        /// <summary>How far the model reaches behind its pivot, as built.</summary>
        public static float BuiltTailReach(Breed breed) => Lookup(BuiltTailReaches, breed);

        /// <summary>The water line of an adult of this breed in the game.
        /// Puppies don't swim (#921), so only the adult size is given.</summary>
        public static float WaterLine(Breed breed) => BuiltWaterLine(breed) * AdultScale(breed);

        /// <summary>The adult's nose reach in the game.</summary>
        public static float NoseReach(Breed breed) => BuiltNoseReach(breed) * AdultScale(breed);

        /// <summary>The adult's tail reach in the game.</summary>
        public static float TailReach(Breed breed) => BuiltTailReach(breed) * AdultScale(breed);

        private static float AdultScale(Breed breed) => DogSizes.Scale(breed, isPuppy: false);

        private static float Lookup(Dictionary<Breed, float> table, Breed breed)
        {
            if (!table.TryGetValue(breed, out var value))
            {
                throw new ArgumentOutOfRangeException(nameof(breed), breed, "no swim figures for this breed");
            }

            return value;
        }
    }
}
