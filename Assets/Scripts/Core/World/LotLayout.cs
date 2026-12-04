using System;
using System.Collections.Generic;
using System.Linq;

namespace Doggiehood.Core.World
{
    /// <summary>Which side of a lot, in lot space (X across from the centre line), the
    /// side street is on (#978). <see cref="None"/> for a lot with no side street.</summary>
    public enum LotSideStreet
    {
        None,
        NegativeX,
        PositiveX,
    }

    /// <summary>What a reservation on a lot is for, in the order a layout places them (#978).</summary>
    public enum LotReservationKind
    {
        HouseBase,
        Garage,
        Deck,
        Patio,
        Driveway,
        Walkway,
        FenceLine,
        ComfortSpot,
        PoolSlot,
        ToySlot,
    }

    public readonly struct LotReservation
    {
        public LotReservationKind Kind { get; }
        public LotShape Shape { get; }

        public LotReservation(LotReservationKind kind, LotShape shape)
        {
            Kind = kind;
            Shape = shape;
        }
    }

    /// <summary>One yard tree a layout planted, in lot space (#978).</summary>
    public readonly struct LotTree
    {
        public float X { get; }
        public float Y { get; }
        public YardTreeKind Kind { get; }
        public float Scale { get; }
        public bool IsFront { get; }

        public LotTree(float x, float y, YardTreeKind kind, float scale, bool isFront)
        {
            X = x;
            Y = y;
            Kind = kind;
            Scale = scale;
            IsFront = isFront;
        }
    }

    /// <summary>Thrown when a lot's full layout cannot fit (#978). The build stops and the
    /// misfit is flagged to Derek; nothing is shrunk or moved to make it pass.</summary>
    public sealed class LotLayoutMisfitException : InvalidOperationException
    {
        public LotLayoutMisfitException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// One fixed layout per lot, planned as if the lot were fully populated before anything is
    /// bought (#978). A pure function of the lot kind, its house base, the side street and a
    /// seed derived from the lot's house id, so nothing is saved: it is computed fresh every
    /// load. Coordinates are lot space: X across from the lot's centre line, Y the distance
    /// from the faced road's centre line (see <see cref="LotEnvelopes"/>).
    ///
    /// Placement order: the level-4 house parts (real outlines), driveway and front walkway,
    /// the backyard fence line, the comfort spot in the patio corner, the pool slot, the toy
    /// slots, and only then trees, in what is left. Reserved slots stay clear whether or not
    /// they are filled.
    /// </summary>
    public sealed class LotLayout
    {
        /// <summary>Toy slots per lot: today's 3 toys plus 3 spares for later (#978).</summary>
        public const int ToySlotCount = 6;

        /// <summary>Each toy slot is a clear circle this wide, so a dog fits beside the toy.</summary>
        public const float ToySlotDiameter = 1.5f;

        /// <summary>Width of the strip along the backyard fence that stays clear of every slot and tree.</summary>
        public const float FenceLineClearance = 0.5f;

        /// <summary>Radius of the comfort spot in the patio corner (#967).</summary>
        public const float ComfortSpotRadius = 0.5f;

        /// <summary>A driveway is two slabs wide (#803).</summary>
        public const int DrivewaySlabCount = 2;

        /// <summary>Each driveway slab's width, metres (#803).</summary>
        public const float DrivewaySlabWidth = 1.5f;

        /// <summary>A straight driveway, two 1.5 m slabs wide (#803).</summary>
        public const float DrivewayWidth = DrivewaySlabCount * DrivewaySlabWidth;

        private const float PoolGridStep = 0.25f;
        private const float ToyGridStep = 0.5f;
        private const float TreeGridStep = 0.5f;
        private const float QuarterTurnDegrees = 90f;
        private const float BaseTolerance = 0.0001f;
        private const int SeedMultiplier = 397;
        private const int SeedSalt = 978;
        private const int GarageSideSalt = 1;
        private const int PoolShapeSalt = 2;
        private const int ToySalt = 3;
        private const int FrontTreeSalt = 4;
        private const int BackTreeSalt = 5;
        private const int PoolShapeCount = 2;
        private const int TreeKindCount = 2;
        private const int BackTreeRange = YardLandscaping.BackSelectMax - YardLandscaping.BackSelectMin + 1;
        private const int CornerCount = 4;

        private readonly List<LotReservation> reservations;
        private readonly List<LotTree> trees;

        private LotLayout(LotKind kind, LotEnvelope envelope, HouseLotPlacement placement, int baseId, bool mirrored,
            int seed, float backYardMinY, GridPoint backDoorSpot, List<LotReservation> reservations, PoolSlot poolSlot,
            List<LotTree> trees)
        {
            BackDoorSpot = backDoorSpot;
            Kind = kind;
            Envelope = envelope;
            Placement = placement;
            BaseId = baseId;
            Mirrored = mirrored;
            Seed = seed;
            BackYardMinY = backYardMinY;
            this.reservations = reservations;
            PoolSlot = poolSlot;
            this.trees = trees;
        }

        public LotKind Kind { get; }

        /// <summary>The envelope the layout was planned on: the kind's worst case, or a
        /// real lot's own (#1111).</summary>
        public LotEnvelope Envelope { get; }

        /// <summary>Where the level-4 house sits on <see cref="Envelope"/>.</summary>
        public HouseLotPlacement Placement { get; }

        public int BaseId { get; }

        /// <summary>True when the garage, deck and patio are on the lot's -X side (the +X side street
        /// case). Always false on a starter lot (#1034).</summary>
        public bool Mirrored { get; }
        public int Seed { get; }

        /// <summary>Where the back yard starts: the house's front line. The strip in front of it is the front yard.</summary>
        public float BackYardMinY { get; }

        /// <summary>Where a dog comes out of the house into the back yard (#1111), in lot space
        /// (X across, Z the depth): on the back door's line, <see cref="YardPath.BackDoorSetback"/>
        /// behind the deck, so it never moves when a piece is added.</summary>
        public GridPoint BackDoorSpot { get; }

        /// <summary>Every reservation, in the order they were placed.</summary>
        public IReadOnlyList<LotReservation> Reservations => reservations;

        public PoolSlot PoolSlot { get; }
        public IReadOnlyList<LotTree> Trees => trees;

        /// <summary>The seed a lot's layout uses, derived from its house id.</summary>
        public static int SeedFor(int houseId) => unchecked(houseId * SeedMultiplier + SeedSalt);

        /// <summary>The layout of an existing house's lot, computed fresh from its base.</summary>
        public static LotLayout For(GameState state, int houseId, LotSideStreet sideStreet)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var house = state.Houses.FirstOrDefault(h => h.Id == houseId)
                ?? throw new ArgumentException($"No house {houseId}.", nameof(houseId));
            return Compute(state.LotKindForHouse(houseId), house.BaseId, sideStreet, SeedFor(houseId));
        }

        public static LotLayout Compute(LotKind kind, int baseId, LotSideStreet sideStreet, int seed) =>
            Compute(kind, LotEnvelopes.For(kind), baseId, sideStreet, seed);

        /// <summary>The layout on a lot's real <paramref name="envelope"/> (#1111), read from
        /// its own roads and fences (<see cref="LotFrame"/>). The kind decides only the starter rule.</summary>
        public static LotLayout Compute(LotKind kind, LotEnvelope envelope, int baseId, LotSideStreet sideStreet, int seed)
        {
            // A starter house is never mirrored, whichever side its side street is on (#1034).
            var mirrored = kind != LotKind.Starter
                && (sideStreet == LotSideStreet.PositiveX
                    || (sideStreet == LotSideStreet.None && new Random(Mix(seed, GarageSideSalt)).Next(2) == 1));
            var placement = HouseLotPlacement.Compute(baseId, mirrored, kind, envelope);

            var reservations = new List<LotReservation>();
            void Reserve(LotReservationKind kindOfSlot, LotShape shape) =>
                reservations.Add(new LotReservation(kindOfSlot, shape));

            // 1. The level-4 house parts, by their real outlines.
            var baseRect = placement.ToLot(HousePieces.BaseFootprint(baseId, mirrored));
            var garage = placement.ToLot(HousePieces.Get(baseId, HousePieceType.Garage, mirrored).Footprint);
            var deck = placement.ToLot(HousePieces.Get(baseId, HousePieceType.Deck, mirrored).Footprint);
            var patio = placement.ToLot(HousePieces.Get(baseId, HousePieceType.Patio, mirrored).Footprint);
            Reserve(LotReservationKind.HouseBase, LotShape.Rect(baseRect));
            Reserve(LotReservationKind.Garage, LotShape.Rect(garage));
            Reserve(LotReservationKind.Deck, LotShape.Rect(deck));
            Reserve(LotReservationKind.Patio, LotShape.Rect(patio));

            // The back-door spot (#1111): on the back door's line, behind the deck whether or not it is built.
            var backDoor = new GridPoint(
                placement.PivotAcross + HousePieces.AttachPoint(baseId, HouseAttachKind.Back, mirrored).X,
                deck.MaxY + YardPath.BackDoorSetback);

            // 2. Driveway and front walkway, reserved whether or not a house is built; the fence line.
            var driveway = new HouseRect(
                garage.CenterX - DrivewayWidth / 2f, garage.CenterX + DrivewayWidth / 2f,
                envelope.FrontDepth, garage.MinY);
            var doorX = placement.PivotAcross + HousePieces.FrontDoorX(baseId, mirrored);
            var frontLineY = envelope.FrontDepth + HouseLotPlacement.FrontSetback;
            var walkway = new HouseRect(
                doorX - HousePieceValidator.WalkwayWidth / 2f, doorX + HousePieceValidator.WalkwayWidth / 2f,
                envelope.FrontDepth, frontLineY);
            Reserve(LotReservationKind.Driveway, LotShape.Rect(driveway));
            Reserve(LotReservationKind.Walkway, LotShape.Rect(walkway));

            var half = envelope.Width / 2f;
            Reserve(LotReservationKind.FenceLine, LotShape.Rect(new HouseRect(-half, -half + FenceLineClearance, frontLineY, envelope.RearDepth)));
            Reserve(LotReservationKind.FenceLine, LotShape.Rect(new HouseRect(half - FenceLineClearance, half, frontLineY, envelope.RearDepth)));
            Reserve(LotReservationKind.FenceLine, LotShape.Rect(new HouseRect(-half, half, envelope.RearDepth - FenceLineClearance, envelope.RearDepth)));

            // The back yard that slots may use: behind the front line, inside the fence line.
            var yard = new HouseRect(
                -half + FenceLineClearance, half - FenceLineClearance,
                frontLineY, envelope.RearDepth - FenceLineClearance);
            var houseParts = new[] { baseRect, garage, deck, patio }.Select(LotShape.Rect).ToList();
            var describe = $"{kind}, base {baseId}, side street {sideStreet}";

            // 3. The comfort spot, in the patio corner next to the house.
            var comfort = ComfortSpot(patio, baseRect, new[] { baseRect, garage, deck }, describe);
            Reserve(LotReservationKind.ComfortSpot, comfort);

            // 4. The pool slot: the shape is decided here, from the seed.
            var shape = (PoolShape)new Random(Mix(seed, PoolShapeSalt)).Next(PoolShapeCount);
            var rearOfHouse = new[] { baseRect, garage, deck, patio }.Max(r => r.MaxY);
            var openSideX = mirrored ? half : -half;
            var blockers = houseParts.Concat(new[] { comfort, LotShape.Rect(walkway), LotShape.Rect(driveway) }).ToList();
            var pool = PlacePool(shape, yard, blockers, rearOfHouse, openSideX, envelope.RearDepth, describe);
            Reserve(LotReservationKind.PoolSlot, LotShape.Rect(pool.Footprint));

            // 5. The toy slots.
            blockers.Add(LotShape.Rect(pool.Footprint));
            var toys = PlaceToys(yard, blockers, Mix(seed, ToySalt), describe);
            foreach (var toy in toys) Reserve(LotReservationKind.ToySlot, toy);

            // 6. Trees last, only in space no reservation holds.
            var planted = PlantTrees(envelope, yard, frontLineY, reservations, seed, describe);
            return new LotLayout(kind, envelope, placement, baseId, mirrored, seed, frontLineY, backDoor,
                reservations, pool, planted);
        }

        private static LotShape ComfortSpot(HouseRect patio, HouseRect baseRect, HouseRect[] clearOf, string describe)
        {
            var corners = new List<LotShape>();
            foreach (var x in new[] { patio.MinX + ComfortSpotRadius, patio.MaxX - ComfortSpotRadius })
            foreach (var y in new[] { patio.MinY + ComfortSpotRadius, patio.MaxY - ComfortSpotRadius })
            {
                corners.Add(LotShape.Circle(x, y, ComfortSpotRadius));
            }

            // Next to the house: the corner nearest the base's wall that no other house part covers.
            var chosen = corners
                .Where(c => clearOf.All(r => !c.Overlaps(LotShape.Rect(r))))
                .OrderBy(c => Math.Abs(c.CenterX - baseRect.CenterX) + Math.Abs(c.CenterY - baseRect.MaxY))
                .Cast<LotShape?>().FirstOrDefault();
            if (chosen == null)
            {
                throw new LotLayoutMisfitException($"No patio corner is free for the comfort spot ({describe}).");
            }

            return chosen.Value;
        }

        private static PoolSlot PlacePool(PoolShape shape, HouseRect yard, List<LotShape> blockers,
            float rearOfHouse, float openSideX, float rearFenceY, string describe)
        {
            var model = PoolModels.For(shape);
            PoolSlot? best = null;
            var bestRank = int.MaxValue;
            var bestDistance = float.MaxValue;

            foreach (var yaw in new[] { 0f, QuarterTurnDegrees })
            {
                var turned = yaw > 0f;
                var width = turned ? model.FootprintDepth : model.FootprintWidth;
                var depth = turned ? model.FootprintWidth : model.FootprintDepth;
                for (var cx = yard.MinX + width / 2f; cx <= yard.MaxX - width / 2f + BaseTolerance; cx += PoolGridStep)
                for (var cy = yard.MinY + depth / 2f; cy <= yard.MaxY - depth / 2f + BaseTolerance; cy += PoolGridStep)
                {
                    var footprint = new HouseRect(cx - width / 2f, cx + width / 2f, cy - depth / 2f, cy + depth / 2f);
                    var shapeRect = LotShape.Rect(footprint);
                    if (blockers.Any(b => b.Overlaps(shapeRect))) continue;

                    // Behind the house first; beside the deck on the open side when the rear is too shallow.
                    var rank = footprint.MinY >= rearOfHouse - BaseTolerance ? 0 : 1;
                    var dx = cx - openSideX;
                    var dy = cy - rearFenceY;
                    var distance = dx * dx + dy * dy;
                    if (rank < bestRank || (rank == bestRank && distance < bestDistance - BaseTolerance))
                    {
                        best = new PoolSlot(shape, cx, cy, yaw, footprint);
                        bestRank = rank;
                        bestDistance = distance;
                    }
                }
            }

            if (best == null)
            {
                throw new LotLayoutMisfitException(
                    $"The {shape} pool has no room on this lot ({describe}). Nothing was shrunk or moved; flag to Derek.");
            }

            return best.Value;
        }

        private static List<LotShape> PlaceToys(HouseRect yard, List<LotShape> blockers, int seed, string describe)
        {
            var radius = ToySlotDiameter / 2f;
            var candidates = new List<LotShape>();
            for (var cx = yard.MinX + radius; cx <= yard.MaxX - radius + BaseTolerance; cx += ToyGridStep)
            for (var cy = yard.MinY + radius; cy <= yard.MaxY - radius + BaseTolerance; cy += ToyGridStep)
            {
                var circle = LotShape.Circle(cx, cy, radius);
                if (!blockers.Any(b => b.Overlaps(circle))) candidates.Add(circle);
            }

            Shuffle(candidates, new Random(seed));
            var chosen = new List<LotShape>();
            foreach (var candidate in candidates)
            {
                if (chosen.Any(c => c.Overlaps(candidate))) continue;
                chosen.Add(candidate);
                if (chosen.Count == ToySlotCount) return chosen;
            }

            throw new LotLayoutMisfitException(
                $"Only {chosen.Count} of {ToySlotCount} toy slots fit ({describe}). Nothing was shrunk or moved; flag to Derek.");
        }

        private static List<LotTree> PlantTrees(LotEnvelope envelope, HouseRect yard, float frontLineY,
            List<LotReservation> reservations, int seed, string describe)
        {
            var radius = YardLandscaping.TreeFootprintRadius;
            var half = envelope.Width / 2f;
            var planted = new List<LotTree>();

            var frontRng = new Random(Mix(seed, FrontTreeSalt));
            var frontCount = frontRng.NextDouble() < YardLandscaping.TwoFrontTreesProbability
                ? YardLandscaping.FrontSelectMax
                : YardLandscaping.FrontSelectMin;
            var backRng = new Random(Mix(seed, BackTreeSalt));
            var backCount = YardLandscaping.BackSelectMin + backRng.Next(BackTreeRange);

            PlantIn(planted, envelope.FrontDepth + radius, frontLineY - radius, half, radius, true, frontCount, frontRng, reservations);
            PlantIn(planted, frontLineY + radius, envelope.RearDepth - radius, half, radius, false, backCount, backRng, reservations);

            if (planted.Count(t => t.IsFront) < frontCount || planted.Count(t => !t.IsFront) < backCount)
            {
                throw new LotLayoutMisfitException(
                    $"Not every tree fits around the reserved slots ({describe}). Nothing was shrunk or moved; flag to Derek.");
            }

            return planted;
        }

        private static void PlantIn(List<LotTree> planted, float minY, float maxY, float half, float radius,
            bool isFront, int count, Random rng, List<LotReservation> reservations)
        {
            var candidates = new List<LotShape>();
            for (var x = -half + radius; x <= half - radius + BaseTolerance; x += TreeGridStep)
            for (var y = minY; y <= maxY + BaseTolerance; y += TreeGridStep)
            {
                var canopy = LotShape.Circle(x, y, radius);
                if (!reservations.Any(r => r.Shape.Overlaps(canopy))) candidates.Add(canopy);
            }

            Shuffle(candidates, rng);
            var placed = new List<LotShape>();
            foreach (var candidate in candidates)
            {
                if (placed.Count == count) break;
                if (placed.Any(p => DistanceBetween(p, candidate) < YardLandscaping.MinSpacing)) continue;
                placed.Add(candidate);
                var scale = YardTreePlacement.BaselineScale
                    + (float)rng.NextDouble() * (YardLandscaping.MaxTreeScaleVariance - YardTreePlacement.BaselineScale);
                planted.Add(new LotTree(candidate.CenterX, candidate.CenterY, (YardTreeKind)rng.Next(TreeKindCount), scale, isFront));
            }
        }

        private static float DistanceBetween(LotShape a, LotShape b)
        {
            var dx = a.CenterX - b.CenterX;
            var dy = a.CenterY - b.CenterY;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        private static void Shuffle<T>(IList<T> items, Random rng)
        {
            for (var i = items.Count - 1; i > 0; i--)
            {
                var j = rng.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }

        private static int Mix(int seed, int salt) => unchecked(seed * SeedMultiplier + salt);
    }
}
