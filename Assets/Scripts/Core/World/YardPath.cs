using System;
using System.Collections.Generic;
using System.Linq;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// #937: everything a dog's back-yard walk has to know about one lot — the
    /// back yard it may walk in, the house and fence line it keeps clear of,
    /// the yard objects standing in it, and the fixed back-door spot it comes
    /// out of the house at.
    /// </summary>
    public readonly struct BackYardRegion
    {
        public LotRect Yard { get; }

        /// <summary>The bounds of <see cref="HouseParts"/>.</summary>
        public LotRect House { get; }

        /// <summary>#1111: every outline the dog keeps clear of as "the house" — for a
        /// real lot the base, garage, deck and patio at level 4.</summary>
        public IReadOnlyList<LotRect> HouseParts { get; }

        public IReadOnlyList<FenceRun> Fence { get; }
        public IReadOnlyList<YardObstacle> Obstacles { get; }

        /// <summary>#926: yard objects kept clear of by their whole rectangle — the pool,
        /// as its drawn model's footprint, steps included.</summary>
        public IReadOnlyList<LotRect> RectObstacles { get; }

        public GridPoint BackDoor { get; }

        public BackYardRegion(
            LotRect yard,
            LotRect house,
            IReadOnlyList<FenceRun> fence,
            IReadOnlyList<YardObstacle> obstacles,
            GridPoint backDoor)
            : this(yard, new[] { house }, fence, obstacles, backDoor)
        {
        }

        public BackYardRegion(
            LotRect yard,
            IReadOnlyList<LotRect> houseParts,
            IReadOnlyList<FenceRun> fence,
            IReadOnlyList<YardObstacle> obstacles,
            GridPoint backDoor)
            : this(yard, houseParts, fence, obstacles, new LotRect[0], backDoor)
        {
        }

        public BackYardRegion(
            LotRect yard,
            IReadOnlyList<LotRect> houseParts,
            IReadOnlyList<FenceRun> fence,
            IReadOnlyList<YardObstacle> obstacles,
            IReadOnlyList<LotRect> rectObstacles,
            GridPoint backDoor)
        {
            if (houseParts == null) throw new ArgumentNullException(nameof(houseParts));
            if (houseParts.Count == 0) throw new ArgumentException("A house has at least one part.", nameof(houseParts));
            Yard = yard;
            HouseParts = houseParts;
            House = BoundsOf(houseParts);
            Fence = fence ?? throw new ArgumentNullException(nameof(fence));
            Obstacles = obstacles ?? throw new ArgumentNullException(nameof(obstacles));
            RectObstacles = rectObstacles ?? throw new ArgumentNullException(nameof(rectObstacles));
            BackDoor = backDoor;
        }

        private static LotRect BoundsOf(IReadOnlyList<LotRect> parts)
        {
            var minX = parts[0].MinX;
            var maxX = parts[0].MaxX;
            var minZ = parts[0].MinZ;
            var maxZ = parts[0].MaxZ;
            foreach (var part in parts)
            {
                minX = Math.Min(minX, part.MinX);
                maxX = Math.Max(maxX, part.MaxX);
                minZ = Math.Min(minZ, part.MinZ);
                maxZ = Math.Max(maxZ, part.MaxZ);
            }

            return new LotRect(minX, maxX, minZ, maxZ);
        }
    }

    /// <summary>#1116: where a dog can walk to from one start in a back yard, over
    /// <see cref="YardPath"/>'s walk grid (<see cref="YardPath.ReachFrom"/>).</summary>
    public sealed class YardReach
    {
        internal YardReach(BackYardRegion region, int columns, int rows, bool[] free, bool[] reached)
        {
            Region = region;
            Columns = columns;
            Rows = rows;
            Free = free;
            Reached = reached;
        }

        internal BackYardRegion Region { get; }
        internal int Columns { get; }
        internal int Rows { get; }
        internal bool[] Free { get; }
        internal bool[] Reached { get; }

        /// <summary>Whether <see cref="YardPath.TryPlan"/> would find a path from the
        /// start to <paramref name="to"/>.</summary>
        public bool CanReach(GridPoint to) => YardPath.CanReach(this, to);
    }

    /// <summary>
    /// #937: a dog's walk inside its own back yard. A house has one fixed
    /// back-door spot, just behind the rear wall of its largest (fully
    /// upgraded) footprint, so it never moves when the house is upgraded. From
    /// there <see cref="TryPlan"/> finds a short path to any reachable point of
    /// the back yard over a coarse grid, keeping the dog's whole body clear of
    /// the house, the fence line and every yard object.
    ///
    /// The grid's free cells are kept clear by the dog's clearance PLUS half a
    /// cell diagonal, so every point on a leg between two neighbouring free
    /// cells — not only the cell centres — keeps the dog's clearance. That is
    /// also why a path can never step over the fence: no leg ever touches it.
    /// A target beyond the fence, in a neighbour's lot, or inside a yard object
    /// is simply unreachable, and the caller sends the dog back out of its
    /// front door (#677: a dog is never left stuck).
    /// </summary>
    public static class YardPath
    {
        /// <summary>How far (metres) a walking dog's centre stays from the
        /// house, the fence and a yard object's edge: half the reference adult
        /// dog's width, the same dog <see cref="PoolPlacement"/> sizes from.</summary>
        public const float DogClearance = PoolPlacement.AdultDogWidth / 2f;

        /// <summary>The yard-path grid's cell size, metres.</summary>
        public const float CellSize = 0.5f;

        /// <summary>Half of √2 — a cell's half diagonal is
        /// <see cref="CellSize"/> times this.</summary>
        private const float HalfSqrtTwo = 0.70710677f;

        /// <summary>The longest distance any point on a grid leg can be from
        /// the nearer of its two cell centres.</summary>
        public const float CellHalfDiagonal = CellSize * HalfSqrtTwo;

        /// <summary>The clearance a free grid cell's centre keeps, so every
        /// point on a leg out of it keeps <see cref="DogClearance"/>.</summary>
        public const float CellClearance = DogClearance + CellHalfDiagonal;

        /// <summary>How far behind the house's rear wall the back-door spot
        /// sits: one free cell's clearance plus one cell, so the grid cell the
        /// spot falls in is always clear of the house.</summary>
        public const float BackDoorSetback = CellClearance + CellSize;

        /// <summary>Where a cell's centre sits across the cell, as a fraction of it.</summary>
        private const float CellCentreFraction = 0.5f;

        private const float StraightStepCost = 1f;
        private const float DiagonalStepCost = HalfSqrtTwo * 2f;

        /// <summary>The back-door spot of a house with footprint
        /// <paramref name="house"/> facing <paramref name="facing"/> (a
        /// cardinal unit direction toward its street): the middle of the rear
        /// wall, stepped <see cref="BackDoorSetback"/> back into the yard.</summary>
        public static GridPoint BackDoorSpot(LotRect house, GridPoint facing)
        {
            var centre = house.Center;
            if (facing.X != 0f)
            {
                var back = house.Width / 2f + BackDoorSetback;
                return new GridPoint(centre.X - Math.Sign(facing.X) * back, centre.Z);
            }

            if (facing.Z != 0f)
            {
                var back = house.Depth / 2f + BackDoorSetback;
                return new GridPoint(centre.X, centre.Z - Math.Sign(facing.Z) * back);
            }

            throw new ArgumentException("A house faces a nonzero cardinal direction.", nameof(facing));
        }

        /// <summary>#1111: a starting lot's back-door spot — its layout's, on the base's
        /// back-door line behind the deck, so it is fixed for the house at every level.</summary>
        public static GridPoint BackDoorSpotFor(HouseLot lot)
        {
            return HouseSite.For(lot).BackDoorSpot;
        }

        /// <summary>#1111: a lot's back-door spot in <paramref name="state"/>, for its
        /// stored base on its real lot.</summary>
        public static GridPoint BackDoorSpotFor(HouseLot lot, GameState state)
        {
            return HouseSite.For(lot, state).BackDoorSpot;
        }

        /// <summary>
        /// The back-yard region of a real lot, from its house site (#1111): the
        /// layout's back yard, the level-4 house parts, its fence line (whether or
        /// not a fence was bought), the layout's back-door spot, and as yard objects
        /// its back trees, its own decorations and its pool when it has one.
        /// </summary>
        public static BackYardRegion RegionFor(HouseLot lot, GameState state)
        {
            if (lot == null)
            {
                throw new ArgumentNullException(nameof(lot));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            var site = HouseSite.For(lot, state);
            // #967: a comfort item stands on the patio, a house part the path already keeps
            // clear of, so it is not a round yard object too: its reserve would spill past the
            // patio's edge and wall off the comfort approach the dog walks to.
            var onPatio = new HashSet<GridPoint>(state.Decorations
                .Where(d => d.HouseId == lot.HouseId
                    && Doggiehood.Core.Decorations.ComfortDecorations.ItemNames.Contains(d.ItemName))
                .Select(d => d.YardPosition));
            var obstacles = PoolPlacement.ObstaclesFor(lot, state, site.BackTrees)
                .Where(o => !onPatio.Contains(o.Position))
                .ToList();
            // #926: the pool as the drawn model's whole footprint rectangle, steps included.
            var rects = PoolPlacement.HasPool(lot.HouseId, state)
                ? new[] { site.PoolPose.Footprint }
                : new LotRect[0];

            return new BackYardRegion(
                site.BackYard,
                site.Level4Parts,
                LotFence.GeometryFor(lot, state),
                obstacles,
                rects,
                site.BackDoorSpot);
        }

        /// <summary>Whether a point is at least <paramref name="clearance"/> from every
        /// one of <paramref name="region"/>'s house parts.</summary>
        private static bool ClearOfHouse(BackYardRegion region, GridPoint point, float clearance)
        {
            foreach (var part in region.HouseParts)
            {
                if (part.DistanceTo(point) < clearance)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Whether a dog can stand at <paramref name="point"/>: inside
        /// the yard and <paramref name="clearance"/> clear of the house, the
        /// fence line and every yard object.</summary>
        public static bool IsClear(BackYardRegion region, GridPoint point, float clearance)
        {
            if (!region.Yard.Contains(point))
            {
                return false;
            }

            if (!ClearOfHouse(region, point, clearance))
            {
                return false;
            }

            foreach (var run in region.Fence)
            {
                if (DistanceToSegment(point, run.A, run.B) < clearance)
                {
                    return false;
                }
            }

            foreach (var obstacle in region.Obstacles)
            {
                if (Distance(point, obstacle.Position) < obstacle.Radius + clearance)
                {
                    return false;
                }
            }

            foreach (var rect in region.RectObstacles)
            {
                if (rect.DistanceTo(point) < clearance)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// A path from <paramref name="from"/> to <paramref name="to"/> inside
        /// <paramref name="region"/>'s yard, every point of it
        /// <see cref="DogClearance"/> clear of the house, fence and yard
        /// objects. Starts exactly on <paramref name="from"/> and ends exactly
        /// on <paramref name="to"/>. False, with a null path, when either end
        /// is not a place a dog can stand or nothing connects them.
        /// </summary>
        public static bool TryPlan(
            BackYardRegion region, GridPoint from, GridPoint to, out IReadOnlyList<GridPoint> path)
        {
            path = null;
            var yard = region.Yard;
            var columns = Columns(yard);
            var rows = Rows(yard);

            if (!IsClear(region, from, DogClearance) || !IsClear(region, to, DogClearance))
            {
                return false;
            }

            var free = FreeCells(region, columns, rows);
            var start = CellOf(yard, from, columns, rows);
            var goal = CellOf(yard, to, columns, rows);
            if (!free[start] || !free[goal])
            {
                return false;
            }

            var cells = Search(free, columns, rows, start, goal);
            if (cells == null)
            {
                return false;
            }

            var result = new List<GridPoint> { from };
            foreach (var cell in Straighten(cells, columns))
            {
                result.Add(CellCentre(yard, cell % columns, cell / columns));
            }

            result.Add(to);
            path = result;
            return true;
        }

        /// <summary>
        /// #1116: every point <see cref="TryPlan"/> could reach from <paramref name="from"/>
        /// in <paramref name="region"/>, worked out once over the same walk grid, so many
        /// targets can be checked without planning a path to each.
        /// </summary>
        public static YardReach ReachFrom(BackYardRegion region, GridPoint from)
        {
            return ReachFrom(region, from, OpenCellsIgnoringObstacles(region));
        }

        /// <summary><see cref="ReachFrom(BackYardRegion, GridPoint)"/> from the region's cells
        /// already worked out without its yard objects (<see cref="OpenCellsIgnoringObstacles"/>),
        /// so a caller trying many yard objects in one yard builds the house and fence part once.</summary>
        internal static YardReach ReachFrom(BackYardRegion region, GridPoint from, bool[] openIgnoringObstacles)
        {
            var yard = region.Yard;
            var columns = Columns(yard);
            var rows = Rows(yard);
            var free = (bool[])openIgnoringObstacles.Clone();
            CloseAroundObstacles(region, free, columns, rows);
            var reached = new bool[free.Length];
            var start = CellOf(yard, from, columns, rows);
            if (IsClear(region, from, DogClearance) && free[start])
            {
                Flood(free, reached, columns, rows, start);
            }

            return new YardReach(region, columns, rows, free, reached);
        }

        /// <summary>Whether <paramref name="reach"/>'s start reaches <paramref name="to"/>:
        /// the same test <see cref="TryPlan"/> passes.</summary>
        internal static bool CanReach(YardReach reach, GridPoint to)
        {
            if (!IsClear(reach.Region, to, DogClearance))
            {
                return false;
            }

            var goal = CellOf(reach.Region.Yard, to, reach.Columns, reach.Rows);
            return reach.Free[goal] && reach.Reached[goal];
        }

        private static int Columns(LotRect yard) => Math.Max(1, (int)Math.Ceiling(yard.Width / CellSize));

        private static int Rows(LotRect yard) => Math.Max(1, (int)Math.Ceiling(yard.Depth / CellSize));

        private static bool[] FreeCells(BackYardRegion region, int columns, int rows)
        {
            var free = OpenCellsIgnoringObstacles(region);
            CloseAroundObstacles(region, free, columns, rows);
            return free;
        }

        /// <summary>The walk grid's open cells counting only the yard, the house and the fence;
        /// <see cref="CloseAroundObstacles"/> then closes the ones a yard object blocks. Together
        /// they are exactly <see cref="IsClear"/> at each cell centre with <see cref="CellClearance"/>.</summary>
        internal static bool[] OpenCellsIgnoringObstacles(BackYardRegion region)
        {
            var columns = Columns(region.Yard);
            var rows = Rows(region.Yard);
            var bare = new BackYardRegion(region.Yard, region.HouseParts, region.Fence, new YardObstacle[0],
                new LotRect[0], region.BackDoor);
            var free = new bool[columns * rows];
            for (var row = 0; row < rows; row++)
            {
                for (var column = 0; column < columns; column++)
                {
                    free[row * columns + column] = IsClear(bare, CellCentre(region.Yard, column, row), CellClearance);
                }
            }

            return free;
        }

        private static void CloseAroundObstacles(BackYardRegion region, bool[] free, int columns, int rows)
        {
            var yard = region.Yard;
            foreach (var obstacle in region.Obstacles)
            {
                var reach = obstacle.Radius + CellClearance;
                var firstColumn = Math.Max(0, (int)Math.Floor((obstacle.Position.X - reach - yard.MinX) / CellSize));
                var lastColumn = Math.Min(columns - 1, (int)Math.Ceiling((obstacle.Position.X + reach - yard.MinX) / CellSize));
                var firstRow = Math.Max(0, (int)Math.Floor((obstacle.Position.Z - reach - yard.MinZ) / CellSize));
                var lastRow = Math.Min(rows - 1, (int)Math.Ceiling((obstacle.Position.Z + reach - yard.MinZ) / CellSize));
                for (var row = firstRow; row <= lastRow; row++)
                {
                    for (var column = firstColumn; column <= lastColumn; column++)
                    {
                        if (Distance(CellCentre(yard, column, row), obstacle.Position) < reach)
                        {
                            free[row * columns + column] = false;
                        }
                    }
                }
            }

            foreach (var rect in region.RectObstacles)
            {
                var firstColumn = Math.Max(0, (int)Math.Floor((rect.MinX - CellClearance - yard.MinX) / CellSize));
                var lastColumn = Math.Min(columns - 1, (int)Math.Ceiling((rect.MaxX + CellClearance - yard.MinX) / CellSize));
                var firstRow = Math.Max(0, (int)Math.Floor((rect.MinZ - CellClearance - yard.MinZ) / CellSize));
                var lastRow = Math.Min(rows - 1, (int)Math.Ceiling((rect.MaxZ + CellClearance - yard.MinZ) / CellSize));
                for (var row = firstRow; row <= lastRow; row++)
                {
                    for (var column = firstColumn; column <= lastColumn; column++)
                    {
                        if (rect.DistanceTo(CellCentre(yard, column, row)) < CellClearance)
                        {
                            free[row * columns + column] = false;
                        }
                    }
                }
            }
        }

        /// <summary>Marks every free cell connected to <paramref name="start"/> by the moves
        /// <see cref="Search"/> may take.</summary>
        private static void Flood(bool[] free, bool[] reached, int columns, int rows, int start)
        {
            var open = new Stack<int>();
            reached[start] = true;
            open.Push(start);
            while (open.Count > 0)
            {
                var cell = open.Pop();
                var column = cell % columns;
                var row = cell / columns;
                for (var dz = -1; dz <= 1; dz++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var next = Neighbour(free, columns, rows, column, row, dx, dz);
                        if (next >= 0 && !reached[next])
                        {
                            reached[next] = true;
                            open.Push(next);
                        }
                    }
                }
            }
        }

        /// <summary>The free cell one step (<paramref name="dx"/>, <paramref name="dz"/>) from
        /// a cell, or −1 when that step is not allowed: off the grid, onto a blocked cell, or a
        /// diagonal squeezing past a blocked cell.</summary>
        private static int Neighbour(bool[] free, int columns, int rows, int column, int row, int dx, int dz)
        {
            if (dx == 0 && dz == 0)
            {
                return -1;
            }

            var nextColumn = column + dx;
            var nextRow = row + dz;
            if (nextColumn < 0 || nextColumn >= columns || nextRow < 0 || nextRow >= rows)
            {
                return -1;
            }

            var next = nextRow * columns + nextColumn;
            if (!free[next])
            {
                return -1;
            }

            var diagonal = dx != 0 && dz != 0;
            if (diagonal && (!free[row * columns + nextColumn] || !free[nextRow * columns + column]))
            {
                return -1;
            }

            return next;
        }

        /// <summary>A* over the free cells, eight-connected. A diagonal step is
        /// only taken when both cells it cuts past are free too, so it never
        /// squeezes between two blocked cells.</summary>
        private static List<int> Search(bool[] free, int columns, int rows, int start, int goal)
        {
            var cost = new float[free.Length];
            var came = new int[free.Length];
            var closed = new bool[free.Length];
            for (var i = 0; i < cost.Length; i++)
            {
                cost[i] = float.PositiveInfinity;
                came[i] = -1;
            }

            cost[start] = 0f;
            var open = new SortedSet<(float Priority, int Cell)> { (Heuristic(start, goal, columns), start) };

            while (open.Count > 0)
            {
                var current = open.Min;
                open.Remove(current);
                var cell = current.Cell;
                if (closed[cell])
                {
                    continue;
                }

                if (cell == goal)
                {
                    return Unwind(came, goal);
                }

                closed[cell] = true;
                var column = cell % columns;
                var row = cell / columns;

                for (var dz = -1; dz <= 1; dz++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var next = Neighbour(free, columns, rows, column, row, dx, dz);
                        if (next < 0 || closed[next])
                        {
                            continue;
                        }

                        var step = dx != 0 && dz != 0 ? DiagonalStepCost : StraightStepCost;
                        var candidate = cost[cell] + step;
                        if (candidate < cost[next])
                        {
                            cost[next] = candidate;
                            came[next] = cell;
                            open.Add((candidate + Heuristic(next, goal, columns), next));
                        }
                    }
                }
            }

            return null;
        }

        private static List<int> Unwind(int[] came, int goal)
        {
            var cells = new List<int>();
            for (var cell = goal; cell != -1; cell = came[cell])
            {
                cells.Add(cell);
            }

            cells.Reverse();
            return cells;
        }

        /// <summary>Drops the cells in the middle of a straight run, keeping
        /// only the turns — the longer leg is the same cells' legs joined, so
        /// it keeps the same clearance.</summary>
        private static IEnumerable<int> Straighten(List<int> cells, int columns)
        {
            for (var i = 0; i < cells.Count; i++)
            {
                if (i > 0 && i < cells.Count - 1
                    && Step(cells[i - 1], cells[i], columns) == Step(cells[i], cells[i + 1], columns))
                {
                    continue;
                }

                yield return cells[i];
            }
        }

        private static (int, int) Step(int from, int to, int columns)
        {
            return (to % columns - from % columns, to / columns - from / columns);
        }

        private static float Heuristic(int cell, int goal, int columns)
        {
            var dx = Math.Abs(cell % columns - goal % columns);
            var dz = Math.Abs(cell / columns - goal / columns);
            return Math.Max(dx, dz) + (DiagonalStepCost - StraightStepCost) * Math.Min(dx, dz);
        }

        private static GridPoint CellCentre(LotRect yard, int column, int row)
        {
            return new GridPoint(
                yard.MinX + (column + CellCentreFraction) * CellSize,
                yard.MinZ + (row + CellCentreFraction) * CellSize);
        }

        private static int CellOf(LotRect yard, GridPoint point, int columns, int rows)
        {
            var column = Math.Min(columns - 1, Math.Max(0, (int)((point.X - yard.MinX) / CellSize)));
            var row = Math.Min(rows - 1, Math.Max(0, (int)((point.Z - yard.MinZ) / CellSize)));
            return row * columns + column;
        }

        private static float Distance(GridPoint a, GridPoint b)
        {
            var dx = a.X - b.X;
            var dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float DistanceToSegment(GridPoint point, GridPoint a, GridPoint b)
        {
            var abx = b.X - a.X;
            var abz = b.Z - a.Z;
            var lengthSquared = abx * abx + abz * abz;
            if (lengthSquared <= 0f)
            {
                return Distance(point, a);
            }

            var t = ((point.X - a.X) * abx + (point.Z - a.Z) * abz) / lengthSquared;
            t = Math.Max(0f, Math.Min(1f, t));
            return Distance(point, new GridPoint(a.X + t * abx, a.Z + t * abz));
        }
    }
}
