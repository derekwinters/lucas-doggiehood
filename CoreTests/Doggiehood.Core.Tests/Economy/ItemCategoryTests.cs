using System.Linq;
using Doggiehood.Core.Economy;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Economy
{
    /// <summary>#949: every purchasable item has a category, and each category
    /// has a fixed per-house limit (Derek, 2026-11-29).</summary>
    public class ItemCategoryTests
    {
        [Test]
        public void EveryPurchasableItem_HasACategory_AndFindOnlyItemsHaveNone()
        {
            foreach (var item in ItemCatalog.Items)
            {
                if (item.Cost.HasValue)
                {
                    Assert.That(item.Category, Is.Not.EqualTo(ItemCategory.None), item.Name);
                }
                else
                {
                    Assert.That(item.Category, Is.EqualTo(ItemCategory.None), item.Name);
                }
            }
        }

        [TestCase("pool", ItemCategory.Pool)]
        [TestCase("fence", ItemCategory.Fence)]
        [TestCase("bed", ItemCategory.Comfort)]
        [TestCase("cushion", ItemCategory.Comfort)]
        [TestCase("blanket", ItemCategory.Comfort)]
        [TestCase("toy", ItemCategory.Toy)]
        [TestCase("ball", ItemCategory.Toy)]
        [TestCase("chew bone", ItemCategory.Toy)]
        [TestCase("puppy", ItemCategory.None)]
        public void CatalogItems_AreInTheAgreedCategory(string name, ItemCategory expected)
        {
            Assert.That(ItemCatalog.Get(name).Category, Is.EqualTo(expected));
        }

        [Test]
        public void Limits_MatchDereksNumbers()
        {
            Assert.That(ItemCategoryLimits.PerHouse(ItemCategory.Pool), Is.EqualTo(1));
            Assert.That(ItemCategoryLimits.PerHouse(ItemCategory.Fence), Is.EqualTo(1));
            Assert.That(ItemCategoryLimits.PerHouse(ItemCategory.Comfort), Is.EqualTo(1));
            Assert.That(ItemCategoryLimits.PerHouse(ItemCategory.Toy), Is.EqualTo(3));
        }

        [Test]
        public void ToyLimit_FitsTheLotsToyslots()
        {
            const int lotToySlots = 6; // #978
            Assert.That(ItemCategoryLimits.PerHouse(ItemCategory.Toy), Is.LessThanOrEqualTo(lotToySlots));
        }

        [Test]
        public void AnItemWithNoCategory_HasNoLimit()
        {
            Assert.That(ItemCategoryLimits.PerHouse(ItemCategory.None), Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void EveryPurchasableCategory_HasALimit_SoNothingIsSilentlyUnlimited()
        {
            foreach (var item in ItemCatalog.Items.Where(i => i.Cost.HasValue))
            {
                Assert.That(ItemCategoryLimits.PerHouse(item.Category), Is.LessThan(int.MaxValue), item.Name);
            }
        }
    }
}
