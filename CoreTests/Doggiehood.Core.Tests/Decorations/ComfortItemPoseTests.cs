using System.Linq;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Decorations
{
    /// <summary>#967: how the view draws a decoration. A comfort item stands at its
    /// patio spot on the paver top, turned with its house; anything else stands on
    /// the grass, unturned.</summary>
    public class ComfortItemPoseTests
    {
        private const float Tolerance = 0.001f;

        [Test]
        public void AComfortItem_StandsOnThePaverTop_TurnedWithItsHouse()
        {
            foreach (var lot in NeighborhoodLayout.HouseLots)
            foreach (var itemName in ComfortDecorations.ItemNames)
            {
                var state = GameState.CreateNew();
                Assert.That(state.TryPlaceComfortItem(itemName, lot.HouseId, null), Is.True);
                var decoration = state.Decorations.Single();
                var site = HouseSite.For(lot, state);

                var pose = ComfortItemPose.For(state, decoration);

                Assert.AreEqual(decoration.YardPosition.X, pose.Position.X, Tolerance);
                Assert.AreEqual(decoration.YardPosition.Z, pose.Position.Z, Tolerance);
                Assert.AreEqual(HousePieces.PatioHeight, pose.Height, Tolerance, "on the pavers, neither floating nor sunk");
                Assert.AreEqual(site.ComfortYawDegrees, pose.YawDegrees, Tolerance);
            }
        }

        [Test]
        public void ADecorationThatIsNotAComfortItem_StandsOnTheGrass_Unturned()
        {
            var state = GameState.CreateNew();
            var decoration = new Decoration("gnome", state.Houses.First().Id, new GridPoint(3f, 4f));

            var pose = ComfortItemPose.For(state, decoration);

            Assert.AreEqual(3f, pose.Position.X, Tolerance);
            Assert.AreEqual(0f, pose.Height, Tolerance);
            Assert.AreEqual(0f, pose.YawDegrees, Tolerance);
        }
    }
}
