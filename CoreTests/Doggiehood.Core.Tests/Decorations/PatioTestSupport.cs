using System.Linq;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Tests.Decorations
{
    /// <summary>#967: a decoration request is only offered to a house with its
    /// patio, so tests of the request raise the house to the patio's level first,
    /// for free (no coins move).</summary>
    internal static class PatioTestSupport
    {
        public static void GivePatio(GameState state, int houseId)
        {
            var house = state.Houses.First(h => h.Id == houseId);
            while (house.Level < HousePieces.LevelAddingPiece(HousePieceType.Patio))
            {
                house.RaiseLevel();
            }
        }
    }
}
