using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Doggiehood.Core.Cameras;

namespace Doggiehood.Core.World
{
    /// <summary>#808: which of the 8 lawn variants each 3 m world cell shows.</summary>
    public static class LawnCells
    {
        /// <summary>The cell index a world coordinate (X or Z, metres) falls in.</summary>
        public static int CellOf(double world) => (int)Math.Floor(world / LawnNumbers.CellSize);

        /// <summary>The variant of world cell (<paramref name="x"/>, <paramref name="z"/>), exactly as
        /// the ground set picks it (dh_ground.cell_variant): the CRC-32 of "seed,x,z" modulo the
        /// variant count. It depends only on the cell, so a cell cut by a tile border shows the
        /// same variant on both sides.</summary>
        public static int VariantFor(int x, int z)
        {
            var key = string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", LawnNumbers.HashSeed, x, z);
            return (int)(PavingSlabHash.Crc32(Encoding.ASCII.GetBytes(key)) % LawnNumbers.VariantCount);
        }
    }

    /// <summary>#808: where each lawn variant sits in the atlas (dh_ground._slot_uv).</summary>
    public static class LawnAtlas
    {
        private const int SlotSize = LawnNumbers.AtlasCell + 2 * LawnNumbers.AtlasPad;
        private const double Width = LawnNumbers.AtlasColumns * SlotSize;
        private const double Height = LawnNumbers.AtlasRows * SlotSize;

        /// <summary>Atlas UV (V up) of cell-local (u, v), each 0 to 1, on slot <paramref name="slot"/>.</summary>
        public static (double U, double V) SlotUv(int slot, double u, double v)
        {
            var row = slot / LawnNumbers.AtlasColumns;
            var column = slot % LawnNumbers.AtlasColumns;
            var x = (column * SlotSize + LawnNumbers.AtlasPad + u * LawnNumbers.AtlasCell) / Width;
            var y = 1.0 - (row * SlotSize + LawnNumbers.AtlasPad + (1.0 - v) * LawnNumbers.AtlasCell) / Height;
            return (x, y);
        }

        /// <summary>The cell-local (u, v) an atlas UV maps to, in whichever slot it lies: the
        /// inverse of <see cref="SlotUv"/>.</summary>
        public static (double U, double V) CellUv((double U, double V) atlas)
        {
            var px = atlas.U * Width;
            var py = (1.0 - atlas.V) * Height;
            var column = Math.Min(LawnNumbers.AtlasColumns - 1, (int)Math.Floor(px / SlotSize));
            var row = Math.Min(LawnNumbers.AtlasRows - 1, (int)Math.Floor(py / SlotSize));
            var u = (px - column * SlotSize - LawnNumbers.AtlasPad) / LawnNumbers.AtlasCell;
            var v = 1.0 - (py - row * SlotSize - LawnNumbers.AtlasPad) / LawnNumbers.AtlasCell;
            return (u, v);
        }
    }

    /// <summary>#808: an axis-aligned stretch of ground (metres) one lawn mesh covers.</summary>
    public readonly struct LawnArea
    {
        public double MinX { get; }
        public double MaxX { get; }
        public double MinZ { get; }
        public double MaxZ { get; }

        public LawnArea(double minX, double maxX, double minZ, double maxZ)
        {
            MinX = minX;
            MaxX = maxX;
            MinZ = minZ;
            MaxZ = maxZ;
        }
    }

    /// <summary>#808: one tile's lawn: the 60 m grid tile it belongs to and the ground it covers.</summary>
    public readonly struct TileLawn
    {
        public TileCoordinate Coordinate { get; }
        public LawnArea Area { get; }

        public TileLawn(TileCoordinate coordinate, LawnArea area)
        {
            Coordinate = coordinate;
            Area = area;
        }
    }

    /// <summary>
    /// #808: the lawns the ground is made of. The ground covers the map's tiles plus a constant
    /// margin (<see cref="CameraController.GroundExtentForMap"/>, docs/specs/world/world.md#open-space-environment);
    /// it is cut on the 60 m tile grid into one lawn per tile it touches, so every placed tile,
    /// including one unlocked later, has exactly one whole lawn, and the open space and margin
    /// around them are the same lawn.
    /// </summary>
    public static class LawnGround
    {
        private const double Size = WorldDimensions.TileSize;
        private const double Half = Size / 2.0;
        private const double EdgeTolerance = 1e-6;

        public static IReadOnlyList<TileLawn> For(TileMap map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            var extent = CameraController.GroundExtentForMap(map);
            var lawns = new List<TileLawn>();
            var minCol = TileIndex(extent.MinX + EdgeTolerance);
            var maxCol = TileIndex(extent.MaxX - EdgeTolerance);
            var minRow = TileIndex(extent.MinZ + EdgeTolerance);
            var maxRow = TileIndex(extent.MaxZ - EdgeTolerance);
            for (var row = minRow; row <= maxRow; row++)
            {
                for (var col = minCol; col <= maxCol; col++)
                {
                    var coordinate = new TileCoordinate(col, row);
                    var centre = TileGeometry.CenterOf(coordinate);
                    lawns.Add(new TileLawn(coordinate, new LawnArea(
                        Math.Max(centre.X - Half, extent.MinX), Math.Min(centre.X + Half, extent.MaxX),
                        Math.Max(centre.Z - Half, extent.MinZ), Math.Min(centre.Z + Half, extent.MaxZ))));
                }
            }

            return lawns;
        }

        private static int TileIndex(double world) => (int)Math.Floor((world + Half) / Size);
    }

    /// <summary>
    /// #808: what Unity needs to draw one lawn: a quad per 3 m world cell (cut at the area's
    /// edges), two triangles facing up (clockwise seen from above, Unity's front face), each
    /// vertex's UV on its cell's variant slot. Vertices are not shared between cells, so each keeps
    /// its own slot. Positions are on the ground (X, Z); Unity adds the height
    /// (dh_ground.lawn_tile, approach "rec").
    /// </summary>
    public sealed class LawnMeshData
    {
        private const double EdgeTolerance = 1e-9;

        /// <summary>The two triangles of a cell's quad, as corner indices (SW, SE, NE, NW),
        /// clockwise seen from above.</summary>
        private static readonly int[] QuadTriangles = { 0, 2, 1, 0, 3, 2 };

        private LawnMeshData(List<PavingPoint> positions, List<(double U, double V)> uvs, List<int> triangles)
        {
            Positions = positions;
            Uvs = uvs;
            Triangles = triangles;
        }

        public IReadOnlyList<PavingPoint> Positions { get; }
        public IReadOnlyList<(double U, double V)> Uvs { get; }

        /// <summary>Vertex indices, three per triangle, clockwise seen from above.</summary>
        public IReadOnlyList<int> Triangles { get; }

        /// <summary>The whole lawn of tile <paramref name="coordinate"/>.</summary>
        public static LawnMeshData ForTile(TileCoordinate coordinate)
        {
            var centre = TileGeometry.CenterOf(coordinate);
            var half = WorldDimensions.TileSize / 2.0;
            return For(new LawnArea(centre.X - half, centre.X + half, centre.Z - half, centre.Z + half));
        }

        public static LawnMeshData For(LawnArea area)
        {
            var positions = new List<PavingPoint>();
            var uvs = new List<(double, double)>();
            var triangles = new List<int>();
            var size = LawnNumbers.CellSize;
            for (var z = LawnCells.CellOf(area.MinZ + EdgeTolerance); z * size < area.MaxZ - EdgeTolerance; z++)
            {
                for (var x = LawnCells.CellOf(area.MinX + EdgeTolerance); x * size < area.MaxX - EdgeTolerance; x++)
                {
                    var x0 = Math.Max(area.MinX, x * size);
                    var x1 = Math.Min(area.MaxX, (x + 1) * size);
                    var z0 = Math.Max(area.MinZ, z * size);
                    var z1 = Math.Min(area.MaxZ, (z + 1) * size);
                    var variant = LawnCells.VariantFor(x, z);
                    var first = positions.Count;
                    foreach (var p in new[]
                             {
                                 new PavingPoint(x0, z0), new PavingPoint(x1, z0),
                                 new PavingPoint(x1, z1), new PavingPoint(x0, z1),
                             })
                    {
                        positions.Add(p);
                        uvs.Add(LawnAtlas.SlotUv(variant, (p.X - x * size) / size, (p.Z - z * size) / size));
                    }

                    foreach (var corner in QuadTriangles)
                    {
                        triangles.Add(first + corner);
                    }
                }
            }

            return new LawnMeshData(positions, uvs, triangles);
        }
    }
}
