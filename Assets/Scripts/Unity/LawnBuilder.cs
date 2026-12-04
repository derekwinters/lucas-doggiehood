using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Debugging;
using Doggiehood.Core.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #808: draws the ground as the approved lawn (#801, look C with edge set 1). Core decides
    /// everything: which lawns the ground is cut into (<see cref="LawnGround"/>), each lawn's
    /// cells and atlas UVs (<see cref="LawnMeshData"/>) and each lot's stripes
    /// (<see cref="LawnStripes"/>). This only turns them into one mesh per tile under the
    /// ground container, with the lawn shader's material and a per-tile property block.
    /// </summary>
    public static class LawnBuilder
    {
        /// <summary>The lawn shader's properties (DoggiehoodLawn.shader).</summary>
        public const string AtlasProperty = "_MainTex";
        public const string NormalProperty = "_BumpMap";
        public const string MacroProperty = "_MacroTex";
        public const string MacroPeriodProperty = "_MacroPeriod";
        public const string StripeAmplitudeProperty = "_StripeAmplitude";
        public const string StripeSharpnessProperty = "_StripeSharpness";
        public const string StripeEdgeFadeProperty = "_StripeEdgeFade";
        public const string StripeLotCountProperty = "_StripeLotCount";
        public const string StripeRectProperty = "_StripeRect";
        public const string StripeWaveProperty = "_StripeWave";

        private static Material lawnMaterial;

        /// <summary>
        /// The lawn material every lawn plane draws with: the lawn shader with the 8-cell atlas
        /// (colour and normal, as glTFast imported them for the staged ground export) and the
        /// macro tint. Null when any of them can't load, or the #171 fallback is forced, so the
        /// lawn planes are painted the flat grass colour instead.
        /// </summary>
        public static Material LoadMaterial(bool forceFallback)
        {
            if (forceFallback)
            {
                return null;
            }

            if (lawnMaterial != null)
            {
                return lawnMaterial;
            }

            var shader = Resources.Load<Shader>(LawnArt.ShaderResource);
            var model = Resources.Load<GameObject>(LawnArt.MaterialModelResource);
            var macro = Resources.Load<Texture2D>(LawnArt.MacroTextureResource);
            if (shader == null || model == null || macro == null)
            {
                return null;
            }

            var source = model.GetComponentsInChildren<MeshRenderer>()
                .SelectMany(r => r.sharedMaterials)
                .FirstOrDefault(m => m != null && m.name.StartsWith(LawnArt.MaterialName));
            var atlas = source == null ? null : TextureNamed(source, LawnArt.ColorTextureName);
            var normal = source == null ? null : TextureNamed(source, LawnArt.NormalTextureName);
            if (atlas == null || normal == null)
            {
                return null;
            }

            var material = new Material(shader) { name = LawnArt.MaterialName };
            material.SetTexture(AtlasProperty, atlas);
            material.SetTexture(NormalProperty, normal);
            material.SetTexture(MacroProperty, macro);
            material.SetFloat(MacroPeriodProperty, LawnNumbers.MacroPeriod);
            material.SetVector(StripeAmplitudeProperty, new Vector4(
                (float)LawnNumbers.StripeAmplitudeR, (float)LawnNumbers.StripeAmplitudeG,
                (float)LawnNumbers.StripeAmplitudeB, 0f));
            material.SetFloat(StripeSharpnessProperty, (float)LawnNumbers.StripeEdgeSharpness);
            material.SetFloat(StripeEdgeFadeProperty, (float)LawnNumbers.StripeEdgeFade);
            lawnMaterial = material;
            return material;
        }

        private static Texture TextureNamed(Material material, string name)
        {
            return material.GetTexturePropertyNames()
                .Select(material.GetTexture)
                .FirstOrDefault(t => t != null && t.name.StartsWith(name));
        }

        /// <summary>Replaces every lawn under <paramref name="ground"/> with one per tile of
        /// <paramref name="state"/>'s ground (<see cref="LawnGround.For"/>).</summary>
        public static void Rebuild(Transform ground, GameState state, string namePrefix, bool forceFallback,
            bool debugColours)
        {
            foreach (var child in ground.Cast<Transform>().ToList())
            {
                DestroyLawn(child.gameObject);
            }

            var material = LookFor(forceFallback, debugColours);
            foreach (var lawn in LawnGround.For(state.Map))
            {
                var plane = new GameObject(namePrefix + lawn.Coordinate.Col + "," + lawn.Coordinate.Row);
                plane.transform.SetParent(ground, false);
                plane.AddComponent<MeshFilter>().sharedMesh = BuildMesh(lawn.Area, out var centre);
                plane.transform.position = centre;
                var renderer = plane.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                SetStripes(renderer, state.Map.HasTileAt(lawn.Coordinate)
                    ? LawnStripes.ForTile(state, lawn.Coordinate)
                    : new LawnStripeLot[0]);
                renderer.sharedMaterial = material;
            }
        }

        /// <summary>Paints every lawn under <paramref name="ground"/> for the debug toggle (#611).</summary>
        public static void Repaint(Transform ground, bool forceFallback, bool debugColours)
        {
            var material = LookFor(forceFallback, debugColours);
            foreach (var renderer in ground.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.sharedMaterial = material;
            }
        }

        /// <summary>The lawn material; with the debug toggle on (#611) or without the lawn art,
        /// a flat <see cref="DebugElementColors.GroundHex"/> colour.</summary>
        private static Material LookFor(bool forceFallback, bool debugColours)
        {
            var lawn = LoadMaterial(forceFallback);
            if (lawn != null && !debugColours)
            {
                return lawn;
            }

            return new Material(Shader.Find("Standard"))
            {
                color = CoreColors.FromHex(DebugElementColors.GroundHex(debugColours)),
            };
        }

        /// <summary>Hands the shader the tile's lots' stripes (<see cref="LawnStripeLot"/>).</summary>
        private static void SetStripes(Renderer renderer, IReadOnlyList<LawnStripeLot> stripes)
        {
            var rects = new Vector4[LawnStripes.MaxLotsPerTile];
            var waves = new Vector4[LawnStripes.MaxLotsPerTile];
            var count = Mathf.Min(stripes.Count, LawnStripes.MaxLotsPerTile);
            for (var i = 0; i < count; i++)
            {
                var s = stripes[i];
                rects[i] = new Vector4((float)s.CentreX, (float)s.CentreZ, (float)s.HalfX, (float)s.HalfZ);
                waves[i] = new Vector4((float)s.NormalX, (float)s.NormalZ, (float)s.Width, (float)s.Strength);
            }

            var block = new MaterialPropertyBlock();
            block.SetFloat(StripeLotCountProperty, count);
            block.SetVectorArray(StripeRectProperty, rects);
            block.SetVectorArray(StripeWaveProperty, waves);
            renderer.SetPropertyBlock(block);
        }

        /// <summary>The Unity mesh of Core's lawn over <paramref name="area"/>: vertices relative
        /// to the area's centre (<paramref name="centre"/>, at the lawn's height), in Core's order.</summary>
        private static Mesh BuildMesh(LawnArea area, out Vector3 centre)
        {
            var data = LawnMeshData.For(area);
            var centreX = (area.MinX + area.MaxX) / 2.0;
            var centreZ = (area.MinZ + area.MaxZ) / 2.0;
            centre = new Vector3((float)centreX, LawnNumbers.SurfaceHeight, (float)centreZ);

            var count = data.Positions.Count;
            var vertices = new Vector3[count];
            var uvs = new Vector2[count];
            for (var i = 0; i < count; i++)
            {
                vertices[i] = new Vector3((float)(data.Positions[i].X - centreX), 0f, (float)(data.Positions[i].Z - centreZ));
                uvs[i] = new Vector2((float)data.Uvs[i].U, (float)data.Uvs[i].V);
            }

            var mesh = new Mesh { name = "Lawn" };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = data.Triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void DestroyLawn(GameObject lawn)
        {
            var filter = lawn.GetComponent<MeshFilter>();
            var mesh = filter == null ? null : filter.sharedMesh;
            if (Application.isPlaying)
            {
                Object.Destroy(lawn);
                if (mesh != null)
                {
                    Object.Destroy(mesh);
                }
            }
            else
            {
                Object.DestroyImmediate(lawn);
                if (mesh != null)
                {
                    Object.DestroyImmediate(mesh);
                }
            }
        }
    }
}
