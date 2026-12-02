using System;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Dogs
{
    /// <summary>#921: what a dog decides, on its own, to go and do.</summary>
    public enum AutonomousActivity
    {
        None,
        Rest,
        Swim,
    }

    /// <summary>
    /// #921: the one autonomous scheduler shared by resting on a comfort item
    /// (#52, #112) and swimming in the pool. Each tick an eligible dog rolls
    /// once against <see cref="RestBehavior.RestChancePerTick"/>; on a hit it
    /// goes to rest or to swim, and a dog that could do either picks one of
    /// the two at even odds. A dog that can do neither rolls nothing.
    /// </summary>
    public static class AutonomousActivities
    {
        /// <summary>How many activities a dog that can do both picks between.</summary>
        private const int ActivityChoices = 2;

        public static AutonomousActivity Choose(Dog dog, GameState state, Random rng)
        {
            if (dog == null)
            {
                throw new ArgumentNullException(nameof(dog));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (rng == null)
            {
                throw new ArgumentNullException(nameof(rng));
            }

            var canRest = RestBehavior.CanRest(dog, state);
            var canSwim = SwimBehavior.CanSwim(dog, state);
            if (!canRest && !canSwim)
            {
                return AutonomousActivity.None;
            }

            if (rng.NextDouble() >= RestBehavior.RestChancePerTick)
            {
                return AutonomousActivity.None;
            }

            if (canRest && canSwim)
            {
                return rng.Next(ActivityChoices) == 0 ? AutonomousActivity.Rest : AutonomousActivity.Swim;
            }

            return canRest ? AutonomousActivity.Rest : AutonomousActivity.Swim;
        }
    }
}
