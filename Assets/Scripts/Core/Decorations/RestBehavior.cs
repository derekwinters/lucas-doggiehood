using System;
using System.Linq;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Decorations
{
    /// <summary>
    /// Autonomous comfort use (#52, #112): a wandering dog whose house has a
    /// comfort decoration periodically decides — on its own, no player
    /// trigger — to walk over to it and settle down. The decision produces a
    /// <see cref="RestApproach"/> the dog follows over the walk network; it
    /// enters the Rest pose only on arrival, never by teleport. Dogs without
    /// a comfort decoration never approach or rest.
    /// </summary>
    public static class RestBehavior
    {
        /// <summary>Chance per tick that an eligible dog decides to walk over
        /// to its comfort item (#52). The roll gates when an APPROACH starts,
        /// not when the dog is instantly placed into the Rest pose (#112).</summary>
        public const double RestChancePerTick = 0.05;

        /// <summary>
        /// #112: on a successful <see cref="RestChancePerTick"/> roll, begins a
        /// real walk-over from <paramref name="dogPosition"/> to a comfort
        /// decoration in the dog's yard via the walk network, returning the
        /// <see cref="RestApproach"/> to advance frame by frame. Returns null
        /// when the dog isn't eligible (not wandering, or its house has no
        /// comfort decoration) or the roll fails — no state change, no
        /// teleport. The dog enters the Rest pose only once the returned
        /// approach reports <see cref="RestApproach.HasArrived"/>.
        /// </summary>
        public static RestApproach TryBeginApproach(
            Dog dog, GameState state, GridPoint dogPosition, WalkNetwork network, Random rng)
        {
            if (!CanRest(dog, state))
            {
                return null;
            }

            if (rng.NextDouble() >= RestChancePerTick)
            {
                return null;
            }

            return RestApproach.Begin(dogPosition, ComfortFor(dog, state), network);
        }

        /// <summary>Whether <paramref name="dog"/> may set off to rest: it is
        /// wandering, not away on a back-yard trip (#937), and its house has a
        /// comfort decoration.</summary>
        public static bool CanRest(Dog dog, GameState state)
        {
            // #937: a dog away on a back-yard trip is moved by the trip alone.
            if (dog.State != DogState.IdleWander || dog.IsOnBackYardTrip)
            {
                return false;
            }

            return ComfortFor(dog, state) != null;
        }

        /// <summary>The comfort decoration in <paramref name="dog"/>'s yard,
        /// or null when its house has none.</summary>
        public static Decoration ComfortFor(Dog dog, GameState state)
        {
            return state.Decorations.FirstOrDefault(d =>
                d.HouseId == dog.HouseId && ComfortDecorations.ItemNames.Contains(d.ItemName));
        }
    }
}
