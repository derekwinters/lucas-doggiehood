using System;
using System.Globalization;

namespace Doggiehood.Core.World
{
    /// <summary>Which Blender base and colour scheme a house is (#1110), and
    /// whether it is mirrored left to right (#980).
    /// Stored on the house (<see cref="House.BaseId"/>, <see cref="House.SchemeId"/>,
    /// <see cref="House.Mirrored"/>) and, before a zone lot is built, on its unlocked lot.</summary>
    public readonly struct HouseDesign : IEquatable<HouseDesign>
    {
        private const int HashPrime = 31;
        private const int MirroredHash = 1;

        public int BaseId { get; }
        public int SchemeId { get; }

        /// <summary>#980: whether the house is mirrored, so its garage, deck and patio
        /// sit on the other side of it. Never true for a starter house.</summary>
        public bool Mirrored { get; }

        public HouseDesign(int baseId, int schemeId, bool mirrored = false)
        {
            BaseId = baseId;
            SchemeId = schemeId;
            Mirrored = mirrored;
        }

        public bool Equals(HouseDesign other) =>
            BaseId == other.BaseId && SchemeId == other.SchemeId && Mirrored == other.Mirrored;

        public override bool Equals(object obj) => obj is HouseDesign o && Equals(o);

        public override int GetHashCode()
        {
            unchecked
            {
                return (BaseId * HashPrime + SchemeId) * HashPrime + (Mirrored ? MirroredHash : 0);
            }
        }

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "base {0}, scheme {1}{2}", BaseId, SchemeId,
                Mirrored ? ", mirrored" : string.Empty);
    }
}
