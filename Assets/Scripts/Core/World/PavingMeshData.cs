using System;
using System.Collections.Generic;
using System.Linq;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// #810: what Unity needs to draw a set of paving slabs as one mesh: each slab's outline cut
    /// into triangles that face up (clockwise seen from above, Unity's front face), every vertex's
    /// atlas UV on its slab's slot and the slab's grey tone. Vertices are not shared between
    /// slabs, so each keeps its own slot. Positions are on the ground (X, Z); Unity adds the height.
    /// </summary>
    public sealed class PavingMeshData
    {
        private const double CollinearTolerance = 1e-12;

        /// <summary>Outline points closer than this (m) are one vertex: well under any visible
        /// size, and well over a float's step (about 4e-6 m) at a tile's distance from the mesh
        /// centre, where Unity stores the vertices.</summary>
        private const double MinVertexSpacing = 1e-4;

        private PavingMeshData(List<PavingPoint> positions, List<(double U, double V)> uvs, List<double> tones,
            List<int> triangles, List<int> vertexCounts)
        {
            Positions = positions;
            Uvs = uvs;
            Tones = tones;
            Triangles = triangles;
            VertexCounts = vertexCounts;
        }

        public IReadOnlyList<PavingPoint> Positions { get; }
        public IReadOnlyList<(double U, double V)> Uvs { get; }
        public IReadOnlyList<double> Tones { get; }

        /// <summary>Vertex indices, three per triangle, clockwise seen from above.</summary>
        public IReadOnlyList<int> Triangles { get; }

        /// <summary>How many vertices each slab contributed, in slab order.</summary>
        public IReadOnlyList<int> VertexCounts { get; }

        public static PavingMeshData For(IEnumerable<PavingSlab> slabs)
        {
            if (slabs == null) throw new ArgumentNullException(nameof(slabs));
            var positions = new List<PavingPoint>();
            var uvs = new List<(double, double)>();
            var tones = new List<double>();
            var triangles = new List<int>();
            var counts = new List<int>();
            foreach (var slab in slabs)
            {
                var first = positions.Count;
                var ring = Welded(slab.Outline);
                foreach (var p in ring)
                {
                    positions.Add(p);
                    uvs.Add(slab.AtlasUv(p));
                    tones.Add(slab.Tone);
                }

                foreach (var i in Triangulate(ring)) triangles.Add(first + i);
                counts.Add(ring.Count);
            }

            return new PavingMeshData(positions, uvs, tones, triangles, counts);
        }

        /// <summary><paramref name="outline"/> without any point closer than
        /// <see cref="MinVertexSpacing"/> to the one kept before it (the ring closing back to its
        /// first point included): a joint cut that lands next to a band corner adds no shape, and
        /// as floats in Unity the sliver between them would have no area and no normal.</summary>
        private static List<PavingPoint> Welded(IReadOnlyList<PavingPoint> outline)
        {
            var ring = new List<PavingPoint>();
            foreach (var p in outline)
            {
                if (ring.Count == 0 || PavingPoint.Distance(ring[ring.Count - 1], p) > MinVertexSpacing) ring.Add(p);
            }

            while (ring.Count > 1 && PavingPoint.Distance(ring[ring.Count - 1], ring[0]) <= MinVertexSpacing)
            {
                ring.RemoveAt(ring.Count - 1);
            }

            return ring;
        }

        /// <summary>A simple polygon cut into triangles by ear clipping, as indices into
        /// <paramref name="ring"/>, clockwise seen from above.</summary>
        public static List<int> Triangulate(IReadOnlyList<PavingPoint> ring)
        {
            var idx = Enumerable.Range(0, ring.Count).ToList();
            if (PavingGeometry.SignedArea(ring) < 0.0) idx.Reverse();
            var result = new List<int>();
            while (idx.Count > 3)
            {
                var clipped = false;
                for (var k = 0; k < idx.Count; k++)
                {
                    var a = idx[(k + idx.Count - 1) % idx.Count];
                    var b = idx[k];
                    var c = idx[(k + 1) % idx.Count];
                    var turn = PavingPoint.Cross(ring[b] - ring[a], ring[c] - ring[b]);
                    if (Math.Abs(turn) <= CollinearTolerance)
                    {
                        // A straight-through vertex adds no area: drop it.
                        idx.RemoveAt(k);
                        clipped = true;
                        break;
                    }

                    if (turn < 0.0 || idx.Any(o => o != a && o != b && o != c && Inside(ring[o], ring[a], ring[b], ring[c])))
                    {
                        continue;
                    }

                    result.Add(a);
                    result.Add(c);
                    result.Add(b);
                    idx.RemoveAt(k);
                    clipped = true;
                    break;
                }

                if (!clipped) throw new InvalidOperationException("A paving slab's outline is not a simple polygon.");
            }

            if (idx.Count == 3 && Math.Abs(PavingPoint.Cross(ring[idx[1]] - ring[idx[0]], ring[idx[2]] - ring[idx[1]]))
                > CollinearTolerance)
            {
                result.Add(idx[0]);
                result.Add(idx[2]);
                result.Add(idx[1]);
            }

            return result;
        }

        /// <summary>Whether <paramref name="p"/> lies inside or on the counter-clockwise triangle abc.</summary>
        private static bool Inside(PavingPoint p, PavingPoint a, PavingPoint b, PavingPoint c) =>
            PavingPoint.Cross(b - a, p - a) >= -CollinearTolerance
            && PavingPoint.Cross(c - b, p - b) >= -CollinearTolerance
            && PavingPoint.Cross(a - c, p - c) >= -CollinearTolerance;
    }
}
