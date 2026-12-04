using System;
using System.Linq;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.Quests;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Quests
{
    /// <summary>
    /// #968: a house with a comfort item, or one on the way, is never offered
    /// another decoration request. No substitute type is handed out and no other
    /// quest type is boosted (Derek's amendment, via #949).
    /// </summary>
    public class ComfortItemOfferTests
    {
        // #967: only a house with its patio is asked, so every house has one here.
        private static GameState NewState()
        {
            var state = GameState.CreateNew();
            foreach (var house in state.Houses)
            {
                Doggiehood.Core.Tests.Decorations.PatioTestSupport.GivePatio(state, house.Id);
            }

            return state;
        }

        private static Doggiehood.Core.Dogs.Dog DogOf(GameState state, int houseId, int skip = 0)
        {
            return state.Dogs.Where(d => d.HouseId == houseId).Skip(skip).First();
        }

        [Test]
        public void AHouseWithAComfortItem_IsNeverOfferedADecorationRequest()
        {
            var state = NewState();
            var dog = state.Dogs[0];
            state.AddDecoration(new Decoration("bed", dog.HouseId, YardPlacement.PositionFor(dog.HouseId, 0)));

            var quest = state.Quests.GiveQuestTo(dog, QuestType.DecorationRequest, new Random(1));

            Assert.That(quest, Is.Null);
            Assert.That(dog.HasActiveQuest, Is.False, "no substitute quest, the dog stays free");
            Assert.That(state.Quests.ActiveQuests, Is.Empty);
        }

        [Test]
        public void AHouseWithARequestOnTheWay_IsNotOfferedASecond_EvenForAHousemate()
        {
            var state = NewState();
            var houseId = state.Dogs
                .GroupBy(d => d.HouseId).First(g => g.Count() >= 2).Key;
            var first = DogOf(state, houseId, 0);
            var housemate = DogOf(state, houseId, 1);
            var offered = state.Quests.GiveQuestTo(first, QuestType.DecorationRequest, new Random(1));
            Assert.That(offered, Is.Not.Null, "sanity: the first offer is made");

            Assert.That(state.Quests.GiveQuestTo(housemate, QuestType.DecorationRequest, new Random(2)), Is.Null,
                "offered");

            state.Wallet.Deposit(1000);
            state.Quests.AcceptWithChoice(offered, offered.Options.First());
            Assert.That(state.Quests.GiveQuestTo(housemate, QuestType.DecorationRequest, new Random(3)), Is.Null,
                "accepted but not yet delivered");
        }

        [Test]
        public void AHouseWithNoComfortItemAndNoneOnTheWay_IsOfferedOneAsBefore()
        {
            var state = NewState();
            var dog = state.Dogs[0];

            var quest = state.Quests.GiveQuestTo(dog, QuestType.DecorationRequest, new Random(1));

            Assert.That(quest, Is.Not.Null);
            Assert.That(quest.Options, Is.Not.Empty);
        }

        [Test]
        public void AnotherHousesComfortItem_DoesNotBlockThisHouse()
        {
            var state = NewState();
            var other = state.Dogs.First(d => d.HouseId != state.Dogs[0].HouseId);
            state.AddDecoration(new Decoration("bed", other.HouseId, YardPlacement.PositionFor(other.HouseId, 0)));

            Assert.That(state.Quests.GiveQuestTo(state.Dogs[0], QuestType.DecorationRequest, new Random(1)), Is.Not.Null);
        }

        [Test]
        public void ARotationOverHousesThatAllHaveTheirComfortItem_NeverRollsADecorationRequest_AndKeepsOtherTypesUnchanged()
        {
            Func<bool, QuestType[]> typesFor = withItems =>
            {
                var state = NewState();
                if (withItems)
                {
                    foreach (var house in state.Houses)
                    {
                        state.AddDecoration(new Decoration("bed", house.Id, YardPlacement.PositionFor(house.Id, 0)));
                    }
                }

                state.Quests.StartNewDay(new Random(5));
                return state.Quests.ActiveQuests.Select(q => q.Type).ToArray();
            };

            var without = typesFor(false);
            var with = typesFor(true);

            Assert.That(with, Does.Not.Contain(QuestType.DecorationRequest));
            Assert.That(with, Is.EqualTo(without), "no substitute and no boost for other types");
        }

        [Test]
        public void ADeliveryThatWouldBeAHousesSecondComfortItem_IsNotPlaced_AndIsRefunded()
        {
            // A request accepted before this rule can race a second item in.
            var state = NewState();
            state.Wallet.Deposit(1000);
            var dog = state.Dogs[0];
            var quest = state.Quests.GiveQuestTo(dog, QuestType.DecorationRequest, new Random(1));
            var chosen = quest.Options.First();
            state.Quests.AcceptWithChoice(quest, chosen);
            state.AddDecoration(new Decoration("bed", dog.HouseId, YardPlacement.PositionFor(dog.HouseId, 0)));
            var coinsBefore = state.Wallet.Coins;

            state.Quests.NotifyDogArrivedHome(quest);
            state.Quests.DeliverPackage(quest);

            Assert.That(state.DecorationCountForHouse(dog.HouseId), Is.EqualTo(1));
            Assert.That(state.Wallet.Coins, Is.GreaterThanOrEqualTo(coinsBefore + quest.Cost.Value),
                "the fronted cost is refunded (plus the completion payout)");
        }
    }
}
