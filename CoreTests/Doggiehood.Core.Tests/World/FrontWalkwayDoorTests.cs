using System;
using System.Linq;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#1111: the front walkway follows the Blender door. Its house end is the
    /// site's front door (the door's line at the base's front-most step), and it never
    /// moves when the house is upgraded.</summary>
    public class FrontWalkwayDoorTests
    {
        private const float Tolerance = 0.001f;

        [Test]
        public void EveryStartingWalkway_StartsAtItsSitesFrontDoor()
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                Assert.That(NeighborhoodLayout.WalkNetwork.TryGetFrontWalkway(lot.HouseId, out var walkway), Is.True);
                var door = HouseSite.For(lot).FrontDoor;
                Assert.That(walkway.A.X, Is.EqualTo(door.X).Within(Tolerance), $"lot {lot.HouseId}");
                Assert.That(walkway.A.Z, Is.EqualTo(door.Z).Within(Tolerance), $"lot {lot.HouseId}");
            }
        }

        [Test]
        public void AWalkway_RunsSquarelyToItsStreet_AndNeverUnderTheDrawnHouse()
        {
            var state = GameState.CreateNew();
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                Assert.That(state.WalkNetwork.TryGetFrontWalkway(lot.HouseId, out var walkway), Is.True);
                var site = HouseSite.For(lot, state);
                var facing = HousePlacement.FacingToward(walkway.A, walkway.B);
                Assert.That(facing, Is.EqualTo(site.Frame.Facing), $"lot {lot.HouseId}: the walkway runs toward the street");
                var halfWidth = HousePieceValidator.WalkwayWidth / 2f;
                var strip = facing.X != 0f
                    ? new LotRect(Math.Min(walkway.A.X, walkway.B.X), Math.Max(walkway.A.X, walkway.B.X),
                        walkway.A.Z - halfWidth, walkway.A.Z + halfWidth)
                    : new LotRect(walkway.A.X - halfWidth, walkway.A.X + halfWidth,
                        Math.Min(walkway.A.Z, walkway.B.Z), Math.Max(walkway.A.Z, walkway.B.Z));
                foreach (var part in site.Level4Parts)
                {
                    Assert.That(strip.Overlaps(part), Is.False, $"lot {lot.HouseId}: walkway clear of the level-4 house");
                }
            }
        }

        [Test]
        public void ABuiltZoneHousesWalkway_StartsAtItsStoredBasesDoor()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked(HouseBuildNumbers.Cost(0));
            var lot = state.LotsForUnlockedTile(FrontierTestWorld.FirstTile)[0];
            Assert.That(state.TryBuildHouse(lot.HouseId), Is.True);
            var rolled = HouseDesignAssignment.For(lot.HouseId).BaseId;
            var stored = rolled == HouseBases.Count ? HouseBases.FirstBaseId : rolled + 1;
            state.RestoreHouseDesign(lot.HouseId, stored, HouseBases.FirstSchemeId);
            var reloaded = SaveCodec.Load(SaveCodec.Save(state));

            Assert.That(reloaded.WalkNetwork.TryGetFrontWalkway(lot.HouseId, out var walkway), Is.True);
            var door = HouseSite.For(lot, reloaded).FrontDoor;
            Assert.That(HouseSite.For(lot, reloaded).BaseId, Is.EqualTo(stored));
            Assert.That(walkway.A.X, Is.EqualTo(door.X).Within(Tolerance));
            Assert.That(walkway.A.Z, Is.EqualTo(door.Z).Within(Tolerance));
        }

        [Test]
        public void UpgradingAHouse_NeverMovesItsWalkway()
        {
            var state = GameState.CreateNew();
            var lot = NeighborhoodLayout.HouseLots[0];
            Assert.That(state.WalkNetwork.TryGetFrontWalkway(lot.HouseId, out var before), Is.True);

            Assert.That(state.WalkNetwork.RefreshFrontWalkway(lot, HouseUpgradeNumbers.MaxLevel), Is.True);

            Assert.That(state.WalkNetwork.TryGetFrontWalkway(lot.HouseId, out var after), Is.True);
            Assert.That(after, Is.EqualTo(before), "nothing moves when a piece is added");
        }
    }
}
