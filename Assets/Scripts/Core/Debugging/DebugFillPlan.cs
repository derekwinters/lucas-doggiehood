using System.Collections.Generic;
using Doggiehood.Core.Art;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Debugging
{
    /// <summary>One lot the debug fill action puts a level-4 house on (#910).</summary>
    public readonly struct DebugFillEntry
    {
        public DebugFillEntry(HouseLot lot, House house, bool replacesBuiltHouse)
        {
            Lot = lot;
            House = house;
            ReplacesBuiltHouse = replacesBuiltHouse;
        }

        public HouseLot Lot { get; }

        /// <summary>A detached, level-4 <see cref="World.House"/> for the lot — never
        /// a member of <see cref="GameState.Houses"/>, so rendering it cannot change
        /// what is saved.</summary>
        public House House { get; }

        /// <summary>True when the lot already has a built house (to be re-rendered at
        /// level 4); false when the lot is empty.</summary>
        public bool ReplacesBuiltHouse { get; }
    }

    /// <summary>
    /// #910: the plan behind the debug "fill lots with level-4 houses" action
    /// (docs/specs/ui/debug-performance-readout.md), so a "full neighborhood" can be
    /// measured on a phone without playing to it.
    ///
    /// <para><b>Invariant — the fill never changes the save.</b> The plan is
    /// computed from <see cref="GameState"/> without writing to it, and every house
    /// in it is a detached copy: nothing is built, charged or levelled in the real
    /// state, so the autosave keeps writing exactly what the player earned. The
    /// Unity layer only renders these houses over the world.</para>
    /// </summary>
    public static class DebugFillPlan
    {
        /// <summary>The level every filled house is shown at — the top of the
        /// upgrade ladder.</summary>
        public static int TargetLevel => HouseUpgradeNumbers.MaxLevel;

        /// <summary>One entry per unlocked lot whose house is below
        /// <see cref="TargetLevel"/> (or missing): the four starting lots first, then
        /// each unlocked tile's lots in unlock order.</summary>
        public static IReadOnlyList<DebugFillEntry> Compute(GameState state)
        {
            var entries = new List<DebugFillEntry>();

            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                AddEntry(entries, state, lot);
            }

            foreach (var coordinate in state.UnlockedTiles)
            {
                foreach (var lot in state.LotsForUnlockedTile(coordinate))
                {
                    AddEntry(entries, state, lot);
                }
            }

            return entries;
        }

        private static void AddEntry(List<DebugFillEntry> entries, GameState state, HouseLot lot)
        {
            House built = null;
            foreach (var house in state.Houses)
            {
                if (house.Id == lot.HouseId)
                {
                    built = house;
                    break;
                }
            }

            if (built != null && built.Level >= TargetLevel)
            {
                return;
            }

            var filled = built != null
                ? new House(built.Id, built.Quadrant, built.IsVacant, TargetLevel, built.Variant, built.BaseId, built.SchemeId,
                    built.Mirrored)
                : new House(lot.HouseId, lot.Quadrant, isVacant: false, level: TargetLevel, variant: VariantFor(state, lot.HouseId));

            entries.Add(new DebugFillEntry(lot, filled, built != null));
        }

        private static HouseVariant VariantFor(GameState state, int houseId)
        {
            return state.AssignedLotVariants.TryGetValue(houseId, out var assigned)
                ? assigned
                : HouseVariantAssignment.ForHouse(houseId);
        }
    }
}
