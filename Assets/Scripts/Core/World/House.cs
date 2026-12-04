using Doggiehood.Core.Art;

namespace Doggiehood.Core.World
{
    /// <summary>A house in the neighborhood, keyed to its lot (#38).</summary>
    public sealed class House
    {
        /// <summary>The level every newly built house starts at (#57).
        /// The full upgrade path (levels 2-4, upgrade costs, decoration-slot
        /// caps) is #59's job — this only pins the starting value so a
        /// house built via GameState.TryBuildHouse can commit to "level 1"
        /// now, per docs/specs/expansion.md#house-leveling.</summary>
        public const int InitialLevel = 1;

        public int Id { get; }
        public Quadrant Quadrant { get; }

        /// <summary>
        /// Whether this house has no dog living in it yet (#58). A freshly
        /// built house starts vacant and stays that way until #54's
        /// move-in system fills it (<see cref="MarkOccupied"/>) — the only
        /// place this flips. Defaults to true so "a newly built house" is
        /// vacant with no extra ceremony; GameState.CreateNew's 4 starting
        /// houses pass isVacant: false since their dogs (#63) already live
        /// there.
        /// </summary>
        public bool IsVacant { get; private set; }

        /// <summary>This house's current level (#59). A house is built at
        /// <see cref="InitialLevel"/> and climbs one level at a time via
        /// <see cref="RaiseLevel"/> — the max-level ceiling and coin cost of
        /// each step live on the validated upgrade path
        /// (GameState.TryUpgradeHouse / Expansion.HouseUpgradeNumbers), not
        /// here. Level adds no decoration slots (#968): a house holds one
        /// comfort item at any level, per docs/specs/expansion.md#house-leveling.</summary>
        public int Level { get; private set; }

        /// <summary>
        /// This zone-built house's rolled art identity (#299): which of the
        /// five ladders it renders through and which generated palette tint
        /// multiplies over it (<see cref="HouseVariant"/>). Assigned once at
        /// build (<see cref="GameState.TryBuildHouse"/>) from
        /// <see cref="HouseVariantAssignment"/> and never re-rolled — leveling
        /// swaps the mesh within the same ladder. Null for the four starting
        /// houses (ids 1-4). #789: the Kenney ladders are retired, so this is a
        /// migration-only record (#779 maps ladder N to base N).
        /// </summary>
        public HouseVariant? Variant { get; }

        /// <summary>Which of the 10 bases (<see cref="HouseBases"/>) this house
        /// is built on (#777). GameState sets it from
        /// <see cref="HouseDesignAssignment"/> (#1110) and #779 saves it; the
        /// constructor's default only serves callers that don't care.</summary>
        public int BaseId { get; }

        /// <summary>This house's colour scheme id (#777), set alongside
        /// <see cref="BaseId"/> by <see cref="HouseDesignAssignment"/> (#1110).</summary>
        public int SchemeId { get; }

        /// <summary>#980: whether this house is mirrored left to right, so its garage,
        /// deck and patio sit on its other side. A zone house takes it from the roll
        /// its lot made at tile unlock and keeps it for good; a starter is never
        /// mirrored. The lot layout reads it (never the side street).</summary>
        public bool Mirrored { get; }

        public House(int id, Quadrant quadrant, bool isVacant = true, int level = InitialLevel,
            HouseVariant? variant = null, int baseId = HouseBases.FirstBaseId,
            int schemeId = HouseBases.FirstSchemeId, bool mirrored = false)
        {
            BaseId = baseId;
            SchemeId = schemeId;
            Mirrored = mirrored;
            Id = id;
            Quadrant = quadrant;
            IsVacant = isVacant;
            Level = level;
            Variant = variant;
        }

        /// <summary>A household has moved in (#54) — vacancy never
        /// reverses from here (there is no "move out").</summary>
        public void MarkOccupied()
        {
            IsVacant = false;
        }

        /// <summary>#704: the load-time repair for an occupied-but-empty house
        /// — a house a legacy save recorded as occupied while the household
        /// that filled it was never persisted. Marking it vacant again is the
        /// only way it can ever receive a move-in (occupancy only ever
        /// considers vacant houses), so without this the house is permanently
        /// dead. This is NOT a "move out": no gameplay path calls it — only
        /// <see cref="GameState.VacateHousesWithNoResidents"/>, from the save
        /// load, and only for a house nobody lives in.</summary>
        public void MarkVacant()
        {
            IsVacant = true;
        }

        /// <summary>Upgrades this house one level (#59). Like
        /// <see cref="MarkOccupied"/> this is a bare one-way mutation: the
        /// max-level ceiling and the coin cost of the step are enforced by
        /// the caller (GameState.TryUpgradeHouse, using
        /// Expansion.HouseUpgradeNumbers), so a level only ever climbs
        /// through that validated path — never past its cap.</summary>
        public void RaiseLevel()
        {
            Level += 1;
        }
    }
}
