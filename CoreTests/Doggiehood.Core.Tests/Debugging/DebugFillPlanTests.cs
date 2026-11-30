using System.Linq;
using Doggiehood.Core.Debugging;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.Tests.World;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Debugging
{
    /// <summary>
    /// #910: the debug "fill lots with level-4 houses" action, so a full
    /// neighborhood can be measured without playing to it. The plan is pure data:
    /// it says which lot gets which level-4 house and never touches
    /// <see cref="GameState"/>, which is what keeps the save unchanged.
    /// </summary>
    public class DebugFillPlanTests
    {
        private const int ExtraCoins = 100000;

        [Test]
        public void TheTargetLevel_IsTheTopOfTheUpgradeLadder()
        {
            Assert.That(DebugFillPlan.TargetLevel, Is.EqualTo(HouseUpgradeNumbers.MaxLevel));
            Assert.That(DebugFillPlan.TargetLevel, Is.EqualTo(4));
        }

        [Test]
        public void ANewGame_RaisesTheFourStartersToLevelFour()
        {
            // The four starting houses already stand on their lots; the plan raises them.
            var state = GameState.CreateNew();

            var plan = DebugFillPlan.Compute(state);

            Assert.That(plan.Count, Is.EqualTo(NeighborhoodLayout.HouseLots.Count));
            Assert.That(plan.All(entry => entry.House.Level == DebugFillPlan.TargetLevel), Is.True);
            Assert.That(plan.All(entry => entry.ReplacesBuiltHouse), Is.True);
        }

        [Test]
        public void EveryUnlockedLot_GetsALevelFourHouse()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked(ExtraCoins);
            var expectedLotIds = NeighborhoodLayout.HouseLots.Select(lot => lot.HouseId)
                .Concat(state.LotsForUnlockedTile(FrontierTestWorld.FirstTile).Select(lot => lot.HouseId))
                .OrderBy(id => id)
                .ToList();

            var plan = DebugFillPlan.Compute(state);

            Assert.That(plan.Select(entry => entry.Lot.HouseId).OrderBy(id => id), Is.EqualTo(expectedLotIds));
            Assert.That(plan.All(entry => entry.House.Level == DebugFillPlan.TargetLevel), Is.True);
            Assert.That(plan.All(entry => entry.House.Id == entry.Lot.HouseId), Is.True);
        }

        [Test]
        public void AnEmptyLot_IsFilledWithAHouseThatUsesItsAssignedVariant()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked(ExtraCoins);

            var plan = DebugFillPlan.Compute(state);
            var empty = plan.Single(entry => entry.Lot.HouseId == FrontierTestWorld.FirstLotId);

            Assert.That(empty.ReplacesBuiltHouse, Is.False);
            Assert.That(empty.House.Variant, Is.Not.Null, "a zone lot renders through its rolled ladder");
        }

        [Test]
        public void ABuiltHouseBelowLevelFour_IsRaisedAndKeepsItsIdentity()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked(ExtraCoins);
            Assert.That(state.TryBuildHouse(FrontierTestWorld.FirstLotId), Is.True);
            var built = state.Houses.Single(house => house.Id == FrontierTestWorld.FirstLotId);

            var entry = DebugFillPlan.Compute(state).Single(e => e.Lot.HouseId == FrontierTestWorld.FirstLotId);

            Assert.That(entry.ReplacesBuiltHouse, Is.True);
            Assert.That(entry.House, Is.Not.SameAs(built), "the plan never hands back a live house to mutate");
            Assert.That(entry.House.Variant, Is.EqualTo(built.Variant));
            Assert.That(entry.House.BaseId, Is.EqualTo(built.BaseId));
            Assert.That(entry.House.SchemeId, Is.EqualTo(built.SchemeId));
        }

        [Test]
        public void AHouseAlreadyAtLevelFour_NeedsNoEntry()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked(ExtraCoins);
            var starter = state.Houses.First();
            while (starter.Level < DebugFillPlan.TargetLevel)
            {
                starter.RaiseLevel();
            }

            var plan = DebugFillPlan.Compute(state);

            Assert.That(plan.Any(entry => entry.Lot.HouseId == starter.Id), Is.False);
        }

        [Test]
        public void Invariant_ComputingThePlan_NeverChangesTheSave()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked(ExtraCoins);
            state.TryBuildHouse(FrontierTestWorld.FirstLotId);
            var before = SaveCodec.Save(state);
            var housesBefore = state.Houses.Count;
            var levelsBefore = state.Houses.Select(house => house.Level).ToList();

            DebugFillPlan.Compute(state);

            Assert.That(SaveCodec.Save(state), Is.EqualTo(before));
            Assert.That(state.Houses.Count, Is.EqualTo(housesBefore));
            Assert.That(state.Houses.Select(house => house.Level), Is.EqualTo(levelsBefore));
        }

        [Test]
        public void ALockedTile_ContributesNoLots()
        {
            var state = GameState.CreateNew();

            var plan = DebugFillPlan.Compute(state);

            Assert.That(plan.Select(entry => entry.Lot.HouseId),
                Is.EquivalentTo(NeighborhoodLayout.HouseLots.Select(lot => lot.HouseId)));
        }
    }
}
