using System;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Dogs
{
    /// <summary>
    /// #921: who may set off to swim. Only an adult dog whose own house has a
    /// delivered pool swims, and only in that pool; only while it is free to
    /// wander, so a dog walking home for a delivery, sitting waiting for the
    /// truck, resting, or already away in its back yard never leaves to swim.
    /// Puppies don't swim for now (a puppy's head would sit below the rim).
    /// </summary>
    public static class SwimBehavior
    {
        public static bool CanSwim(Dog dog, GameState state)
        {
            if (dog == null)
            {
                throw new ArgumentNullException(nameof(dog));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (dog.IsPuppy || !dog.WantsToWander)
            {
                return false;
            }

            return PoolWater.TryFor(state.GetHouseLot(dog.HouseId), state, out var water)
                && PoolSwim.Fits(water, dog.Breed);
        }
    }
}
