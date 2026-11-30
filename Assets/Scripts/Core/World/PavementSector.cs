using System;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// A quarter-disc of paved ground (#838): every point within
    /// <see cref="Radius"/> of <see cref="Center"/> that lies on the
    /// (<see cref="SignX"/>, <see cref="SignZ"/>)-opposite side of it. A bend's
    /// curved road, verge and sidewalk are exactly this shape about the
    /// corner-arc centre — a region the straight arm corridors
    /// (<see cref="LotRect"/>) cannot describe.
    /// </summary>
    public readonly struct PavementSector
    {
        public PavementSector(GridPoint center, float radius, float signX, float signZ)
        {
            Center = center;
            Radius = radius;
            SignX = signX;
            SignZ = signZ;
        }

        public GridPoint Center { get; }

        public float Radius { get; }

        /// <summary>+1/-1: the sector lies toward -SignX of the centre on X.</summary>
        public float SignX { get; }

        /// <summary>+1/-1: the sector lies toward -SignZ of the centre on Z.</summary>
        public float SignZ { get; }

        /// <summary>Straight-line distance from <paramref name="point"/> to the
        /// sector; 0 when the point is inside it.</summary>
        public float DistanceTo(GridPoint point)
        {
            // Project onto the quadrant (a quarter-plane with its apex at the
            // centre), then radially onto the disc; both keep the apex fixed, so
            // the composition is the exact nearest point of the quarter-disc.
            var vx = point.X - Center.X;
            var vz = point.Z - Center.Z;
            var px = SignX > 0f ? Math.Min(vx, 0f) : Math.Max(vx, 0f);
            var pz = SignZ > 0f ? Math.Min(vz, 0f) : Math.Max(vz, 0f);
            var length = (float)Math.Sqrt(px * px + pz * pz);
            if (length > Radius)
            {
                px *= Radius / length;
                pz *= Radius / length;
            }

            var dx = vx - px;
            var dz = vz - pz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
