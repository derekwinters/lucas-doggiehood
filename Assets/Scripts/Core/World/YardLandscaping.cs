using System;
using System.Collections.Generic;
using System.Linq;

namespace Doggiehood.Core.World
{
    /// <summary>One candidate point for a yard landscaping pick (#170):
    /// collision-clear of the house footprint, the front walkway or
    /// backyard fence line (whichever applies to its yard), and every
    /// other candidate in the same batch.</summary>
    public readonly struct YardTreeCandidate
    {
        public GridPoint Position { get; }

        public YardTreeCandidate(GridPoint position)
        {
            Position = position;
        }
    }

    /// <summary>One SELECTED yard landscaping pick (#170): a candidate
    /// position, the kit model it renders as, and a per-tree size multiplier
    /// (#458).</summary>
    public readonly struct YardTreePlacement
    {
        /// <summary>The unscaled baseline size multiplier — today's fixed tree
        /// size (#458). "Never smaller" than this: yard-tree scales are drawn
        /// upward from here toward <see cref="YardLandscaping.MaxTreeScaleVariance"/>,
        /// and pieces with no lot/seed context (cul-de-sac open-space trees)
        /// stay at exactly this baseline.</summary>
        public const float BaselineScale = 1f;

        public GridPoint Position { get; }
        public YardTreeKind Kind { get; }

        /// <summary>Per-tree size multiplier applied on top of
        /// <see cref="YardLandscaping.UniformScale"/> (#458): always in
        /// [<see cref="BaselineScale"/>, <see cref="YardLandscaping.MaxTreeScaleVariance"/>],
        /// so trees only ever get bigger, never smaller. Defaults to
        /// <see cref="BaselineScale"/> for pieces constructed with no per-lot
        /// seed to draw from.</summary>
        public float Scale { get; }

        public YardTreePlacement(GridPoint position, YardTreeKind kind)
            : this(position, kind, BaselineScale)
        {
        }

        /// <summary>The tree's species (#811): with <see cref="Kind"/> (large or young) it names
        /// the textured model the tree draws (<see cref="TreeModels.ResourceKey"/>). The legacy
        /// samplers that pick no species leave it at the first in-use species.</summary>
        public TreeSpecies Species { get; }

        public YardTreePlacement(GridPoint position, YardTreeKind kind, float scale)
            : this(position, kind, default, scale)
        {
        }

        public YardTreePlacement(GridPoint position, YardTreeKind kind, TreeSpecies species, float scale)
        {
            Position = position;
            Kind = kind;
            Species = species;
            Scale = scale;
        }
    }

    /// <summary>
    /// Procedural yard landscaping (#170): per property, candidate points
    /// are generated inside the front/back yard regions,
    /// collision-aware against the house footprint, the front walkway
    /// (#128) or backyard fence line (#146, <see cref="LotFence"/>), and
    /// each other — then a subset is selected, seeded deterministically
    /// per lot so the same lot always lands on the same trees across
    /// sessions and builds. No per-lot manual authoring: everything here
    /// is a pure function of the lot's own geometry and
    /// <see cref="HouseLot.HouseId"/>.
    ///
    /// Two-tier design (matching <see cref="LotFence"/>): the
    /// <c>Generate*</c>/<c>Select*</c> overloads taking explicit geometry
    /// are pure and independently testable; the <c>*For(HouseLot)</c>
    /// overloads resolve that geometry from
    /// <see cref="NeighborhoodLayout"/> and derive the per-lot seed.
    /// </summary>
    public static class YardLandscaping
    {
        /// <summary>Candidate points generated in the front yard.
        /// Decision (#170, Derek, 2026-07-20): 4.</summary>
        public const int FrontCandidateCount = 4;

        /// <summary>Candidate points generated in the back yard.
        /// Decision (#170, Derek, 2026-07-20): 11.</summary>
        public const int BackCandidateCount = 11;

        /// <summary>Minimum front trees actually shown.</summary>
        public const int FrontSelectMin = 1;

        /// <summary>Maximum front trees actually shown ("occasionally 2").</summary>
        public const int FrontSelectMax = 2;

        /// <summary>Minimum back trees actually shown.</summary>
        public const int BackSelectMin = 3;

        /// <summary>Maximum back trees actually shown.</summary>
        public const int BackSelectMax = 5;

        /// <summary>Candidate points generated in ONE open-space quadrant
        /// (#700). Sized like <see cref="BackCandidateCount"/> relative to its
        /// selection range: a generous pool so the rejection sampler can spread
        /// <see cref="OpenSpaceSelectMax"/> picks around a whole quadrant
        /// without the selection collapsing onto whatever it happened to
        /// find.</summary>
        public const int OpenSpaceCandidateCount = 8;

        /// <summary>Minimum trees planted in an open-space quadrant (#700).
        /// Never one: an empty lot with a single tree in it read as bare grass
        /// in playtesting (Derek and Lucas, v0.14).</summary>
        public const int OpenSpaceSelectMin = 2;

        /// <summary>Maximum trees planted in an open-space quadrant (#700) —
        /// the small-cluster ceiling, mirroring the back yard's 3-5
        /// range.</summary>
        public const int OpenSpaceSelectMax = 4;

        /// <summary>Chance a front yard shows its occasional second tree
        /// rather than the common single tree. Decision (#170): a plain
        /// minority-of-the-time reading of "1 most of the time, 2
        /// occasionally" — tuned visually like the rest of this kit's
        /// first-pass constants (e.g. FenceTiling.Scale).</summary>
        public const float TwoFrontTreesProbability = 0.25f;

        /// <summary>Model-local half-extent (X axis) of tree-large.fbx /
        /// tree-small.fbx, parsed from the kit FBX geometry (raw units /
        /// 100 — the same cm-to-m convention FenceTiling's piece sizes use;
        /// cross-checked against FenceTiling.PieceModelLength, which the
        /// same conversion reproduces exactly).</summary>
        public const float TreeHalfExtentX = 0.1052f;

        /// <summary>Model-local half-extent (Z axis) of tree-large.fbx /
        /// tree-small.fbx — both trees share the same canopy footprint,
        /// only their height differs. This is the larger of the two tree
        /// half-extents (Z 0.1215 > X 0.1052), so it drives
        /// <see cref="TreeFootprintRadius"/>.</summary>
        public const float TreeHalfExtentZ = 0.1215f;

        /// <summary>
        /// Uniform scale applied to every yard landscaping kit piece.
        /// Decision (#170): reuses <see cref="FenceTiling.Scale"/> (×5) —
        /// the fence pieces the trees stand alongside in the same
        /// backyard space are already tuned to that scale, so matching it
        /// keeps yard props visually consistent; Derek tunes it further
        /// in the Editor check, same as the fence scale itself.
        /// </summary>
        public const float UniformScale = FenceTiling.Scale;

        /// <summary>
        /// Maximum per-tree size multiplier (#458): a yard tree may render up to
        /// 25% larger than <see cref="UniformScale"/>, never smaller than it
        /// (Derek, v0.8 playtesting — "allow the tree models to scale up to 25%
        /// larger… never smaller"). Each yard pick draws its
        /// <see cref="YardTreePlacement.Scale"/> from
        /// [<see cref="YardTreePlacement.BaselineScale"/>, this], and
        /// <see cref="TreeFootprintRadius"/> derives from this worst case so the
        /// widened trees still can't overlap.
        /// </summary>
        public const float MaxTreeScaleVariance = 1.25f;

        /// <summary>
        /// The single collision radius used for every candidate and pick,
        /// regardless of which of the two tree models ends up there: the
        /// largest model-local half-extent among tree-large.fbx/
        /// tree-small.fbx (their shared canopy's Z half-extent,
        /// <see cref="TreeHalfExtentZ"/>) at <see cref="UniformScale"/>, widened
        /// to the WORST-CASE per-tree size (× <see cref="MaxTreeScaleVariance"/>,
        /// #458) so that even two trees both drawn at the +25% cap can never
        /// visually overlap. Conservative by construction — a spacing derived
        /// from the widest piece at its largest possible scale can never let a
        /// narrower or smaller one overlap either. (#243 removed the planter
        /// kind, which used to be the widest piece; the spacing is now
        /// re-derived from the trees that actually remain.)
        /// </summary>
        public const float TreeFootprintRadius = TreeHalfExtentZ * UniformScale * MaxTreeScaleVariance;

        /// <summary>Minimum center-to-center distance between two placed
        /// yard props: two footprint radii.</summary>
        public const float MinSpacing = TreeFootprintRadius * 2f;

        /// <summary>Rejection-sampling attempt budget per candidate batch —
        /// generous enough to reliably fill <see cref="BackCandidateCount"/>
        /// candidates spaced by <see cref="MinSpacing"/> inside a typical
        /// back yard region, small enough to keep generation instant.</summary>
        private const int MaxGenerationAttempts = 1000;

        private const float Epsilon = 0.0001f;

        /// <summary>Spacing of the trunk-spot grid an open-space cluster searches (#811), the
        /// same step a lot layout's tree grid uses.</summary>
        private const float OpenSpaceGridStep = 0.5f;

        private static readonly YardTreeKind[] Kinds =
        {
            YardTreeKind.TreeLarge, YardTreeKind.TreeSmall,
        };

        /// <summary>
        /// Up to <see cref="FrontCandidateCount"/> candidate points inside
        /// <paramref name="frontYard"/>, clear of <paramref name="houseFootprint"/>,
        /// clear of <paramref name="walkway"/> (its full paved width, not
        /// just its centerline) when present, and mutually spaced by
        /// <see cref="MinSpacing"/>. Pure — no NeighborhoodLayout lookups.
        /// </summary>
        public static IReadOnlyList<YardTreeCandidate> GenerateFrontCandidates(
            LotRect frontYard, LotRect houseFootprint, WalkEdge? walkway, int seed)
        {
            bool IsBlocked(GridPoint point)
            {
                if (DistanceToRect(point, houseFootprint) < TreeFootprintRadius)
                {
                    return true;
                }

                if (walkway.HasValue)
                {
                    var edge = walkway.Value;
                    if (DistanceToSegment(point, edge.A, edge.B) < TreeFootprintRadius + edge.Width / 2f)
                    {
                        return true;
                    }
                }

                return false;
            }

            return GenerateCandidates(frontYard, FrontCandidateCount, IsBlocked, new Random(seed));
        }

        /// <summary>
        /// Up to <see cref="BackCandidateCount"/> candidate points inside
        /// <paramref name="backYard"/>, clear of <paramref name="houseFootprint"/>,
        /// clear of every run in <paramref name="fenceRuns"/> (#146's
        /// backyard fence line — checked regardless of whether the fence
        /// is currently purchased/visible, same as <see cref="LotFence.GeometryFor"/>),
        /// and mutually spaced by <see cref="MinSpacing"/>. Pure — no
        /// NeighborhoodLayout lookups.
        /// </summary>
        public static IReadOnlyList<YardTreeCandidate> GenerateBackCandidates(
            LotRect backYard, LotRect houseFootprint, IReadOnlyList<FenceRun> fenceRuns, int seed)
        {
            bool IsBlocked(GridPoint point)
            {
                if (DistanceToRect(point, houseFootprint) < TreeFootprintRadius)
                {
                    return true;
                }

                foreach (var run in fenceRuns)
                {
                    if (DistanceToSegment(point, run.A, run.B) < TreeFootprintRadius)
                    {
                        return true;
                    }
                }

                return false;
            }

            return GenerateCandidates(backYard, BackCandidateCount, IsBlocked, new Random(seed));
        }

        /// <summary>
        /// Up to <see cref="OpenSpaceCandidateCount"/> candidate points inside
        /// <paramref name="region"/>, mutually spaced by
        /// <see cref="MinSpacing"/> (#700). An open-space quadrant holds no
        /// house, no walkway and no fence, so the region itself — already
        /// cleared of the tile's roads by the caller — is the only constraint.
        /// Pure: same region + same seed, same candidates.
        /// </summary>
        public static IReadOnlyList<YardTreeCandidate> GenerateOpenSpaceCandidates(LotRect region, int seed)
        {
            return GenerateOpenSpaceCandidates(region, Array.Empty<LotRect>(), seed);
        }

        /// <summary>
        /// <see cref="GenerateOpenSpaceCandidates(LotRect, int)"/> with explicit
        /// obstacles: every candidate also keeps <see cref="TreeFootprintRadius"/>
        /// clear of each rect in <paramref name="pavement"/> (#700). An open-space
        /// quadrant borders the tile's own roads, and a dead-end tile's bulb is
        /// paved ground the per-edge corridor trim can't see — so the caller
        /// passes those paved regions here rather than relying on the sampling
        /// region's edges alone.
        /// </summary>
        public static IReadOnlyList<YardTreeCandidate> GenerateOpenSpaceCandidates(
            LotRect region, IReadOnlyList<LotRect> pavement, int seed)
        {
            return GenerateOpenSpaceCandidates(
                region, pavement, Array.Empty<PavementSector>(), seed);
        }

        /// <summary>
        /// <see cref="GenerateOpenSpaceCandidates(LotRect, IReadOnlyList{LotRect}, int)"/>
        /// plus curved paved regions (#838): every candidate also keeps
        /// <see cref="TreeFootprintRadius"/> clear of each
        /// <see cref="PavementSector"/> — a bend's curved road and sidewalk,
        /// which no rect corridor describes.
        /// </summary>
        public static IReadOnlyList<YardTreeCandidate> GenerateOpenSpaceCandidates(
            LotRect region, IReadOnlyList<LotRect> pavement,
            IReadOnlyList<PavementSector> curvedPavement, int seed)
        {
            if (pavement == null)
            {
                throw new ArgumentNullException(nameof(pavement));
            }

            if (curvedPavement == null)
            {
                throw new ArgumentNullException(nameof(curvedPavement));
            }

            bool IsBlocked(GridPoint point)
            {
                foreach (var paved in pavement)
                {
                    if (DistanceToRect(point, paved) < TreeFootprintRadius)
                    {
                        return true;
                    }
                }

                foreach (var curve in curvedPavement)
                {
                    if (curve.DistanceTo(point) < TreeFootprintRadius)
                    {
                        return true;
                    }
                }

                return false;
            }

            return GenerateCandidates(region, OpenSpaceCandidateCount, IsBlocked, new Random(seed));
        }

        /// <summary>
        /// Picks a uniformly random count between <see cref="OpenSpaceSelectMin"/>
        /// and <see cref="OpenSpaceSelectMax"/> (inclusive) from
        /// <paramref name="candidates"/>, deterministically for
        /// <paramref name="seed"/>, capped by availability like
        /// <see cref="SelectBack"/> — and drawing each pick's #458 per-tree
        /// <see cref="YardTreePlacement.Scale"/> from the same seeded stream, so
        /// open-space trees vary in size exactly like yard trees (#700).
        /// </summary>
        public static IReadOnlyList<YardTreePlacement> SelectOpenSpace(
            IReadOnlyList<YardTreeCandidate> candidates, int seed)
        {
            var rng = new Random(seed);
            var desired = OpenSpaceSelectMin + rng.Next(OpenSpaceSelectMax - OpenSpaceSelectMin + 1);
            return Select(candidates, Math.Min(desired, candidates.Count), rng);
        }

        /// <summary>
        /// #811: an open-space quadrant's cluster, fitted by each tree's own crown. The count
        /// (<see cref="OpenSpaceSelectMin"/>..<see cref="OpenSpaceSelectMax"/>) and each tree's
        /// size, species and #458 scale come from <paramref name="selectionSeed"/>; the trunk
        /// spots are a grid over <paramref name="region"/> shuffled by
        /// <paramref name="candidateSeed"/>, each keeping <see cref="TreeFootprintRadius"/> clear
        /// of the pavement. A crown stays inside <paramref name="region"/> (the quadrant's
        /// road-cleared grass), off every paved rect and curve, and off every other crown; a tree
        /// with no spot falls back to a narrower model (<see cref="TreeCrownFit"/>), and one that
        /// fits nowhere is not planted. A region with no room plants nothing.
        /// </summary>
        public static IReadOnlyList<YardTreePlacement> PlantOpenSpace(LotRect region, IReadOnlyList<LotRect> pavement,
            IReadOnlyList<PavementSector> curvedPavement, int candidateSeed, int selectionSeed)
        {
            if (pavement == null) throw new ArgumentNullException(nameof(pavement));
            if (curvedPavement == null) throw new ArgumentNullException(nameof(curvedPavement));

            bool ClearOfPavement(GridPoint point, float radius) =>
                pavement.All(p => DistanceToRect(point, p) >= radius - Epsilon)
                && curvedPavement.All(c => c.DistanceTo(point) >= radius - Epsilon);

            var spots = new List<GridPoint>();
            for (var x = region.MinX + TreeFootprintRadius; x <= region.MaxX - TreeFootprintRadius + Epsilon; x += OpenSpaceGridStep)
            for (var z = region.MinZ + TreeFootprintRadius; z <= region.MaxZ - TreeFootprintRadius + Epsilon; z += OpenSpaceGridStep)
            {
                var spot = new GridPoint(x, z);
                if (ClearOfPavement(spot, TreeFootprintRadius)) spots.Add(spot);
            }

            var shuffle = new Random(candidateSeed);
            for (var i = spots.Count - 1; i > 0; i--)
            {
                var j = shuffle.Next(i + 1);
                (spots[i], spots[j]) = (spots[j], spots[i]);
            }

            var rng = new Random(selectionSeed);
            var count = OpenSpaceSelectMin + rng.Next(OpenSpaceSelectMax - OpenSpaceSelectMin + 1);
            var planted = new List<CrownedTree>();

            bool Fits(GridPoint p, float r) =>
                p.X - r >= region.MinX - Epsilon && p.X + r <= region.MaxX + Epsilon
                && p.Z - r >= region.MinZ - Epsilon && p.Z + r <= region.MaxZ + Epsilon
                && ClearOfPavement(p, r)
                && planted.All(t => Distance(t.Trunk, p) >= t.CrownRadius + r - Epsilon);

            var placements = new List<YardTreePlacement>();
            for (var i = 0; i < count && spots.Count > 0; i++)
            {
                var size = Kinds[rng.Next(Kinds.Length)];
                var species = TreeModels.RollSpecies(rng);
                var scale = NextTreeScale(rng);
                if (!TreeCrownFit.TryPlace(spots, species, size, scale, Fits, out var tree)) continue;
                planted.Add(tree);
                placements.Add(new YardTreePlacement(tree.Trunk, tree.Size, tree.Species, tree.Scale));
            }

            return placements;
        }

        /// <summary>
        /// Picks <see cref="FrontSelectMin"/> trees most of the time,
        /// <see cref="FrontSelectMax"/> occasionally
        /// (<see cref="TwoFrontTreesProbability"/>) from
        /// <paramref name="candidates"/>, deterministically for
        /// <paramref name="seed"/>. Never picks more than
        /// <paramref name="candidates"/> has available (a yard whose
        /// generator was too obstructed to fill its full candidate count
        /// still yields a valid, if smaller, selection).
        /// </summary>
        public static IReadOnlyList<YardTreePlacement> SelectFront(
            IReadOnlyList<YardTreeCandidate> candidates, int seed)
        {
            var rng = new Random(seed);
            var desired = rng.NextDouble() < TwoFrontTreesProbability ? FrontSelectMax : FrontSelectMin;
            return Select(candidates, Math.Min(desired, candidates.Count), rng);
        }

        /// <summary>
        /// Picks a uniformly random count between <see cref="BackSelectMin"/>
        /// and <see cref="BackSelectMax"/> (inclusive) from
        /// <paramref name="candidates"/>, deterministically for
        /// <paramref name="seed"/>, capped by availability like
        /// <see cref="SelectFront"/>.
        /// </summary>
        public static IReadOnlyList<YardTreePlacement> SelectBack(
            IReadOnlyList<YardTreeCandidate> candidates, int seed)
        {
            var rng = new Random(seed);
            var desired = BackSelectMin + rng.Next(BackSelectMax - BackSelectMin + 1);
            return Select(candidates, Math.Min(desired, candidates.Count), rng);
        }

        // #1111: every lot's trees are its layout's trees (LotLayout places them last,
        // clear of every reservation), read through the house's site so they land on
        // the real lot around the drawn Blender house. The candidate generators above
        // stay for the legacy sampler until #789 retires the Kenney placement.

        /// <summary>The lot's front trees: its site's layout front trees.</summary>
        public static IReadOnlyList<YardTreePlacement> FrontTreesFor(HouseLot lot)
        {
            return HouseSite.For(lot).FrontTrees;
        }

        /// <summary>The lot's front trees on its own tile's real lot (#455), facing its
        /// singleton-network street.</summary>
        public static IReadOnlyList<YardTreePlacement> FrontTreesFor(HouseLot lot, TileType tileType)
        {
            return TileSiteFor(lot, tileType).FrontTrees;
        }

        /// <summary>The lot's back trees: its site's layout back trees.</summary>
        public static IReadOnlyList<YardTreePlacement> BackTreesFor(HouseLot lot)
        {
            return HouseSite.For(lot).BackTrees;
        }

        /// <summary>The tile-aware companion of <see cref="BackTreesFor(HouseLot)"/>.</summary>
        public static IReadOnlyList<YardTreePlacement> BackTreesFor(HouseLot lot, TileType tileType)
        {
            return TileSiteFor(lot, tileType).BackTrees;
        }

        /// <summary>#461: the lot's front trees oriented to the facing resolved from an
        /// explicit map-spanning <paramref name="network"/>, for the lot's rolled base.</summary>
        public static IReadOnlyList<YardTreePlacement> FrontTreesFor(
            HouseLot lot, TileType tileType, WalkNetwork network)
        {
            return HouseSite.For(lot, tileType, network).FrontTrees;
        }

        /// <summary>#461: the network-aware companion of
        /// <see cref="BackTreesFor(HouseLot, TileType)"/>.</summary>
        public static IReadOnlyList<YardTreePlacement> BackTreesFor(
            HouseLot lot, TileType tileType, WalkNetwork network)
        {
            return HouseSite.For(lot, tileType, network).BackTrees;
        }

        /// <summary>#1111: the lot's whole yard in <paramref name="state"/> — the layout
        /// trees of its stored base (a built house's, else its lot's assigned design).</summary>
        public static IReadOnlyList<YardTreePlacement> TreesFor(HouseLot lot, GameState state)
        {
            return HouseSite.For(lot, state).Trees;
        }

        /// <summary>The lot's site from its tile alone: a starting lot's own site, else the
        /// rolled base facing the street its tile's own walk network gives it.</summary>
        private static HouseSite TileSiteFor(HouseLot lot, TileType tileType)
        {
            if (HouseSite.KindFor(lot, tileType) == LotKind.Starter) return HouseSite.For(lot);
            var tileOnly = new TileMap(LotBounds.NearestTileCoordinate(lot.Position), tileType);
            return HouseSite.For(lot, tileType, MapWalkNetwork.BuildFrom(tileOnly, new HouseLot[0]));
        }

        /// <summary>
        /// #702: a lot's WHOLE yard — its front picks followed by its back picks
        /// — as one list. The render layer used to compose those two halves
        /// itself at each of its call sites, which left "what counts as this
        /// lot's trees" as a decision outside Core; keeping it here gives the
        /// yard a single seam that the never-bare invariant can be asserted
        /// against (a lot with a house has yard trees in every session, not only
        /// the one it was built in).
        /// </summary>
        public static IReadOnlyList<YardTreePlacement> TreesFor(HouseLot lot)
        {
            return Combine(FrontTreesFor(lot), BackTreesFor(lot));
        }

        /// <summary>#702: <see cref="TreesFor(HouseLot)"/> for a frontier lot,
        /// resolved through the live map-spanning <paramref name="network"/> —
        /// the form every unlocked tile's lots render through, built or
        /// not.</summary>
        public static IReadOnlyList<YardTreePlacement> TreesFor(
            HouseLot lot, TileType tileType, WalkNetwork network)
        {
            return Combine(
                FrontTreesFor(lot, tileType, network), BackTreesFor(lot, tileType, network));
        }

        private static IReadOnlyList<YardTreePlacement> Combine(
            IReadOnlyList<YardTreePlacement> front, IReadOnlyList<YardTreePlacement> back)
        {
            var trees = new List<YardTreePlacement>(front.Count + back.Count);
            trees.AddRange(front);
            trees.AddRange(back);
            return trees;
        }

        private static List<YardTreeCandidate> GenerateCandidates(
            LotRect region, int maxCount, Func<GridPoint, bool> isBlocked, Random rng)
        {
            var candidates = new List<YardTreeCandidate>();

            var insetMinX = region.MinX + TreeFootprintRadius;
            var insetMaxX = region.MaxX - TreeFootprintRadius;
            var insetMinZ = region.MinZ + TreeFootprintRadius;
            var insetMaxZ = region.MaxZ - TreeFootprintRadius;
            if (insetMinX > insetMaxX || insetMinZ > insetMaxZ)
            {
                // The region is too small to fit even one tree's footprint
                // — no candidates rather than one that spills outside it.
                return candidates;
            }

            var attempts = 0;
            while (candidates.Count < maxCount && attempts < MaxGenerationAttempts)
            {
                attempts++;

                var point = new GridPoint(
                    Lerp(insetMinX, insetMaxX, (float)rng.NextDouble()),
                    Lerp(insetMinZ, insetMaxZ, (float)rng.NextDouble()));

                if (isBlocked(point))
                {
                    continue;
                }

                if (candidates.Any(c => Distance(c.Position, point) < MinSpacing))
                {
                    continue;
                }

                candidates.Add(new YardTreeCandidate(point));
            }

            return candidates;
        }

        private static List<YardTreePlacement> Select(
            IReadOnlyList<YardTreeCandidate> candidates, int count, Random rng)
        {
            var pool = candidates.ToList();
            var picks = new List<YardTreePlacement>(count);

            for (var i = 0; i < count && pool.Count > 0; i++)
            {
                var index = rng.Next(pool.Count);
                var kind = Kinds[rng.Next(Kinds.Length)];
                picks.Add(new YardTreePlacement(pool[index].Position, kind, NextTreeScale(rng)));
                pool.RemoveAt(index);
            }

            return picks;
        }

        /// <summary>Draws one per-tree size multiplier (#458) from the SAME
        /// already-seeded per-lot <paramref name="rng"/> the picks are drawn
        /// from, so it stays deterministic per lot: uniformly in
        /// [<see cref="YardTreePlacement.BaselineScale"/> (never smaller),
        /// <see cref="MaxTreeScaleVariance"/> (+25% cap)].</summary>
        private static float NextTreeScale(Random rng)
        {
            return YardTreePlacement.BaselineScale
                + (float)rng.NextDouble() * (MaxTreeScaleVariance - YardTreePlacement.BaselineScale);
        }

        private static float Lerp(float min, float max, float t)
        {
            return min + t * (max - min);
        }

        private static float DistanceToRect(GridPoint point, LotRect rect)
        {
            var dx = Math.Max(rect.MinX - point.X, Math.Max(0f, point.X - rect.MaxX));
            var dz = Math.Max(rect.MinZ - point.Z, Math.Max(0f, point.Z - rect.MaxZ));
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float DistanceToSegment(GridPoint point, GridPoint a, GridPoint b)
        {
            var abx = b.X - a.X;
            var abz = b.Z - a.Z;
            var lengthSquared = abx * abx + abz * abz;
            if (lengthSquared < Epsilon)
            {
                return Distance(point, a);
            }

            var t = ((point.X - a.X) * abx + (point.Z - a.Z) * abz) / lengthSquared;
            t = Math.Max(0f, Math.Min(1f, t));
            var closest = new GridPoint(a.X + t * abx, a.Z + t * abz);
            return Distance(point, closest);
        }

        private static float Distance(GridPoint a, GridPoint b)
        {
            var dx = a.X - b.X;
            var dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
