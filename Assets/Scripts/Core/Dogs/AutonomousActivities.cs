using System;
using System.Collections.Generic;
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

        /// <summary>#929: play with one of its house's delivered toys.</summary>
        Play,
    }

    /// <summary>
    /// #921: the one autonomous scheduler shared by resting on a comfort item
    /// (#52, #112), swimming in the pool and, #929, playing with a delivered
    /// toy. Each tick an eligible dog rolls once against
    /// <see cref="RestBehavior.RestChancePerTick"/>; on a hit it does one of the
    /// activities it can, picked at even odds (in the order rest, swim, play).
    /// A dog that can do none rolls nothing.
    /// </summary>
    public static class AutonomousActivities
    {
        public static AutonomousActivity Choose(Dog dog, GameState state, Random rng, ToyArrivals arrivals = null)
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

            var possible = new List<AutonomousActivity>();
            if (RestBehavior.CanRest(dog, state))
            {
                possible.Add(AutonomousActivity.Rest);
            }

            if (SwimBehavior.CanSwim(dog, state))
            {
                possible.Add(AutonomousActivity.Swim);
            }

            if (PlayBehavior.CanPlay(dog, state, arrivals))
            {
                possible.Add(AutonomousActivity.Play);
            }

            if (possible.Count == 0)
            {
                return AutonomousActivity.None;
            }

            if (rng.NextDouble() >= RestBehavior.RestChancePerTick)
            {
                return AutonomousActivity.None;
            }

            return possible.Count == 1 ? possible[0] : possible[rng.Next(possible.Count)];
        }
    }
}
