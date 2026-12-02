using Doggiehood.Core.World;

namespace Doggiehood.Core.Decorations
{
    /// <summary>
    /// A yard decoration (#45). Always scoped to exactly one house's yard
    /// (#46) — there is deliberately no way to target streets or common
    /// spaces. Placement position is assigned automatically (#48).
    /// </summary>
    public sealed class Decoration
    {
        public string ItemName { get; }
        public int HouseId { get; }
        public GridPoint YardPosition { get; }

        /// <summary>#932: the colour a comfort item was delivered in
        /// (<see cref="Art.ComfortItemModels"/>), picked once on delivery and
        /// kept in the save. Null for an item with no model.</summary>
        public string ColourId { get; }

        public Decoration(string itemName, int houseId, GridPoint yardPosition, string colourId = null)
        {
            ItemName = itemName;
            HouseId = houseId;
            YardPosition = yardPosition;
            ColourId = colourId;
        }
    }
}
