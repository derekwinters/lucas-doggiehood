namespace Doggiehood.Core.World
{
    /// <summary>The three upgrade pieces on the fixed path (#778, #771, #817):
    /// level 2 adds the garage, level 3 the deck, level 4 the patio.</summary>
    public enum HousePieceType
    {
        Garage,
        Deck,
        Patio,
    }

    /// <summary>The named attach points of a house (#778): Side and Back are
    /// declared by every base, Patio by the garage piece.</summary>
    public enum HouseAttachKind
    {
        Side,
        Back,
        Patio,
    }
}
