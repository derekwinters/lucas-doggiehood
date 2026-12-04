using System.Linq;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Economy;
using Doggiehood.Core.Quests;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #929: a delivered item records the dog that asked for it, so a toy can
    /// show that dog's own design and colour after a reload, even on a house
    /// with two adults. An older save's item, which has no dog, loads as owned
    /// by the house's first listed adult, or its first dog when it has no adult.
    /// </summary>
    public class PlacedItemOwnerTests
    {
        private const int MultiDogHouse = 4;
        private const string FirstAdultOfHouseFour = "Duke";
        private const string SecondAdultOfHouseFour = "Waffles";

        [Test]
        public void APlacedItem_KeepsTheDogThatAskedForIt_ThroughASaveAndLoad()
        {
            var state = GameState.CreateNew();
            state.AddPlacedItem(MultiDogHouse, ItemCatalog.BallItemName, SecondAdultOfHouseFour);

            var loaded = SaveCodec.Load(SaveCodec.Save(state));

            var ball = loaded.PlacedItems.Single(p => p.HouseId == MultiDogHouse);
            Assert.That(ball.ItemName, Is.EqualTo(ItemCatalog.BallItemName));
            Assert.That(ball.OwnerDogName, Is.EqualTo(SecondAdultOfHouseFour));
        }

        [Test]
        public void AnOlderSavesItem_WithNoDog_LoadsAsOwnedByTheHousesFirstListedAdult()
        {
            var state = GameState.CreateNew();
            var legacy = SaveCodec.Save(state) + "placed=" + MultiDogHouse + "|" + ItemCatalog.ToyItemName + "\n";

            var loaded = SaveCodec.Load(legacy);

            var toy = loaded.PlacedItems.Single(p => p.HouseId == MultiDogHouse);
            Assert.That(toy.OwnerDogName, Is.EqualTo(FirstAdultOfHouseFour));
        }

        [Test]
        public void TheDefaultOwner_IsTheFirstAdultListed_EvenWhenAPuppyIsListedFirst()
        {
            var dogs = new[]
            {
                new Dog("Pup", Breed.Beagle, Personality.Shy, 9, isPuppy: true),
                new Dog("Elder", Breed.Labrador, Personality.Brave, 9, isPuppy: false),
                new Dog("Second", Breed.Labrador, Personality.Brave, 9, isPuppy: false),
            };

            Assert.That(PlacedItemOwnership.DefaultOwner(dogs), Is.EqualTo("Elder"));
        }

        [Test]
        public void TheDefaultOwner_OfAHouseWithNoAdult_IsItsFirstDog()
        {
            var dogs = new[]
            {
                new Dog("Pip", Breed.Beagle, Personality.Shy, 9, isPuppy: true),
                new Dog("Squeak", Breed.Puggle, Personality.Excited, 9, isPuppy: true),
            };

            Assert.That(PlacedItemOwnership.DefaultOwner(dogs), Is.EqualTo("Pip"));
        }

        [Test]
        public void TheDefaultOwner_OfAHouseWithNoDog_IsNobody()
        {
            Assert.That(PlacedItemOwnership.DefaultOwner(new Dog[0]), Is.Null);
        }

        [Test]
        public void ADeliveredGift_IsSavedWithTheDogThatAskedForIt()
        {
            var state = GameState.CreateNew();
            var waffles = state.Dogs.Single(d => d.Name == SecondAdultOfHouseFour);
            var quest = state.Quests.RestoreQuest(1, QuestType.BuyGift, waffles.Name, ItemCatalog.BallItemName,
                new string[0], null, ItemCatalog.Get(ItemCatalog.BallItemName).Cost, null, null,
                QuestStatus.Accepted, DeliveryPhase.HeadingHome);
            state.Quests.NotifyDogArrivedHome(quest);

            state.Quests.DeliverPackage(quest);

            var ball = state.PlacedItems.Single(p => p.HouseId == MultiDogHouse);
            Assert.That(ball.OwnerDogName, Is.EqualTo(SecondAdultOfHouseFour));
        }
    }
}
