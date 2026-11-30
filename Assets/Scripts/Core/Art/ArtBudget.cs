namespace Doggiehood.Core.Art
{
    /// <summary>
    /// The art budget. CI's EditMode sweep asserts every mesh under
    /// <see cref="ArtRoot"/> (all subfolders, including Houses/Doggiehood and
    /// the world art folders) stays within the per-mesh backstop. The real
    /// per-scene limits (on-screen triangles, draw calls, texture memory) are
    /// set later from phone measurements (#910, #911, #912).
    /// </summary>
    public static class ArtBudget
    {
        /// <summary>Folder the EditMode sweep scans recursively.</summary>
        public const string ArtRoot = "Assets/Art";

        /// <summary>
        /// PROVISIONAL per-mesh backstop (#799), to be revisited once the
        /// per-scene limits are measured on a phone. A model over it is
        /// changed, not exempted.
        /// </summary>
        public const int ProvisionalMaxTrianglesPerMesh = 6000;

        /// <summary>
        /// Shader-name prefixes a material under <see cref="ArtRoot"/> may
        /// use (the EditMode sweep checks it). <c>glTF/PbrMetallicRoughness</c>
        /// is the built-in-pipeline shader glTFast's importer assigns to every
        /// imported .glb/.gltf material (#776); it is listed by exact name
        /// rather than a <c>glTF/</c> wildcard so only what the import
        /// produces is allowed.
        /// </summary>
        public static readonly string[] AllowedShaderPrefixes =
        {
            "Standard",
            "Unlit/",
            "Mobile/",
            "UI/",
            "Sprites/",
            "glTF/PbrMetallicRoughness",
        };

        public static bool IsWithinBudget(int triangleCount)
        {
            return triangleCount <= ProvisionalMaxTrianglesPerMesh;
        }
    }
}
