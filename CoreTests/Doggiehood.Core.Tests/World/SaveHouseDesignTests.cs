using System.Globalization;
using System.Linq;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#779: each house's base and colour scheme save and load, a
    /// level-only save migrates, and installed pieces are never stored.</summary>
    public class SaveHouseDesignTests
    {
        private const int StarterHouseId = 2;
        private const int StarterBase = 7;
        private const int StarterScheme = 9;
        private const int UnknownId = 999;
        private const int LevelThree = 3;
        private const int StartingCoins = 250;
        private const int SchemeSpreadSampleSize = 24;

        private static House HouseById(GameState state, int id) => state.Houses.Single(h => h.Id == id);

        private static string LevelOnlySave(params string[] extraLines)
        {
            var lines = new System.Collections.Generic.List<string>
            {
                "version=1",
                "coins=" + StartingCoins.ToString(CultureInfo.InvariantCulture),
                "onboarded=1",
                "rewardChain=Done",
            };
            lines.AddRange(extraLines);
            lines.Add(string.Empty);
            return string.Join("\n", lines);
        }

        private static string ZoneHouseLine(int houseId, int level, int ladder) =>
            "house=" + houseId.ToString(CultureInfo.InvariantCulture) + "|" + level.ToString(CultureInfo.InvariantCulture) + "|0|"
            + ladder.ToString(CultureInfo.InvariantCulture) + "|4";

        [Test]
        public void ABasesAndSchemeRoundTrip_AndPiecesMatchTheLevel()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked(extraCoins: 1000);
            Assert.That(state.TryBuildHouse(FrontierTestWorld.FirstLotId), Is.True);
            state.RestoreHouseDesign(FrontierTestWorld.FirstLotId, StarterBase, StarterScheme);
            HouseById(state, FrontierTestWorld.FirstLotId).RaiseLevel();
            HouseById(state, FrontierTestWorld.FirstLotId).RaiseLevel();

            var loaded = SaveCodec.Load(SaveCodec.Save(state));

            var zone = HouseById(loaded, FrontierTestWorld.FirstLotId);
            Assert.That(zone.BaseId, Is.EqualTo(StarterBase));
            Assert.That(zone.SchemeId, Is.EqualTo(StarterScheme));
            // #1110: a starter's design is fixed, so it round-trips unchanged.
            Assert.That(HouseById(loaded, StarterHouseId).BaseId, Is.EqualTo(HouseDesignAssignment.For(StarterHouseId).BaseId));
            Assert.That(HouseById(loaded, StarterHouseId).SchemeId, Is.EqualTo(HouseDesignAssignment.DoveGraySchemeId));
            Assert.That(SaveCodec.Save(loaded), Is.EqualTo(SaveCodec.Save(state)));
            Assert.That(HouseAppearance.Resolve(zone).InstalledPieces.Select(p => p.Type),
                Is.EqualTo(HousePieces.InstalledAt(StarterBase, zone.Level).Select(p => p.Type)));
            Assert.That(HouseAppearance.Resolve(zone).InstalledPieces.Count, Is.EqualTo(zone.Level - 1));
        }

        [Test]
        public void TheSaveWritesOneGoldenDesignLinePerHouse()
        {
            var state = GameState.CreateNew();

            var lines = SaveCodec.Save(state).Split('\n');

            // #1110: starter 2 is base 2 in Dove Gray (scheme 5).
            Assert.That(lines, Does.Contain("housedesign=2|2|5"));
            Assert.That(lines.Count(l => l.StartsWith("housedesign=")), Is.EqualTo(state.Houses.Count));
        }

        [Test]
        public void ALevelOnlySave_LoadsBaseAsLadderIdWithThePiecesForItsLevel()
        {
            var zoneId = FrontierTestWorld.FirstLotId;
            var save = LevelOnlySave("tile=0|1|CulDeSacSouth", ZoneHouseLine(zoneId, LevelThree, 5));

            var loaded = SaveCodec.Load(save);

            var zone = HouseById(loaded, zoneId);
            Assert.That(zone.BaseId, Is.EqualTo(5), "zone house: ladder 5 -> base 5");
            Assert.That(zone.Level, Is.EqualTo(LevelThree));
            Assert.That(HouseAppearance.Resolve(zone).InstalledPieces.Count, Is.EqualTo(LevelThree - 1));
            Assert.That(HouseById(loaded, 3).BaseId, Is.EqualTo(3), "starter 3 renders ladder 3");
        }

        [Test]
        public void AMigratedSchemeIsStableAndComesFromTheHouseId()
        {
            var zoneId = FrontierTestWorld.FirstLotId;
            var save = LevelOnlySave("tile=0|1|CulDeSacSouth", ZoneHouseLine(zoneId, 1, 2));

            var first = HouseById(SaveCodec.Load(save), zoneId).SchemeId;
            var second = HouseById(SaveCodec.Load(save), zoneId).SchemeId;

            Assert.That(second, Is.EqualTo(first));
            Assert.That(first, Is.EqualTo(HouseDesignMigration.SchemeForHouse(zoneId)));
            Assert.That(first, Is.InRange(HouseBases.FirstSchemeId, HouseBases.SchemeCount));
        }

        [Test]
        public void DifferentHouseIdsSpreadAcrossSchemes()
        {
            var schemes = Enumerable.Range(1, SchemeSpreadSampleSize)
                .Select(HouseDesignMigration.SchemeForHouse).Distinct().ToList();

            Assert.That(schemes.Count, Is.EqualTo(HouseBases.SchemeCount));
        }

        [TestCase(UnknownId, 1)]
        [TestCase(1, UnknownId)]
        [TestCase(0, 0)]
        [TestCase(-3, -3)]
        public void AnUnknownBaseOrSchemeIsHandledSafely(int baseId, int schemeId)
        {
            var save = LevelOnlySave("housedesign=2|"
                + baseId.ToString(CultureInfo.InvariantCulture) + "|" + schemeId.ToString(CultureInfo.InvariantCulture));

            GameState loaded = null;
            Assert.DoesNotThrow(() => loaded = SaveCodec.Load(save));

            var house = HouseById(loaded, 2);
            Assert.That(house.BaseId, Is.InRange(HouseBases.FirstBaseId, HouseBases.Count));
            Assert.That(house.SchemeId, Is.InRange(HouseBases.FirstSchemeId, HouseBases.SchemeCount));
        }

        [Test]
        public void GarbageDesignLines_NeverThrow()
        {
            var save = LevelOnlySave("housedesign=", "housedesign=x|y|z", "housedesign=2|3", "housedesign=77|1|1");

            Assert.DoesNotThrow(() => SaveCodec.Load(save));
        }

        [Test]
        public void AFencedLevelOneHouseInAPreChangeSave_LoadsAtLevelTwoForFree()
        {
            var save = LevelOnlySave("placed=2|fence", "placed=3|toy");

            var loaded = SaveCodec.Load(save);

            Assert.That(HouseById(loaded, 2).Level, Is.EqualTo(2), "fenced house gets its garage");
            Assert.That(HouseAppearance.Resolve(HouseById(loaded, 2)).InstalledPieces.Count, Is.EqualTo(1));
            Assert.That(loaded.Wallet.Coins, Is.EqualTo(StartingCoins), "no coins charged");
            Assert.That(loaded.PlacedItems.Any(p => p.HouseId == 2 && p.ItemName == "fence"), Is.True);
            Assert.That(HouseById(loaded, 3).Level, Is.EqualTo(1), "unfenced house stays at level 1");
            Assert.That(HouseById(loaded, 1).Level, Is.EqualTo(1));
        }

        [Test]
        public void AFencedHouseAlreadyAboveLevelOne_IsLeftAlone()
        {
            var zoneId = FrontierTestWorld.FirstLotId;
            var save = LevelOnlySave("tile=0|1|CulDeSacSouth", ZoneHouseLine(zoneId, LevelThree, 1),
                "placed=" + zoneId.ToString(CultureInfo.InvariantCulture) + "|fence");

            Assert.That(HouseById(SaveCodec.Load(save), zoneId).Level, Is.EqualTo(LevelThree));
        }

        [Test]
        public void TheSaveHoldsNoPieceList()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked(extraCoins: 1000);
            state.TryBuildHouse(FrontierTestWorld.FirstLotId);
            HouseById(state, FrontierTestWorld.FirstLotId).RaiseLevel();
            HouseById(state, FrontierTestWorld.FirstLotId).RaiseLevel();

            var saved = SaveCodec.Load(SaveCodec.Save(state)) != null ? SaveCodec.Save(state) : string.Empty;

            Assert.That(saved, Does.Not.Contain("piece").IgnoreCase);
            foreach (var type in System.Enum.GetNames(typeof(HousePieceType)))
            {
                Assert.That(saved, Does.Not.Contain(type).IgnoreCase, type);
            }
        }
    }
}
