using System.Collections.Generic;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// #929: delivered toys still waiting out their parcel's beat at the front
    /// door (#703). The parcel lands and the toy is saved on the same frame, so
    /// without this the toy would show in the back yard while its parcel still
    /// sits at the door. Each toy runs its own <see cref="DeliveredPackageLifetime"/>,
    /// the same beat as its parcel. Session-only, never saved: after a relaunch
    /// every owned toy is simply in its yard.
    /// </summary>
    public sealed class ToyArrivals
    {
        private readonly Dictionary<(int HouseId, string ItemName), DeliveredPackageLifetime> waiting =
            new Dictionary<(int HouseId, string ItemName), DeliveredPackageLifetime>();

        /// <summary>Starts the beat of a toy whose parcel just landed.</summary>
        public void Begin(int houseId, string itemName)
        {
            waiting[(houseId, itemName)] = new DeliveredPackageLifetime();
        }

        /// <summary>True while the toy's parcel is still at the front door.</summary>
        public bool IsArriving(int houseId, string itemName) => waiting.ContainsKey((houseId, itemName));

        /// <summary>Advances every waiting beat; true when at least one ended
        /// this step, so its toy should now appear in its yard.</summary>
        public bool Advance(float deltaTime)
        {
            List<(int, string)> ended = null;
            foreach (var entry in waiting)
            {
                entry.Value.Advance(deltaTime);
                if (entry.Value.HasElapsed)
                {
                    (ended ??= new List<(int, string)>()).Add(entry.Key);
                }
            }

            if (ended == null)
            {
                return false;
            }

            foreach (var key in ended)
            {
                waiting.Remove(key);
            }

            return true;
        }
    }
}
