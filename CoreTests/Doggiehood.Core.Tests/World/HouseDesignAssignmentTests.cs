using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Doggiehood.Core.Art;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#1110: which Blender base and colour scheme each house is.
    /// Starters are fixed to bases 1-4 in their approved schemes; a zone house
    /// rolls both when its tile unlocks and keeps them through building,
    /// upgrades and save/load (docs/specs/world/house-design.md).</summary>
    public class HouseDesignAssignmentTests
    {
        private const string SchemesPath = "Assets/Art/Houses/Doggiehood/Resources/colour-schemes.json";
        private const int ExtraCoins = 100000;
        private const int ZoneSampleSize = 400;
        private const int ZoneSampleFirstId = FrontierHouseId.BaseId;
        private const int StarterHouseId = 2;
        private const int MaxUpgrades = 3;

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        private static HouseColourSchemes Schemes() =>
            HouseColourSchemes.Parse(File.ReadAllText(Path.Combine(RepoRoot(), SchemesPath)));

        private static House HouseById(GameState state, int id) => state.Houses.Single(h => h.Id == id);

        private static string Save(params string[] lines) =>
            string.Join("\n", new[] { "version=1", "coins=0", "onboarded=1", "rewardChain=Done" }.Concat(lines)) + "\n";

        private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

        [TestCase(1, 1, "Sage Cottage")]
        [TestCase(2, 2, "Dove Gray")]
        [TestCase(3, 3, "Colonial White")]
        [TestCase(4, 4, "Charcoal Craftsman")]
        public void TheStarterHouses_ResolveToBasesOneToFour_InTheirApprovedSchemes(int houseId, int baseId, string schemeName)
        {
            var house = HouseById(GameState.CreateNew(), houseId);

            Assert.That(house.BaseId, Is.EqualTo(baseId));
            Assert.That(Schemes().Get(house.SchemeId).Name, Is.EqualTo(schemeName));
            Assert.That(HouseDesignAssignment.For(houseId), Is.EqualTo(new HouseDesign(baseId, house.SchemeId)));
        }

        [Test]
        public void AZoneRoll_DrawsFromAllTenBasesAndAllTwelveSchemes()
        {
            var designs = Enumerable.Range(ZoneSampleFirstId, ZoneSampleSize).Select(HouseDesignAssignment.For).ToList();

            Assert.That(designs.Select(d => d.BaseId).Distinct().OrderBy(b => b),
                Is.EqualTo(Enumerable.Range(HouseBases.FirstBaseId, HouseBases.Count)));
            Assert.That(designs.Select(d => d.SchemeId).Distinct().OrderBy(s => s),
                Is.EqualTo(Enumerable.Range(HouseBases.FirstSchemeId, HouseBases.SchemeCount)));
        }

        [Test]
        public void AZoneRoll_IsTheSameEveryTimeForAHouseId()
        {
            Assert.That(HouseDesignAssignment.For(FrontierTestWorld.FirstLotId),
                Is.EqualTo(HouseDesignAssignment.For(FrontierTestWorld.FirstLotId)));
        }

        [Test]
        public void AZoneLotsDesign_IsRolledWhenItsTileUnlocks()
        {
            var state = FrontierTestWorld.AfterOnboarding();
            state.Wallet.Deposit(ExtraCoins);
            Assert.That(state.AssignedLotDesigns.ContainsKey(FrontierTestWorld.FirstLotId), Is.False, "not before unlock");

            Assert.That(state.TryUnlockTile(FrontierTestWorld.FirstTile), Is.True);

            Assert.That(state.AssignedLotDesigns[FrontierTestWorld.FirstLotId],
                Is.EqualTo(HouseDesignAssignment.For(FrontierTestWorld.FirstLotId)));
            Assert.That(state.AssignedLotDesigns[FrontierTestWorld.SecondLotId],
                Is.EqualTo(HouseDesignAssignment.For(FrontierTestWorld.SecondLotId)));
        }

        [Test]
        public void AZoneHouse_KeepsItsDesignThroughBuildingEveryUpgradeAndSaveLoad()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked(extraCoins: ExtraCoins);
            var rolled = state.AssignedLotDesigns[FrontierTestWorld.FirstLotId];

            Assert.That(state.TryBuildHouse(FrontierTestWorld.FirstLotId), Is.True);
            var house = HouseById(state, FrontierTestWorld.FirstLotId);
            Assert.That(new HouseDesign(house.BaseId, house.SchemeId), Is.EqualTo(rolled), "built");

            for (var i = 0; i < MaxUpgrades; i++)
            {
                house.RaiseLevel();
                Assert.That(new HouseDesign(house.BaseId, house.SchemeId), Is.EqualTo(rolled), "level " + house.Level);
            }

            var loaded = HouseById(SaveCodec.Load(SaveCodec.Save(state)), FrontierTestWorld.FirstLotId);
            Assert.That(new HouseDesign(loaded.BaseId, loaded.SchemeId), Is.EqualTo(rolled), "after save/load");
        }

        [Test]
        public void AnUnbuiltLot_KeepsItsRolledDesignAcrossSaveLoad()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked(extraCoins: ExtraCoins);
            var rolled = state.AssignedLotDesigns[FrontierTestWorld.SecondLotId];

            var loaded = SaveCodec.Load(SaveCodec.Save(state));

            Assert.That(loaded.AssignedLotDesigns[FrontierTestWorld.SecondLotId], Is.EqualTo(rolled));
        }

        [Test]
        public void AZoneHouseMigratedFromAnOlderSave_KeepsItsMigratedBaseAndScheme()
        {
            var zoneId = FrontierTestWorld.FirstLotId;
            var rolled = HouseDesignAssignment.For(zoneId);
            var migratedBase = rolled.BaseId == 1 ? 2 : 1;
            var migratedScheme = rolled.SchemeId == 1 ? 2 : 1;
            var save = Save("tile=0|1|CulDeSacSouth",
                "house=" + Int(zoneId) + "|1|0|" + Int(migratedBase) + "|4",
                "housedesign=" + Int(zoneId) + "|" + Int(migratedBase) + "|" + Int(migratedScheme));

            var house = HouseById(SaveCodec.Load(save), zoneId);

            Assert.That(house.BaseId, Is.EqualTo(migratedBase));
            Assert.That(house.SchemeId, Is.EqualTo(migratedScheme));
        }

        [Test]
        public void AZoneHouseFromALevelOnlySave_TakesItsLadderAsItsBase_NotARoll()
        {
            var zoneId = FrontierTestWorld.FirstLotId;
            var ladder = HouseDesignAssignment.For(zoneId).BaseId == 1 ? 2 : 1;
            var save = Save("tile=0|1|CulDeSacSouth", "house=" + Int(zoneId) + "|1|0|" + Int(ladder) + "|4");

            Assert.That(HouseById(SaveCodec.Load(save), zoneId).BaseId, Is.EqualTo(ladder));
        }

        [Test]
        public void AStarter_KeepsItsFixedDesign_EvenWhenAnOlderSaveCarriesAMigratedScheme()
        {
            var fixedDesign = HouseDesignAssignment.For(StarterHouseId);
            var migratedScheme = HouseDesignMigration.SchemeForHouse(StarterHouseId);
            Assert.That(migratedScheme, Is.Not.EqualTo(fixedDesign.SchemeId), "test needs a differing migrated scheme");
            var save = Save("housedesign=" + Int(StarterHouseId) + "|" + Int(StarterHouseId) + "|" + Int(migratedScheme));

            var house = HouseById(SaveCodec.Load(save), StarterHouseId);

            Assert.That(new HouseDesign(house.BaseId, house.SchemeId), Is.EqualTo(fixedDesign));
        }

        [Test]
        public void AStarter_KeepsItsFixedDesign_WhenALevelOnlySaveIsMigrated()
        {
            var house = HouseById(SaveCodec.Load(Save()), StarterHouseId);

            Assert.That(new HouseDesign(house.BaseId, house.SchemeId), Is.EqualTo(HouseDesignAssignment.For(StarterHouseId)));
        }
    }
}
