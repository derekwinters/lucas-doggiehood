using Doggiehood.Core.Art;
using Doggiehood.Core.Expansion;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>
    /// #464: the house -> model-resource-name resolution used by
    /// WorldBuilder.BuildHouse is a single Core.Art function
    /// (<see cref="HouseModelResolver"/>) so the world and the house-profile
    /// render-to-texture snapshot resolve a house's model from ONE source.
    /// #1111 made that model the house's stored Blender base; #789 removed the
    /// Kenney per-level ladder overload.
    /// </summary>
    public class HouseModelResolverTests
    {
        [Test]
        public void AHouse_ResolvesItsStoredBasesFinishedBlenderModel_AtEveryLevel_NeverAKenneyMesh()
        {
            // #1111: every house draws base-NN-level1 of its stored base, whatever
            // its id, level or legacy ladder variant.
            for (var baseId = Doggiehood.Core.World.HouseBases.FirstBaseId;
                 baseId <= Doggiehood.Core.World.HouseBases.Count; baseId++)
            {
                foreach (var id in new[] { 1, HouseVariantAssignment.FirstZoneHouseId })
                {
                    for (var level = Doggiehood.Core.World.House.InitialLevel;
                         level <= HouseUpgradeNumbers.MaxLevel; level++)
                    {
                        var house = new Doggiehood.Core.World.House(id, Doggiehood.Core.World.Quadrant.NorthEast,
                            isVacant: false, level: level,
                            variant: HouseVariantAssignment.ForHouse(HouseVariantAssignment.FirstZoneHouseId),
                            baseId: baseId);
                        var name = HouseModelResolver.ResolveModelName(house);
                        Assert.That(name, Is.EqualTo($"base-{baseId:00}-level1"), $"house {id} base {baseId} level {level}");
                        Assert.That(name, Does.Not.StartWith("building-type-"));
                    }
                }
            }
        }
    }
}
