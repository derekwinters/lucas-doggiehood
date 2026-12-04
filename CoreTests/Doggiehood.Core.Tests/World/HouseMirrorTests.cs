using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#980: a zone house rolls whether it is mirrored when its tile unlocks,
    /// with its base and scheme, and keeps that for good; starter houses are never
    /// mirrored; the flag saves on its own additive line, and a save without it loads
    /// every house unmirrored (docs/specs/world/house-design.md, Mirroring).</summary>
    public class HouseMirrorTests
    {
        private const int ExtraCoins = 100000000;
        private const int MaxUpgrades = 3;
        private const int TilesToUnlock = 12;
        private const int StarterHouseCount = 4;
        private const string MirrorKey = "housemirror=";

        private static readonly TileCoordinate Origin = new TileCoordinate(0, 0);

        private static House HouseById(GameState state, int id) => state.Houses.Single(h => h.Id == id);

        private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static string Save(params string[] lines) =>
            string.Join("\n", new[] { "version=1", "coins=0", "onboarded=1", "rewardChain=Done" }.Concat(lines)) + "\n";

        /// <summary>A lot on the first tile whose roll comes out <paramref name="mirrored"/>.</summary>
        private static int FirstTileLotRolled(bool mirrored)
        {
            var ids = new[] { FrontierTestWorld.FirstLotId, FrontierTestWorld.SecondLotId };
            var match = ids.Where(id => HouseDesignAssignment.For(id).Mirrored == mirrored).ToList();
            Assume.That(match, Is.Not.Empty, $"a first-tile lot rolled mirrored={mirrored}");
            return match.First();
        }

        [Test]
        public void AZoneHousesMirror_IsRolledAtTileUnlock_AndKeptThroughBuildingEveryUpgradeAndSaveLoad()
        {
            foreach (var lotId in new[] { FrontierTestWorld.FirstLotId, FrontierTestWorld.SecondLotId })
            {
                var state = FrontierTestWorld.AfterOnboarding();
                state.Wallet.Deposit(ExtraCoins);
                Assert.That(state.TryUnlockTile(FrontierTestWorld.FirstTile), Is.True);

                var rolled = state.AssignedLotDesigns[lotId].Mirrored;
                Assert.That(rolled, Is.EqualTo(HouseDesignAssignment.For(lotId).Mirrored), $"lot {lotId}: rolled at unlock");

                Assert.That(state.TryBuildHouse(lotId), Is.True);
                Assert.That(HouseById(state, lotId).Mirrored, Is.EqualTo(rolled), $"lot {lotId}: built");

                for (var i = 0; i < MaxUpgrades; i++)
                {
                    Assert.That(state.TryUpgradeHouse(lotId), Is.True, $"lot {lotId}: upgrade {i + 1}");
                    Assert.That(HouseById(state, lotId).Mirrored, Is.EqualTo(rolled), $"lot {lotId}: level {HouseById(state, lotId).Level}");
                }

                var loaded = SaveCodec.Load(SaveCodec.Save(state));
                Assert.That(HouseById(loaded, lotId).Mirrored, Is.EqualTo(rolled), $"lot {lotId}: after save/load");
            }
        }

        [Test]
        public void AcrossManyTileUnlocks_BothMirrorValuesOccur()
        {
            var state = FrontierTestWorld.AfterOnboarding();
            state.Wallet.Deposit(ExtraCoins);
            for (var i = 0; i < TilesToUnlock; i++)
            {
                var next = state.UnlockableFrontier().OrderBy(c => c.Col).ThenBy(c => c.Row).First();
                Assert.That(state.TryUnlockTile(next), Is.True, $"unlock {i + 1}");
            }

            var rolls = state.AssignedLotDesigns.Values.Select(d => d.Mirrored).Distinct().ToList();

            CollectionAssert.AreEquivalent(new[] { false, true }, rolls);
        }

        [Test]
        public void TheFourStarterHouses_AreNeverMirrored()
        {
            var state = GameState.CreateNew();
            var starters = NeighborhoodLayout.HouseLots.Select(l => l.HouseId).ToList();
            Assert.That(starters.Count, Is.EqualTo(StarterHouseCount));

            foreach (var id in starters)
            {
                Assert.That(HouseDesignAssignment.For(id).Mirrored, Is.False, $"starter {id}: design");
                Assert.That(HouseById(state, id).Mirrored, Is.False, $"starter {id}: new game");

                // Even a save that claims otherwise loads the starter unmirrored.
                var loaded = SaveCodec.Load(Save(MirrorKey + Int(id) + "|1"));
                Assert.That(HouseById(loaded, id).Mirrored, Is.False, $"starter {id}: loaded");
                state.RestoreHouseMirror(id, true);
                Assert.That(HouseById(state, id).Mirrored, Is.False, $"starter {id}: restored");
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TheMirrorFlag_RoundTripsThroughSaveAndLoad(bool mirrored)
        {
            var lotId = FrontierTestWorld.FirstLotId;
            var state = FrontierTestWorld.WithFirstTileUnlocked(extraCoins: ExtraCoins);
            Assert.That(state.TryBuildHouse(lotId), Is.True);
            state.RestoreHouseMirror(lotId, mirrored);
            Assert.That(HouseById(state, lotId).Mirrored, Is.EqualTo(mirrored), "set before saving");

            var text = SaveCodec.Save(state);
            var loaded = SaveCodec.Load(text);

            // Golden: the flag is its own additive line, houseId|0 or 1.
            Assert.That(text.Split('\n'), Does.Contain(MirrorKey + Int(lotId) + "|" + (mirrored ? "1" : "0")));
            Assert.That(HouseById(loaded, lotId).Mirrored, Is.EqualTo(mirrored));
            Assert.That(SaveCodec.Save(loaded), Is.EqualTo(text), "loading and saving again changes nothing");
        }

        [Test]
        public void ASaveWithoutTheMirrorLine_LoadsEveryHouseAsNotMirrored()
        {
            // Golden pre-#980 save: a built zone house whose roll would be mirrored, and
            // design lines for every house, but no housemirror= lines.
            var lotId = FirstTileLotRolled(true);
            var design = HouseDesignAssignment.For(lotId);
            var save = Save(
                "tile=0|1|CulDeSacSouth",
                "house=" + Int(lotId) + "|2|0|1|4",
                "housedesign=1|1|9",
                "housedesign=2|2|5",
                "housedesign=3|3|1",
                "housedesign=4|4|6",
                "housedesign=" + Int(lotId) + "|" + Int(design.BaseId) + "|" + Int(design.SchemeId));

            var loaded = SaveCodec.Load(save);

            Assert.That(loaded.Houses.Count, Is.EqualTo(StarterHouseCount + 1));
            foreach (var house in loaded.Houses)
            {
                Assert.That(house.Mirrored, Is.False, $"house {house.Id}");
            }
        }

        [Test]
        public void ALevelOnlySave_LoadsEveryHouseAsNotMirrored()
        {
            var lotId = FirstTileLotRolled(true);
            var loaded = SaveCodec.Load(Save("tile=0|1|CulDeSacSouth", "house=" + Int(lotId) + "|1|0|1|4"));

            Assert.That(loaded.Houses.All(h => !h.Mirrored), Is.True);
        }

        [Test]
        public void GarbageMirrorLines_NeverThrow()
        {
            var save = Save("housemirror=", "housemirror=x|y", "housemirror=2", "housemirror=77|1", "housemirror=2|maybe");

            Assert.DoesNotThrow(() => SaveCodec.Load(save));
        }

        [TestCaseSource(nameof(CornerLotTypes))]
        public void ALotLayout_TakesTheHousesSavedMirror_NeverItsSideStreet(TileType type)
        {
            // #980 (Derek, 2026-12-01): the 50/50 roll wins over "garage away from the side
            // street", so a corner lot can have its garage on the side-street side, and its
            // driveway, walkway, fence and slots follow the mirror.
            var coordinate = Origin.Neighbor(TileCatalog.Get(type).RoadEdges.First().Opposite());
            var sawGarageOnTheSideStreet = false;
            foreach (var mirrored in new[] { false, true })
            {
                var state = GameState.CreateNew();
                state.RestoreUnlockedTile(coordinate, type);
                foreach (var lot in state.LotsForUnlockedTile(coordinate))
                {
                    state.RestoreBuiltHouse(lot.HouseId, House.InitialLevel, isVacant: false,
                        HouseVariantAssignment.ForHouse(lot.HouseId));
                    state.RestoreHouseMirror(lot.HouseId, mirrored);
                }

                foreach (var lot in state.LotsForUnlockedTile(coordinate))
                {
                    var site = HouseSite.For(lot, state);
                    var at = $"{type} lot {lot.HouseId} side street {site.Frame.SideStreet} mirrored {mirrored}";
                    Assert.That(site.Mirrored, Is.EqualTo(mirrored), at);
                    if (site.Frame.SideStreet == LotSideStreet.None) continue;

                    var layout = site.Layout;
                    var baseRect = Bounds(layout, LotReservationKind.HouseBase);
                    var garageSign = System.Math.Sign(Bounds(layout, LotReservationKind.Garage).CenterX - baseRect.CenterX);
                    Assert.That(garageSign, Is.EqualTo(mirrored ? -1 : 1), $"{at}: the garage is on the mirror's side");
                    Assert.That(System.Math.Sign(Bounds(layout, LotReservationKind.Driveway).CenterX - baseRect.CenterX),
                        Is.EqualTo(garageSign), $"{at}: the driveway follows the garage");
                    Assert.That(System.Math.Sign(layout.PoolSlot.CenterX - baseRect.CenterX), Is.EqualTo(-garageSign),
                        $"{at}: the pool slot is on the open side");
                    Assert.That(Bounds(layout, LotReservationKind.Walkway).CenterX,
                        Is.EqualTo(layout.Placement.PivotAcross + HousePieces.FrontDoorX(layout.BaseId, mirrored)).Within(Tolerance),
                        $"{at}: the walkway meets the mirrored door");
                    Assert.That(layout.Placement.Fits, at);

                    var sideStreetSign = site.Frame.SideStreet == LotSideStreet.PositiveX ? 1 : -1;
                    sawGarageOnTheSideStreet |= garageSign == sideStreetSign;
                }
            }

            Assert.That(sawGarageOnTheSideStreet, Is.True, $"{type}: some corner lot has its garage on the side-street side");
        }

        private const float Tolerance = 0.001f;

        private static HouseRect Bounds(LotLayout layout, LotReservationKind kind) =>
            layout.Reservations.First(r => r.Kind == kind).Shape.Bounds;

        /// <summary>The lotted tile types with at least one corner (side-street) lot.</summary>
        private static IEnumerable<TileType> CornerLotTypes()
        {
            foreach (var type in TileLotCatalog.Types)
            {
                var coordinate = Origin.Neighbor(TileCatalog.Get(type).RoadEdges.First().Opposite());
                var state = GameState.CreateNew();
                state.RestoreUnlockedTile(coordinate, type);
                if (state.LotsForUnlockedTile(coordinate).Any(lot =>
                        HouseSite.For(lot, state).Frame.SideStreet != LotSideStreet.None))
                {
                    yield return type;
                }
            }
        }
    }
}
