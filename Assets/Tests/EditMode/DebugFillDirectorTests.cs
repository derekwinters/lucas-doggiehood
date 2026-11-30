using System.Linq;
using Doggiehood.Core.Debugging;
using Doggiehood.Core.World;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #910: the debug "fill lots with level-4 houses" action renders a level-4
    /// house on every unlocked lot — and never changes the save.
    /// </summary>
    public class DebugFillDirectorTests
    {
        private const int ExtraCoins = 100000;
        private const string ReplacedSuffix = " (replaced)";

        private GameState state;
        private GameObject root;
        private DebugFillDirector director;
        private GameObject directorHost;

        [SetUp]
        public void BuildWorld()
        {
            state = FrontierEditModeWorld.WithFirstTileUnlocked(ExtraCoins);

            root = WorldBuilder.Build(state);
            directorHost = new GameObject("fill-director");
            director = directorHost.AddComponent<DebugFillDirector>();
            director.Init(state, root.transform);
        }

        [TearDown]
        public void Cleanup()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(directorHost);
        }

        private static string HouseName(int id) => WorldBuilder.HouseNamePrefix + id;

        private static string MarkerName(int id) => WorldBuilder.EmptyLotNamePrefix + id;

        [Test]
        public void Fill_PlacesAHouseOnEveryUnlockedLot_AndRemovesTheEmptyLotMarkers()
        {
            var emptyLotIds = state.LotsForUnlockedTile(FrontierEditModeWorld.FirstTile).Select(lot => lot.HouseId).ToList();
            Assert.That(emptyLotIds, Is.Not.Empty);
            foreach (var id in emptyLotIds)
            {
                Assert.That(root.transform.Find(MarkerName(id)), Is.Not.Null, "precondition: the lot starts empty");
            }

            var filled = director.Fill();

            Assert.That(filled, Is.GreaterThan(0));
            foreach (var id in emptyLotIds)
            {
                Assert.That(root.transform.Find(HouseName(id)), Is.Not.Null, "lot " + id + " now shows a house");
                Assert.That(root.transform.Find(MarkerName(id)), Is.Null, "and its empty-lot marker is gone");
            }

            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                Assert.That(root.transform.Find(HouseName(lot.HouseId)), Is.Not.Null, "starter house " + lot.HouseId + " stays");
            }
        }

        [Test]
        public void Fill_ShowsExactlyOneHousePerLot_EvenWhenPressedTwice()
        {
            director.Fill();
            director.Fill();

            var names = root.transform.Cast<Transform>()
                .Select(child => child.name)
                .Where(name => name.StartsWith(WorldBuilder.HouseNamePrefix) && !name.EndsWith(ReplacedSuffix))
                .ToList();
            Assert.That(names.Distinct().Count(), Is.EqualTo(names.Count), "no lot has two live houses");
        }

        [Test]
        public void Invariant_Fill_NeverChangesTheSave()
        {
            var before = SaveCodec.Save(state);
            var houseCount = state.Houses.Count;
            var levels = state.Houses.Select(house => house.Level).ToList();
            var coins = state.Wallet.Coins;

            director.Fill();

            Assert.That(SaveCodec.Save(state), Is.EqualTo(before), "the serialized save is byte-identical");
            Assert.That(state.Houses.Count, Is.EqualTo(houseCount), "no house was built");
            Assert.That(state.Houses.Select(house => house.Level), Is.EqualTo(levels), "no house was levelled");
            Assert.That(state.Wallet.Coins, Is.EqualTo(coins), "nothing was charged");
        }

        [Test]
        public void Fill_BeforeInit_DoesNothing()
        {
            var bare = new GameObject("bare").AddComponent<DebugFillDirector>();

            Assert.That(bare.Fill(), Is.EqualTo(0));
            Object.DestroyImmediate(bare.gameObject);
        }
    }
}
