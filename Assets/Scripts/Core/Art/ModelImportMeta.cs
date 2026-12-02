using System.Security.Cryptography;
using System.Text;

namespace Doggiehood.Core.Art
{
    /// <summary>
    /// Constants for the committed model import settings (#776). Every
    /// glb/gltf under <see cref="ModelRoots"/> carries a hand-authored .meta
    /// whose GUID is the MD5 of its asset path, so it is stable across
    /// machines and re-derivable (art-source/blender/write_unity_meta.py
    /// writes the same value).
    /// </summary>
    public static class ModelImportMeta
    {
        /// <summary>Folders whose models are imported by glTFast with the
        /// committed settings.</summary>
        public static readonly string[] ModelRoots =
        {
            "Assets/Art/Houses/Doggiehood",
            "Assets/Art/World",
            "Assets/Art/Dogs",
            PestRoot,
            "Assets/Art/Vehicles/delivery-truck",
            "Assets/Art/Items",
        };

        /// <summary>The pests' model root (#927). Every model here holds its
        /// mesh and its animation in one file, so it imports both.</summary>
        public const string PestRoot = "Assets/Art/Pests";

        /// <summary>File-name ending of a dog breed's motion clips file (#922),
        /// which imports its animations.</summary>
        public const string AnimatedModelSuffix = "_anim.gltf";

        /// <summary>True for a model whose committed .meta imports its
        /// animation clips (mask Mesh | Animation, Mecanim): a dog's motion
        /// file, or any pest. Every other model imports meshes only.</summary>
        public static bool IsAnimated(string assetPath) =>
            assetPath.EndsWith(AnimatedModelSuffix, System.StringComparison.Ordinal)
            || assetPath.StartsWith(PestRoot + "/", System.StringComparison.Ordinal);

        /// <summary>Pinned com.unity.cloud.gltfast version.</summary>
        public const string GltfastVersion = "6.7.1";

        /// <summary>The built-in module glTFast needs to load PNG/JPEG
        /// textures: its asmdef sets UNITY_IMAGECONVERSION only when this is in
        /// the manifest, and without it every texture is skipped (#809).</summary>
        public const string ImageConversionModule = "com.unity.modules.imageconversion";

        /// <summary>GUID of glTFast's GltfImporter script (its .cs.meta).</summary>
        public const string GltfastImporterGuid = "715df9372183c47e389bb6e19fbc3b52";

        public static string GuidForAssetPath(string assetPath)
        {
            using (var md5 = MD5.Create())
            {
                var hash = md5.ComputeHash(Encoding.UTF8.GetBytes(assetPath));
                var sb = new StringBuilder(hash.Length * 2);
                foreach (var b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
