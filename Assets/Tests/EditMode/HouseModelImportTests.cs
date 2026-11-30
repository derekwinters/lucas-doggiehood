using System.Collections.Generic;
using System.IO;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// Load checks for the Blender house parts (#776). Data-driven from the
    /// Core part catalog (<see cref="HouseBases"/>): every part loads by name
    /// through glTFast, carries the attach points the catalog declares, sits
    /// within its declared footprint and faces +Z (the street side, see
    /// <see cref="BlenderModelAxes"/>). A new part is covered by adding a
    /// catalog entry. Needs the Unity Editor, so CI runs it.
    /// </summary>
    public class HouseModelImportTests
    {
        private const string SideAttachName = "ATTACH_ADDITION";
        private const string BackAttachName = "ATTACH_DECK";
        private const float AttachToleranceMetres = 0.05f;
        private const float FootprintToleranceMetres = 0.25f;
        private const float OverhangAllowanceMetres = 2.5f;
        private const string WorldArtFolder = "Assets/Art/World";

        private static IEnumerable<string> PartNames(HouseBasePart p)
        {
            yield return p.FramingModelName;
            yield return p.FinishedModelName;
        }

        /// <summary>Everything wrong with one catalog part's imported models,
        /// empty when the part is sound.</summary>
        internal static List<string> Problems(HouseBasePart part)
        {
            var problems = new List<string>();
            foreach (var name in PartNames(part))
            {
                var prefab = Resources.Load<GameObject>(name);
                if (prefab == null)
                {
                    problems.Add(name + ": does not load by name");
                    continue;
                }

                var go = Object.Instantiate(prefab);
                try
                {
                    CheckAttach(go, name, SideAttachName, part.Side, problems);
                    CheckAttach(go, name, BackAttachName, part.Back, problems);
                    CheckBounds(go, name, part, problems);
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }

            return problems;
        }

        private static void CheckAttach(GameObject go, string name, string attach,
            HouseAttachPoint declared, List<string> problems)
        {
            var node = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == attach);
            if (node == null)
            {
                problems.Add(name + ": missing " + attach);
                return;
            }

            var expected = BlenderModelAxes.BlenderToModelLocal(declared);
            var p = go.transform.InverseTransformPoint(node.position);
            if (Mathf.Abs(p.x - expected.X) > AttachToleranceMetres || Mathf.Abs(p.z - expected.Z) > AttachToleranceMetres)
                problems.Add(name + ": " + attach + " at (" + p.x + ", " + p.z + "), catalog says (" + expected.X + ", " + expected.Z + ")");
        }

        private static void CheckBounds(GameObject go, string name, HouseBasePart part, List<string> problems)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                problems.Add(name + ": has no renderer");
                return;
            }

            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            var halfW = part.FootprintWidth / 2f;
            var halfD = part.FootprintDepth / 2f;
            var frontZ = -part.FrontLineY;

            if (b.min.x > -halfW + FootprintToleranceMetres || b.max.x < halfW - FootprintToleranceMetres)
                problems.Add(name + ": does not cover its declared width " + part.FootprintWidth);
            if (b.min.x < -halfW - OverhangAllowanceMetres || b.max.x > halfW + OverhangAllowanceMetres)
                problems.Add(name + ": extends beyond its declared width " + part.FootprintWidth);
            if (b.max.z < frontZ - FootprintToleranceMetres)
                problems.Add(name + ": front (+Z) stops at " + b.max.z + ", short of the catalog front line " + frontZ);
            if (b.max.z > frontZ + OverhangAllowanceMetres)
                problems.Add(name + ": front (+Z) overshoots the catalog front line " + frontZ);
            if (b.min.z < -halfD - OverhangAllowanceMetres)
                problems.Add(name + ": back (-Z) extends beyond the declared depth " + part.FootprintDepth);
            // The back attach point sits on the -Z side, so a model that does
            // not reach it there is mirrored front-to-back (faces away from
            // the street). Depth is not symmetric about the pivot for every
            // base (base 6's tall wing runs deeper than its wall rectangle).
            if (b.min.z > -part.Back.Y + FootprintToleranceMetres)
                problems.Add(name + ": back (-Z) stops at " + b.min.z + ", short of the back attach point at " + (-part.Back.Y) + " (faces away from the street)");
        }

        [Test]
        public void CatalogIsNotEmpty()
        {
            Assert.That(HouseBases.All.Count, Is.GreaterThan(0));
        }

        [Test]
        public void EveryCatalogPartLoadsWithItsAttachPointsFootprintAndFront()
        {
            foreach (var part in HouseBases.All)
                Assert.IsEmpty(Problems(part), "base " + part.Id);
        }

        [Test]
        public void ABrokenCatalogEntryIsCaught()
        {
            // Deliberately broken: a model name that does not exist, and a
            // footprint far smaller than the real house.
            var good = HouseBases.Get(1);
            var missing = new HouseBasePart(99, "no-such-model", good.FinishedModelName,
                good.FootprintWidth, good.FootprintDepth, good.FrontLineY, good.Side, good.Back);
            Assert.That(Problems(missing), Has.Some.Contains("does not load by name"));

            var wrongAttach = new HouseBasePart(98, good.FramingModelName, good.FinishedModelName,
                good.FootprintWidth, good.FootprintDepth, good.FrontLineY,
                new HouseAttachPoint(good.Side.X + 5f, good.Side.Y), good.Back);
            Assert.That(Problems(wrongAttach), Has.Some.Contains(SideAttachName));

            var tiny = new HouseBasePart(97, good.FramingModelName, good.FinishedModelName,
                1f, 1f, -0.5f, good.Side, good.Back);
            Assert.That(Problems(tiny), Is.Not.Empty);
        }

        [Test]
        public void EveryModelUnderTheModelRootsUsesTheGltfastImporter()
        {
            foreach (var path in ModelPaths())
            {
                var importer = AssetImporter.GetAtPath(path);
                Assert.IsNotNull(importer, path);
                Assert.AreEqual("GltfImporter", importer.GetType().Name, path);
            }
        }

        [Test]
        public void WorldGltfFilesResolveTheirExternalTextures()
        {
            var gltfs = ModelPaths().Where(p => p.StartsWith(WorldArtFolder) && p.EndsWith(".gltf")
                && File.ReadAllText(p).Contains("\"images\"")).ToList();
            if (gltfs.Count == 0)
                Assert.Ignore("No textured .gltf under " + WorldArtFolder + " yet (#808-#813).");

            foreach (var path in gltfs)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(go, path);
                var textured = go.GetComponentsInChildren<Renderer>()
                    .SelectMany(r => r.sharedMaterials)
                    .Any(m => m != null && m.mainTexture != null);
                Assert.IsTrue(textured, path + ": external textures did not resolve");
            }
        }

        private static IEnumerable<string> ModelPaths()
        {
            return AssetDatabase.FindAssets("", ModelImportMeta.ModelRoots.Where(Directory.Exists).ToArray())
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".glb") || p.EndsWith(".gltf"));
        }
    }
}
