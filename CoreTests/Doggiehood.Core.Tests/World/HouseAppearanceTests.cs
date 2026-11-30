using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#777: Core's one answer to "what does this house look like
    /// right now" (docs/specs/world/house-design.md#build-states).</summary>
    public class HouseAppearanceTests
    {
        private const int HouseId = 5;
        private const int BaseId = 7;
        private const int SchemeId = 3;

        private static House NewHouse(bool vacant) =>
            new House(HouseId, Quadrant.NorthEast, vacant, House.InitialLevel, null, BaseId, SchemeId);

        [Test]
        public void VacantHouseResolvesToFraming()
        {
            Assert.AreEqual(HouseBuildState.Framing, HouseAppearance.Resolve(NewHouse(true)).BuildState);
        }

        [Test]
        public void OccupiedHouseResolvesToFinished()
        {
            Assert.AreEqual(HouseBuildState.Finished, HouseAppearance.Resolve(NewHouse(false)).BuildState);
        }

        [Test]
        public void MoveInFlipsOnlyTheBuildState()
        {
            var house = NewHouse(true);
            var before = HouseAppearance.Resolve(house);
            house.MarkOccupied();
            var after = HouseAppearance.Resolve(house);

            Assert.AreEqual(HouseBuildState.Framing, before.BuildState);
            Assert.AreEqual(HouseBuildState.Finished, after.BuildState);
            Assert.AreEqual(before.BaseId, after.BaseId);
            Assert.AreEqual(before.SchemeId, after.SchemeId);
            Assert.AreEqual(HouseId, house.Id);
            Assert.AreEqual(House.InitialLevel, house.Level);
        }

        [Test]
        public void CarriesBaseIdAndSchemeId()
        {
            var appearance = HouseAppearance.Resolve(NewHouse(true));
            Assert.AreEqual(BaseId, appearance.BaseId);
            Assert.AreEqual(SchemeId, appearance.SchemeId);
        }

        [Test]
        public void ResolutionIsDeterministicForTheSameHouseState()
        {
            var a = HouseAppearance.Resolve(NewHouse(true));
            var b = HouseAppearance.Resolve(NewHouse(true));
            Assert.AreEqual(a, b);
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
        }

        [Test]
        public void ModelNameFollowsBuildState()
        {
            Assert.AreEqual("base-07-framing", HouseAppearance.Resolve(NewHouse(true)).ModelName);
            Assert.AreEqual("base-07-level1", HouseAppearance.Resolve(NewHouse(false)).ModelName);
        }

        [Test]
        public void DefaultHouseUsesTheDefaultBaseAndScheme()
        {
            var house = new House(1, Quadrant.NorthEast);
            Assert.AreEqual(HouseBases.FirstBaseId, house.BaseId);
            Assert.AreEqual(HouseBases.FirstSchemeId, house.SchemeId);
        }
    }
}
