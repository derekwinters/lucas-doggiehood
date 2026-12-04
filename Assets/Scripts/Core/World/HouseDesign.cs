using System;
using System.Globalization;

namespace Doggiehood.Core.World
{
    /// <summary>Which Blender base and colour scheme a house is (#1110).
    /// Stored on the house (<see cref="House.BaseId"/>, <see cref="House.SchemeId"/>)
    /// and, before a zone lot is built, on its unlocked lot.</summary>
    public readonly struct HouseDesign : IEquatable<HouseDesign>
    {
        private const int HashPrime = 31;

        public int BaseId { get; }
        public int SchemeId { get; }

        public HouseDesign(int baseId, int schemeId)
        {
            BaseId = baseId;
            SchemeId = schemeId;
        }

        public bool Equals(HouseDesign other) => BaseId == other.BaseId && SchemeId == other.SchemeId;

        public override bool Equals(object obj) => obj is HouseDesign o && Equals(o);

        public override int GetHashCode()
        {
            unchecked
            {
                return BaseId * HashPrime + SchemeId;
            }
        }

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "base {0}, scheme {1}", BaseId, SchemeId);
    }
}
