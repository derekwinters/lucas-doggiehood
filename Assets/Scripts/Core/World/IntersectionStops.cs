using System;
using System.Collections.Generic;
using System.Linq;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// The one rule naming each intersection's stopping approaches (#837,
    /// #809): at a tee only the stem (the side street) stops; a four-way is an
    /// all-way stop; a tile with no intersection has no stops. The road kit's
    /// stop lines and the stop signs (#812) are both placed from this rule, so
    /// a stop line is drawn only where a stop sign stands
    /// (docs/specs/world/world-art.md, Roads).
    /// </summary>
    public static class IntersectionStops
    {
        private const int FourWayArmCount = 4;
        private const int TeeArmCount = 3;

        /// <summary>The road edges of <paramref name="type"/> whose approach
        /// stops, as the edge the approaching road enters from.</summary>
        public static IReadOnlyList<TileEdge> StoppingApproaches(TileType type)
        {
            var roads = TileCatalog.Get(type).RoadEdges;
            switch (roads.Count)
            {
                case FourWayArmCount:
                    return roads.ToList();
                case TeeArmCount:
                    // The stem is the one arm with no road straight across from it.
                    return roads.Where(edge => !roads.Contains(Opposite(edge))).ToList();
                default:
                    return Array.Empty<TileEdge>();
            }
        }

        private static TileEdge Opposite(TileEdge edge)
        {
            switch (edge)
            {
                case TileEdge.North: return TileEdge.South;
                case TileEdge.South: return TileEdge.North;
                case TileEdge.East: return TileEdge.West;
                default: return TileEdge.East;
            }
        }
    }
}
