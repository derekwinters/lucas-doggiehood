using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Doggiehood.Core.World
{
    /// <summary>How a slab maps onto its atlas slot (#810): a run slab maps u across its band and
    /// v along its run between its two joints, so the joint drawn on the slot border lands on its
    /// real edges, also on a curve; a box slab maps its bounding box.</summary>
    public enum PavingSlabMode
    {
        Run,
        Box,
    }

    /// <summary>
    /// One concrete slab of the approved P1 paving (#810): its outline in the world, how it maps
    /// onto the slab atlas, and the atlas slot and grey tone its world centre hashes to.
    /// </summary>
    public sealed class PavingSlab
    {
        private readonly PavingLine line;
        private readonly double width;
        private readonly double minX, maxX, minZ, maxZ;

        internal PavingSlab(IReadOnlyList<PavingPoint> outline, PavingSlabMode mode, int runIndex, PavingLine line,
            double s0, double s1, double width, PavingPoint centroid)
        {
            Outline = outline;
            Mode = mode;
            RunIndex = runIndex;
            this.line = line;
            S0 = s0;
            S1 = s1;
            this.width = width;
            CentroidX = centroid.X;
            CentroidZ = centroid.Z;
            Area = Math.Abs(PavingGeometry.SignedArea(outline));
            var (slot, tone) = PavingSlabHash.For(centroid.X, centroid.Z);
            Slot = slot;
            Tone = tone;
            minX = minZ = double.MaxValue;
            maxX = maxZ = double.MinValue;
            foreach (var p in outline)
            {
                minX = Math.Min(minX, p.X);
                maxX = Math.Max(maxX, p.X);
                minZ = Math.Min(minZ, p.Z);
                maxZ = Math.Max(maxZ, p.Z);
            }
        }

        /// <summary>The slab's outline in the world (a simple polygon).</summary>
        public IReadOnlyList<PavingPoint> Outline { get; }

        public PavingSlabMode Mode { get; }

        /// <summary>Which run of its layout a run slab lies on; -1 for a box slab.</summary>
        public int RunIndex { get; }

        /// <summary>A run slab's two joints, as distances along its run.</summary>
        public double S0 { get; }
        public double S1 { get; }

        public double CentroidX { get; }
        public double CentroidZ { get; }
        public double Area { get; }

        /// <summary>The atlas slot (0 to <see cref="PavingNumbers.VariantCount"/> - 1) the slab shows.</summary>
        public int Slot { get; }

        /// <summary>The slab's grey tone, <see cref="PavingNumbers.ToneMin"/> to <see cref="PavingNumbers.ToneMax"/>.</summary>
        public double Tone { get; }

        /// <summary>Slab-local (u, v), each 0 to 1, of a world point on the slab (dh_paving_geom.Slab.uv).</summary>
        public (double U, double V) SlabUv(PavingPoint p)
        {
            double u, v;
            if (Mode == PavingSlabMode.Run)
            {
                var s = line.Project(p);
                var (q, t) = line.Frame(s);
                var lateral = t.X * (p.Z - q.Z) - t.Z * (p.X - q.X);
                u = (lateral + width / 2.0) / width;
                v = (s - S0) / (S1 - S0);
            }
            else
            {
                u = (p.X - minX) / (maxX - minX);
                v = (p.Z - minZ) / (maxZ - minZ);
            }

            return (Math.Min(1.0, Math.Max(0.0, u)), Math.Min(1.0, Math.Max(0.0, v)));
        }

        /// <summary>The atlas UV (V up) of a world point on the slab, inside its slot.</summary>
        public (double U, double V) AtlasUv(PavingPoint p)
        {
            var (u, v) = SlabUv(p);
            return PavingAtlas.SlotUv(Slot, u, v);
        }
    }

    /// <summary>#810: where each slab variant sits in the concrete atlas (dh_paving_tex.slot_uv).</summary>
    public static class PavingAtlas
    {
        private const int SlotSize = PavingNumbers.AtlasCell + 2 * PavingNumbers.AtlasPad;
        private const double Width = PavingNumbers.AtlasColumns * SlotSize;
        private const double Height = PavingNumbers.AtlasRows * SlotSize;

        /// <summary>Atlas UV (V up) of slab-local (u, v) on slot <paramref name="slot"/>.</summary>
        public static (double U, double V) SlotUv(int slot, double u, double v)
        {
            var row = slot / PavingNumbers.AtlasColumns;
            var column = slot % PavingNumbers.AtlasColumns;
            var x = (column * SlotSize + PavingNumbers.AtlasPad + u * PavingNumbers.AtlasCell) / Width;
            var y = 1.0 - (row * SlotSize + PavingNumbers.AtlasPad + (1.0 - v) * PavingNumbers.AtlasCell) / Height;
            return (x, y);
        }
    }

    /// <summary>
    /// #810: a slab's atlas slot and grey tone from its world centre, exactly as the paving set
    /// hashes it (dh_paving_geom.slab_hash): the CRC-32 of "seed,x,z" with x and z in whole
    /// centimetres, so neighbouring slabs differ, nothing repeats, and Core matches the art.
    /// </summary>
    public static class PavingSlabHash
    {
        private const uint Polynomial = 0xEDB88320u;
        private const int ToneShift = 8;
        private const uint ToneMask = 0xFFu;
        private const double ToneSteps = 255.0;
        private const int ByteValues = 256;
        private const int BitsPerByte = 8;

        private static readonly uint[] Table = BuildTable();

        public static (int Slot, double Tone) For(double worldX, double worldZ)
        {
            var x = (long)Math.Round(worldX * PavingNumbers.HashStepsPerMetre, MidpointRounding.ToEven);
            var z = (long)Math.Round(worldZ * PavingNumbers.HashStepsPerMetre, MidpointRounding.ToEven);
            var key = string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", PavingNumbers.HashSeed, x, z);
            var h = Crc32(Encoding.ASCII.GetBytes(key));
            var slot = (int)(h % PavingNumbers.VariantCount);
            var tone = PavingNumbers.ToneMin
                + (PavingNumbers.ToneMax - PavingNumbers.ToneMin) * ((h >> ToneShift) & ToneMask) / ToneSteps;
            return (slot, tone);
        }

        /// <summary>The standard CRC-32 (zlib's) of <paramref name="bytes"/>.</summary>
        public static uint Crc32(byte[] bytes)
        {
            var crc = uint.MaxValue;
            foreach (var b in bytes)
            {
                crc = Table[(crc ^ b) & ToneMask] ^ (crc >> BitsPerByte);
            }

            return crc ^ uint.MaxValue;
        }

        private static uint[] BuildTable()
        {
            var table = new uint[ByteValues];
            for (uint n = 0; n < ByteValues; n++)
            {
                var c = n;
                for (var k = 0; k < BitsPerByte; k++)
                {
                    c = (c & 1u) != 0 ? Polynomial ^ (c >> 1) : c >> 1;
                }

                table[n] = c;
            }

            return table;
        }
    }
}
