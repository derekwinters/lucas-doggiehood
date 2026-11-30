using Doggiehood.Core.World;

namespace Doggiehood.Core.Art
{
    /// <summary>
    /// The axis convention for Blender-made models (#776). Blender's front is
    /// -Y (up +Z); the glTF exporter writes it as glTF +Z (Y-up); glTFast
    /// imports by inverting X, so glTF +Z stays Unity +Z. A Blender house
    /// therefore faces model-local +Z, and Blender (x, y) lands at Unity
    /// ground (-x, -y). The Kenney kit faces -Z and needs
    /// <see cref="HousePlacement.ModelYawOffsetDegrees"/> (180); Blender
    /// models need none.
    /// </summary>
    public static class BlenderModelAxes
    {
        /// <summary>Yaw correction after pointing a Blender house at its
        /// street-front facing: none, the model already faces +Z.</summary>
        public const float YawOffsetDegrees = 0f;

        /// <summary>A Blender ground-plane point (X across, Y front to back)
        /// in imported model-local ground coordinates (X, Z).</summary>
        public static GridPoint BlenderToModelLocal(HouseAttachPoint blender) =>
            new GridPoint(-blender.X, -blender.Y);
    }
}
