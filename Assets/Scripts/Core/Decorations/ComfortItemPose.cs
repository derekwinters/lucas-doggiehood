using System;
using System.Linq;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Decorations
{
    /// <summary>
    /// #967: how a decoration is drawn: where its model's pivot stands, how high, and
    /// which way it is turned. A comfort item stands at its patio spot on the paver top
    /// (<see cref="HousePieces.PatioHeight"/>), turned with its house
    /// (<see cref="HouseSite.ComfortYawDegrees"/>), so it neither floats nor sinks and
    /// its long side runs across the patio. Anything else stands on the grass, unturned.
    /// The view applies this and decides nothing itself.
    /// </summary>
    public readonly struct ComfortItemPose
    {
        private const float GrassHeight = 0f;
        private const float Unturned = 0f;

        public ComfortItemPose(GridPoint position, float height, float yawDegrees)
        {
            Position = position;
            Height = height;
            YawDegrees = yawDegrees;
        }

        /// <summary>Where the model's pivot stands on the ground plane.</summary>
        public GridPoint Position { get; }

        /// <summary>The pivot's height above the grass.</summary>
        public float Height { get; }

        /// <summary>The model's world yaw, in degrees.</summary>
        public float YawDegrees { get; }

        public static ComfortItemPose For(GameState state, Decoration decoration)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (decoration == null) throw new ArgumentNullException(nameof(decoration));

            if (!ComfortDecorations.ItemNames.Contains(decoration.ItemName)
                || state.Houses.All(h => h.Id != decoration.HouseId))
            {
                return new ComfortItemPose(decoration.YardPosition, GrassHeight, Unturned);
            }

            var site = HouseSite.For(state.GetHouseLot(decoration.HouseId), state);
            return new ComfortItemPose(decoration.YardPosition, HousePieces.PatioHeight, site.ComfortYawDegrees);
        }
    }
}
