using System.Linq;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Decorations
{
    /// <summary>
    /// Autonomous comfort use (#52, #112): a wandering dog whose house has a
    /// comfort decoration periodically decides — on its own, no player
    /// trigger — to go and settle on it. #967: the item is on the patio, so
    /// the dog goes through its house into its back yard on a
    /// <see cref="RestVisit"/>; it enters the Rest pose only on arrival,
    /// never by teleport. Dogs without a comfort decoration never rest.
    /// </summary>
    public static class RestBehavior
    {
        /// <summary>Chance per tick that an eligible dog decides to do one of
        /// its autonomous activities (#52, #921): the shared roll of
        /// <see cref="AutonomousActivities.Choose"/>.</summary>
        public const double RestChancePerTick = 0.05;

        /// <summary>Whether <paramref name="dog"/> may set off to rest: #967, the
        /// play rule — it is free to wander (not walking home for or waiting on a
        /// delivery, not resting, not away in its back yard) and has no quest,
        /// so a quest walk never starts from the back yard — and its house has a
        /// comfort decoration.</summary>
        public static bool CanRest(Dog dog, GameState state)
        {
            if (!dog.WantsToWander || dog.HasActiveQuest)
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
