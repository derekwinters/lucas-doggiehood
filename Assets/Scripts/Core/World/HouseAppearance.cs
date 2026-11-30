using System;
using System.Collections.Generic;

namespace Doggiehood.Core.World
{
    /// <summary>What a house looks like right now (#777), resolved purely
    /// from Core state: its base, colour scheme and build state. The view
    /// draws this and never decides on its own. Installed pieces join in #778.</summary>
    public readonly struct HouseAppearance : IEquatable<HouseAppearance>
    {
        public int BaseId { get; }
        public int SchemeId { get; }
        public HouseBuildState BuildState { get; }
        public int Level { get; }

        public HouseAppearance(int baseId, int schemeId, HouseBuildState buildState, int level = House.InitialLevel)
        {
            Level = level;
            BaseId = baseId;
            SchemeId = schemeId;
            BuildState = buildState;
        }

        /// <summary>The base's framing model while vacant, its finished
        /// (level 1) model once occupied.</summary>
        public string ModelName
        {
            get
            {
                var part = HouseBases.Get(BaseId);
                return BuildState == HouseBuildState.Framing ? part.FramingModelName : part.FinishedModelName;
            }
        }

        /// <summary>The pieces the house has: the first Level-1 of the fixed path
        /// (garage, deck, patio), derived from the level (#778).</summary>
        public IReadOnlyList<HousePiece> InstalledPieces => HousePieces.InstalledAt(BaseId, Level);

        public static HouseAppearance Resolve(House house)
        {
            if (house == null) throw new ArgumentNullException(nameof(house));
            var state = house.IsVacant ? HouseBuildState.Framing : HouseBuildState.Finished;
            return new HouseAppearance(house.BaseId, house.SchemeId, state, house.Level);
        }

        public bool Equals(HouseAppearance other) =>
            BaseId == other.BaseId && SchemeId == other.SchemeId && BuildState == other.BuildState && Level == other.Level;

        public override bool Equals(object obj) => obj is HouseAppearance o && Equals(o);

        public override int GetHashCode() => HashCode(HashCode(BaseId, SchemeId, (int)BuildState), Level, 0);

        private static int HashCode(int a, int b, int c)
        {
            unchecked
            {
                int h = a;
                h = h * HashPrime + b;
                h = h * HashPrime + c;
                return h;
            }
        }

        private const int HashPrime = 31;
    }
}
