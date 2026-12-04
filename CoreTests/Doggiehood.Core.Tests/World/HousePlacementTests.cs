using System;
using Doggiehood.Core.Art;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// Which way a house faces (#127/#128/#461): squarely toward the road its
    /// lot's front walkway attaches to. #789 retired the Kenney kit placement
    /// (×7 kit scale, front-setback position, kit footprints) that these tests
    /// also used to cover; where a house stands is HouseSite's (#1111).
    /// </summary>
    public class HousePlacementTests
    {
        private static WalkEdge FrontWalkwayFor(HouseLot lot)
        {
            Assert.That(NeighborhoodLayout.WalkNetwork.TryGetFrontWalkway(lot.HouseId, out var walkway),
                Is.True, $"house {lot.HouseId} has no front walkway");
            return walkway;
        }

        [Test]
        public void FrontFacing_IsAUnitCardinalDirection_TowardTheWalkwayAttachPoint()
        {
            // The facing rule (#127, retargeted by #128): squarely toward
            // the road the lot's front walkway attaches to.
            foreach (var lot in NeighborhoodLayout.HouseLots)
            {
                var facing = HousePlacement.FrontFacing(lot);

                Assert.That(facing.X == 0f || facing.Z == 0f, Is.True,
                    $"house {lot.HouseId} facing {facing} is not cardinal");
                Assert.That(Math.Abs(facing.X) + Math.Abs(facing.Z), Is.EqualTo(1f).Within(0.0001f),
                    $"house {lot.HouseId} facing {facing} is not a unit direction");

                var attach = FrontWalkwayFor(lot).B;
                var towardAttach = facing.X != 0f
                    ? (attach.X - lot.Position.X) * facing.X
                    : (attach.Z - lot.Position.Z) * facing.Z;
                Assert.That(towardAttach, Is.GreaterThan(0f),
                    $"house {lot.HouseId} must face its walkway attach point {attach}");
            }
        }

        [Test]
        public void FrontFacing_WithAZoneSpanningNetwork_UsesTheWalkwayFacing_NotTheZSignFallback()
        {
            // #405: FrontFacing keys the house's orientation off the lot's
            // front walkway, but for a zone lot (id >= 5) the starting-tile
            // NeighborhoodLayout.WalkNetwork has no such edge, so the single-arg
            // overload falls back to the crude Z-sign guess. Given a network
            // that DOES span the zone (the #398 map-derived graph shape,
            // hand-built here so the test needs no live GameState), the
            // network-aware overload must return the real street-ward facing
            // the walkway attaches to.
            //
            // The lot sits far out along +X but well within the north-south
            // road's span, so its nearest sidewalk is that NS road's east
            // sidewalk: the walkway-derived facing is along X (-1, 0), which
            // can never coincide with the Z-sign fallback (0, -1) — making the
            // "walkway facing, not the fallback" distinction unambiguous.
            var zoneLot = new HouseLot(
                HouseVariantAssignment.FirstZoneHouseId, Quadrant.NorthEast,
                new GridPoint(NeighborhoodLayout.LotDistanceFromCenter, 20f));

            var network = WalkNetwork.BuildFrom(NeighborhoodLayout.Roads, new[] { zoneLot });
            Assert.That(network.TryGetFrontWalkway(zoneLot.HouseId, out var walkway), Is.True,
                "the zone-spanning network must attach a front walkway to the zone lot");

            var walkwayFacing = HousePlacement.FacingToward(walkway.A, walkway.B);
            var zSignFallback = new GridPoint(0f, -Math.Sign(zoneLot.Position.Z));
            Assert.That(walkwayFacing, Is.Not.EqualTo(zSignFallback),
                "this lot is chosen so the walkway facing differs from the fallback");

            Assert.That(HousePlacement.FrontFacing(zoneLot, network), Is.EqualTo(walkwayFacing),
                "the network-aware FrontFacing must use the walkway-derived facing");

            // And the single-arg overload (starting-tile network only) still
            // gives the fallback for a zone lot — the overload is what changes.
            Assert.That(HousePlacement.FrontFacing(zoneLot), Is.EqualTo(zSignFallback),
                "without a zone-spanning network the zone lot falls back to the Z-sign guess");
        }

        [Test]
        public void PredeterminedFrontFacing_AtUnlock_MatchesTheActualBuiltFacing_AndDiffersFromTheZSignGuess()
        {
            // #461: a zone lot's trees are pre-baked at UNLOCK time, before its
            // house (and so its front-walkway edge) exists. The predetermined
            // facing — resolved by projecting the lot centre onto its nearest
            // sidewalk in the map-spanning network — must equal the facing the
            // house actually gets once built (FrontFacing(lot, network) with the
            // walkway present), or #434's "never regenerate trees on build"
            // assumption breaks. It must also differ from the crude Z-sign guess,
            // proving the fix is meaningful for this lot.
            var state = GameState.CreateNew();
            state.SetTargetMap(Doggiehood.Core.Tests.World.FrontierTestWorld.LoadAuthoredTargetMap());
            state.Wallet.Deposit(1_000_000);
            Assert.That(state.TryUnlockTile(Doggiehood.Core.Tests.World.FrontierTestWorld.FirstTile), Is.True, "the first zone unlocks");

            var lot = Doggiehood.Core.Tests.World.FrontierTestWorld.FirstTileLots()[0];
            var zSignGuess = new GridPoint(0f, -Math.Sign(lot.Position.Z));

            // At unlock the lot has no built house / walkway edge yet.
            Assert.That(state.WalkNetwork.TryGetFrontWalkway(lot.HouseId, out _), Is.False,
                "precondition: no front walkway exists for the unbuilt zone lot");
            var predetermined = HousePlacement.PredeterminedFrontFacing(lot, state.WalkNetwork);
            Assert.That(predetermined, Is.Not.EqualTo(zSignGuess),
                "the predetermined facing must be the real street-ward facing, not the Z-sign guess");

            // Build the house; the walkway now exists and FrontFacing resolves it.
            Assert.That(state.TryBuildHouse(lot.HouseId), Is.True, "the zone house builds");
            Assert.That(state.WalkNetwork.TryGetFrontWalkway(lot.HouseId, out _), Is.True,
                "the built house grows its front walkway");
            var actual = HousePlacement.FrontFacing(lot, state.WalkNetwork);

            Assert.That(predetermined, Is.EqualTo(actual),
                "predetermined-at-unlock facing must equal the actual built walkway facing");
        }
    }
}
