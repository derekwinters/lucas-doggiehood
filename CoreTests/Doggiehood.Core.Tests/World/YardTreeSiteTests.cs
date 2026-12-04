using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#1111: a lot's yard trees are its layout's trees (LotLayout places them
    /// last, clear of every reservation), drawn through the house's site — so no tree
    /// stands inside the drawn Blender house or its level-4 outline.</summary>
    public class YardTreeSiteTests
    {
        private const float Tolerance = 0.001f;

        [Test]
        public void AStartingLotsTrees_AreItsSitesLayoutTrees()
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var site = HouseSite.For(lot);
                AssertSame(YardLandscaping.FrontTreesFor(lot), site.FrontTrees, $"lot {lot.HouseId} front");
                AssertSame(YardLandscaping.BackTreesFor(lot), site.BackTrees, $"lot {lot.HouseId} back");
                AssertSame(YardLandscaping.TreesFor(lot), site.Trees, $"lot {lot.HouseId} all");
            }
        }

        [Test]
        public void AFrontierLotsTrees_AreItsSitesLayoutTrees()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked(HouseBuildNumbers.Cost(0));
            var tileType = state.Map.GetTileAt(FrontierTestWorld.FirstTile);
            foreach (var lot in state.LotsForUnlockedTile(FrontierTestWorld.FirstTile))
            {
                var site = HouseSite.For(lot, tileType, state.WalkNetwork);
                AssertSame(YardLandscaping.TreesFor(lot, tileType, state.WalkNetwork), site.Trees, $"lot {lot.HouseId}");
                AssertSame(YardLandscaping.FrontTreesFor(lot, tileType, state.WalkNetwork), site.FrontTrees,
                    $"lot {lot.HouseId} front");
                AssertSame(YardLandscaping.BackTreesFor(lot, tileType, state.WalkNetwork), site.BackTrees,
                    $"lot {lot.HouseId} back");
            }
        }

        [Test]
        public void ABuiltHousesTrees_FollowItsStoredBase_NotTheRoll()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked(HouseBuildNumbers.Cost(0));
            var lot = state.LotsForUnlockedTile(FrontierTestWorld.FirstTile)[0];
            Assert.That(state.TryBuildHouse(lot.HouseId), Is.True);
            var rolled = HouseDesignAssignment.For(lot.HouseId).BaseId;
            state.RestoreHouseDesign(lot.HouseId, rolled == HouseBases.Count ? HouseBases.FirstBaseId : rolled + 1,
                HouseBases.FirstSchemeId);

            var site = HouseSite.For(lot, state);
            AssertSame(YardLandscaping.TreesFor(lot, state), site.Trees, "the stored base's layout trees");
            foreach (var tree in YardLandscaping.TreesFor(lot, state))
            {
                foreach (var part in site.Level4Parts)
                {
                    Assert.That(part.DistanceTo(tree.Position), Is.GreaterThan(0f),
                        $"tree at {tree.Position} stands clear of the stored base's level-4 outline");
                }
            }
        }

        private static void AssertSame(IReadOnlyList<YardTreePlacement> actual, IReadOnlyList<YardTreePlacement> expected,
            string what)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count), $"{what}: tree count");
            for (var i = 0; i < expected.Count; i++)
            {
                Assert.That(actual[i].Position.X, Is.EqualTo(expected[i].Position.X).Within(Tolerance), $"{what} #{i} X");
                Assert.That(actual[i].Position.Z, Is.EqualTo(expected[i].Position.Z).Within(Tolerance), $"{what} #{i} Z");
                Assert.That(actual[i].Kind, Is.EqualTo(expected[i].Kind), $"{what} #{i} kind");
            }
        }
    }
}
