using Doggiehood.Core.Art;

namespace Doggiehood.Core.World
{
    /// <summary>The named migration for a save that predates saved base and scheme
    /// lines (#779): such a save knows only a house level and a Kenney kit ladder,
    /// so the ladder becomes the base and the scheme is picked from the house id.
    /// Both are pure functions, so a migrated house is the same on every load.</summary>
    public static class HouseDesignMigration
    {
        /// <summary>The garage level a fenced house is raised to for free, since a
        /// fence now needs a garage (#907).</summary>
        public const int FencedHouseMinimumLevel = 2;

        public const string FenceItemName = "fence";

        /// <summary>Ladder N (1-5) maps to base N. Zone houses carry their rolled
        /// ladder; a starter house's ladder was its own id (the retired Kenney
        /// ladders, #789).</summary>
        public static int BaseForLadder(int ladderId)
        {
            return IsKnownBase(ladderId) ? ladderId : HouseBases.FirstBaseId;
        }

        public static int BaseForHouse(House house)
        {
            return BaseForLadder(house.Variant.HasValue ? house.Variant.Value.LadderId : house.Id);
        }

        /// <summary>A scheme from the house id alone: consecutive ids walk the
        /// schemes in turn, so neighbours differ and every scheme gets used.</summary>
        public static int SchemeForHouse(int houseId)
        {
            var offset = ((houseId - HouseBases.FirstSchemeId) % HouseBases.SchemeCount + HouseBases.SchemeCount)
                % HouseBases.SchemeCount;
            return HouseBases.FirstSchemeId + offset;
        }

        public static bool IsKnownBase(int baseId) =>
            baseId >= HouseBases.FirstBaseId && baseId <= HouseBases.Count;

        public static bool IsKnownScheme(int schemeId) =>
            schemeId >= HouseBases.FirstSchemeId && schemeId <= HouseBases.SchemeCount;
    }
}
