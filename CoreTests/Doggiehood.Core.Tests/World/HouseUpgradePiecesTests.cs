using System.Linq;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#778: GameState.TryUpgradeHouse installs the next piece on the
    /// fixed path; costs and slots are unchanged.</summary>
    public class HouseUpgradePiecesTests
    {
        private static GameState NewState()
        {
            var state = GameState.CreateNew();
            state.SetTargetMap(FrontierTestWorld.LoadAuthoredTargetMap());
            return state;
        }

        [Test]
        public void UpgradingToLevel2_3_4_InstallsGarageDeckPatioInOrder()
        {
            var state = NewState();
            state.Wallet.Deposit(HouseUpgradeNumbers.CostToLevel2 + HouseUpgradeNumbers.CostToLevel3 + HouseUpgradeNumbers.CostToLevel4);
            var house = state.Houses.First();
            Assert.IsEmpty(HouseAppearance.Resolve(house).InstalledPieces);

            Assert.IsTrue(state.TryUpgradeHouse(house.Id));
            CollectionAssert.AreEqual(new[] { HousePieceType.Garage }, HouseAppearance.Resolve(house).InstalledPieces.Select(p => p.Type));
            Assert.IsTrue(state.TryUpgradeHouse(house.Id));
            CollectionAssert.AreEqual(new[] { HousePieceType.Garage, HousePieceType.Deck }, HouseAppearance.Resolve(house).InstalledPieces.Select(p => p.Type));
            Assert.IsTrue(state.TryUpgradeHouse(house.Id));
            CollectionAssert.AreEqual(new[] { HousePieceType.Garage, HousePieceType.Deck, HousePieceType.Patio }, HouseAppearance.Resolve(house).InstalledPieces.Select(p => p.Type));
        }

        [Test]
        public void EveryBase_InstallsThePathInOrder_ThroughItsAppearance()
        {
            foreach (var baseId in Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count))
            {
                for (var level = 1; level <= 4; level++)
                {
                    var house = new House(100 + baseId, Quadrant.NorthEast, isVacant: false, level: level, baseId: baseId);
                    var names = HouseAppearance.Resolve(house).InstalledPieces.Select(p => p.ModelName).ToArray();
                    var expected = new[] { $"piece-garage-base-{baseId:00}", $"piece-deck-base-{baseId:00}", $"piece-patio-base-{baseId:00}" }.Take(level - 1).ToArray();
                    CollectionAssert.AreEqual(expected, names, $"base {baseId} level {level}");
                }
            }
        }

        [Test]
        public void CostsStayAtThe100_200_400_AndSlotsEqualTheLevel()
        {
            Assert.AreEqual(100, HouseUpgradeNumbers.CostToLevel2);
            Assert.AreEqual(200, HouseUpgradeNumbers.CostToLevel3);
            Assert.AreEqual(400, HouseUpgradeNumbers.CostToLevel4);
            var state = NewState();
            state.Wallet.Deposit(HouseUpgradeNumbers.CostToLevel2 + HouseUpgradeNumbers.CostToLevel3 + HouseUpgradeNumbers.CostToLevel4);
            var house = state.Houses.First();
            for (var level = 2; level <= 4; level++)
            {
                Assert.IsTrue(state.TryUpgradeHouse(house.Id));
                Assert.AreEqual(level, state.DecorationCapacityForHouse(house.Id));
            }

            Assert.AreEqual(0, state.Wallet.Coins);
        }

        [Test]
        public void InsufficientBalance_IsRejected_WithNoStateChange()
        {
            var state = NewState();
            state.Wallet.Deposit(HouseUpgradeNumbers.CostToLevel2 - 1);
            var house = state.Houses.First();

            Assert.IsFalse(state.TryUpgradeHouse(house.Id));
            Assert.AreEqual(House.InitialLevel, house.Level);
            Assert.AreEqual(HouseUpgradeNumbers.CostToLevel2 - 1, state.Wallet.Coins);
            Assert.IsEmpty(HouseAppearance.Resolve(house).InstalledPieces);
        }

        [Test]
        public void LotKinds_AreResolvedFromTheHouseId()
        {
            var state = NewState();
            Assert.AreEqual(LotKind.Starter, state.LotKindForHouse(NeighborhoodLayout.HouseLots.First().HouseId));
        }
    }
}
