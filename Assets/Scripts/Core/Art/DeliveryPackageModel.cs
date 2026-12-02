namespace Doggiehood.Core.Art
{
    /// <summary>
    /// #930: where the approved Blender delivery package (#410) lives in the
    /// game and how big it is. Its pivot is on the ground at the centre of its
    /// footprint, so it is placed at ground height, and its tap collider is a
    /// box of exactly this size. Checked against the committed export by a
    /// Core test. See art-source/blender/items/package/README.md.
    /// </summary>
    public static class DeliveryPackageModel
    {
        /// <summary>The package's <c>Resources.Load</c> path.</summary>
        public const string ResourcePath = "package";

        /// <summary>The package's asset path, under the items model root.</summary>
        public const string AssetPath = "Assets/Art/Items/package/Resources/" + ResourcePath + ".glb";

        /// <summary>Width across its local X axis, in metres.</summary>
        public const float SizeX = 0.6f;

        /// <summary>Height, from the ground up, in metres.</summary>
        public const float SizeY = 0.45f;

        /// <summary>Depth along its local Z axis, in metres.</summary>
        public const float SizeZ = 0.5f;
    }
}
