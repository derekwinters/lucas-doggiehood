using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Doggiehood.Core.Art;
using Doggiehood.Core.Quests;
using Doggiehood.Core.Showcase;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Showcase
{
    /// <summary>
    /// #868, STORE-SHOT-016: the showcase save the store screenshots are staged
    /// from. It is built through the game's own rules, from frozen inputs only
    /// (a fixed seed and a fixed time), so the same commit always builds the
    /// same neighborhood.
    /// </summary>
    public class ShowcaseSaveTests
    {
        internal static TileMap AuthoredTargetMap()
        {
            var definition = MapDefinition.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "docs", "tools", "map-data.json")));
            return MapLoader.Load(definition).Map;
        }

        internal static string RepoRoot([CallerFilePath] string thisFile = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", ".."));

        [Test]
        public void BuiltTwice_SerializesToIdenticalBytes()
        {
            var first = SaveCodec.Save(ShowcaseSave.Build(AuthoredTargetMap()));
            var second = SaveCodec.Save(ShowcaseSave.Build(AuthoredTargetMap()));

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void EveryStoredTime_IsTheFixedShowcaseTime()
        {
            var state = ShowcaseSave.Build(AuthoredTargetMap());

            Assert.That(state.QuestRefreshTimerStartedUtc, Is.EqualTo(ShowcaseSave.FixedUtc));
            Assert.That(state.LastRotationUtc, Is.EqualTo(ShowcaseSave.FixedUtc));
        }

        [Test]
        public void TheStreetHasGrown_BesideTheStartingIntersection()
        {
            var state = ShowcaseSave.Build(AuthoredTargetMap());

            Assert.That(state.UnlockedTiles, Is.Not.Empty, "STORE-SHOT-001: a grown street");
            Assert.That(state.OnboardingComplete, Is.True, "no tutorial UI in a store shot");
        }

        [Test]
        public void SeveralFinishedHouses_WearDifferentColourSchemes()
        {
            var state = ShowcaseSave.Build(AuthoredTargetMap());
            var schemes = state.Houses.Where(h => !h.IsVacant).Select(h => h.SchemeId).Distinct().Count();

            Assert.That(schemes, Is.GreaterThanOrEqualTo(ShowcaseSave.MinimumDistinctSchemes));
        }

        [Test]
        public void ADogIsAskingForHelp_AndADeliveryIsOnItsWay()
        {
            var state = ShowcaseSave.Build(AuthoredTargetMap());
            var quests = state.Quests.ActiveQuests.ToList();

            Assert.That(quests.Any(q => q.Status == QuestStatus.Available && q.DogName == ShowcaseSave.AskingDogName),
                "STORE-SHOT-001/002: one dog has a speech bubble and asks for help");
            Assert.That(quests.Any(q => q.Status == QuestStatus.Accepted && q.Type == QuestType.BuyGift
                    && q.DogName == ShowcaseSave.DeliveryDogName),
                "STORE-SHOT-003: a bought gift is being delivered");
        }

        [Test]
        public void TheDeliveryPayout_IsWhatCompletingTheBoughtGiftPays()
        {
            var state = ShowcaseSave.Build(AuthoredTargetMap());
            var gift = state.Quests.ActiveQuests.Single(q => q.DogName == ShowcaseSave.DeliveryDogName);

            Assert.That(ShowcaseSave.DeliveryPayout(state),
                Is.EqualTo(Doggiehood.Core.Economy.EconomyNumbers.PaidQuestPayout(gift.Cost.Value)),
                "STORE-SHOT-003: the toast shows the coins this delivery really pays");
        }

        [Test]
        public void ALevelFourHouse_HasABedOnItsPatio()
        {
            var state = ShowcaseSave.Build(AuthoredTargetMap());
            var house = state.Houses.Single(h => h.Id == ShowcaseSave.PatioHouseId);

            Assert.That(house.Level, Is.EqualTo(4), "STORE-SHOT-004: the patio arrives at level 4");
            Assert.That(state.Decorations.Any(d => d.HouseId == house.Id && d.ItemName == ComfortItemModels.BedItemName),
                "STORE-SHOT-004: a delivered bed on the patio");
            Assert.That(state.Dogs.Any(d => d.Name == ShowcaseSave.RestingDogName && d.HouseId == house.Id),
                "the resting dog lives there");
        }

        [Test]
        public void TheNewestHousehold_IsAParentAndPuppy_InAHouseJustFinished()
        {
            var state = ShowcaseSave.Build(AuthoredTargetMap());
            var household = ShowcaseSave.NewestHousehold(state);

            Assert.That(household.Count, Is.EqualTo(2), "STORE-SHOT-005: a parent and a puppy");
            Assert.That(household.Count(d => d.IsPuppy), Is.EqualTo(1));
            Assert.That(household.Select(d => d.HouseId).Distinct().Count(), Is.EqualTo(1));
            Assert.That(state.Houses.Single(h => h.Id == household[0].HouseId).IsVacant, Is.False);
        }

        [Test]
        public void ThereIsStillAnAffordableEmptyZoneToUnlock()
        {
            var state = ShowcaseSave.Build(AuthoredTargetMap());

            Assert.That(state.UnlockableFrontier(), Does.Contain(ShowcaseSave.UnlockOffer(state)),
                "STORE-SHOT-006: the gold lock sits on a frontier zone");
            Assert.That(state.Wallet.CanAfford(Doggiehood.Core.Expansion.TileUnlock.Cost(state.RoadTileCount)), Is.True,
                "a gold lock is an affordable one");
        }

        /// <summary>The frozen-input invariant, enforced on the source: nothing
        /// under Core/Showcase reads a clock or an unseeded random source.</summary>
        [Test]
        public void TheStoreCode_ReadsNoClock_AndNoUnseededRandomness()
        {
            var forbidden = new[]
            {
                "DateTime.Now", "DateTime.UtcNow", "DateTime.Today", "DateTimeOffset.Now", "DateTimeOffset.UtcNow",
                "Environment.TickCount", "Stopwatch", "Guid.NewGuid", "new Random()", "new System.Random()",
            };
            var folder = Path.Combine(RepoRoot(), "Assets", "Scripts", "Core", "Showcase");
            var files = Directory.GetFiles(folder, "*.cs");
            Assert.That(files, Is.Not.Empty);
            foreach (var file in files)
            {
                var source = File.ReadAllText(file);
                foreach (var token in forbidden)
                {
                    Assert.That(source, Does.Not.Contain(token), $"{Path.GetFileName(file)} uses {token}");
                }
            }
        }
    }
}
