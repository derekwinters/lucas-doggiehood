using System;
using System.Collections.Generic;

namespace Doggiehood.Core.World
{
    /// <summary>One tree that found a spot for its crown (#811): where its trunk stands, the
    /// model it ended up as and the radius of that model's crown at its drawn scale.</summary>
    public readonly struct CrownedTree
    {
        public GridPoint Trunk { get; }
        public TreeSpecies Species { get; }
        public YardTreeKind Size { get; }
        public float Scale { get; }
        public float CrownRadius { get; }

        public CrownedTree(GridPoint trunk, TreeSpecies species, YardTreeKind size, float scale, float crownRadius)
        {
            Trunk = trunk;
            Species = species;
            Size = size;
            Scale = scale;
            CrownRadius = crownRadius;
        }
    }

    /// <summary>
    /// How one tree finds a spot for its crown (#811, docs/specs/world/world.md#yard-landscaping):
    /// the rolled model searches every candidate spot, in order, for one where its crown fits;
    /// if none does, the tree becomes a narrower model (<see cref="TreeModels.FallbackChain"/>:
    /// columnar at the same size, then young columnar) and searches again. The drawn scale is
    /// kept, so a tree is never smaller than drawn. The caller decides what "fits" means.
    /// </summary>
    public static class TreeCrownFit
    {
        /// <summary>Places one tree at the first of <paramref name="spots"/> where
        /// <paramref name="crownFits"/>(trunk, crown radius) holds, trying each model of the
        /// fallback chain in turn. False when no model fits anywhere.</summary>
        public static bool TryPlace(IEnumerable<GridPoint> spots, TreeSpecies species, YardTreeKind size, float scale,
            Func<GridPoint, float, bool> crownFits, out CrownedTree tree)
        {
            if (spots == null) throw new ArgumentNullException(nameof(spots));
            if (crownFits == null) throw new ArgumentNullException(nameof(crownFits));

            var ordered = spots as IReadOnlyList<GridPoint> ?? new List<GridPoint>(spots);
            foreach (var (modelSpecies, modelSize) in TreeModels.FallbackChain(species, size))
            {
                var radius = TreeModels.CrownRadius(modelSpecies, modelSize, scale);
                foreach (var spot in ordered)
                {
                    if (!crownFits(spot, radius)) continue;
                    tree = new CrownedTree(spot, modelSpecies, modelSize, scale, radius);
                    return true;
                }
            }

            tree = default;
            return false;
        }
    }
}
