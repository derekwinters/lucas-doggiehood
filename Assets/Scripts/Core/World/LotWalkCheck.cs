using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Dogs;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// #1116: whether a dog coming out of its back door can walk to the places a lot layout
    /// reserves for it, checked while the layout is planned, in lot space, over
    /// <see cref="YardPath"/>'s own walk grid. The back yard is the one
    /// <see cref="YardPath.RegionFor"/> builds in the world: the house parts, the fence (side
    /// runs, rear run and the two connectors), the back trees and the pool.
    ///
    /// The world grid is anchored at the back yard's world min corner, which can be any of the
    /// lot's four corners depending on which way the lot faces, so every check holds for the
    /// grid anchored at each of the four corners.
    /// </summary>
    internal sealed class LotWalkCheck
    {
        private static readonly (float X, float Y)[] GridAnchors = { (1f, 1f), (-1f, 1f), (1f, -1f), (-1f, -1f) };

        /// <summary>Every breed; those that fit a pool swim in it (<see cref="PoolSwim.Fits"/>).</summary>
        private static readonly Breed[] Breeds = (Breed[])Enum.GetValues(typeof(Breed));

        private readonly HouseRect yard;
        private readonly IReadOnlyList<HouseRect> houseParts;
        private readonly IReadOnlyList<(GridPoint A, GridPoint B)> fence;
        private readonly GridPoint backDoor;

        /// <summary>Per grid anchoring, the cells the yard, house and fence leave open.</summary>
        private readonly bool[][] openIgnoringObstacles;

        public LotWalkCheck(HouseRect yard, IReadOnlyList<HouseRect> houseParts,
            IReadOnlyList<(GridPoint A, GridPoint B)> fence, GridPoint backDoor)
        {
            this.yard = yard;
            this.houseParts = houseParts;
            this.fence = fence;
            this.backDoor = backDoor;
            var none = new List<YardObstacle>();
            openIgnoringObstacles = GridAnchors
                .Select(a => YardPath.OpenCellsIgnoringObstacles(Region(a, none, new List<HouseRect>())))
                .ToArray();
        }

        /// <summary>Everywhere the dog can walk from the back door with
        /// <paramref name="obstacles"/> (lot space) standing in the yard.</summary>
        public Reach With(IEnumerable<YardObstacle> obstacles) => With(obstacles, Enumerable.Empty<HouseRect>());

        /// <summary>#926: everywhere the dog can walk from the back door with
        /// <paramref name="obstacles"/> and the rectangular yard objects <paramref name="rects"/>
        /// (lot space; the pool's footprint) standing in the yard.</summary>
        public Reach With(IEnumerable<YardObstacle> obstacles, IEnumerable<HouseRect> rects)
        {
            var list = obstacles.ToList();
            var rectList = rects.ToList();
            var reaches = new ((float X, float Y), YardReach)[GridAnchors.Length];
            for (var i = 0; i < GridAnchors.Length; i++)
            {
                var a = GridAnchors[i];
                reaches[i] = (a, YardPath.ReachFrom(Region(a, list, rectList), Flip(backDoor, a), openIgnoringObstacles[i]));
            }

            return new Reach(reaches);
        }

        private BackYardRegion Region((float X, float Y) a, List<YardObstacle> obstacles, List<HouseRect> rects)
        {
            return new BackYardRegion(
                Flip(yard, a),
                houseParts.Select(p => Flip(p, a)).ToList(),
                fence.Select(f => new FenceRun(Flip(f.A, a), Flip(f.B, a))).ToList(),
                obstacles.Select(o => new YardObstacle(Flip(o.Position, a), o.Radius)).ToList(),
                rects.Select(r => Flip(r, a)).ToList(),
                Flip(backDoor, a));
        }

        private static GridPoint Flip(GridPoint p, (float X, float Y) a) => new GridPoint(a.X * p.X, a.Y * p.Z);

        private static LotRect Flip(HouseRect r, (float X, float Y) a) => new LotRect(
            Math.Min(a.X * r.MinX, a.X * r.MaxX), Math.Max(a.X * r.MinX, a.X * r.MaxX),
            Math.Min(a.Y * r.MinY, a.Y * r.MaxY), Math.Max(a.Y * r.MinY, a.Y * r.MaxY));

        /// <summary>The walkable yard from the back door, under every grid anchoring.</summary>
        public sealed class Reach
        {
            private readonly ((float X, float Y) Anchor, YardReach Reach)[] reaches;

            internal Reach(((float X, float Y), YardReach)[] reaches)
            {
                this.reaches = reaches;
            }

            /// <summary>Whether <paramref name="test"/> holds under every grid anchoring, given
            /// a "can the dog walk to this lot-space point" check for that anchoring.</summary>
            private bool Everywhere(Func<Func<GridPoint, bool>, bool> test) =>
                reaches.All(r => test(p => r.Reach.CanReach(Flip(p, r.Anchor))));

            public bool CanReach(GridPoint point) => Everywhere(can => can(point));

            public bool CanReachAny(IReadOnlyList<GridPoint> points) => Everywhere(can => points.Any(can));

            /// <summary>Whether every adult that fits the pool model in
            /// <paramref name="slot"/> can walk to one of the rim spots round its real
            /// water (#926) that <see cref="PoolVisit"/> tries, nearest the back door first.</summary>
            public bool CanSwim(PoolSlot slot, GridPoint backDoor)
            {
                var water = PoolWater.For(slot.Shape, slot.Pivot, slot.StepsDirection);
                var swimmers = Breeds.Where(b => PoolSwim.Fits(water, b)).ToList();
                return Everywhere(can => swimmers.All(breed =>
                    PoolSwim.RimSpots(water, breed, backDoor).Any(can)));
            }
        }
    }
}
