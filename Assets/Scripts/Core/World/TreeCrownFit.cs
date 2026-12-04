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

    /// <summary>What a tree rolled before it looks for a spot (#811): its species, its
    /// large/small size and its #458 drawn scale.</summary>
    public readonly struct TreeRoll
    {
        public TreeSpecies Species { get; }
        public YardTreeKind Size { get; }
        public float Scale { get; }

        public TreeRoll(TreeSpecies species, YardTreeKind size, float scale)
        {
            Species = species;
            Size = size;
            Scale = scale;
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

        /// <summary>
        /// Plants a whole yard's trees in order (#811, Derek's 2026-12-04 decision). Each tree
        /// searches its own spots (<paramref name="spotsFor"/>) with
        /// <see cref="TryPlace"/>; <paramref name="fits"/>(tree index, trunk, crown radius, the
        /// trees planted before it) says whether a crown fits. When a later tree fits nowhere,
        /// the earlier tree with the largest crown that can still step down moves one step down
        /// its fallback chain, and the yard is planted again from the start. False when a tree
        /// fits nowhere and no earlier tree can step down any further.
        /// </summary>
        public static bool TryPlantYard(IReadOnlyList<TreeRoll> rolls, Func<int, IReadOnlyList<GridPoint>> spotsFor,
            Func<int, GridPoint, float, IReadOnlyList<CrownedTree>, bool> fits, out IReadOnlyList<CrownedTree> planted)
        {
            if (rolls == null) throw new ArgumentNullException(nameof(rolls));
            if (spotsFor == null) throw new ArgumentNullException(nameof(spotsFor));
            if (fits == null) throw new ArgumentNullException(nameof(fits));

            var models = new (TreeSpecies Species, YardTreeKind Size)[rolls.Count];
            for (var i = 0; i < rolls.Count; i++) models[i] = (rolls[i].Species, rolls[i].Size);

            while (true)
            {
                var placed = new List<CrownedTree>(rolls.Count);
                var failed = false;
                for (var i = 0; i < rolls.Count && !failed; i++)
                {
                    var index = i;
                    if (TryPlace(spotsFor(i), models[i].Species, models[i].Size, rolls[i].Scale,
                            (spot, radius) => fits(index, spot, radius, placed), out var tree))
                    {
                        placed.Add(tree);
                    }
                    else
                    {
                        failed = true;
                    }
                }

                if (!failed)
                {
                    planted = placed;
                    return true;
                }

                // The earlier tree with the largest crown that can still step down does so.
                var step = -1;
                for (var j = 0; j < placed.Count; j++)
                {
                    if (TreeModels.FallbackChain(placed[j].Species, placed[j].Size).Count < 2) continue;
                    if (step < 0 || placed[j].CrownRadius > placed[step].CrownRadius) step = j;
                }

                if (step < 0)
                {
                    planted = placed;
                    return false;
                }

                models[step] = TreeModels.FallbackChain(placed[step].Species, placed[step].Size)[1];
            }
        }
    }
}
