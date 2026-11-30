using System;

namespace Doggiehood.Core.Economy
{
    /// <summary>#949: the kind of thing a purchasable catalog item is, which
    /// decides how many of it one house may hold
    /// (<see cref="ItemCategoryLimits"/>). Find-only items have
    /// <see cref="None"/>.</summary>
    public enum ItemCategory
    {
        None = 0,
        Pool = 1,
        Fence = 2,
        Comfort = 3,
        Toy = 4,
    }

    /// <summary>
    /// #949: the fixed per-house limit for each <see cref="ItemCategory"/>
    /// (Derek, 2026-11-29): a flat count, not a value budget, and it does not
    /// grow with house level. Housemates share one yard, so the limit is per
    /// house, not per dog.
    ///
    /// <para><b>Invariant — a house never holds more than a category's
    /// limit</b>, whether owned, on its way, or loaded from a save.</para>
    /// </summary>
    public static class ItemCategoryLimits
    {
        public const int PoolPerHouse = 1;
        public const int FencePerHouse = 1;
        public const int ComfortPerHouse = 1;

        /// <summary>Fits inside the 6 toy slots each lot reserves (#978).</summary>
        public const int ToysPerHouse = 3;

        /// <summary>How many items of <paramref name="category"/> one house may
        /// hold. <see cref="ItemCategory.None"/> is unlimited.</summary>
        public static int PerHouse(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Pool:
                    return PoolPerHouse;
                case ItemCategory.Fence:
                    return FencePerHouse;
                case ItemCategory.Comfort:
                    return ComfortPerHouse;
                case ItemCategory.Toy:
                    return ToysPerHouse;
                default:
                    return int.MaxValue;
            }
        }
    }
}
