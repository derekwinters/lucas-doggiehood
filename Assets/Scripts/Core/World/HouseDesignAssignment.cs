using System;
using Doggiehood.Core.Art;

namespace Doggiehood.Core.World
{
    /// <summary>Which Blender base and colour scheme each house gets (#1110,
    /// docs/specs/world/house-design.md). The four starter houses are fixed to
    /// bases 1-4 in the scheme each base was approved in, never mirrored. A zone
    /// house rolls a base from all 10, a scheme from all 12 and a 50/50 mirror
    /// (#980); the roll is a pure function of
    /// the house id (a seeded RNG, like <see cref="HouseVariantAssignment"/>), so
    /// the lot's pick is the same whenever it is made. GameState makes it when
    /// the tile unlocks and the house keeps it from then on.</summary>
    public static class HouseDesignAssignment
    {
        /// <summary>Scheme ids are 1-based positions in colour-schemes.json.</summary>
        public const int ColonialWhiteSchemeId = 1;
        public const int DoveGraySchemeId = 5;
        public const int CharcoalCraftsmanSchemeId = 6;
        public const int SageCottageSchemeId = 9;

        /// <summary>Starter house id N sits on base N; its scheme is the one that
        /// base was approved in.</summary>
        private static readonly HouseDesign[] StarterDesigns =
        {
            new HouseDesign(1, SageCottageSchemeId),
            new HouseDesign(2, DoveGraySchemeId),
            new HouseDesign(3, ColonialWhiteSchemeId),
            new HouseDesign(4, CharcoalCraftsmanSchemeId),
        };

        private const int FirstStarterHouseId = 1;

        /// <summary>Whether this id is one of the four fixed starter houses.</summary>
        public static bool IsStarter(int houseId) =>
            houseId >= FirstStarterHouseId && houseId < FirstStarterHouseId + StarterDesigns.Length;

        /// <summary>The starter's fixed design, or a zone house's rolled one.</summary>
        public static HouseDesign For(int houseId)
        {
            if (IsStarter(houseId)) return StarterDesigns[houseId - FirstStarterHouseId];

            var rng = new Random(SeedFor(houseId));
            var baseId = rng.Next(HouseBases.FirstBaseId, HouseBases.FirstBaseId + HouseBases.Count);
            var schemeId = rng.Next(HouseBases.FirstSchemeId, HouseBases.FirstSchemeId + HouseBases.SchemeCount);
            // #980: the mirror is a 50/50 roll from the same RNG, drawn after the base
            // and scheme so those picks are unchanged. Starters never get here.
            var mirrored = rng.Next(MirrorRollSides) == MirroredRoll;
            return new HouseDesign(baseId, schemeId, mirrored);
        }

        /// <summary>#980: the mirror roll is a coin flip.</summary>
        private const int MirrorRollSides = 2;
        private const int MirroredRoll = 1;

        /// <summary>A well-mixed seed from the house id, so consecutive ids
        /// spread across every base and scheme. Salted differently from the
        /// Kenney variant roll so the two rolls are independent.</summary>
        private static int SeedFor(int houseId)
        {
            unchecked
            {
                var h = (uint)houseId;
                h ^= SeedSalt;
                h *= FnvPrime;
                h ^= h >> MixShiftA;
                h *= MurmurMultiplier;
                h ^= h >> MixShiftB;
                return (int)h;
            }
        }

        private const uint SeedSalt = 0x9E3779B9u;
        private const uint FnvPrime = 16777619u;
        private const uint MurmurMultiplier = 0x5bd1e995u;
        private const int MixShiftA = 13;
        private const int MixShiftB = 15;
    }
}
