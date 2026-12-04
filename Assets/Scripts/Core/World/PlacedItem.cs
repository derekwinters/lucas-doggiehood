namespace Doggiehood.Core.World
{
    /// <summary>A permanently placed world item from a completed quest (#27).</summary>
    public sealed class PlacedItem
    {
        public int HouseId { get; }
        public string ItemName { get; }

        /// <summary>#929: the name of the dog that asked for the item (a dog's
        /// name is unique in the neighbourhood and is how the save knows it),
        /// so a delivered toy shows that dog's own design and colour. Null only
        /// until an older save's item is given its default owner on load
        /// (<see cref="PlacedItemOwnership.DefaultOwner"/>), or for a house with
        /// no dog.</summary>
        public string OwnerDogName { get; }

        public PlacedItem(int houseId, string itemName, string ownerDogName = null)
        {
            HouseId = houseId;
            ItemName = itemName;
            OwnerDogName = ownerDogName;
        }
    }
}
