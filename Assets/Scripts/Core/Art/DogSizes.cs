using System;
using System.Collections.Generic;
using Doggiehood.Core.Dogs;

namespace Doggiehood.Core.Art
{
    /// <summary>
    /// The game scale of each breed's model (#922). The breeds are built at
    /// their real relative sizes; in the game the range is compressed so a
    /// small dog stays easy to see and tap.
    ///
    /// <b>Invariant — dog sizes keep their breed order, and the smallest adult
    /// breed is never less than <see cref="MinHeightRatio"/> of the tallest's
    /// height.</b> Back heights are mapped linearly from [shortest, tallest]
    /// built onto [<see cref="MinHeightRatio"/> × tallest, tallest], so the
    /// tallest breed stays as built and the ratio is the one tunable.
    /// </summary>
    public static class DogSizes
    {
        /// <summary>The smallest adult's back height as a fraction of the
        /// tallest's (Derek, 2026-11-26).</summary>
        public const float MinHeightRatio = 0.8f;

        /// <summary>A puppy's size as a fraction of its own breed's adult.</summary>
        public const float PuppyScale = 0.55f;

        // Built back heights in metres, from each breed's
        // art-source/blender/dogs/<folder>/exports/dog_stats.json
        // (measurements_m.back_height).
        private static readonly Dictionary<Breed, float> BuiltBackHeights = new Dictionary<Breed, float>
        {
            { Breed.GermanShepherd, 1.053f },
            { Breed.Labrador, 1.035f },
            { Breed.GoldenRetriever, 1.034f },
            { Breed.Dalmatian, 1.028f },
            { Breed.Beagle, 0.703f },
            { Breed.Puggle, 0.644f },
            { Breed.Frenchton, 0.639f },
            { Breed.FrenchBulldog, 0.582f },
            { Breed.Chihuahua, 0.472f },
        };

        private static readonly float TallestBuilt = Extreme(Math.Max);
        private static readonly float ShortestBuilt = Extreme(Math.Min);

        private static float Extreme(Func<float, float, float> pick)
        {
            var result = float.NaN;
            foreach (var height in BuiltBackHeights.Values)
            {
                result = float.IsNaN(result) ? height : pick(result, height);
            }

            return result;
        }

        /// <summary>The breed's back height as built, in metres.</summary>
        public static float BuiltBackHeight(Breed breed)
        {
            if (!BuiltBackHeights.TryGetValue(breed, out var height))
            {
                throw new ArgumentOutOfRangeException(nameof(breed), breed, "no built height for this breed");
            }

            return height;
        }

        /// <summary>The adult's back height in the game, in metres.</summary>
        public static float AdultBackHeight(Breed breed)
        {
            var t = (BuiltBackHeight(breed) - ShortestBuilt) / (TallestBuilt - ShortestBuilt);
            return TallestBuilt * (MinHeightRatio + (1f - MinHeightRatio) * t);
        }

        /// <summary>The uniform scale an adult of this breed renders at.</summary>
        public static float AdultScale(Breed breed) => AdultBackHeight(breed) / BuiltBackHeight(breed);

        /// <summary>The uniform scale a dog of this breed renders at.</summary>
        public static float Scale(Breed breed, bool isPuppy) =>
            AdultScale(breed) * (isPuppy ? PuppyScale : 1f);
    }
}
