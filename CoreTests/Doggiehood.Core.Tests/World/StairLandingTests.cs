using System.Linq;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#967: the deck-stair landing on the patio and the paver height,
    /// pinned to art-source/blender/bases_stats.json so a comfort item can be
    /// kept off the landing without Core and Blender drifting apart.</summary>
    public class StairLandingTests
    {
        private const float JsonTolerance = 0.011f;
        private static readonly int[] AllBases = Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count).ToArray();

        [Test]
        public void TheLanding_IsTheStairBandAtEachBasesSolvedStairPosition_AcrossThePatio()
        {
            var stats = HousePieceFootprintTests.LoadStats();
            foreach (var baseId in AllBases)
            {
                var deckStats = stats.GetProperty(baseId.ToString()).GetProperty("pieces").GetProperty("deck");
                var deck = HousePieces.Get(baseId, HousePieceType.Deck).Footprint;
                var patio = HousePieces.Get(baseId, HousePieceType.Patio).Footprint;
                var landing = HousePieces.StairLanding(baseId);

                // stair_y is measured from the deck's attach point, the deck's house-side edge.
                var stairCentre = deck.MinY + deckStats.GetProperty("stair_y").GetSingle();
                Assert.AreEqual(deckStats.GetProperty("stair_width").GetSingle(), HousePieces.DeckStairWidth, JsonTolerance);
                Assert.AreEqual(stairCentre, (landing.MinY + landing.MaxY) / 2f, JsonTolerance, $"base {baseId}");
                Assert.AreEqual(HousePieces.DeckStairWidth, landing.MaxY - landing.MinY, JsonTolerance, $"base {baseId}");
                Assert.AreEqual(patio.MinX, landing.MinX, JsonTolerance, $"base {baseId}");
                Assert.AreEqual(patio.MaxX, landing.MaxX, JsonTolerance, $"base {baseId}");
            }
        }

        [Test]
        public void TheLanding_MirrorsWithTheHouse()
        {
            foreach (var baseId in AllBases)
            {
                var plain = HousePieces.StairLanding(baseId);
                var mirrored = HousePieces.StairLanding(baseId, true);
                Assert.AreEqual(-plain.MaxX, mirrored.MinX, JsonTolerance, $"base {baseId}");
                Assert.AreEqual(-plain.MinX, mirrored.MaxX, JsonTolerance, $"base {baseId}");
                Assert.AreEqual(plain.MinY, mirrored.MinY, JsonTolerance, $"base {baseId}");
            }
        }

        [Test]
        public void ThePaverTop_IsThePatioHeightInTheExports()
        {
            var stats = HousePieceFootprintTests.LoadStats();
            foreach (var baseId in AllBases)
            {
                var patio = stats.GetProperty(baseId.ToString()).GetProperty("pieces").GetProperty("patio");
                Assert.AreEqual(patio.GetProperty("height").GetSingle(), HousePieces.PatioHeight, JsonTolerance);
            }
        }
    }
}
