using System.Linq;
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

        [Test]
        public void AVacantHouse_ResolvesItsStoredBasesFramingModel_AtEveryLevel()
        {
            // #609: a vacant house draws its base's framing version, never the
            // finished shell; the world and the profile thumbnail both read this.
            for (var baseId = Doggiehood.Core.World.HouseBases.FirstBaseId;
                 baseId <= Doggiehood.Core.World.HouseBases.Count; baseId++)
            {
                for (var level = Doggiehood.Core.World.House.InitialLevel;
                     level <= HouseUpgradeNumbers.MaxLevel; level++)
                {
                    var house = new Doggiehood.Core.World.House(HouseVariantAssignment.FirstZoneHouseId,
                        Doggiehood.Core.World.Quadrant.NorthEast, isVacant: true, level: level, baseId: baseId);
                    Assert.That(HouseModelResolver.ResolveModelName(house), Is.EqualTo($"base-{baseId:00}-framing"),
                        $"vacant base {baseId} level {level}");
                }
            }
        }

        [Test]
        public void MovingIn_SwitchesTheResolvedModelFromFramingToFinished()
        {
            var house = new Doggiehood.Core.World.House(HouseVariantAssignment.FirstZoneHouseId,
                Doggiehood.Core.World.Quadrant.NorthEast, isVacant: true, baseId: Doggiehood.Core.World.HouseBases.Count);
            Assert.That(HouseModelResolver.ResolveModelName(house), Is.EqualTo(
                Doggiehood.Core.World.HouseBases.Get(house.BaseId).FramingModelName));

            house.MarkOccupied();

            Assert.That(HouseModelResolver.ResolveModelName(house), Is.EqualTo(
                Doggiehood.Core.World.HouseBases.Get(house.BaseId).FinishedModelName));
        }

        [Test]
        public void AHouse_ResolvesEachInstalledPiecesFittedModel_AtItsAttachPoint_InTheBasesModelFrame()
        {
            // #783: each installed piece draws its per-base fitted model with its origin
            // on its attach point, in the imported base model's local ground frame (the
            // frame the base is yawed and mirrored in, so the pieces follow it).
            for (var baseId = Doggiehood.Core.World.HouseBases.FirstBaseId;
                 baseId <= Doggiehood.Core.World.HouseBases.Count; baseId++)
            {
                for (var level = Doggiehood.Core.World.House.InitialLevel;
                     level <= HouseUpgradeNumbers.MaxLevel; level++)
                {
                    var house = new Doggiehood.Core.World.House(HouseVariantAssignment.FirstZoneHouseId,
                        Doggiehood.Core.World.Quadrant.NorthEast, isVacant: false, level: level, baseId: baseId);
                    var pieces = HouseModelResolver.ResolvePieceModels(house);
                    var installed = Doggiehood.Core.World.HousePieces.InstalledAt(baseId, level);
                    Assert.That(pieces.Count, Is.EqualTo(installed.Count), $"base {baseId} level {level}: one model per piece");
                    for (var i = 0; i < installed.Count; i++)
                    {
                        var what = $"base {baseId} level {level} {installed[i].Type}";
                        var attach = Doggiehood.Core.World.HousePieces.AttachPoint(baseId, installed[i].Attach);
                        var expected = BlenderModelAxes.BlenderToModelLocal(attach);
                        Assert.That(pieces[i].ModelName, Is.EqualTo($"piece-{installed[i].Type.ToString().ToLowerInvariant()}-base-{baseId:00}"), what);
                        Assert.That(pieces[i].ModelLocal, Is.EqualTo(expected), what + ": on its attach point");
                    }
                }
            }
        }

        [Test]
        public void ALevelThreeHouse_DrawsItsDeck_AtItsBasesBackAttachPoint()
        {
            var house = new Doggiehood.Core.World.House(1, Doggiehood.Core.World.Quadrant.NorthEast,
                isVacant: false, level: 3, baseId: 4);
            var deck = HouseModelResolver.ResolvePieceModels(house).Single(p => p.ModelName == "piece-deck-base-04");
            var back = Doggiehood.Core.World.HouseBases.Get(4).Back;
            Assert.That(deck.ModelLocal, Is.EqualTo(new Doggiehood.Core.World.GridPoint(-back.X, -back.Y)));
        }

        [Test]
        public void TheThumbnailsMirror_IsTheWorldSitesMirror_ForEveryBuiltHouse_MirroredOrNot()
        {
            // #981: the house profile thumbnail has only the house, the world draws from
            // the house's site. Both must agree, so a mirrored house is mirrored in both.
            var sawMirrored = false;
            foreach (var mirrored in new[] { false, true })
            {
                var state = Doggiehood.Core.Tests.World.FrontierTestWorld.WithFirstTileUnlocked(ExtraCoins);
                foreach (var lot in Doggiehood.Core.Tests.World.FrontierTestWorld.FirstTileLots())
                {
                    Assert.That(state.TryBuildHouse(lot.HouseId), Is.True, $"lot {lot.HouseId} builds");
                }

                foreach (var house in state.Houses.ToList())
                {
                    // A starter ignores this, as it ignores a save that claims it is mirrored.
                    state.RestoreHouseMirror(house.Id, mirrored);
                }

                foreach (var house in state.Houses)
                {
                    var site = Doggiehood.Core.World.HouseSite.For(state.GetHouseLot(house.Id), state);
                    Assert.That(HouseModelResolver.ResolveMirrored(house), Is.EqualTo(site.Mirrored),
                        $"house {house.Id}, mirror set to {mirrored}");
                    sawMirrored |= site.Mirrored;
                }
            }

            Assert.That(sawMirrored, Is.True, "a mirrored house is covered");
        }

        [Test]
        public void AStarterHouse_IsNeverDrawnMirrored_EvenWhenItsRecordSaysItIs()
        {
            // house-design.md: a starter house is never mirrored, and its layout never
            // mirrors it, so its thumbnail never does either.
            var starter = new Doggiehood.Core.World.House(1, Doggiehood.Core.World.Quadrant.NorthEast,
                isVacant: false, mirrored: true);
            var zone = new Doggiehood.Core.World.House(HouseVariantAssignment.FirstZoneHouseId,
                Doggiehood.Core.World.Quadrant.NorthEast, isVacant: false, mirrored: true);
            Assert.That(HouseModelResolver.ResolveMirrored(starter), Is.False);
            Assert.That(HouseModelResolver.ResolveMirrored(zone), Is.True);
        }

        private const int ExtraCoins = 100000000;
    }
}
