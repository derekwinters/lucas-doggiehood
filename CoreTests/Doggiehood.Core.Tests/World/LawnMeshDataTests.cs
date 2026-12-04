using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Cameras;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #808: the approved lawn (#801, look C) as Core builds it. Each 3 m world cell shows one of
    /// 8 shared-edge atlas variants, picked by a seeded hash of the cell's world coordinates
    /// exactly as the ground set does (dh_ground.cell_variant), and one lawn mesh covers each
    /// 60 m tile of the ground.
    /// </summary>
    public class LawnMeshDataTests
    {
        private const double Tolerance = 1e-9;
        private const double CellSize = LawnNumbers.CellSize;
        private const double TileSize = WorldDimensions.TileSize;

        /// <summary>Cells and the variant dh_ground.cell_variant(ix, iy, 8) gives them
        /// (zlib.crc32("801,ix,iy") % 8), computed with the ground set's own Python.</summary>
        private static readonly (int X, int Z, int Variant)[] PythonVariants =
        {
            (0, 0, 4), (1, 0, 3), (0, 1, 2), (-1, -1, 2), (-10, 9, 5), (19, 19, 1), (7, -3, 3),
        };

        [Test]
        public void TheVariantForACell_IsTheGroundSetsHash()
        {
            foreach (var (x, z, variant) in PythonVariants)
            {
                Assert.That(LawnCells.VariantFor(x, z), Is.EqualTo(variant), $"cell {x},{z}");
            }
        }

        [Test]
        public void TheVariantForACell_IsDeterministic_AndUsesAllEightSlots()
        {
            var seen = new HashSet<int>();
            for (var x = -20; x < 20; x++)
            {
                for (var z = -20; z < 20; z++)
                {
                    var variant = LawnCells.VariantFor(x, z);
                    Assert.That(LawnCells.VariantFor(x, z), Is.EqualTo(variant), "the same cell, the same variant");
                    Assert.That(variant, Is.InRange(0, LawnNumbers.VariantCount - 1));
                    seen.Add(variant);
                }
            }

            Assert.That(seen, Has.Count.EqualTo(LawnNumbers.VariantCount));
        }

        [Test]
        public void ACellIsFoundFromAnyWorldPointInIt()
        {
            Assert.That(LawnCells.CellOf(0.0), Is.EqualTo(0));
            Assert.That(LawnCells.CellOf(CellSize - Tolerance), Is.EqualTo(0));
            Assert.That(LawnCells.CellOf(CellSize), Is.EqualTo(1));
            Assert.That(LawnCells.CellOf(-Tolerance), Is.EqualTo(-1));
            Assert.That(LawnCells.CellOf(-TileSize / 2.0), Is.EqualTo(-(int)(TileSize / 2.0 / CellSize)));
        }

        [Test]
        public void ATilesLawn_IsOneQuadPerCell_CoveringTheTile()
        {
            var tile = new TileCoordinate(1, -2);
            var mesh = LawnMeshData.ForTile(tile);
            var cellsPerSide = (int)(TileSize / CellSize);
            Assert.That(mesh.Triangles.Count / 3, Is.EqualTo(cellsPerSide * cellsPerSide * 2), "800 triangles");
            Assert.That(mesh.Positions.Count, Is.EqualTo(cellsPerSide * cellsPerSide * 4), "1,600 vertices");

            var centre = TileGeometry.CenterOf(tile);
            Assert.That(mesh.Positions.Min(p => p.X), Is.EqualTo(centre.X - TileSize / 2.0).Within(Tolerance));
            Assert.That(mesh.Positions.Max(p => p.X), Is.EqualTo(centre.X + TileSize / 2.0).Within(Tolerance));
            Assert.That(mesh.Positions.Min(p => p.Z), Is.EqualTo(centre.Z - TileSize / 2.0).Within(Tolerance));
            Assert.That(mesh.Positions.Max(p => p.Z), Is.EqualTo(centre.Z + TileSize / 2.0).Within(Tolerance));
            Assert.That(Area(mesh), Is.EqualTo(TileSize * TileSize).Within(Tolerance), "no gap and no overlap");
        }

        [Test]
        public void EveryTriangle_FacesUp()
        {
            var mesh = LawnMeshData.ForTile(new TileCoordinate(0, 0));
            for (var t = 0; t < mesh.Triangles.Count; t += 3)
            {
                Assert.That(Signed(mesh, t), Is.LessThan(0.0), "clockwise seen from above, Unity's front face");
            }
        }

        [Test]
        public void EachCell_MapsOntoItsVariantsSlot()
        {
            var mesh = LawnMeshData.ForTile(new TileCoordinate(-1, 2));
            for (var q = 0; q < mesh.Positions.Count; q += 4)
            {
                var corners = Enumerable.Range(q, 4).ToList();
                var minX = corners.Min(i => mesh.Positions[i].X);
                var minZ = corners.Min(i => mesh.Positions[i].Z);
                var variant = LawnCells.VariantFor(LawnCells.CellOf(minX + Tolerance), LawnCells.CellOf(minZ + Tolerance));
                foreach (var i in corners)
                {
                    var p = mesh.Positions[i];
                    var expected = LawnAtlas.SlotUv(variant, (p.X - minX) / CellSize, (p.Z - minZ) / CellSize);
                    Assert.That(mesh.Uvs[i].U, Is.EqualTo(expected.U).Within(Tolerance));
                    Assert.That(mesh.Uvs[i].V, Is.EqualTo(expected.V).Within(Tolerance));
                }
            }
        }

        [Test]
        public void NeighbouringCells_ShareTheirEdge()
        {
            // The two cells meet on the same world line, and each maps that line onto the same
            // edge of its own slot's cell area: every variant carries the same edge band (#801),
            // so whichever two variants meet, the texture runs on across the edge with no seam.
            var mesh = LawnMeshData.ForTile(new TileCoordinate(0, 0));
            var byCell = Quads(mesh);
            foreach (var pair in byCell)
            {
                var (x, z) = pair.Key;
                if (!byCell.TryGetValue((x + 1, z), out var east))
                {
                    continue;
                }

                var westEdge = pair.Value.Where(i => mesh.Positions[i].X > pair.Value.Min(j => mesh.Positions[j].X) + Tolerance).ToList();
                var eastEdge = east.Where(i => mesh.Positions[i].X < east.Max(j => mesh.Positions[j].X) - Tolerance).ToList();
                Assert.That(westEdge.Select(i => mesh.Positions[i]).OrderBy(p => p.Z),
                    Is.EqualTo(eastEdge.Select(i => mesh.Positions[i]).OrderBy(p => p.Z)), "one shared world edge");

                foreach (var i in westEdge)
                {
                    var local = LawnAtlas.CellUv(mesh.Uvs[i]);
                    Assert.That(local.U, Is.EqualTo(1.0).Within(Tolerance), "the west cell's east edge");
                }

                foreach (var i in eastEdge)
                {
                    var local = LawnAtlas.CellUv(mesh.Uvs[i]);
                    Assert.That(local.U, Is.EqualTo(0.0).Within(Tolerance), "the east cell's west edge");
                }
            }
        }

        [Test]
        public void ACellCutByAnAreaEdge_KeepsItsVariantAndUvsOnBothSides()
        {
            // The lawn is world space: a cell cut where one lawn mesh ends and the next begins
            // shows the same variant at the same atlas UVs on both sides (dh_ground.lawn_tile).
            const double cut = 1.5;
            var left = LawnMeshData.For(new LawnArea(0.0, cut, 0.0, CellSize));
            var right = LawnMeshData.For(new LawnArea(cut, CellSize, 0.0, CellSize));
            var whole = LawnMeshData.For(new LawnArea(0.0, CellSize, 0.0, CellSize));
            foreach (var part in new[] { left, right })
            {
                for (var i = 0; i < part.Positions.Count; i++)
                {
                    var p = part.Positions[i];
                    var expected = LawnAtlas.SlotUv(LawnCells.VariantFor(0, 0), p.X / CellSize, p.Z / CellSize);
                    Assert.That(part.Uvs[i].U, Is.EqualTo(expected.U).Within(Tolerance));
                    Assert.That(part.Uvs[i].V, Is.EqualTo(expected.V).Within(Tolerance));
                }
            }

            Assert.That(Area(left) + Area(right), Is.EqualTo(Area(whole)).Within(Tolerance));
        }

        [Test]
        public void TheGround_HasOneLawnPerTileItTouches_EveryPlacedTileWhole()
        {
            var state = GameState.CreateNew();
            var lawns = LawnGround.For(state.Map);
            var extent = CameraController.GroundExtentForMap(state.Map);

            Assert.That(lawns.Select(l => l.Coordinate).Distinct().Count(), Is.EqualTo(lawns.Count), "one lawn per tile");
            foreach (var tile in state.Map.Tiles.Select(t => t.Key))
            {
                var lawn = lawns.Single(l => l.Coordinate.Equals(tile));
                var centre = TileGeometry.CenterOf(tile);
                Assert.That(lawn.Area.MinX, Is.EqualTo(centre.X - TileSize / 2.0).Within(Tolerance));
                Assert.That(lawn.Area.MaxX, Is.EqualTo(centre.X + TileSize / 2.0).Within(Tolerance));
                Assert.That(lawn.Area.MinZ, Is.EqualTo(centre.Z - TileSize / 2.0).Within(Tolerance));
                Assert.That(lawn.Area.MaxZ, Is.EqualTo(centre.Z + TileSize / 2.0).Within(Tolerance));
            }

            var covered = lawns.Sum(l => (l.Area.MaxX - l.Area.MinX) * (l.Area.MaxZ - l.Area.MinZ));
            Assert.That(covered, Is.EqualTo((double)extent.Width * extent.Depth).Within(Tolerance),
                "the lawns cover exactly the ground: the map's tiles plus the margin");
            Assert.That(lawns.Min(l => l.Area.MinX), Is.EqualTo(extent.MinX).Within(Tolerance));
            Assert.That(lawns.Max(l => l.Area.MaxX), Is.EqualTo(extent.MaxX).Within(Tolerance));
            Assert.That(lawns.Min(l => l.Area.MinZ), Is.EqualTo(extent.MinZ).Within(Tolerance));
            Assert.That(lawns.Max(l => l.Area.MaxZ), Is.EqualTo(extent.MaxZ).Within(Tolerance));
        }

        [Test]
        public void TheGround_GrowsALawnForATileUnlockedLater()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked();
            var lawns = LawnGround.For(state.Map);
            foreach (var tile in state.Map.Tiles.Select(t => t.Key))
            {
                Assert.That(lawns.Count(l => l.Coordinate.Equals(tile)), Is.EqualTo(1), $"tile {tile}");
            }
        }

        private static Dictionary<(int, int), List<int>> Quads(LawnMeshData mesh)
        {
            var quads = new Dictionary<(int, int), List<int>>();
            for (var q = 0; q < mesh.Positions.Count; q += 4)
            {
                var corners = Enumerable.Range(q, 4).ToList();
                var key = (LawnCells.CellOf(corners.Min(i => mesh.Positions[i].X) + Tolerance),
                    LawnCells.CellOf(corners.Min(i => mesh.Positions[i].Z) + Tolerance));
                quads[key] = corners;
            }

            return quads;
        }

        private static double Area(LawnMeshData mesh)
        {
            var area = 0.0;
            for (var t = 0; t < mesh.Triangles.Count; t += 3)
            {
                area += Math.Abs(Signed(mesh, t));
            }

            return area;
        }

        /// <summary>Signed area of triangle t in (X, Z): negative when clockwise seen from above.</summary>
        private static double Signed(LawnMeshData mesh, int t)
        {
            var a = mesh.Positions[mesh.Triangles[t]];
            var b = mesh.Positions[mesh.Triangles[t + 1]];
            var c = mesh.Positions[mesh.Triangles[t + 2]];
            return ((b.X - a.X) * (c.Z - a.Z) - (c.X - a.X) * (b.Z - a.Z)) / 2.0;
        }
    }
}
