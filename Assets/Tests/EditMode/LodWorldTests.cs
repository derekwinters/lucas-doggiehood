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
    /// #975: every model <see cref="WorldBuilder"/> builds carries the LODGroup its Core entry
    /// (<see cref="ModelLod"/>) gives it: each house one group on its root covering its base and
    /// every piece, each tree, each board fence panel and each street prop its own; every exempt,
    /// always-drawn piece (a fence post, a split-rail or chain-link piece) none. A tap on a house
    /// hits its one root collider at every level.
    /// </summary>
    public class LodWorldTests
    {
        private GameObject root;
        private GameState state;

        [SetUp]
        public void BuildWorldWithPiecesAndFences()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            WorldBuilder.ForceFencesVisible = true;
            state = GameState.CreateNew();
            foreach (var house in state.Houses.ToList())
            {
                state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(HousePieces.LevelAddingPiece(HousePieceType.Garage)));
                Assert.That(state.TryUpgradeHouse(house.Id), Is.True, $"sanity: house {house.Id} gets its garage");
            }

            root = WorldBuilder.Build(state);
        }

        [TearDown]
        public void DestroyWorld()
        {
            WorldBuilder.ForceFencesVisible = false;
            Object.DestroyImmediate(root);
        }

        [Test]
        public void EveryHouse_HasOneLodGroupOnItsRoot_CoveringItsBaseAndEveryPiece()
        {
            var views = root.GetComponentsInChildren<HouseView>();
            Assert.That(views, Is.Not.Empty);
            foreach (var view in views)
            {
                var what = "house " + view.HouseId;
                var group = view.GetComponent<LODGroup>();
                LodAssert.MatchesCore(group, LodFamily.House, what);
                Assert.That(view.GetComponentsInChildren<LODGroup>(true).Length, Is.EqualTo(1), what + ": one group per house");

                var lod0 = group.GetLODs()[0].renderers;
                var model = view.transform.Find(WorldBuilder.HouseModelChildName);
                var pieces = view.transform.Find(WorldBuilder.HousePiecesChildName);
                Assert.That(pieces, Is.Not.Null, what + ": sanity, it has its garage");
                Assert.That(lod0, Is.EquivalentTo(model.GetComponentsInChildren<Renderer>(true)
                    .Concat(pieces.GetComponentsInChildren<Renderer>(true))), what + ": LOD0 is the base and its pieces");
                foreach (var level in new[] { 1, 2 })
                {
                    var levelRoot = view.transform.Find(LodGroups.LevelName(level));
                    Assert.That(levelRoot, Is.Not.Null, what + ": draws its LOD" + level);
                    Assert.That(levelRoot.Find(WorldBuilder.HousePiecesChildName), Is.Not.Null,
                        what + ": its pieces switch with it at LOD" + level);
                    Assert.That(group.GetLODs()[level].renderers, Is.EquivalentTo(levelRoot.GetComponentsInChildren<Renderer>(true)));
                }
            }
        }

        [Test]
        public void ATapOnAHouse_HitsItsOneRootCollider_AtEveryLevel()
        {
            foreach (var view in root.GetComponentsInChildren<HouseView>())
            {
                var colliders = view.GetComponents<Collider>();
                Assert.That(colliders.Length, Is.EqualTo(1), "house " + view.HouseId + ": one tap collider, on its root");
                LodAssert.TapHitsTheSameObjectAtEveryLevel(view.GetComponent<LODGroup>(), colliders[0], "house " + view.HouseId);
            }
        }

        [Test]
        public void RedrawingAHouse_KeepsOneLodGroup_OverItsNewModel()
        {
            var view = root.GetComponentsInChildren<HouseView>().First();
            var house = state.Houses.Single(h => h.Id == view.HouseId);
            WorldBuilder.RedrawHouseModel(view, house, HouseSite.ForHouse(house, state.GetHouseLot(house.Id), state));

            LodAssert.MatchesCore(view.GetComponent<LODGroup>(), LodFamily.House, "the redrawn house");
            foreach (var level in new[] { 1, 2 })
            {
                Assert.That(view.transform.Cast<Transform>().Count(t => t.name == LodGroups.LevelName(level)), Is.EqualTo(1),
                    "the old levels are gone, the new ones drawn once");
            }
        }

        [Test]
        public void EveryYardTree_CarriesItsOwnLodGroup()
        {
            var trees = root.transform.Cast<Transform>()
                .Where(t => t.name.StartsWith(WorldBuilder.YardLandscapingNamePrefix))
                .SelectMany(t => t.Cast<Transform>()).ToList();
            Assert.That(trees, Is.Not.Empty);
            foreach (var tree in trees)
            {
                LodAssert.MatchesCore(tree.GetComponent<LODGroup>(), LodFamily.Tree, tree.name);
            }
        }

        [Test]
        public void EveryFencePiece_HasTheLodGroupItsCoreFamilyGives()
        {
            var fences = root.transform.Cast<Transform>()
                .Where(t => t.name.StartsWith(WorldBuilder.FenceNamePrefix)).ToList();
            Assert.That(fences, Is.Not.Empty, "sanity: the garaged houses are fenced");
            var sawPanelWithLevels = false;
            foreach (var fence in fences)
            {
                var houseId = int.Parse(fence.name.Substring(WorldBuilder.FenceNamePrefix.Length));
                var style = FenceStyles.ForHouse(houseId);
                foreach (Transform piece in fence)
                {
                    var kind = new[] { FencePieceKind.Panel, FencePieceKind.LinePost, FencePieceKind.CornerPost, FencePieceKind.EndPost }
                        .Single(k => piece.name.StartsWith(WorldBuilder.FencePieceNamePrefix + k + " "));
                    var family = ModelLod.ForFencePiece(style, kind);
                    if (ModelLod.HasLodGroup(family))
                    {
                        LodAssert.MatchesCore(piece.GetComponent<LODGroup>(), family, style + " " + piece.name);
                        sawPanelWithLevels = true;
                    }
                    else
                    {
                        LodAssert.HasNone(piece.gameObject, style + " " + piece.name);
                    }
                }
            }

            if (!fences.Any(f => ModelLod.HasLodGroup(ModelLod.ForFencePiece(
                    FenceStyles.ForHouse(int.Parse(f.name.Substring(WorldBuilder.FenceNamePrefix.Length))), FencePieceKind.Panel))))
            {
                Assert.Ignore("no privacy or picket fence in this world");
            }

            Assert.That(sawPanelWithLevels, Is.True);
        }
    }
}
