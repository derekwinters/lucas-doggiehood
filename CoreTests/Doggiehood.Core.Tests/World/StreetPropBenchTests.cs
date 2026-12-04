using System.Linq;
using Doggiehood.Core.World;
using NUnit.Framework;
using static Doggiehood.Core.Tests.World.StreetPropFixtures;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #812: the bench stands on the lawn behind its corner's side-street sidewalk, and the lot
    /// layout reserves its spot (docs/specs/world/world.md#lot-layout). <b>Invariant — a bench and
    /// a newspaper box never share a corner, and a bench's lawn spot is reserved before any tree
    /// is planted.</b>
    /// </summary>
    public class StreetPropBenchTests
    {
        private const double Tolerance = 1e-3;

        [Test]
        public void TheBenchLot_ReservesTheBenchsFootprint_BeforeTrees_AndNoTreeTouchesIt()
        {
            foreach (var config in Configurations().Where(c => IntersectionTypes().Contains(c.Type)))
            {
                var at = Describe(config.Type, config.BaseId, config.Mirrored, config.LastFacing);
                var lots = Lots(config.Type, At, config.BaseId, config.Mirrored, config.LastFacing);
                var bench = StreetPropLayout.ForTile(config.Type, At, lots, _ => null)
                    .Single(p => p.Kind == StreetPropKind.Bench);
                var corner = StreetPropLayout.BenchCorner(config.Type, At).Value;
                foreach (var lot in lots)
                {
                    var layout = lot.Site.Layout;
                    var slots = layout.Reservations.Where(r => r.Kind == LotReservationKind.Bench).ToList();
                    if (lot.Site.Lot.Quadrant != corner)
                    {
                        Assert.That(slots, Is.Empty, $"{at}: only the bench's lot reserves it");
                        Assert.That(lot.Site.BenchFootprint, Is.Null, at);
                        continue;
                    }

                    Assert.That(slots, Has.Count.EqualTo(1), $"{at}: the bench lot reserves the bench");
                    var world = lot.Site.BenchFootprint.Value;
                    var xs = bench.Footprint.Select(p => p.X).ToList();
                    var zs = bench.Footprint.Select(p => p.Z).ToList();
                    Assert.That(world.MinX, Is.EqualTo(xs.Min()).Within(Tolerance), at);
                    Assert.That(world.MaxX, Is.EqualTo(xs.Max()).Within(Tolerance), at);
                    Assert.That(world.MinZ, Is.EqualTo(zs.Min()).Within(Tolerance), at);
                    Assert.That(world.MaxZ, Is.EqualTo(zs.Max()).Within(Tolerance), at);

                    foreach (var tree in layout.Trees)
                    {
                        var canopy = LotShape.Circle(tree.X, tree.Y, YardLandscaping.TreeFootprintRadius);
                        Assert.That(slots[0].Shape.Overlaps(canopy), Is.False, $"{at}: a tree's crown on the bench");
                    }

                    foreach (var paved in layout.Reservations.Where(r =>
                                 r.Kind == LotReservationKind.Driveway || r.Kind == LotReservationKind.Walkway))
                    {
                        Assert.That(slots[0].Shape.Overlaps(paved.Shape), Is.False, $"{at}: the bench on the {paved.Kind}");
                    }
                }
            }
        }

        [Test]
        public void OffTheBenchCorner_NoLotReservesABench()
        {
            foreach (var type in RoadTypes().Except(IntersectionTypes()))
            {
                foreach (var lot in Lots(type, At, HouseBases.FirstBaseId, false))
                {
                    Assert.That(lot.Site.Layout.Reservations.Any(r => r.Kind == LotReservationKind.Bench), Is.False,
                        type.ToString());
                }
            }
        }
    }
}
