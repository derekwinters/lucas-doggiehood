using System;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Economy;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>#975: the model-family table (spec #970/#1030, art-style.md "Level of detail on
    /// zoom-out") says, per in-game model family, whether it has levels, is exempt, or may be
    /// hidden. Unity reads it and never decides on its own.</summary>
    public class ModelLodTests
    {
        private static readonly LodFamily[] All = (LodFamily[])Enum.GetValues(typeof(LodFamily));

        // The spec's hide list: balls, toys, the chew bone, the package, beds, cushions,
        // blankets, the bench, the newspaper box, signs, mailboxes and hydrants.
        private static readonly LodFamily[] HideList =
        {
            LodFamily.Ball, LodFamily.Toy, LodFamily.ChewBone, LodFamily.Package, LodFamily.Bed,
            LodFamily.Cushion, LodFamily.Blanket, LodFamily.Bench, LodFamily.NewspaperBox,
            LodFamily.StopSign, LodFamily.Mailbox, LodFamily.FireHydrant,
        };

        // Always drawn: dogs, houses, trees, the pest bugs, lamp posts, fences, pools and the truck
        // (and the flat ground pieces, which are exempt and never hidden).
        private static readonly LodFamily[] AlwaysDrawn =
        {
            LodFamily.Dog, LodFamily.House, LodFamily.Tree, LodFamily.PestBug, LodFamily.LampPost,
            LodFamily.FenceBoardPanel, LodFamily.FencePiece, LodFamily.Pool, LodFamily.DeliveryTruck,
            LodFamily.Road, LodFamily.Paving, LodFamily.Ground,
        };

        // Exempt: every in-game model of at most 300 triangles at LOD0 (#1030–#1033: the stop
        // sign, mailbox, bench and newspaper box; every fence post and every split-rail and
        // chain-link piece; the chew bone and the package) and every flat ground piece.
        private static readonly LodFamily[] Exempt =
        {
            LodFamily.StopSign, LodFamily.Mailbox, LodFamily.Bench, LodFamily.NewspaperBox,
            LodFamily.FencePiece, LodFamily.ChewBone, LodFamily.Package,
            LodFamily.Road, LodFamily.Paving, LodFamily.Ground,
        };

        [Test]
        public void EveryFamilyIsEitherOnTheHideListOrAlwaysDrawn()
        {
            Assert.That(HideList.Concat(AlwaysDrawn).OrderBy(f => f), Is.EqualTo(All.OrderBy(f => f)));
        }

        [Test]
        public void EveryHideListModel_MayHide()
        {
            foreach (var family in HideList)
            {
                Assert.That(ModelLod.MayHide(family), Is.True, family.ToString());
            }
        }

        [Test]
        public void EveryAlwaysDrawnFamily_NeverHides()
        {
            foreach (var family in AlwaysDrawn)
            {
                Assert.That(ModelLod.MayHide(family), Is.False, family.ToString());
            }
        }

        [Test]
        public void EveryLightModelAndFlatGroundPiece_IsExempt_AndNothingElse()
        {
            foreach (var family in All)
            {
                Assert.That(ModelLod.IsExempt(family), Is.EqualTo(Exempt.Contains(family)), family.ToString());
            }
        }

        [Test]
        public void TheMeshLevels_FollowFromExemptAndMayHide()
        {
            // An exempt model ships LOD0 only; a may-hide model LOD0 and LOD1; the rest three.
            foreach (var family in All)
            {
                var expected = ModelLod.IsExempt(family) ? 1 : ModelLod.MayHide(family) ? 2 : 3;
                Assert.That(ModelLod.MeshLevelCount(family), Is.EqualTo(expected), family.ToString());
            }
        }

        [Test]
        public void AnExemptModelThatIsAlwaysDrawn_HasNoLodGroup_TheRestDo()
        {
            foreach (var family in All)
            {
                var expected = !(ModelLod.IsExempt(family) && !ModelLod.MayHide(family));
                Assert.That(ModelLod.HasLodGroup(family), Is.EqualTo(expected), family.ToString());
            }
        }

        [Test]
        public void ALevelledAlwaysDrawnModel_SwitchesAt35And12Px_AndItsLastLevelReachesZero()
        {
            Assert.That(ModelLod.ScreenTransitions(LodFamily.Dog),
                Is.EqualTo(new[] { LodSwitch.Lod1ScreenFraction, LodSwitch.Lod2ScreenFraction, 0f }));
        }

        [Test]
        public void AMayHideModelWithLevels_IsLod0ThenLod1ThenHiddenBelow12Px()
        {
            Assert.That(ModelLod.ScreenTransitions(LodFamily.Ball),
                Is.EqualTo(new[] { LodSwitch.Lod1ScreenFraction, LodSwitch.Lod2ScreenFraction }));
        }

        [Test]
        public void AnExemptMayHideModel_IsLod0ThenHiddenBelow12Px()
        {
            Assert.That(ModelLod.ScreenTransitions(LodFamily.StopSign),
                Is.EqualTo(new[] { LodSwitch.Lod2ScreenFraction }));
        }

        [Test]
        public void AnExemptAlwaysDrawnModel_HasNoTransitions()
        {
            Assert.That(ModelLod.ScreenTransitions(LodFamily.FencePiece), Is.Empty);
        }

        [Test]
        public void Invariant_NoAlwaysDrawnFamilyHides_AndOnlyMayHideFamiliesHideOnlyBelow12Px()
        {
            foreach (var family in All)
            {
                var transitions = ModelLod.ScreenTransitions(family);
                if (transitions.Count == 0)
                {
                    continue;
                }

                var last = transitions[transitions.Count - 1];
                if (ModelLod.MayHide(family))
                {
                    Assert.That(last, Is.EqualTo(LodSwitch.Lod2ScreenFraction), family.ToString());
                }
                else
                {
                    Assert.That(last, Is.EqualTo(0f), family + " is always drawn, so its last level reaches 0");
                }
            }
        }

        [Test]
        public void TheTransitionsMatchTheMeshLevels()
        {
            foreach (var family in All.Where(ModelLod.HasLodGroup))
            {
                Assert.That(ModelLod.ScreenTransitions(family).Count, Is.EqualTo(ModelLod.MeshLevelCount(family)),
                    family.ToString());
            }
        }

        [Test]
        public void EachInUseStreetProp_HasItsOwnFamily()
        {
            Assert.That(ModelLod.ForStreetProp(StreetPropKind.LampPost), Is.EqualTo(LodFamily.LampPost));
            Assert.That(ModelLod.ForStreetProp(StreetPropKind.FireHydrant), Is.EqualTo(LodFamily.FireHydrant));
            Assert.That(ModelLod.ForStreetProp(StreetPropKind.StopSign), Is.EqualTo(LodFamily.StopSign));
            Assert.That(ModelLod.ForStreetProp(StreetPropKind.Mailbox), Is.EqualTo(LodFamily.Mailbox));
            Assert.That(ModelLod.ForStreetProp(StreetPropKind.Bench), Is.EqualTo(LodFamily.Bench));
            Assert.That(ModelLod.ForStreetProp(StreetPropKind.NewspaperBox), Is.EqualTo(LodFamily.NewspaperBox));
        }

        [Test]
        public void OnlyThePrivacyAndPicketPanels_AreBoardPanelsWithLevels()
        {
            // #1033: the privacy and picket panels have levels; every post, and every split-rail
            // and chain-link piece, is exempt.
            foreach (var style in FenceStyles.All)
            {
                foreach (FencePieceKind kind in Enum.GetValues(typeof(FencePieceKind)))
                {
                    var boardPanel = kind == FencePieceKind.Panel
                                     && (style == FenceStyle.Privacy || style == FenceStyle.Picket);
                    Assert.That(ModelLod.ForFencePiece(style, kind),
                        Is.EqualTo(boardPanel ? LodFamily.FenceBoardPanel : LodFamily.FencePiece), style + " " + kind);
                }
            }
        }

        [Test]
        public void EachYardItemWithAModel_HasItsOwnFamily()
        {
            Assert.That(ModelLod.ForItem(ItemCatalog.ToyItemName), Is.EqualTo(LodFamily.Toy));
            Assert.That(ModelLod.ForItem(ItemCatalog.BallItemName), Is.EqualTo(LodFamily.Ball));
            Assert.That(ModelLod.ForItem(ItemCatalog.ChewBoneItemName), Is.EqualTo(LodFamily.ChewBone));
            Assert.That(ModelLod.ForItem(ComfortItemModels.BedItemName), Is.EqualTo(LodFamily.Bed));
            Assert.That(ModelLod.ForItem(ComfortItemModels.CushionItemName), Is.EqualTo(LodFamily.Cushion));
            Assert.That(ModelLod.ForItem(ComfortItemModels.BlanketItemName), Is.EqualTo(LodFamily.Blanket));
            Assert.That(() => ModelLod.ForItem(ItemCatalog.PuppyItemName), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void ALevelsResourcePath_FollowsItsSetsNaming()
        {
            // The house kit names a level <name>-lod1 (#972); every other set <name>_lod1.
            Assert.That(ModelLod.LevelResourcePath(LodFamily.House, "base-03-level1", 1), Is.EqualTo("base-03-level1-lod1"));
            Assert.That(ModelLod.LevelResourcePath(LodFamily.House, "piece-deck-base-03", 2),
                Is.EqualTo("piece-deck-base-03-lod2"));
            Assert.That(ModelLod.LevelResourcePath(LodFamily.Tree, "exports/tree-maple-large", 2),
                Is.EqualTo("exports/tree-maple-large_lod2"));
            Assert.That(ModelLod.LevelResourcePath(LodFamily.Ball, "exports/ball_red", 1), Is.EqualTo("exports/ball_red_lod1"));
            Assert.That(ModelLod.LevelResourcePath(LodFamily.Tree, "exports/tree-maple-large", 0),
                Is.EqualTo("exports/tree-maple-large"));
        }
    }
}
