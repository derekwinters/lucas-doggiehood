using System;
using System.Linq;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Economy;
using Doggiehood.Core.Quests;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Quests
{
    /// <summary>
    /// #310: the policy-driven refresh boundary on <see cref="QuestManager"/>.
    /// The refresh is a top-up toward the population-scaled cap that fires on
    /// the persisted UTC cadence, is purely additive (never clears/expires/fails
    /// a quest — economy.md #27/#28), pays out every interval that elapsed while
    /// the game was closed (#743, bounded by the cap rather than by a
    /// max-offline constant), and guarantees at least one free-type quest so the
    /// player is never soft-locked at 0 coins.
    /// </summary>
    public class QuestRefreshTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 7, 29, 0, 0, 0, DateTimeKind.Utc);

        private static bool IsFree(QuestType type)
        {
            return type == QuestType.LostItem || type == QuestType.PestControl;
        }

        private static int Target(GameState state)
        {
            return new QuestPacingPolicy().TargetActiveCount(state);
        }

        /// <summary>A state topped up to <paramref name="dogCount"/> dogs so the
        /// population-scaled target (and hence the #543 per-hour rate) can be
        /// exercised above the floor.</summary>
        private static GameState StateWithDogs(int dogCount)
        {
            var state = GameState.CreateNew();
            for (var i = state.Dogs.Count; i < dogCount; i++)
            {
                state.AddDog(new Dog($"extra-{i}", Breed.GermanShepherd, Personality.Brave, state.Houses[i % state.Houses.Count].Id, false));
            }

            return state;
        }

        [Test]
        public void TickPacing_RefreshesOnBoundary_AndRecordsTimestamp()
        {
            // 18 dogs -> target 6 -> 0.375 per refresh, so a single boundary
            // only delivers a whole quest once the carried fraction has built
            // up. Start it just under a whole quest to isolate the boundary
            // itself from the accumulator's normal quiet refreshes.
            var state = StateWithDogs(18);
            state.RecordQuestPacingAccumulator(0.9d);
            // #704: the clock runs from the moment the board dropped below
            // target (here: it is empty), so arm it one interval before.
            state.RecordQuestRefreshTimerStart(T0 - EconomyNumbers.RefreshInterval);

            state.Quests.TickPacing(T0, new Random(1));

            Assert.That(state.Quests.ActiveQuests.Count(), Is.GreaterThan(0), "the boundary delivers the pending quest");
            Assert.That(state.LastRotationUtc, Is.EqualTo(T0), "the refresh records its UTC instant");
        }

        [Test]
        public void TickPacing_UnderInterval_IsNoOp()
        {
            var state = StateWithDogs(18);
            state.RecordQuestPacingAccumulator(0.9d); // so the first boundary delivers
            state.RecordQuestRefreshTimerStart(T0 - EconomyNumbers.RefreshInterval); // #704: arm the wait
            state.Quests.TickPacing(T0, new Random(1));
            var countAfterFirst = state.Quests.ActiveQuests.Count();

            state.Quests.TickPacing(T0 + EconomyNumbers.RefreshInterval - TimeSpan.FromMinutes(1), new Random(2));

            Assert.That(state.Quests.ActiveQuests.Count(), Is.EqualTo(countAfterFirst),
                "a call under one whole interval must not add quests");
            Assert.That(state.LastRotationUtc, Is.EqualTo(T0), "an under-interval no-op leaves the timestamp alone");
        }

        [Test]
        public void TickPacing_TopsUpTowardTarget_NeverExceedingTheCap()
        {
            var state = GameState.CreateNew();
            var target = Target(state); // 8 dogs -> 3

            var rng = new Random(5);
            var now = T0;
            // One extra boundary because the first tick only starts the clock.
            for (var i = 0; i <= EconomyNumbers.RefreshesPerPacingWindow; i++)
            {
                state.Quests.TickPacing(now, rng);
                Assert.That(state.Quests.ActiveQuests.Count(), Is.LessThanOrEqualTo(target),
                    "the top-up never pushes the active count past the cap");
                now += EconomyNumbers.RefreshInterval;
            }

            Assert.That(state.Quests.ActiveQuests.Count(), Is.EqualTo(target),
                "repeated refreshes fill up to — and hold at — the cap");
        }

        [Test]
        public void Refresh_IsNonPunitive_NeverClearingOrCompletingExistingQuests()
        {
            // economy.md #27/#28: the boundary only adds — an active quest, a
            // completed quest's payout, and a delivered item all survive it.
            var state = GameState.CreateNew();
            state.Wallet.Deposit(500);

            var active = state.Quests.GiveQuestTo(state.Dogs[0], QuestType.LostItem, new Random(1));

            var buy = state.Quests.GiveQuestTo(state.Dogs[1], QuestType.BuyGift, new Random(2));
            state.Quests.Accept(buy);
            state.Quests.NotifyDogArrivedHome(buy);
            state.Quests.DeliverPackage(buy);
            var placedAfterDelivery = state.PlacedItems.Count;

            var now = T0;
            for (var i = 0; i < 20; i++)
            {
                state.Quests.TickPacing(now, new Random(i));
                now += EconomyNumbers.RefreshInterval;
            }

            Assert.That(active.Status, Is.Not.EqualTo(QuestStatus.Completed), "an active quest is never expired");
            Assert.That(state.Quests.ActiveQuests.Select(q => q.Id), Does.Contain(active.Id));
            Assert.That(buy.Status, Is.EqualTo(QuestStatus.Completed), "a completed quest stays completed");
            Assert.That(state.PlacedItems.Count, Is.EqualTo(placedAfterDelivery), "delivered items are never removed");
        }

        [Test]
        public void MissedTime_PaysOutEveryElapsedInterval_StillBoundedByTheBoardCap()
        {
            // #743 reverses #543/#704's "one top-up however long you were away".
            // Away one interval pays one interval's trickle; away four days pays
            // every interval that was due in them — which, because one pacing
            // window's worth already accrues the whole target, lands on a full
            // board rather than a flood. 100 dogs -> target 12.
            var awayOneInterval = StateWithDogs(100);
            var away4d = StateWithDogs(100);
            // #704: the wait is measured from when the board dropped below
            // target — one player away one interval, the other four days.
            awayOneInterval.RecordQuestRefreshTimerStart(T0 - EconomyNumbers.RefreshInterval);
            away4d.RecordQuestRefreshTimerStart(T0 - TimeSpan.FromDays(4));

            awayOneInterval.Quests.TickPacing(T0, new Random(9));
            away4d.Quests.TickPacing(T0, new Random(9));

            Assert.That(awayOneInterval.Quests.ActiveQuests.Count(),
                Is.LessThan(Target(awayOneInterval)),
                "one interval's trickle cannot fill an empty board on its own");
            Assert.That(away4d.Quests.ActiveQuests.Count(),
                Is.GreaterThan(awayOneInterval.Quests.ActiveQuests.Count()),
                "the longer absence pays out the intervals it was owed");
            Assert.That(away4d.Quests.ActiveQuests.Count(), Is.EqualTo(Target(away4d)),
                "and stops at a full board — the cap, not a max-offline constant, is the ceiling");
            Assert.That(away4d.LastRotationUtc, Is.EqualTo(T0), "the rotation stamp is the instant of the top-up");
        }

        [Test]
        public void FreeQuestInvariant_ForcesAFreeType_WhenTheTopUpWouldLeaveAnAllPaidSet()
        {
            // Soft-lock guard: 0 coins + every active quest costs coins to
            // accept is a dead end. Two paid quests already active; the single
            // top-up slot is forced to a free type. The accumulator starts just
            // under a whole quest so the boundary actually adds one (#543 — a
            // quiet refresh that adds nothing has no slot to force).
            var state = StateWithDogs(18);
            state.RecordQuestPacingAccumulator(0.9d);
            state.RecordQuestRefreshTimerStart(T0 - EconomyNumbers.RefreshInterval); // #704: arm the wait
            state.Quests.GiveQuestTo(state.Dogs[0], QuestType.BuyGift, new Random(1));
            state.Quests.GiveQuestTo(state.Dogs[1], QuestType.BuyGift, new Random(2));
            Assert.That(state.Quests.ActiveQuests.All(q => !IsFree(q.Type)), Is.True,
                "precondition: the active set is all-paid");

            state.Quests.TickPacing(T0, new Random(3));

            Assert.That(state.Quests.ActiveQuests.Any(q => IsFree(q.Type)), Is.True,
                "the refresh must guarantee at least one free-type quest");
        }

        [Test]
        public void CompletingAQuest_DoesNotReplenishAFreeQuest_OffCadence()
        {
            // Free-quest income is rate-limited to the refresh tick — completing
            // a quest must NOT instantly inject a free quest (that would be a
            // coin faucet). Two paid quests; completing one leaves the set
            // still all-paid until the next refresh boundary.
            var state = GameState.CreateNew();
            state.Wallet.Deposit(500);
            var buyA = state.Quests.GiveQuestTo(state.Dogs[0], QuestType.BuyGift, new Random(1));
            state.Quests.GiveQuestTo(state.Dogs[1], QuestType.BuyGift, new Random(2));

            state.Quests.Accept(buyA);
            state.Quests.NotifyDogArrivedHome(buyA);
            state.Quests.DeliverPackage(buyA);

            Assert.That(state.Quests.ActiveQuests.Count(), Is.EqualTo(1), "completion adds no replacement quest");
            Assert.That(state.Quests.ActiveQuests.Any(q => IsFree(q.Type)), Is.False,
                "no free quest is injected off the refresh cadence");
        }

        [Test]
        public void LastRotationUtc_RoundTripsThroughSaveCodec()
        {
            var state = GameState.CreateNew();
            var instant = new DateTime(2026, 7, 29, 14, 37, 5, DateTimeKind.Utc);
            state.RecordRotationUtc(instant);

            var loaded = SaveCodec.Load(SaveCodec.Save(state));

            Assert.That(loaded.LastRotationUtc, Is.EqualTo(instant), "the exact UTC instant survives save/load");
            Assert.That(loaded.LastRotationUtc.Value.Kind, Is.EqualTo(DateTimeKind.Utc), "and stays UTC");
            Assert.That(
                new QuestPacingPolicy().ShouldRefresh(
                    instant + EconomyNumbers.RefreshInterval - TimeSpan.FromMinutes(1), loaded),
                Is.False,
                "so the refresh boundary still holds after a reload");
        }

        [Test]
        public void UnrotatedState_RoundTripsAsNull()
        {
            var loaded = SaveCodec.Load(SaveCodec.Save(GameState.CreateNew()));

            Assert.That(loaded.LastRotationUtc, Is.Null, "a never-rotated save loads back with no timestamp");
        }

        // --- #457: the Debug-tab "Refresh quests now" forced refresh ---

        [Test]
        public void ForceRefresh_TopsUp_EvenWhenTheCadenceGateWouldBlock()
        {
            // A rotation just happened, so ShouldRefresh is false inside the
            // interval — yet the forced refresh must add quests anyway (skip the
            // timer). #743: one press advances a whole pacing window, so it
            // delivers from a cold accumulator with no priming needed.
            var state = StateWithDogs(18);
            state.RecordRotationUtc(T0);
            var justAfter = T0 + EconomyNumbers.RefreshInterval - TimeSpan.FromMinutes(1);
            Assert.That(new QuestPacingPolicy().ShouldRefresh(justAfter, state), Is.False,
                "precondition: the natural cadence gate would block a refresh here");
            Assert.That(state.Quests.ActiveQuests.Count(), Is.EqualTo(0), "precondition: no active quests yet");

            state.Quests.ForceRefresh(justAfter, new Random(1));

            Assert.That(state.Quests.ActiveQuests.Count(), Is.GreaterThan(0),
                "the forced refresh tops up even inside the refresh interval");
        }

        [Test]
        public void ForceRefresh_RecordsThePassedInstant_RestartingTheRefreshWindow()
        {
            var state = GameState.CreateNew();
            state.RecordRotationUtc(T0);
            var forcedAt = T0 + EconomyNumbers.RefreshInterval - TimeSpan.FromMinutes(1);

            state.Quests.ForceRefresh(forcedAt, new Random(1));

            Assert.That(state.LastRotationUtc, Is.EqualTo(forcedAt),
                "the forced refresh records its instant, same as a natural rotation");
            Assert.That(
                new QuestPacingPolicy().ShouldRefresh(
                    forcedAt + EconomyNumbers.RefreshInterval - TimeSpan.FromMinutes(1), state),
                Is.False,
                "so the wait restarts from the forced refresh");
        }

        [Test]
        public void ForceRefresh_FillsTheBoardToTarget_InOnePress()
        {
            // #743: at the 15-minute cadence a single refresh's trickle is
            // below one whole quest at EVERY shipping target (a sixteenth of
            // 5..12), so "one natural refresh, fired early" would add nothing on
            // the first press and the Debug button would look broken. Derek's
            // call: one press advances a full pacing window, so it delivers what
            // waiting out that window would have — a full board.
            foreach (var dogCount in new[] { 8, 18, 21, 100 })
            {
                var state = StateWithDogs(dogCount);
                var target = Target(state);

                state.Quests.ForceRefresh(T0, new Random(dogCount));

                var active = state.Quests.ActiveQuests.ToList();
                Assert.That(active.Count, Is.EqualTo(target),
                    $"{dogCount} dogs: one press fills the board to target {target}");
                Assert.That(active.Select(q => q.DogName).Distinct().Count(), Is.EqualTo(active.Count),
                    $"{dogCount} dogs: no dog is double-booked");
                Assert.That(active.Any(q => IsFree(q.Type)), Is.True,
                    $"{dogCount} dogs: the always-one-free-quest invariant survives a forced fill");

                // SeedBatch's min(requested, target - activeCount, freeDogs)
                // clamp still bounds it, so pressing again is a no-op rather
                // than an error or an overfill.
                state.Quests.ForceRefresh(T0 + EconomyNumbers.RefreshInterval, new Random(dogCount + 1));
                Assert.That(state.Quests.ActiveQuests.Count(), Is.EqualTo(target),
                    $"{dogCount} dogs: a second consecutive press adds nothing");
            }
        }

        [Test]
        public void ForceRefresh_AtTheCap_AddsNothing()
        {
            // Mirror StartNewDay's headroom behavior: once the neighborhood
            // already holds the target number of active quests, a forced
            // refresh is a no-op — no double-add past the cap.
            var state = GameState.CreateNew();
            var target = Target(state);
            var rng = new Random(5);
            var now = T0;
            for (var i = 0; i <= EconomyNumbers.RefreshesPerPacingWindow
                && state.Quests.ActiveQuests.Count() < target; i++)
            {
                state.Quests.TickPacing(now, rng);
                now += EconomyNumbers.RefreshInterval;
            }
            Assert.That(state.Quests.ActiveQuests.Count(), Is.EqualTo(target), "precondition: at the cap");

            state.Quests.ForceRefresh(now, new Random(99));

            Assert.That(state.Quests.ActiveQuests.Count(), Is.EqualTo(target),
                "a forced refresh at the cap adds nothing");
        }
    }
}
