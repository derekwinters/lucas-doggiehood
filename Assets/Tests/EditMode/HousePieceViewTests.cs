using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #783: a house draws each installed upgrade piece's per-base fitted model
    /// (<c>piece-garage-base-NN</c>, <c>piece-deck-base-NN</c>, <c>piece-patio-base-NN</c>)
    /// at its attach point, beside its base, following the base's yaw and mirror,
    /// in the world and in the house profile thumbnail.
    /// </summary>
    public class HousePieceViewTests
    {
        /// <summary>Transforms are set exactly; this only absorbs float rounding.</summary>
        private const float PositionTolerance = 0.001f;

        /// <summary>How far a drawn piece's renderer bounds may sit outside its Core
        /// footprint: the glb extents match bases_stats.json to a few centimetres.</summary>
        private const float BoundsTolerance = 0.06f;

        private const int DeckLevel = 3;

        private GameObject root;
        private GameState state;

        [SetUp]
        public void BuildWorld()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            WorldBuilder.ForceFencesVisible = false;

            // A starter house and a built zone house, both with a deck (and so a garage).
            state = FrontierEditModeWorld.WithFirstTileUnlocked(HouseBuildNumbers.Cost(0));
            var zoneLot = FrontierEditModeWorld.FirstTileLots(state)[0];
            Assert.That(state.TryBuildHouse(zoneLot.HouseId), Is.True, "the zone house builds");
            UpgradeTo(state.Houses[0].Id, DeckLevel);
            UpgradeTo(zoneLot.HouseId, DeckLevel);

            root = WorldBuilder.Build(state);
        }

        [TearDown]
        public void DestroyWorld()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            WorldBuilder.ForceFencesVisible = false;
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AHouseWithADeck_BuildsTheDeck_AtItsBasesBackAttachPoint()
        {
            foreach (var house in state.Houses.Where(h => h.Level >= DeckLevel))
            {
                var site = HouseSite.For(state.GetHouseLot(house.Id), state);
                var deckPiece = HousePieces.Get(house.BaseId, HousePieceType.Deck, site.Mirrored);
                var deck = PiecesOf(house.Id).Find(deckPiece.ModelName);
                Assert.That(deck, Is.Not.Null, $"house {house.Id} draws {deckPiece.ModelName}");

                var back = HousePieces.AttachPoint(house.BaseId, HouseAttachKind.Back, site.Mirrored);
                var placement = site.Layout.Placement;
                var expected = site.Frame.ToWorld(placement.PivotAcross + back.X, placement.PivotDepth + back.Y);
                Assert.That(deck.position.x, Is.EqualTo(expected.X).Within(PositionTolerance), $"house {house.Id} deck X");
                Assert.That(deck.position.z, Is.EqualTo(expected.Z).Within(PositionTolerance), $"house {house.Id} deck Z");
                Assert.That(deck.position.y, Is.EqualTo(0f).Within(PositionTolerance), $"house {house.Id} deck on the ground");

                var footprint = site.Frame.ToWorld(placement.ToLot(deckPiece.Footprint));
                var drawn = XZBounds(deck.gameObject);
                Assert.That(drawn.MinX, Is.GreaterThanOrEqualTo(footprint.MinX - BoundsTolerance), $"house {house.Id} deck min X");
                Assert.That(drawn.MaxX, Is.LessThanOrEqualTo(footprint.MaxX + BoundsTolerance), $"house {house.Id} deck max X");
                Assert.That(drawn.MinZ, Is.GreaterThanOrEqualTo(footprint.MinZ - BoundsTolerance), $"house {house.Id} deck min Z");
                Assert.That(drawn.MaxZ, Is.LessThanOrEqualTo(footprint.MaxZ + BoundsTolerance), $"house {house.Id} deck max Z");
            }
        }

        [Test]
        public void EveryInstalledPiece_IsItsFittedModel_AndNoOtherPieceIsDrawn()
        {
            foreach (var house in state.Houses)
            {
                var expected = HouseModelResolver.ResolvePieceModels(house).Select(p => p.ModelName).ToList();
                var houseRoot = root.transform.Find(WorldBuilder.HouseNamePrefix + house.Id);
                var pieces = houseRoot.Find(WorldBuilder.HousePiecesChildName);
                var drawn = pieces == null
                    ? new List<string>()
                    : pieces.Cast<Transform>().Select(t => t.name).ToList();
                Assert.That(drawn, Is.EqualTo(expected), $"house {house.Id} at level {house.Level}");

                foreach (var name in expected)
                {
                    var source = Resources.Load<GameObject>(name);
                    Assert.That(source, Is.Not.Null, name + " loads from Resources");
                    Assert.That(MeshNames(pieces.Find(name).gameObject), Is.EquivalentTo(MeshNames(source)),
                        $"house {house.Id} draws {name}");
                }
            }
        }

        [Test]
        public void TheProfileThumbnail_DrawsTheBaseAndItsInstalledPieces()
        {
            foreach (var house in state.Houses.Where(h => h.Level >= DeckLevel))
            {
                var portrait = PortraitSubjects.ForHouse(house);
                try
                {
                    var expected = MeshNames(Resources.Load<GameObject>(HouseModelResolver.ResolveModelName(house)));
                    foreach (var piece in HouseModelResolver.ResolvePieceModels(house))
                    {
                        expected.AddRange(MeshNames(Resources.Load<GameObject>(piece.ModelName)));
                    }

                    Assert.That(MeshNames(portrait), Is.EquivalentTo(expected),
                        $"house {house.Id}: the thumbnail draws its base and every installed piece");
                }
                finally
                {
                    Object.DestroyImmediate(portrait);
                }
            }
        }

        private void UpgradeTo(int houseId, int level)
        {
            while (state.Houses.Single(h => h.Id == houseId).Level < level)
            {
                var next = state.Houses.Single(h => h.Id == houseId).Level + 1;
                state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(next));
                Assert.That(state.TryUpgradeHouse(houseId), Is.True, $"house {houseId} upgrades to level {next}");
            }
        }

        private Transform PiecesOf(int houseId)
        {
            var houseRoot = root.transform.Find(WorldBuilder.HouseNamePrefix + houseId);
            Assert.That(houseRoot, Is.Not.Null, $"house {houseId} is built");
            var pieces = houseRoot.Find(WorldBuilder.HousePiecesChildName);
            Assert.That(pieces, Is.Not.Null, $"house {houseId} draws its pieces");
            return pieces;
        }

        private static List<string> MeshNames(GameObject go)
        {
            return go.GetComponentsInChildren<MeshFilter>(true)
                .Where(f => f.sharedMesh != null).Select(f => f.sharedMesh.name)
                .ToList();
        }

        private static LotRect XZBounds(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers, Is.Not.Empty, model.name + " has renderers");
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            return new LotRect(bounds.min.x, bounds.max.x, bounds.min.z, bounds.max.z);
        }
    }
}
