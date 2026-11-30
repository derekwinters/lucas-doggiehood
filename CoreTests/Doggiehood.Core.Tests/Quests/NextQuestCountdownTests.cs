using System;
using System.Linq;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Economy;
using Doggiehood.Core.Onboarding;
using Doggiehood.Core.Quests;
using Doggiehood.Core.Tuning;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Quests
{
    /// <summary>
    /// #683: the wall-clock countdown the HUD paints. #743's
    /// <see cref="QuestPacingPolicy.TimeUntilNextQuest(GameState)"/> answers in
    /// whole refresh intervals from the clock's start and never subtracts time
    /// already spent waiting; this is the same answer measured from
    /// <c>nowUtc</c>, so the readout actually counts down between boundaries.
    ///
    /// <para><b>Invariant — the countdown never lies about a quest.</b> It is
    /// derived from the same accumulator and timer the refresh itself uses, so
    /// the boundary it names is the one that delivers.</para>
    /// </summary>
    public class NextQuestCountdownTests
    {
        private const int DogsForTargetFive = 8;
        private const int DogsForTargetTwelve = 100;
        private const int SeedForPacing = 7;

        private static readonly DateTime TimerStartUtc = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc);

        [TearDown]
        public void RestoreDefaults()
        {
            TuningConfig.ResetToDefaults();
        }

        private static GameState OnboardedStateWithDogs(int dogCount)
        {
            var state = GameState.CreateNew();
            for (var i = state.Dogs.Count; i < dogCount; i++)
            {
                state.AddDog(new Dog($"extra-{i}", Breed.GermanShepherd, Personality.Brave, 1, false));
            }

            state.RestoreRewardChainStep(OnboardingRewardStep.Done);
            return state;
        }

        private static GameState RunningClock(int dogCount)
        {
            var state = OnboardedStateWithDogs(dogCount);
            state.RecordQuestRefreshTimerStart(TimerStartUtc);
            return state;
        }

        private static void FillBoard(GameState state)
        {
            var rng = new Random(1);
            var policy = new QuestPacingPolicy();
            while (state.Quests.ActiveQuests.Count() < policy.TargetActiveCount(state))
            {
                state.Quests.GiveQuestTo(state.Dogs.First(d => !d.HasActiveQuest), QuestType.PestControl, rng);
            }
        }

        // --- the wall-clock countdown ---

        [Test]
        public void AtTheClocksStart_ItIsTheWholeWait()
        {
            // Target 5 on an empty accumulator: four refreshes (60 min) away.
            var state = RunningClock(DogsForTargetFive);

            Assert.That(new QuestPacingPolicy().TimeUntilNextQuest(TimerStartUtc, state),
                Is.EqualTo(TimeSpan.FromMinutes(60)));
        }

        [Test]
        public void HalfwayThroughTheWait_HalfIsLeft()
        {
            var state = RunningClock(DogsForTargetFive);

            Assert.That(new QuestPacingPolicy().TimeUntilNextQuest(TimerStartUtc.AddMinutes(30), state),
                Is.EqualTo(TimeSpan.FromMinutes(30)));
        }

        [Test]
        public void ItCountsDownWithinOneInterval_NotOnlyAtBoundaries()
        {
            // #743's number alone sat still between boundaries; this one moves.
            var state = RunningClock(DogsForTargetTwelve);

            Assert.That(new QuestPacingPolicy().TimeUntilNextQuest(TimerStartUtc.AddMinutes(7), state),
                Is.EqualTo(TimeSpan.FromMinutes(23)), "target 12: two refreshes (30 min), 7 min spent");
        }

        [Test]
        public void ExactlyOnTheDeliveringBoundary_ItIsZero()
        {
            var state = RunningClock(DogsForTargetFive);

            Assert.That(new QuestPacingPolicy().TimeUntilNextQuest(TimerStartUtc.AddMinutes(60), state),
                Is.EqualTo(TimeSpan.Zero));
        }

        [Test]
        public void Overdue_ClampsAtZero()
        {
            // The tick that pays it out has not run yet (app just reopened):
            // never a negative wait.
            var state = RunningClock(DogsForTargetFive);

            Assert.That(new QuestPacingPolicy().TimeUntilNextQuest(TimerStartUtc.AddHours(5), state),
                Is.EqualTo(TimeSpan.Zero));
        }

        [Test]
        public void DeviceClockMovedBackwards_NeverWaitsLongerThanTheWholeWait()
        {
            // Mirrors ElapsedRefreshIntervals' guard 1: a clock before the
            // persisted start counts as zero time spent, not negative time.
            var state = RunningClock(DogsForTargetFive);

            Assert.That(new QuestPacingPolicy().TimeUntilNextQuest(TimerStartUtc.AddHours(-3), state),
                Is.EqualTo(TimeSpan.FromMinutes(60)));
        }

        [Test]
        public void ItIsMeasuredInUtc_SoATimezoneChangeCannotMoveIt()
        {
            // The same instant expressed against a different offset is the same
            // countdown: the policy works on the UTC instant only.
            var state = RunningClock(DogsForTargetFive);
            var instant = new DateTimeOffset(TimerStartUtc.AddMinutes(20));
            var sameInstantElsewhere = instant.ToOffset(TimeSpan.FromHours(-8));
            var policy = new QuestPacingPolicy();

            Assert.That(policy.TimeUntilNextQuest(sameInstantElsewhere.UtcDateTime, state),
                Is.EqualTo(policy.TimeUntilNextQuest(instant.UtcDateTime, state)));
            Assert.That(policy.TimeUntilNextQuest(sameInstantElsewhere.UtcDateTime, state),
                Is.EqualTo(TimeSpan.FromMinutes(40)));
        }

        [Test]
        public void NoClockStartedYet_IsTheWholeWaitFromNow()
        {
            // The board is short but the pacing tick has not stamped the start
            // yet; it starts the clock on its next poll, so the honest answer is
            // the whole wait.
            var state = OnboardedStateWithDogs(DogsForTargetFive);
            Assert.That(state.QuestRefreshTimerStartedUtc, Is.Null, "precondition: no clock yet");

            Assert.That(new QuestPacingPolicy().TimeUntilNextQuest(TimerStartUtc, state),
                Is.EqualTo(TimeSpan.FromMinutes(60)));
        }

        // --- when there is nothing to show ---

        [Test]
        public void OnAFullBoard_ItIsHidden()
        {
            var state = RunningClock(DogsForTargetFive);
            FillBoard(state);

            Assert.That(new QuestPacingPolicy().TimeUntilNextQuest(TimerStartUtc, state), Is.Null);
        }

        [Test]
        public void DuringOnboarding_ItIsHidden()
        {
            // The rotation is suppressed until the reward chain completes, so
            // there is no next drop to count down to.
            var state = GameState.CreateNew();
            Assert.That(state.RewardChain.IsComplete, Is.False, "precondition: onboarding running");

            Assert.That(new QuestPacingPolicy().TimeUntilNextQuest(TimerStartUtc, state), Is.Null);

            state.RestoreRewardChainStep(OnboardingRewardStep.BuildHouse);
            Assert.That(new QuestPacingPolicy().TimeUntilNextQuest(TimerStartUtc, state), Is.Null,
                "still hidden on the last guided step");
        }

        [Test]
        public void TheQuestManagerExposesIt_SoTheHudNeedsNoArithmetic()
        {
            var state = RunningClock(DogsForTargetFive);
            var now = TimerStartUtc.AddMinutes(10);

            Assert.That(state.Quests.TimeUntilNextQuestAt(now),
                Is.EqualTo(new QuestPacingPolicy().TimeUntilNextQuest(now, state)));
        }

        // --- invariant: the countdown never lies about a quest ---

        [TestCase(DogsForTargetFive)]
        [TestCase(18)]
        [TestCase(DogsForTargetTwelve)]
        public void TheBoundaryItNames_DeliversAQuest(int dogCount)
        {
            var state = OnboardedStateWithDogs(dogCount);
            var rng = new Random(SeedForPacing);
            var now = TimerStartUtc;
            state.Quests.TickQuests(now, rng); // starts the clock

            for (var round = 0; round < 3; round++)
            {
                var before = state.Quests.ActiveQuests.Count();
                var wait = state.Quests.TimeUntilNextQuestAt(now).Value;
                var arrival = now + wait;

                state.Quests.TickQuests(arrival - TimeSpan.FromSeconds(1), rng);
                Assert.That(state.Quests.ActiveQuests.Count(), Is.EqualTo(before),
                    $"round {round}: nothing arrives before the named moment");

                state.Quests.TickQuests(arrival, rng);
                Assert.That(state.Quests.ActiveQuests.Count(), Is.GreaterThan(before),
                    $"round {round}: a quest arrives at the named moment");
                now = arrival;
            }
        }

        [Test]
        public void AfterTheDebugRefreshNow_TheReadoutIsStillHonest()
        {
            // #457: "Refresh quests now" fills the board and stops the clock, so
            // the readout hides; a move-in that raises the target reopens a
            // slot, and the readout then names a boundary that really delivers.
            var state = OnboardedStateWithDogs(DogsForTargetFive);
            var rng = new Random(SeedForPacing);
            state.Quests.ForceRefresh(TimerStartUtc, rng);
            Assert.That(state.Quests.TimeUntilNextQuestAt(TimerStartUtc), Is.Null, "full board: hidden");

            for (var i = state.Dogs.Count; i < DogsForTargetTwelve; i++)
            {
                state.AddDog(new Dog($"mover-{i}", Breed.GermanShepherd, Personality.Brave, 1, false));
            }

            var reopenedAt = TimerStartUtc.AddMinutes(3);
            state.Quests.TickQuests(reopenedAt, rng); // the slot opening starts the clock
            var before = state.Quests.ActiveQuests.Count();
            var wait = state.Quests.TimeUntilNextQuestAt(reopenedAt);
            Assert.That(wait, Is.Not.Null, "a slot is open again: shown");

            state.Quests.TickQuests(reopenedAt + wait.Value, rng);
            Assert.That(state.Quests.ActiveQuests.Count(), Is.GreaterThan(before),
                "the named moment delivers");
        }

        // --- HH:MM label ---

        [Test]
        public void Label_IsZeroPaddedHoursAndMinutes()
        {
            Assert.That(NextQuestCountdown.Label(TimeSpan.FromMinutes(45)), Is.EqualTo("00:45"));
            Assert.That(NextQuestCountdown.Label(TimeSpan.FromMinutes(60)), Is.EqualTo("01:00"));
            Assert.That(NextQuestCountdown.Label(TimeSpan.FromMinutes(135)), Is.EqualTo("02:15"));
        }

        [Test]
        public void Label_RoundsUpToTheMinute_NeverShowingSeconds()
        {
            Assert.That(NextQuestCountdown.Label(TimeSpan.FromSeconds(44 * 60 + 1)), Is.EqualTo("00:45"));
            Assert.That(NextQuestCountdown.Label(TimeSpan.FromSeconds(59 * 60 + 59)), Is.EqualTo("01:00"));
        }

        [Test]
        public void Label_NeverReadsZeroWhileAWaitIsRunning()
        {
            Assert.That(NextQuestCountdown.Label(TimeSpan.FromSeconds(1)), Is.EqualTo("00:01"));
            Assert.That(NextQuestCountdown.Label(TimeSpan.Zero), Is.EqualTo("00:01"),
                "an overdue drop is moments away, not 'nothing'");
        }
    }
}
