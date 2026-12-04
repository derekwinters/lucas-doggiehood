using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.World;
using NUnit.Framework;
using static Doggiehood.Core.Tests.World.StreetPropFixtures;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #812: the rules hold on every tile and across the whole map
    /// (docs/specs/world/world-art.md#street-props). <b>Invariant — no street prop stands on a
    /// paved landing, a driveway apron or the sidewalk, or overlaps another street prop, and
    /// nothing is placed twice.</b>
    /// </summary>
    public class StreetPropMapTests
    {
        private const double SameSpot = 1e-6;

        private static void AssertNoOverlapsOrRepeats(IReadOnlyList<StreetProp> props, string at)
        {
            for (var i = 0; i < props.Count; i++)
            {
                for (var k = i + 1; k < props.Count; k++)
                {
                    Assert.That(StreetProp.Distance(props[i].Footprint, props[k].Footprint), Is.GreaterThan(0.0),
                        $"{at}: {props[i]} overlaps {props[k]}");
                    Assert.That(PavingPoint.Distance(props[i].Position, props[k].Position), Is.GreaterThan(SameSpot),
                        $"{at}: placed twice");
                }
            }
        }

        [Test]
        public void OnEveryTile_EveryStripPropStandsOnGrass_AndNoPropsOverlap()
        {
            foreach (var config in Configurations())
            {
                var at = Describe(config.Type, config.BaseId, config.Mirrored, config.LastFacing);
                var lots = Lots(config.Type, At, config.BaseId, config.Mirrored, config.LastFacing);
                var props = StreetPropLayout.ForTile(config.Type, At, lots, _ => null);
                var surface = StreetSurface.For(config.Type, At, lots.Select(l => StreetPropLayout.ApronOf(l.Site)));
                foreach (var prop in props.Where(p => p.Kind != StreetPropKind.Bench))
                {
                    Assert.That(surface.IsOnGrass(prop.GroundFootprint), $"{at}: {prop} off the grass");
                }

                AssertNoOverlapsOrRepeats(props, at);
            }
        }

        [Test]
        public void TheWholeAuthoredMap_Unlocked_AndBuilt_PlacesEveryPropOnce_WithNoOverlaps()
        {
            var state = FullyBuiltAuthoredMap();
            var props = StreetPropLayout.For(state);
            Assert.That(props.Count(p => p.Kind == StreetPropKind.Mailbox), Is.EqualTo(state.Houses.Count),
                "a mailbox per built house");
            var roadTiles = state.Map.Tiles.Where(t => TileCatalog.Get(t.Value).RoadEdges.Count > 0).ToList();
            Assert.That(roadTiles.Count, Is.GreaterThan(TileCatalog.Types.Count), "precondition: the whole map is unlocked");
            Assert.That(props.Count(p => p.Kind == StreetPropKind.FireHydrant), Is.EqualTo(roadTiles.Count),
                "a hydrant per road tile");
            Assert.That(props.Select(p => p.Tile).Distinct().Count(), Is.EqualTo(roadTiles.Count));
            AssertNoOverlapsOrRepeats(props, "the authored map");

            var aprons = state.Houses.Select(h => StreetPropLayout.ApronOf(HouseSite.For(state.GetHouseLot(h.Id), state)))
                .ToList();
            foreach (var prop in props.Where(p => p.Kind != StreetPropKind.Bench))
            {
                foreach (var apron in aprons)
                {
                    Assert.That(StreetProp.Distance(apron, prop.GroundFootprint), Is.GreaterThan(0.0),
                        $"{prop} on a driveway apron");
                }
            }
        }

        [Test]
        public void ForAGame_MatchesItsTilesLaidOutOneByOne()
        {
            var state = FullyBuiltAuthoredMap();
            var all = StreetPropLayout.For(state);
            foreach (var tile in state.Map.Tiles.Keys)
            {
                var one = StreetPropLayout.ForTile(state, tile);
                Assert.That(one.Select(p => p.ToString()), Is.EqualTo(all.Where(p => p.Tile.Equals(tile)).Select(p => p.ToString())),
                    $"{tile.Col},{tile.Row}");
            }
        }

        [Test]
        public void AnUnlockedTile_GainsItsPropsWhenUnlocked_AndAMailboxWhenAHouseIsBuilt()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked(1000);
            var tile = FrontierTestWorld.FirstTile;
            Assert.That(StreetPropLayout.ForTile(state, tile), Is.Not.Empty, "an unlocked tile has its props");
            Assert.That(StreetPropLayout.ForTile(state, tile).Any(p => p.Kind == StreetPropKind.Mailbox), Is.False);
            var hydrant = StreetPropLayout.ForTile(state, tile).Single(p => p.Kind == StreetPropKind.FireHydrant);

            Assert.That(state.TryBuildHouse(FrontierTestWorld.FirstLotId), "precondition: the house builds");
            var built = StreetPropLayout.ForTile(state, tile);
            Assert.That(built.Count(p => p.Kind == StreetPropKind.Mailbox), Is.EqualTo(1));
            Assert.That(built.Single(p => p.Kind == StreetPropKind.FireHydrant).Position.ToString(),
                Is.EqualTo(hydrant.Position.ToString()), "a hydrant never moves when a house is built");
        }

        /// <summary>The authored map with every tile unlocked and every lot built, as a save
        /// restores it.</summary>
        private static GameState FullyBuiltAuthoredMap()
        {
            var state = GameState.CreateNew();
            var target = FrontierTestWorld.LoadAuthoredTargetMap();
            state.SetTargetMap(target);
            foreach (var tile in target.Tiles.Where(t => !state.Map.HasTileAt(t.Key)))
            {
                state.RestoreUnlockedTile(tile.Key, tile.Value);
            }

            foreach (var tile in state.Map.Tiles.Keys)
            {
                foreach (var lot in state.LotsForUnlockedTile(tile))
                {
                    state.RestoreBuiltHouse(lot.HouseId, House.InitialLevel, isVacant: false,
                        HouseVariantAssignment.ForHouse(lot.HouseId));
                }
            }

            return state;
        }
    }
}
