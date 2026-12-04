using System;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.Quests;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Decorations
{
    /// <summary>#932: a delivered bed, cushion or blanket picks its colour at
    /// random once, on delivery, and keeps it. Invariant: a delivered comfort
    /// item keeps the colour it was delivered with for as long as it exists.</summary>
    public class ComfortItemColourTests
    {
        private static Decoration Deliver(string itemName, int seed, out GameState state)
        {
            state = GameState.CreateNew();
            state.Wallet.Deposit(100);
            var dog = state.Dogs[0];
            PatioTestSupport.GivePatio(state, dog.HouseId);
            var manager = new QuestManager(state, new Random(seed));
            var quest = manager.GiveQuestTo(dog, QuestType.DecorationRequest, new Random(1));
            Assert.That(quest.Options, Does.Contain(itemName));
            Assert.That(manager.AcceptWithChoice(quest, itemName), Is.True);
            manager.NotifyDogArrivedHome(quest);
            manager.DeliverPackage(quest);
            return state.Decorations.Single();
        }

        [Test]
        public void ADeliveredComfortItem_PicksOneOfItsColours_FromTheQuestManagersRandom()
        {
            foreach (var itemName in ComfortDecorations.ItemNames)
            {
                ComfortItemModels.TryGet(itemName, out var model);
                var ids = model.Colours.Select(c => c.Id).ToList();

                var picks = Enumerable.Range(0, 60).Select(seed => Deliver(itemName, seed, out _).ColourId).ToList();

                Assert.That(picks.Distinct(), Is.SubsetOf(ids), itemName);
                Assert.That(picks.Distinct().Count(), Is.GreaterThan(1), itemName + ": the pick is random");
                Assert.That(Deliver(itemName, 5, out _).ColourId, Is.EqualTo(Deliver(itemName, 5, out _).ColourId),
                    itemName + ": the injected Random makes it deterministic");
            }
        }

        [Test]
        public void SavingAndLoading_KeepsEveryComfortItemsColour()
        {
            foreach (var itemName in ComfortDecorations.ItemNames)
            {
                for (var seed = 0; seed < 12; seed++)
                {
                    var delivered = Deliver(itemName, seed, out var state);

                    var loaded = SaveCodec.Load(SaveCodec.Save(state)).Decorations.Single();
                    var again = SaveCodec.Load(SaveCodec.Save(SaveCodec.Load(SaveCodec.Save(state))))
                        .Decorations.Single();

                    Assert.That(loaded.ColourId, Is.EqualTo(delivered.ColourId), itemName);
                    Assert.That(again.ColourId, Is.EqualTo(delivered.ColourId), itemName);
                }
            }
        }

        [Test]
        public void TheColourIsTheFifthFieldOfTheDecorationLine()
        {
            var state = GameState.CreateNew();
            state.AddDecoration(new Decoration("bed", 2, new GridPoint(3.5f, -2.25f), "teal"));

            Assert.That(SaveCodec.Save(state).Split('\n'), Does.Contain("deco=2|bed|3.5|-2.25|teal"));
        }

        [Test]
        public void AnOlderDecorationLineWithNoColour_LoadsWithTheSameDerivedColourEveryTime()
        {
            var save = SaveCodec.Save(GameState.CreateNew()) + "deco=2|blanket|3.5|-2.25\n";

            var first = SaveCodec.Load(save).Decorations.Single();
            var second = SaveCodec.Load(save).Decorations.Single();

            Assert.That(first.ColourId, Is.EqualTo(ComfortItemModels.ResolveColourId("blanket", null, 2)));
            Assert.That(second.ColourId, Is.EqualTo(first.ColourId));
            // #967: the blanket moves onto its patio on load; its colour is written with it.
            Assert.That(SaveCodec.Save(SaveCodec.Load(save)), Does.Match(@"deco=2\|blanket\|[^|\n]+\|[^|\n]+\|" + first.ColourId),
                "written properly on the next save");
        }

        [Test]
        public void AnUnknownColourId_LoadsWithTheDerivedColour()
        {
            var save = SaveCodec.Save(GameState.CreateNew()) + "deco=2|cushion|3.5|-2.25|plaid-of-mystery\n";

            Assert.That(SaveCodec.Load(save).Decorations.Single().ColourId,
                Is.EqualTo(ComfortItemModels.ResolveColourId("cushion", null, 2)));
        }

        [Test]
        public void ADecorationWithNoModel_SavesItsFourFieldsUnchanged()
        {
            var save = SaveCodec.Save(GameState.CreateNew()) + "deco=2|pool|3.5|-2.25\n";

            var loaded = SaveCodec.Load(save);

            Assert.That(loaded.Decorations.Single().ColourId, Is.Null);
            Assert.That(SaveCodec.Save(loaded).Split('\n'), Does.Contain("deco=2|pool|3.5|-2.25"));
        }
    }
}
