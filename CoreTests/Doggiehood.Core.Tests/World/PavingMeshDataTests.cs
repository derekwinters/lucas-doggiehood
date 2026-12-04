using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#810: the mesh data Unity draws a set of paving slabs with: each slab's outline
    /// cut into triangles that face up, every vertex on its slab's atlas slot, carrying its tone.</summary>
    public class PavingMeshDataTests
    {
        private const double AreaTolerance = 1e-6;
        private const double UvTolerance = 1e-9;

        private static IEnumerable<TileType> RoadTypes() =>
            Enum.GetValues(typeof(TileType)).Cast<TileType>().Where(t => TileCatalog.Get(t).RoadEdges.Count > 0);

        private static IEnumerable<IReadOnlyList<PavingSlab>> SlabSets()
        {
            foreach (var type in RoadTypes())
            {
                yield return SidewalkSlabLayout.For(type, new TileCoordinate(1, -2), Array.Empty<PavingPoint>()).Slabs;
            }

            var state = GameState.CreateNew();
            foreach (var house in state.Houses)
            {
                var site = HouseSite.For(state.GetHouseLot(house.Id), state);
                yield return LotPaving.For(site, true).WalkwaySlabs;
                yield return LotPaving.For(site, true).DrivewaySlabs;
            }
        }

        [Test]
        public void TheTriangles_CoverEachSlabExactly()
        {
            foreach (var slabs in SlabSets())
            {
                var mesh = PavingMeshData.For(slabs);
                var area = 0.0;
                for (var t = 0; t < mesh.Triangles.Count; t += 3)
                {
                    area += Math.Abs(Signed(mesh, t));
                }

                Assert.That(area, Is.EqualTo(slabs.Sum(s => s.Area)).Within(AreaTolerance));
            }
        }

        [Test]
        public void EveryVertex_BelongsToATriangle()
        {
            // An unused vertex gets a zero normal in Unity (RecalculateNormals), so
            // it would light as a black speck at a joint: a straight-through outline
            // point the triangulation drops must not be emitted at all.
            foreach (var slabs in SlabSets())
            {
                var mesh = PavingMeshData.For(slabs);
                var used = new HashSet<int>(mesh.Triangles);
                var unused = Enumerable.Range(0, mesh.Positions.Count).Where(i => !used.Contains(i)).ToList();
                Assert.That(unused, Is.Empty, "vertices on no triangle");
            }
        }

        /// <summary>Unity stores vertices as floats, about 4e-6 m apart at 60 m from the mesh
        /// centre, so two vertices closer than this make a triangle with no area there.</summary>
        private const double FloatSafeVertexSpacing = 1e-4;

        [Test]
        public void NoTwoVerticesOfASlab_AreCloserThanAFloatCanTellApart()
        {
            // #810: a cul-de-sac's bulb put a joint's cut 1e-9 m from a band corner; the
            // sliver triangle between them had a zero normal once Unity read it as floats.
            foreach (var slabs in SlabSets())
            {
                var mesh = PavingMeshData.For(slabs);
                var first = 0;
                foreach (var count in mesh.VertexCounts)
                {
                    for (var i = first; i < first + count; i++)
                    {
                        for (var k = i + 1; k < first + count; k++)
                        {
                            Assert.That(PavingPoint.Distance(mesh.Positions[i], mesh.Positions[k]),
                                Is.GreaterThan(FloatSafeVertexSpacing),
                                $"vertices {i} and {k} at ({mesh.Positions[i].X}, {mesh.Positions[i].Z})");
                        }
                    }

                    first += count;
                }
            }
        }

        [Test]
        public void EveryTriangle_FacesUp_ClockwiseSeenFromAbove()
        {
            foreach (var slabs in SlabSets())
            {
                var mesh = PavingMeshData.For(slabs);
                for (var t = 0; t < mesh.Triangles.Count; t += 3)
                {
                    Assert.That(Signed(mesh, t), Is.LessThan(0.0), "a triangle faces down");
                }
            }
        }

        [Test]
        public void EveryVertex_LiesOnItsSlabsAtlasSlot_AndCarriesItsTone()
        {
            foreach (var slabs in SlabSets())
            {
                var mesh = PavingMeshData.For(slabs);
                Assert.That(mesh.Uvs.Count, Is.EqualTo(mesh.Positions.Count));
                Assert.That(mesh.Tones.Count, Is.EqualTo(mesh.Positions.Count));
                var v = 0;
                foreach (var slab in slabs)
                {
                    var (u0, v0) = PavingAtlas.SlotUv(slab.Slot, 0.0, 0.0);
                    var (u1, v1) = PavingAtlas.SlotUv(slab.Slot, 1.0, 1.0);
                    for (var k = 0; k < mesh.VertexCounts[slabs.ToList().IndexOf(slab)]; k++, v++)
                    {
                        Assert.That(mesh.Uvs[v].U, Is.InRange(u0 - UvTolerance, u1 + UvTolerance));
                        Assert.That(mesh.Uvs[v].V, Is.InRange(v0 - UvTolerance, v1 + UvTolerance));
                        Assert.That(mesh.Tones[v], Is.EqualTo(slab.Tone));
                    }
                }

                Assert.That(v, Is.EqualTo(mesh.Positions.Count));
            }
        }

        [Test]
        public void ARunSlab_MapsAcrossItsBandAndAlongItsRun_SoItsJointsLandOnTheSlotBorder()
        {
            var slab = SidewalkSlabLayout.For(TileType.StraightEW, 0.0, 0.0, Array.Empty<PavingPoint>()).Slabs
                .First(s => s.Mode == PavingSlabMode.Run);
            var xs = slab.Outline.Select(p => p.X).ToList();
            var zs = slab.Outline.Select(p => p.Z).ToList();
            var (u, v) = slab.SlabUv(new PavingPoint(xs.Min(), zs.Min()));
            Assert.That(new[] { u, v }, Has.All.EqualTo(0.0).Or.EqualTo(1.0));
            var (cu, cv) = slab.SlabUv(new PavingPoint(slab.CentroidX, slab.CentroidZ));
            Assert.That(cu, Is.EqualTo(0.5).Within(UvTolerance));
            Assert.That(cv, Is.EqualTo(0.5).Within(UvTolerance));
        }

        private static double Signed(PavingMeshData mesh, int t)
        {
            var a = mesh.Positions[mesh.Triangles[t]];
            var b = mesh.Positions[mesh.Triangles[t + 1]];
            var c = mesh.Positions[mesh.Triangles[t + 2]];
            return PavingPoint.Cross(b - a, c - a) / 2.0;
        }
    }
}
