using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Doggiehood.Core.Art
{
    /// <summary>One texture a cut-out (glTF <c>alphaMode: MASK</c>) material
    /// samples as base colour, and that material's alpha cut-off (#1134).</summary>
    public readonly struct CutoutTexture : IEquatable<CutoutTexture>
    {
        public string AssetPath { get; }
        public float AlphaCutoff { get; }

        public CutoutTexture(string assetPath, float alphaCutoff)
        {
            AssetPath = assetPath;
            AlphaCutoff = alphaCutoff;
        }

        public bool Equals(CutoutTexture other) =>
            string.Equals(AssetPath, other.AssetPath, StringComparison.Ordinal) && AlphaCutoff.Equals(other.AlphaCutoff);

        public override bool Equals(object obj) => obj is CutoutTexture other && Equals(other);

        public override int GetHashCode() => (AssetPath ?? "").GetHashCode() ^ AlphaCutoff.GetHashCode();

        public override string ToString() =>
            AssetPath + " @ " + AlphaCutoff.ToString(CultureInfo.InvariantCulture);
    }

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

        /// <summary>glTF 2.0's default <c>alphaCutoff</c> for a MASK material
        /// that sets none (#1134).</summary>
        public const float DefaultAlphaCutoff = 0.5f;

        /// <summary>The TextureImporter <c>serializedVersion</c> Unity 6 writes
        /// (Assets/Art/Icon/app-icon-background.png.meta); the committed
        /// cut-out texture .meta files use it (#1134).</summary>
        public const int TextureImporterSerializedVersion = 13;

        private const string MaskAlphaMode = "MASK";

        /// <summary>Every image a cut-out (<c>alphaMode: MASK</c>) material of
        /// this glTF samples as base colour, as an asset path resolved against
        /// the glTF's own folder, with that material's alpha cut-off
        /// (<see cref="DefaultAlphaCutoff"/> when it sets none). Distinct by
        /// path and cut-off (#1134).</summary>
        public static IReadOnlyList<CutoutTexture> CutoutTextures(string gltfAssetPath, string gltfJson)
        {
            var root = (Dictionary<string, object>)new HouseColourSchemes.JsonReader(gltfJson).ReadValue();
            var result = new List<CutoutTexture>();
            var materials = Array(root, "materials");
            var textures = Array(root, "textures");
            var images = Array(root, "images");
            var folder = gltfAssetPath.Substring(0, gltfAssetPath.LastIndexOf('/') + 1);
            foreach (Dictionary<string, object> material in materials)
            {
                if (!(material.TryGetValue("alphaMode", out var mode) && (string)mode == MaskAlphaMode)) continue;
                if (!(material.TryGetValue("pbrMetallicRoughness", out var pbr)
                      && ((Dictionary<string, object>)pbr).TryGetValue("baseColorTexture", out var info))) continue;
                var texture = (Dictionary<string, object>)textures[(int)(double)((Dictionary<string, object>)info)["index"]];
                var image = (Dictionary<string, object>)images[(int)(double)texture["source"]];
                if (!image.TryGetValue("uri", out var uri)) continue;
                var cutoff = material.TryGetValue("alphaCutoff", out var c) ? (float)(double)c : DefaultAlphaCutoff;
                var found = new CutoutTexture(ResolvePath(folder, Uri.UnescapeDataString((string)uri)), cutoff);
                if (!result.Contains(found)) result.Add(found);
            }

            return result;
        }

        /// <summary>The cut-out textures of every given glTF, one per texture,
        /// ordered by path. Throws when two MASK materials cut one texture at
        /// different cut-offs, since its importer holds one reference value.</summary>
        public static IReadOnlyList<CutoutTexture> CutoutTextureSet(IEnumerable<(string assetPath, string json)> gltfs)
        {
            var byPath = new SortedDictionary<string, CutoutTexture>(StringComparer.Ordinal);
            foreach (var (assetPath, json) in gltfs)
            {
                foreach (var texture in CutoutTextures(assetPath, json))
                {
                    if (byPath.TryGetValue(texture.AssetPath, out var seen) && seen.AlphaCutoff != texture.AlphaCutoff)
                        throw new InvalidOperationException(texture.AssetPath + " is cut out at both " +
                            seen.AlphaCutoff.ToString(CultureInfo.InvariantCulture) + " and " +
                            texture.AlphaCutoff.ToString(CultureInfo.InvariantCulture) + " (" + assetPath + ")");
                    byPath[texture.AssetPath] = texture;
                }
            }

            return new List<CutoutTexture>(byPath.Values);
        }

        private static List<object> Array(Dictionary<string, object> root, string key) =>
            root.TryGetValue(key, out var value) ? (List<object>)value : new List<object>();

        private static string ResolvePath(string folder, string relative)
        {
            var parts = new List<string>((folder + relative).Split('/'));
            for (var i = 0; i < parts.Count;)
            {
                if (parts[i] == ".") parts.RemoveAt(i);
                else if (parts[i] == ".." && i > 0) { parts.RemoveRange(i - 1, 2); i--; }
                else i++;
            }

            return string.Join("/", parts);
        }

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
