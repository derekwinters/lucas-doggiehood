using System;
using System.Collections.Generic;
using System.Linq;

namespace Doggiehood.Core.Economy
{
    /// <summary>
    /// Which quest types an item may appear in (#190). An item can be
    /// tagged for more than one — e.g. a toy is both find-and-lose and
    /// gift-worthy.
    /// </summary>
    [Flags]
    public enum ItemEligibility
    {
        None = 0,
        Lost = 1 << 0,
        Gift = 1 << 1,
        Decoration = 1 << 2,
    }

    public sealed class CatalogItem
    {
        public string Name { get; }

        /// <summary>Coins to purchase this item. Null for find-only items
        /// (e.g. "puppy") that are never bought, only found.</summary>
        public int? Cost { get; }

        public ItemEligibility Eligibility { get; }

        /// <summary>#949: the kind of thing this is, deciding how many a house
        /// may hold. None for find-only items.</summary>
        public ItemCategory Category { get; }

        public CatalogItem(string name, ItemEligibility eligibility, int? cost = null,
            ItemCategory category = ItemCategory.None)
        {
            Category = category;
            Name = name;
            Eligibility = eligibility;
            Cost = cost;
        }

        public bool IsEligibleFor(ItemEligibility tag)
        {
            return (Eligibility & tag) != 0;
        }
    }

    /// <summary>
    /// Central item catalog (#62, #190): the single source of truth for
    /// every world item. Each entry carries its price (purchasable items
    /// only) and the quest types it's eligible for; quest pools are queries
    /// over this list rather than hand-maintained parallel arrays.
    /// </summary>
    public static class ItemCatalog
    {
        /// <summary>#318: the catalog name of the fence — a Premium-tier
        /// (100-coin) Gift-tagged purchase. Shared so the quest engine
        /// (skip-delivery on accept) and fence-visibility source
        /// (<see cref="Doggiehood.Core.World.LotFence"/>) key off the same
        /// string as this catalog entry rather than duplicating the literal
        /// (#161).</summary>
        public const string FenceItemName = "fence";

        /// <summary>#463: the catalog name of the lost-puppy subject — a
        /// find-only (null-cost) Lost-tagged entry. Shared so the quest engine
        /// can exclude it from a puppy dog's Lost pool (a puppy can't lose its
        /// own puppy) keying off the same string as this catalog entry rather
        /// than duplicating the literal (#161).</summary>
        public const string PuppyItemName = "puppy";

        /// <summary>#740: the catalog name of the backyard pool — a Gift-tagged
        /// purchase whose delivery leaves a permanent yard object. Shared so
        /// Core world code (the pool-visibility gate,
        /// <see cref="Doggiehood.Core.World.PoolPlacement.HasPool"/>) keys off
        /// the same string as this catalog entry rather than duplicating the
        /// literal (#161), exactly as <see cref="FenceItemName"/> does.</summary>
        public const string PoolItemName = "pool";

        /// <summary>#928: the catalog names of the toy and the ball, shared so
        /// the play-item model lookup (<see cref="Doggiehood.Core.Art.PlayItemModels"/>)
        /// keys off the same strings as these entries (#161).</summary>
        public const string ToyItemName = "toy";
        public const string BallItemName = "ball";

        /// <summary>#929: the chew bone's catalog name, shared with its model
        /// lookup and its toy slot (#161).</summary>
        public const string ChewBoneItemName = "chew bone";

        /// <summary>#318: fence cost — a Premium-tier purchase (100 coins),
        /// above the starter 30-50 gift band. Named rather than a bare literal
        /// (#161).</summary>
        public const int FenceCost = 100;

        public static IReadOnlyList<CatalogItem> Items { get; } = new[]
        {
            new CatalogItem(ToyItemName, ItemEligibility.Lost | ItemEligibility.Gift, 30, ItemCategory.Toy),
            new CatalogItem(BallItemName, ItemEligibility.Lost | ItemEligibility.Gift, 30, ItemCategory.Toy),
            new CatalogItem(ChewBoneItemName, ItemEligibility.Gift, 35, ItemCategory.Toy),
            new CatalogItem(PoolItemName, ItemEligibility.Gift, 50, ItemCategory.Pool),
            new CatalogItem("bed", ItemEligibility.Decoration, 40, ItemCategory.Comfort),
            new CatalogItem("cushion", ItemEligibility.Decoration, 30, ItemCategory.Comfort),
            new CatalogItem("blanket", ItemEligibility.Decoration, 30, ItemCategory.Comfort),
            new CatalogItem(PuppyItemName, ItemEligibility.Lost),
            // #318: the fence-purchase quest subject. Reuses the existing Gift
            // eligibility tag (no new 4th tag); its Premium price gates it into
            // the rotation only once the neighborhood reaches ~10 dogs.
            new CatalogItem(FenceItemName, ItemEligibility.Gift, FenceCost, ItemCategory.Fence),
        };

        public static CatalogItem Get(string name)
        {
            foreach (var item in Items)
            {
                if (item.Name == name)
                {
                    return item;
                }
            }

            throw new ArgumentException($"No catalog item named '{name}'.", nameof(name));
        }

        /// <summary>#949: the category of the named item, or
        /// <see cref="ItemCategory.None"/> for a name not in the catalog, so a
        /// stale saved item can never break a limit check or a load.</summary>
        public static ItemCategory CategoryOf(string name)
        {
            foreach (var item in Items)
            {
                if (item.Name == name)
                {
                    return item.Category;
                }
            }

            return ItemCategory.None;
        }

        /// <summary>The subject pool for a quest type: every catalog item
        /// tagged with <paramref name="tag"/>, and nothing else. Adding a
        /// new catalog entry with this tag makes it show up here
        /// automatically — no separate list to update.</summary>
        public static IReadOnlyList<string> NamesEligibleFor(ItemEligibility tag)
        {
            return Items.Where(i => i.IsEligibleFor(tag)).Select(i => i.Name).ToList();
        }
    }
}
