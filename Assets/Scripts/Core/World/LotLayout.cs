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
        BackDoorSpot,
        Driveway,
        Walkway,
        FenceLine,
        FenceConnector,
        ComfortSpot,
        PoolSlot,
        ToySlot,

        /// <summary>#812: the intersection's park bench, on the lawn behind the side-street sidewalk.</summary>
        Bench,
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

    /// <summary>One yard tree a layout planted, in lot space (#978): its trunk, its model
    /// (size and species, #811) and its #458 drawn scale.</summary>
    public readonly struct LotTree
    {
        public float X { get; }
        public float Y { get; }
        public YardTreeKind Kind { get; }
        public TreeSpecies Species { get; }
        public float Scale { get; }
        public bool IsFront { get; }

        public LotTree(float x, float y, YardTreeKind kind, TreeSpecies species, float scale, bool isFront)
        {
            X = x;
            Y = y;
            Kind = kind;
            Species = species;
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
    /// bought (#978). A pure function of the lot kind, its house base, the house's mirror (#980)
    /// and a seed derived from the lot's house id, so nothing is saved: it is computed fresh every
    /// load. Coordinates are lot space: X across from the lot's centre line, Y the distance
    /// from the faced road's centre line (see <see cref="LotEnvelopes"/>).
    ///
    /// Placement order: the level-4 house parts (real outlines) and the back-door spot (#1116), driveway and front walkway,
    /// the backyard fence line and its connectors (#1116), the comfort spot in the patio corner,
    /// the pool slot, the toy slots, and only then trees, in what is left. Reserved slots stay
    /// clear whether or not they are filled, and nothing is placed where it would cut the back
    /// door off from the pool slot, a toy slot or the comfort spot (#1116, <see cref="LotWalkCheck"/>).
    /// </summary>
    public sealed class LotLayout
    {
        /// <summary>Toy slots per lot: today's 3 toys plus 3 spares for later (#978).</summary>
        public const int ToySlotCount = 6;

        /// <summary>Each toy slot is a clear circle this wide, so a dog fits beside the toy.</summary>
        public const float ToySlotDiameter = 1.5f;

        /// <summary>Width of the strip along the backyard fence that stays clear of every slot and tree.</summary>
        public const float FenceLineClearance = 0.5f;

        /// <summary>#967: the comfort spot's width across the patio (lot X): the largest
        /// comfort item's long side, since every item is turned with its house.</summary>
        public static readonly float ComfortReserveWidth = Art.ComfortItemModels.All.Max(m => m.FootprintX);

        /// <summary>#967: the comfort spot's depth along the patio (lot Y): the largest
        /// comfort item's short side.</summary>
        public static readonly float ComfortReserveDepth = Art.ComfortItemModels.All.Max(m => m.FootprintZ);

        /// <summary>Radius of the clear circle reserved at the back-door spot (#1116): the yard
        /// path's cell clearance plus half a cell diagonal, so the grid cell a dog starts its yard
        /// path from stays open wherever the spot falls in it.</summary>
        public const float BackDoorSpotRadius = YardPath.CellClearance + YardPath.CellHalfDiagonal;

        /// <summary>How far off the patio a dog stands to reach the comfort spot (#1116): far
        /// enough that the walk-grid cell it stands in is clear of the patio, the same gap the
        /// pool's rim spot keeps (<see cref="Doggiehood.Core.Dogs.PoolSwim.YardPathReachableGap"/>).</summary>
        public const float ComfortApproachGap = YardPath.CellClearance + YardPath.CellHalfDiagonal;

        /// <summary>A driveway is two slabs wide (#803).</summary>
        public const int DrivewaySlabCount = 2;

        /// <summary>Each driveway slab's width, metres (#803).</summary>
        public const float DrivewaySlabWidth = 1.5f;

        /// <summary>A straight driveway, two 1.5 m slabs wide (#803).</summary>
        public const float DrivewayWidth = DrivewaySlabCount * DrivewaySlabWidth;

        /// <summary>How many seeds a lot's yard trees may try (#811): the lot's own seed, then
        /// seed+1, seed+2 and so on. Only when every one fails is the lot a misfit.</summary>
        public const int TreeSeedAttempts = 8;

        private const float PoolGridStep = 0.25f;
        private const float ToyGridStep = 0.5f;
        private const float TreeGridStep = 0.5f;
        private const float QuarterTurnDegrees = 90f;
        private const float BaseTolerance = 0.0001f;
        private const int SeedMultiplier = 397;
        private const int SeedSalt = 978;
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
            (List<LotTree> Trees, int Seed) trees, ComfortCorner comfort, HouseRect? benchSlot)
        {
            TreeSeed = trees.Seed;
            BenchSlot = benchSlot;
            BackDoorSpot = backDoorSpot;
            ComfortApproaches = comfort.Approaches;
            comfortCorner = comfort;
            Kind = kind;
            Envelope = envelope;
            Placement = placement;
            BaseId = baseId;
            Mirrored = mirrored;
            Seed = seed;
            BackYardMinY = backYardMinY;
            this.reservations = reservations;
            PoolSlot = poolSlot;
            this.trees = trees.Trees;
        }

        /// <summary>The seed the yard's trees were planted with (#811): the lot's
        /// <see cref="Seed"/>, or one of the next seeds when the yard had to be re-rolled.</summary>
        public int TreeSeed { get; }

        public LotKind Kind { get; }

        /// <summary>The envelope the layout was planned on: the kind's worst case, or a
        /// real lot's own (#1111).</summary>
        public LotEnvelope Envelope { get; }

        /// <summary>Where the level-4 house sits on <see cref="Envelope"/>.</summary>
        public HouseLotPlacement Placement { get; }

        public int BaseId { get; }

        /// <summary>True when the garage, deck and patio are on the lot's -X side: the house's
        /// rolled, saved mirror (#980), whichever side its side street is on. Always false on a
        /// starter lot (#1034).</summary>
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

        /// <summary>#812: the intersection bench's footprint, in lot space, when this lot holds it.</summary>
        public HouseRect? BenchSlot { get; }
        public IReadOnlyList<LotTree> Trees => trees;

        /// <summary>Where a dog stands to reach the comfort spot (#1116), in lot space (X across,
        /// Z the depth): straight out from the spot across each patio edge it touches,
        /// <see cref="ComfortApproachGap"/> off the patio. The dog can walk from the back door
        /// to at least one of them.</summary>
        public IReadOnlyList<GridPoint> ComfortApproaches { get; }

        private readonly ComfortCorner comfortCorner;

        /// <summary>
        /// #967: where <paramref name="itemName"/> lies on the patio, in lot space: its own
        /// footprint (long side across the patio, the item turned with its house) flush in the
        /// reserved patio corner next to the house. An item with no model takes the whole
        /// reserved spot. <b>Invariant — a comfort item is only ever placed on its own house's
        /// patio</b>, and it never overlaps the house, its pieces, or the deck-stair landing.
        /// </summary>
        public HouseRect ComfortSpotFor(string itemName)
        {
            var width = ComfortReserveWidth;
            var depth = ComfortReserveDepth;
            if (Art.ComfortItemModels.TryGet(itemName, out var model))
            {
                width = model.FootprintX;
                depth = model.FootprintZ;
            }

            return comfortCorner.Rect(width, depth);
        }

        /// <summary>#967: the patio corner the comfort spot is flush in, the way into the
        /// patio from it, and where the dog stands to reach it.</summary>
        private readonly struct ComfortCorner
        {
            public ComfortCorner(float x, float y, float inwardX, float inwardY, IReadOnlyList<GridPoint> approaches)
            {
                X = x;
                Y = y;
                InwardX = inwardX;
                InwardY = inwardY;
                Approaches = approaches;
            }

            public float X { get; }
            public float Y { get; }
            public float InwardX { get; }
            public float InwardY { get; }
            public IReadOnlyList<GridPoint> Approaches { get; }

            public HouseRect Rect(float width, float depth)
            {
                var farX = X + InwardX * width;
                var farY = Y + InwardY * depth;
                return new HouseRect(Math.Min(X, farX), Math.Max(X, farX), Math.Min(Y, farY), Math.Max(Y, farY));
            }
        }

        /// <summary>The seed a lot's layout uses, derived from its house id.</summary>
        public static int SeedFor(int houseId) => unchecked(houseId * SeedMultiplier + SeedSalt);

        /// <summary>The layout of an existing house's lot, computed fresh from its base and
        /// its saved mirror (#980).</summary>
        public static LotLayout For(GameState state, int houseId)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var house = state.Houses.FirstOrDefault(h => h.Id == houseId)
                ?? throw new ArgumentException($"No house {houseId}.", nameof(houseId));
            return Compute(state.LotKindForHouse(houseId), house.BaseId, house.Mirrored, SeedFor(houseId));
        }

        public static LotLayout Compute(LotKind kind, int baseId, bool mirrored, int seed) =>
            Compute(kind, LotEnvelopes.For(kind), baseId, mirrored, seed);

        /// <summary>The layout on a lot's real <paramref name="envelope"/> (#1111), read from
        /// its own roads and fences (<see cref="LotFrame"/>). <paramref name="mirrored"/> is the
        /// house's rolled, saved mirror (#980); the side street never decides it. The kind
        /// decides only the starter rule.</summary>
        /// <param name="bench">#812: the side street whose sidewalk the lot's intersection bench
        /// stands behind, or <see cref="LotSideStreet.None"/> when the lot holds no bench.</param>
        public static LotLayout Compute(LotKind kind, LotEnvelope envelope, int baseId, bool mirrored, int seed,
            LotSideStreet bench = LotSideStreet.None)
        {
            // A layout is a pure function of these inputs and never changes once made, so each
            // distinct lot is planned once (#1116: planning walks the yard grid many times).
            var key = (kind, envelope.Width, envelope.FrontDepth, envelope.RearDepth, baseId, mirrored, seed, bench);
            lock (Planned)
            {
                if (Planned.TryGetValue(key, out var known)) return known;
            }

            var layout = Plan(kind, envelope, baseId, mirrored, seed, bench);
            lock (Planned)
            {
                Planned[key] = layout;
            }

            return layout;
        }

        private static readonly Dictionary<(LotKind, float, float, float, int, bool, int, LotSideStreet), LotLayout> Planned =
            new Dictionary<(LotKind, float, float, float, int, bool, int, LotSideStreet), LotLayout>();

        /// <summary>#812: the bench's footprint in lot space, on the lawn behind the
        /// <paramref name="side"/> sidewalk: its long side along the side street, centred
        /// <see cref="StreetPropNumbers.BenchStation"/> from the faced road's centre line (lot
        /// Y), its front <see cref="StreetPropNumbers.BenchSetback"/> behind the sidewalk's outer
        /// edge, which lies <see cref="LotFence.BoundaryOffset"/> outside the side fence line.</summary>
        public static HouseRect BenchSlotFor(LotEnvelope envelope, LotSideStreet side)
        {
            if (side == LotSideStreet.None) throw new ArgumentException("A bench needs a side street.", nameof(side));
            var outer = envelope.Width / 2f + LotFence.BoundaryOffset - BenchSetback;
            var inner = outer - BenchDepth;
            var y0 = BenchStation - BenchLength / 2f;
            var y1 = BenchStation + BenchLength / 2f;
            return side == LotSideStreet.PositiveX
                ? new HouseRect(inner, outer, y0, y1)
                : new HouseRect(-outer, -inner, y0, y1);
        }

        private static readonly float BenchDepth = (float)StreetPropModels.Depth(StreetPropKind.Bench);
        private static readonly float BenchLength = (float)StreetPropModels.Width(StreetPropKind.Bench);
        private const float BenchSetback = (float)StreetPropNumbers.BenchSetback;
        private const float BenchStation = (float)StreetPropNumbers.BenchStation;

        private static LotLayout Plan(LotKind kind, LotEnvelope envelope, int baseId, bool houseMirrored, int seed,
            LotSideStreet bench)
        {
            // A starter house is never mirrored, whatever it is handed (#1034).
            var mirrored = houseMirrored && kind != LotKind.Starter;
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
            // #1116: reserved with the house, so no yard slot or tree is ever placed on it.
            var backDoorSpot = LotShape.Circle(backDoor.X, backDoor.Z, BackDoorSpotRadius);
            Reserve(LotReservationKind.BackDoorSpot, backDoorSpot);

            // 2. Driveway and front walkway, reserved whether or not a house is built; the fence line.
            // #810: centred on the garage's middle, where the drawn driveway runs (LotPaving).
            var garageX = placement.PivotAcross + HousePieces.GarageCenterX(baseId, mirrored);
            var driveway = new HouseRect(
                garageX - DrivewayWidth / 2f, garageX + DrivewayWidth / 2f,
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

            // #1116: the fence connectors, from the house's outline (at the base's middle depth) to
            // the side fences, kept clear like the fence line whether or not a fence was bought.
            // #783: a fenced house always has a garage, so they run from the garage's outer wall
            // and the far side wall, the runs the world's fence draws. #979: each at its own
            // end's depth, since a side porch (or, #829, an outside chimney) moves its connector
            // back behind it.
            var (lowEnd, highEnd) = HousePieces.FenceConnectorEnds(baseId, HousePieces.LastPieceLevel, mirrored);
            var low = new GridPoint(placement.PivotAcross + lowEnd.X, placement.PivotDepth + lowEnd.Y);
            var high = new GridPoint(placement.PivotAcross + highEnd.X, placement.PivotDepth + highEnd.Y);
            var connectors = new[]
            {
                LotShape.Rect(new HouseRect(-half, low.X, low.Z - FenceLineClearance, low.Z + FenceLineClearance)),
                LotShape.Rect(new HouseRect(high.X, half, high.Z - FenceLineClearance, high.Z + FenceLineClearance)),
            };
            foreach (var connector in connectors) Reserve(LotReservationKind.FenceConnector, connector);

            // The back yard that slots may use: behind the front line, inside the fence line.
            var yard = new HouseRect(
                -half + FenceLineClearance, half - FenceLineClearance,
                frontLineY, envelope.RearDepth - FenceLineClearance);
            var houseParts = new[] { baseRect, garage, deck, patio }.Select(LotShape.Rect).ToList();
            var describe = $"{kind}, base {baseId}, mirrored {mirrored}";

            // #1116: the dog's walk from the back door, over the yard path's grid, past the house
            // and the fence the world draws (its side runs behind the connectors, the rear run).
            var walk = new LotWalkCheck(yard, new[] { baseRect, garage, deck, patio }, new[]
            {
                (low, new GridPoint(-half, low.Z)),
                (new GridPoint(-half, low.Z), new GridPoint(-half, envelope.RearDepth)),
                (new GridPoint(-half, envelope.RearDepth), new GridPoint(half, envelope.RearDepth)),
                (new GridPoint(half, envelope.RearDepth), new GridPoint(half, high.Z)),
                (new GridPoint(half, high.Z), high),
            }, backDoor);

            // 3. The comfort spot, in the patio corner next to the house, where the dog can reach it,
            // sized to the largest comfort item and clear of the deck-stair landing (#967).
            var bare = walk.With(Enumerable.Empty<YardObstacle>());
            var landing = placement.ToLot(HousePieces.StairLanding(baseId, mirrored));
            var (comfort, comfortCorner) = ComfortSpot(patio, baseRect,
                new[] { baseRect, garage, deck, landing }.Select(LotShape.Rect).Append(backDoorSpot).Concat(connectors).ToArray(),
                bare, describe);
            var comfortApproaches = comfortCorner.Approaches;
            Reserve(LotReservationKind.ComfortSpot, comfort);

            // 4. The pool slot: the shape is decided here, from the seed.
            var shape = (PoolShape)new Random(Mix(seed, PoolShapeSalt)).Next(PoolShapeCount);
            var rearOfHouse = new[] { baseRect, garage, deck, patio }.Max(r => r.MaxY);
            var openSideX = mirrored ? half : -half;
            var blockers = houseParts.Concat(new[] { backDoorSpot, comfort, LotShape.Rect(walkway), LotShape.Rect(driveway) })
                .Concat(connectors).ToList();
            var pool = PlacePool(shape, yard, blockers, baseRect.CenterX, rearOfHouse, openSideX, envelope.RearDepth, slot =>
            {
                var reach = walk.With(NoTrees, new[] { slot.Footprint });
                return reach.CanSwim(slot, backDoor) && reach.CanReachAny(comfortApproaches)
                    && LeavesRoomForToys(yard, blockers, slot, seed, reach, describe);
            }, describe);
            Reserve(LotReservationKind.PoolSlot, LotShape.Rect(pool.Footprint));
            // #926: the dog keeps off the pool model's whole footprint, steps included.
            var poolRect = new[] { pool.Footprint };

            // 5. The toy slots, each one the dog can walk to (toys stand in no one's way).
            blockers.Add(LotShape.Rect(pool.Footprint));
            var withPool = walk.With(NoTrees, poolRect);
            var toys = PlaceToys(yard, blockers, Mix(seed, ToySalt),
                toy => withPool.CanReach(new GridPoint(toy.CenterX, toy.CenterY)), describe);
            foreach (var toy in toys) Reserve(LotReservationKind.ToySlot, toy);

            // 6. #812: the intersection's bench, on the lawn behind the side-street sidewalk.
            HouseRect? benchSlot = null;
            if (bench != LotSideStreet.None)
            {
                benchSlot = BenchSlotFor(envelope, bench);
                Reserve(LotReservationKind.Bench, LotShape.Rect(benchSlot.Value));
            }

            // 7. Trees last, only in space no reservation holds, and never one that would cut the
            // back door off from the pool, a toy slot or the comfort spot.
            var toyCentres = toys.Select(t => new GridPoint(t.CenterX, t.CenterY)).ToList();
            bool KeepsTheWayOpen(IEnumerable<LotShape> backTrees)
            {
                var reach = walk.With(backTrees
                    .Select(t => new YardObstacle(new GridPoint(t.CenterX, t.CenterY), YardLandscaping.TreeFootprintRadius)),
                    poolRect);
                return reach.CanSwim(pool, backDoor) && reach.CanReachAny(comfortApproaches)
                    && toyCentres.All(reach.CanReach);
            }

            var planted = PlantTrees(envelope, yard, frontLineY, reservations, seed, KeepsTheWayOpen, describe);
            return new LotLayout(kind, envelope, placement, baseId, mirrored, seed, frontLineY, backDoor,
                reservations, pool, planted, comfortCorner, benchSlot);
        }

        /// <summary>#926: whether a pool in <paramref name="slot"/> still leaves room for all
        /// <see cref="ToySlotCount"/> toy slots the dog can walk to, placed as they will be.</summary>
        private static bool LeavesRoomForToys(HouseRect yard, List<LotShape> blockers, PoolSlot slot, int seed,
            LotWalkCheck.Reach reach, string describe)
        {
            try
            {
                PlaceToys(yard, blockers.Append(LotShape.Rect(slot.Footprint)).ToList(), Mix(seed, ToySalt),
                    toy => reach.CanReach(new GridPoint(toy.CenterX, toy.CenterY)), describe);
                return true;
            }
            catch (LotLayoutMisfitException)
            {
                return false;
            }
        }

        /// <summary>No round yard objects: the pool's footprint is passed as a rectangle (#926).</summary>
        private static readonly YardObstacle[] NoTrees = new YardObstacle[0];

        private static (LotShape Spot, ComfortCorner Corner) ComfortSpot(HouseRect patio,
            HouseRect baseRect, LotShape[] clearOf, LotWalkCheck.Reach reach, string describe)
        {
            var corners = new List<(LotShape Spot, ComfortCorner Corner)>();
            foreach (var (x, inwardX) in new[] { (patio.MinX, 1f), (patio.MaxX, -1f) })
            foreach (var (y, inwardY) in new[] { (patio.MinY, 1f), (patio.MaxY, -1f) })
            {
                // #967: the largest comfort item, flush in this corner. The dog stands off the
                // patio, straight out from the spot's centre across either edge it touches.
                var probe = new ComfortCorner(x, y, inwardX, inwardY, new GridPoint[0]);
                var rect = probe.Rect(ComfortReserveWidth, ComfortReserveDepth);
                var approaches = new[]
                {
                    new GridPoint(x - inwardX * ComfortApproachGap, (rect.MinY + rect.MaxY) / 2f),
                    new GridPoint(rect.CenterX, y - inwardY * ComfortApproachGap),
                };
                corners.Add((LotShape.Rect(rect), new ComfortCorner(x, y, inwardX, inwardY, approaches)));
            }

            // Next to the house: the corner nearest the base's wall that no other house part, nor
            // the stair landing, covers and the dog can walk up to.
            var chosen = corners
                .Where(c => clearOf.All(r => !c.Spot.Overlaps(r)) && reach.CanReachAny(c.Corner.Approaches))
                .OrderBy(c => Math.Abs(c.Spot.CenterX - baseRect.CenterX) + Math.Abs(c.Spot.CenterY - baseRect.MaxY))
                .Cast<(LotShape, ComfortCorner)?>().FirstOrDefault();
            if (chosen == null)
            {
                throw new LotLayoutMisfitException(
                    $"No patio corner is free for the comfort spot ({describe}). Nothing was shrunk or moved; flag to Derek.");
            }

            return chosen.Value;
        }

        private static PoolSlot PlacePool(PoolShape shape, HouseRect yard, List<LotShape> blockers,
            float houseCentreX, float rearOfHouse, float openSideX, float rearFenceY, Func<PoolSlot, bool> walkable, string describe)
        {
            var model = PoolModels.For(shape);
            var candidates = new List<(PoolSlot Slot, int Rank, float Distance)>();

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
                    // #926: a quarter-turned pool's steps face the house.
                    var slotYaw = turned && houseCentreX < cx ? -yaw : yaw;
                    candidates.Add((new PoolSlot(shape, cx, cy, slotYaw, footprint), rank, distance));
                }
            }

            // The best spot, then the next best, until one the dog can walk to without cutting
            // the back door off from the comfort spot (#1116).
            while (candidates.Count > 0)
            {
                var bestIndex = 0;
                for (var i = 1; i < candidates.Count; i++)
                {
                    var c = candidates[i];
                    var best = candidates[bestIndex];
                    if (c.Rank < best.Rank || (c.Rank == best.Rank && c.Distance < best.Distance - BaseTolerance))
                    {
                        bestIndex = i;
                    }
                }

                var slot = candidates[bestIndex].Slot;
                if (walkable(slot))
                {
                    return slot;
                }

                candidates.RemoveAt(bestIndex);
            }

            throw new LotLayoutMisfitException(
                $"The {shape} pool has no room on this lot ({describe}). Nothing was shrunk or moved; flag to Derek.");
        }

        private static List<LotShape> PlaceToys(HouseRect yard, List<LotShape> blockers, int seed,
            Func<LotShape, bool> walkable, string describe)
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
                if (chosen.Any(c => c.Overlaps(candidate)) || !walkable(candidate)) continue;
                chosen.Add(candidate);
                if (chosen.Count == ToySlotCount) return chosen;
            }

            throw new LotLayoutMisfitException(
                $"Only {chosen.Count} of {ToySlotCount} toy slots fit ({describe}). Nothing was shrunk or moved; flag to Derek.");
        }

        /// <summary>
        /// The yard's trees, placed last (#978) and fitted by their own crowns (#811). Front
        /// then back trees each take the first spot, from a grid shuffled by the seed, where the
        /// trunk keeps clear of every reservation and the crown fits; a tree with no spot falls
        /// back to a narrower model, and when a later tree fits nowhere the yard steps its
        /// earlier trees down, largest crown first (<see cref="TreeCrownFit.TryPlantYard"/>).
        /// If the yard still fails, it is re-rolled with the lot's next seed, up to
        /// <see cref="TreeSeedAttempts"/> seeds; only then is the lot a misfit.
        /// </summary>
        private static (List<LotTree> Trees, int Seed) PlantTrees(LotEnvelope envelope, HouseRect yard, float frontLineY,
            List<LotReservation> reservations, int seed, Func<IEnumerable<LotShape>, bool> keepsTheWayOpen, string describe)
        {
            var trunkRadius = YardLandscaping.TreeFootprintRadius;
            var half = envelope.Width / 2f;

            // #811: a crown never hangs over the house's level-4 parts or the pool slot (built
            // or not), nor another crown, and stays inside the lot: inside the side fences,
            // behind the sidewalk's outer edge and in front of the rear fence.
            var crownKeepOff = reservations.Where(r => HangsNoCrown(r.Kind)).Select(r => r.Shape).ToList();
            bool CrownFits(LotShape crown, IReadOnlyList<CrownedTree> planted) =>
                crown.Bounds.MinX >= -half - BaseTolerance && crown.Bounds.MaxX <= half + BaseTolerance
                && crown.Bounds.MinY >= envelope.FrontDepth - BaseTolerance
                && crown.Bounds.MaxY <= envelope.RearDepth + BaseTolerance
                && !crownKeepOff.Any(k => k.Overlaps(crown))
                && !planted.Any(t => LotShape.Circle(t.Trunk.X, t.Trunk.Z, t.CrownRadius).Overlaps(crown));

            var frontSpots = TrunkSpots(envelope.FrontDepth + trunkRadius, frontLineY - trunkRadius, half, reservations);
            var backSpots = TrunkSpots(frontLineY + trunkRadius, envelope.RearDepth - trunkRadius, half, reservations);

            for (var attempt = 0; attempt < TreeSeedAttempts; attempt++)
            {
                var treeSeed = unchecked(seed + attempt);
                var frontRng = new Random(Mix(treeSeed, FrontTreeSalt));
                var frontCount = frontRng.NextDouble() < YardLandscaping.TwoFrontTreesProbability
                    ? YardLandscaping.FrontSelectMax
                    : YardLandscaping.FrontSelectMin;
                var backRng = new Random(Mix(treeSeed, BackTreeSalt));
                var backCount = YardLandscaping.BackSelectMin + backRng.Next(BackTreeRange);

                var front = Shuffled(frontSpots, frontRng);
                var back = Shuffled(backSpots, backRng);
                var rolls = Enumerable.Range(0, frontCount).Select(_ => RollTree(frontRng))
                    .Concat(Enumerable.Range(0, backCount).Select(_ => RollTree(backRng))).ToList();
                bool IsFront(int index) => index < frontCount;

                // Front trees stand outside the back yard, so only the back ones can get in the dog's way.
                bool Fits(int index, GridPoint spot, float crownRadius, IReadOnlyList<CrownedTree> planted)
                {
                    if (!CrownFits(LotShape.Circle(spot.X, spot.Z, crownRadius), planted)) return false;
                    if (IsFront(index)) return true;
                    return keepsTheWayOpen(planted.Skip(frontCount)
                        .Select(t => LotShape.Circle(t.Trunk.X, t.Trunk.Z, trunkRadius))
                        .Append(LotShape.Circle(spot.X, spot.Z, trunkRadius)));
                }

                if (TreeCrownFit.TryPlantYard(rolls, i => IsFront(i) ? front : back, Fits, out var planted))
                {
                    var trees = planted.Select((t, i) =>
                        new LotTree(t.Trunk.X, t.Trunk.Z, t.Size, t.Species, t.Scale, IsFront(i))).ToList();
                    return (trees, treeSeed);
                }
            }

            throw new LotLayoutMisfitException(
                $"The yard's trees fit on none of {TreeSeedAttempts} seeds, even stepped down to young columnar "
                + $"({describe}). Nothing was shrunk or dropped; flag to Derek.");
        }

        private static TreeRoll RollTree(Random rng)
        {
            var size = (YardTreeKind)rng.Next(TreeKindCount);
            var species = TreeModels.RollSpecies(rng);
            var scale = YardTreePlacement.BaselineScale
                + (float)rng.NextDouble() * (YardLandscaping.MaxTreeScaleVariance - YardTreePlacement.BaselineScale);
            return new TreeRoll(species, size, scale);
        }

        /// <summary>Every trunk spot on the tree grid between <paramref name="minY"/> and
        /// <paramref name="maxY"/> whose trunk keeps clear of every reservation.</summary>
        private static List<GridPoint> TrunkSpots(float minY, float maxY, float half, List<LotReservation> reservations)
        {
            var trunkRadius = YardLandscaping.TreeFootprintRadius;
            var spots = new List<GridPoint>();
            for (var x = -half + trunkRadius; x <= half - trunkRadius + BaseTolerance; x += TreeGridStep)
            for (var y = minY; y <= maxY + BaseTolerance; y += TreeGridStep)
            {
                var trunk = LotShape.Circle(x, y, trunkRadius);
                if (!reservations.Any(r => r.Shape.Overlaps(trunk))) spots.Add(new GridPoint(x, y));
            }

            return spots;
        }

        private static List<GridPoint> Shuffled(List<GridPoint> spots, Random rng)
        {
            var copy = new List<GridPoint>(spots);
            Shuffle(copy, rng);
            return copy;
        }

        /// <summary>What no tree's crown may hang over (#811): the house's level-4 parts and the pool slot.</summary>
        private static bool HangsNoCrown(LotReservationKind kind) =>
            kind == LotReservationKind.HouseBase || kind == LotReservationKind.Garage
            || kind == LotReservationKind.Deck || kind == LotReservationKind.Patio
            || kind == LotReservationKind.PoolSlot;

        private static void Shuffle<T>(IList<T> items, Random rng)
        {
            for (var i = items.Count - 1; i > 0; i--)
            {
                var j = rng.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }

        /// <summary>A sub-seed for one per-lot pick (#813 shares it for the fence style).</summary>
        internal static int Mix(int seed, int salt) => unchecked(seed * SeedMultiplier + salt);
    }
}
