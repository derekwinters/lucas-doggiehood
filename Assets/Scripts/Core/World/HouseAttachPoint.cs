namespace Doggiehood.Core.World
{
    /// <summary>A base's declared attach point on the ground plane (#777), in
    /// metres from the house pivot: X across the house (piece side +X), Y
    /// front to back (back is +Y), as in art-source/blender/bases_stats.json.</summary>
    public readonly struct HouseAttachPoint
    {
        public float X { get; }
        public float Y { get; }

        public HouseAttachPoint(float x, float y)
        {
            X = x;
            Y = y;
        }
    }
}
