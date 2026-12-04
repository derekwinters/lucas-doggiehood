using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Economy;

namespace Doggiehood.Core.World
{
    /// <summary>#929: one delivered toy, ball or chew bone standing in its back yard.</summary>
    public readonly struct DeliveredToy
    {
        public DeliveredToy(int houseId, string itemName, string ownerDogName, GridPoint position, float yawDegrees)
        {
            HouseId = houseId;
            ItemName = itemName;
            OwnerDogName = ownerDogName;
            Position = position;
            YawDegrees = yawDegrees;
        }

        public int HouseId { get; }

        /// <summary>The <see cref="ItemCatalog"/> name: toy, ball or chew bone.</summary>
        public string ItemName { get; }

        /// <summary>The dog that asked for it, whose toy design or ball colour it shows.</summary>
        public string OwnerDogName { get; }

        /// <summary>Where it stands on the lawn: its kind's toy slot's centre.</summary>
        public GridPoint Position { get; }

        /// <summary>Its world yaw: turned with its lot, like the house.</summary>
        public float YawDegrees { get; }
    }

    /// <summary>
    /// #929: where a house's delivered toys stand. Each toy kind has its own
    /// fixed slot among the lot's reserved toy slots (#978), in catalog order,
    /// so a toy never searches for space and delivering, losing or wearing out
    /// one toy never moves another. Derived from the saved
    /// <see cref="PlacedItem"/>s on every build; nothing of it is saved.
    /// <b>Invariant — a delivered toy is always in its own dog's back yard,
    /// and never overlaps the house, the fence, the pool or another yard
    /// object</b>: the lot layout keeps every toy slot clear of them.
    /// </summary>
    public static class ToyPlacement
    {
        private static readonly IReadOnlyList<string> ToyKinds = ItemCatalog.Items
            .Where(item => item.Category == ItemCategory.Toy)
            .Select(item => item.Name)
            .ToList();

        /// <summary>The toy slot <paramref name="itemName"/> takes: its place
        /// among the catalog's toy category. Null for anything that is not a toy.</summary>
        public static int? SlotIndexFor(string itemName)
        {
            for (var i = 0; i < ToyKinds.Count; i++)
            {
                if (ToyKinds[i] == itemName)
                {
                    return i;
                }
            }

            return null;
        }

        /// <summary>
        /// The delivered toys in <paramref name="lot"/>'s back yard: one per
        /// owned toy item, at its kind's slot. A toy still waiting out its
        /// parcel's beat at the front door (<paramref name="arrivals"/>) is
        /// left out until the beat ends.
        /// </summary>
        public static IReadOnlyList<DeliveredToy> ToysFor(HouseLot lot, GameState state, ToyArrivals arrivals = null)
        {
            if (lot == null) throw new ArgumentNullException(nameof(lot));
            if (state == null) throw new ArgumentNullException(nameof(state));

            var owned = state.PlacedItems
                .Where(item => item.HouseId == lot.HouseId && SlotIndexFor(item.ItemName).HasValue)
                .Where(item => arrivals == null || !arrivals.IsArriving(item.HouseId, item.ItemName))
                .ToList();
            if (owned.Count == 0)
            {
                return Array.Empty<DeliveredToy>();
            }

            var site = HouseSite.For(lot, state);
            return owned
                .Select(item => new DeliveredToy(item.HouseId, item.ItemName, item.OwnerDogName,
                    site.ToySlots[SlotIndexFor(item.ItemName).Value], site.YawDegrees))
                .ToList();
        }
    }
}
