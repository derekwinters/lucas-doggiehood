using System;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Dogs
{
    /// <summary>
    /// #929: who may set off to play with a delivered toy. Any dog of a house
    /// that owns a toy showing in its yard, puppies included, the same rule as
    /// resting on a comfort item: only while it is free to wander (not walking
    /// home for or waiting on a delivery, resting, or already away in its back
    /// yard), and never while it has a quest.
    /// </summary>
    public static class PlayBehavior
    {
        public static bool CanPlay(Dog dog, GameState state, ToyArrivals arrivals = null)
        {
            if (dog == null)
            {
                throw new ArgumentNullException(nameof(dog));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (!dog.WantsToWander || dog.HasActiveQuest)
            {
                return false;
            }

            return ToyPlacement.ToysFor(state.GetHouseLot(dog.HouseId), state, arrivals).Count > 0;
        }
    }
}
