using System;

namespace Doggiehood.Core.Quests
{
    /// <summary>
    /// #683: the HUD next-quest countdown's text — <c>HH:MM</c>, never seconds,
    /// so it reads as reassurance ("more is coming") rather than a ticking
    /// timer. The wait itself comes from
    /// <see cref="QuestPacingPolicy.TimeUntilNextQuest(DateTime, GameState)"/>;
    /// this only formats it.
    /// </summary>
    public static class NextQuestCountdown
    {
        /// <summary>The smallest wait the label ever shows, in minutes: a wait
        /// that is running (or just overdue, with the tick moments away) never
        /// reads <c>00:00</c>.</summary>
        public const int MinimumShownMinutes = 1;

        private const int MinutesPerHour = 60;

        /// <summary>The wait as zero-padded <c>HH:MM</c>, rounded <em>up</em>
        /// to the whole minute so the quest never arrives before the readout
        /// says it will, and never below <see cref="MinimumShownMinutes"/>.</summary>
        public static string Label(TimeSpan wait)
        {
            var minutes = (long)Math.Ceiling(wait.TotalMinutes);
            if (minutes < MinimumShownMinutes)
            {
                minutes = MinimumShownMinutes;
            }

            return $"{minutes / MinutesPerHour:D2}:{minutes % MinutesPerHour:D2}";
        }
    }
}
