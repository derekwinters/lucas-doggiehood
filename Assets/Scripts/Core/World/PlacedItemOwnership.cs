using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Dogs;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// #929: who owns a delivered item that an older save recorded without its
    /// dog. Derek's load rule: the first adult listed for the house; when the
    /// house has no adult, the first dog listed for it; nobody for a house with
    /// no dog.
    /// </summary>
    public static class PlacedItemOwnership
    {
        /// <summary>The default owner among <paramref name="dogsOfHouse"/>, in
        /// the order they are listed; null when there is none.</summary>
        public static string DefaultOwner(IEnumerable<Dog> dogsOfHouse)
        {
            if (dogsOfHouse == null)
            {
                throw new ArgumentNullException(nameof(dogsOfHouse));
            }

            var dogs = dogsOfHouse.ToList();
            var owner = dogs.FirstOrDefault(d => !d.IsPuppy) ?? dogs.FirstOrDefault();
            return owner?.Name;
        }
    }
}
