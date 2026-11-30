using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// Automated art budget gate (#6, #799): every mesh under the art asset
    /// folders must stay within ArtBudget.ProvisionalMaxTrianglesPerMesh, and every
    /// material must use an allowlisted shader. Runs over
    /// whatever assets exist, so it starts enforcing the moment the first
    /// real art lands.
    /// </summary>
    public class LowPolyBudgetTests
    {
        private static readonly string[] ArtFolders =
        {
            ArtBudget.ArtRoot,
        };

        private static readonly string[] RequiredCoveredFolders =
        {
            "Assets/Art/Houses/Doggiehood",
            "Assets/Art/Houses/CityKitSuburban",
            "Assets/Art/Vehicles",
            "Assets/Art/Roads",
        };

        private static readonly string[] AllowedShaderPrefixes =
        {
            "Standard",
            "Unlit/",
            "Mobile/",
            "UI/",
            "Sprites/",
        };

        private static IEnumerable<string> AssetPathsUnderArtFolders(string filter)
        {
            return ArtFolders
                .Where(AssetDatabase.IsValidFolder)
                .SelectMany(folder => AssetDatabase.FindAssets(filter, new[] { folder }))
                .Select(AssetDatabase.GUIDToAssetPath)
                .Distinct();
        }

        [Test]
        public void EveryMeshInArtFolders_StaysWithinTheTriangleBudget()
        {
            var offenders = new List<string>();

            foreach (var path in AssetPathsUnderArtFolders("t:Mesh t:Model t:GameObject"))
            {
                foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>())
                {
                    var triangles = mesh.triangles.Length / 3;
                    if (!ArtBudget.IsWithinBudget(triangles))
                    {
                        offenders.Add($"{path} ({mesh.name}): {triangles} tris > {ArtBudget.ProvisionalMaxTrianglesPerMesh}");
                    }
                }
            }

            Assert.That(offenders, Is.Empty,
                "Meshes exceed the art budget backstop:\n" + string.Join("\n", offenders));
        }

        [Test]
        public void ATestMeshJustOverTheBackstop_FailsTheSweep()
        {
            var mesh = BuildMeshWithTriangles(ArtBudget.ProvisionalMaxTrianglesPerMesh + 1);
            try
            {
                Assert.That(ArtBudget.IsWithinBudget(mesh.triangles.Length / 3), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void ATestMeshAtTheBackstop_PassesTheSweep()
        {
            var mesh = BuildMeshWithTriangles(ArtBudget.ProvisionalMaxTrianglesPerMesh);
            try
            {
                Assert.That(ArtBudget.IsWithinBudget(mesh.triangles.Length / 3), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void TheSweepRoot_ContainsTheHouseAndWorldArtFolders()
        {
            foreach (var folder in RequiredCoveredFolders)
            {
                Assert.That(folder.StartsWith(ArtBudget.ArtRoot + "/"), Is.True,
                    folder + " is outside the sweep root " + ArtBudget.ArtRoot);
                Assert.That(ArtFolders.Any(root => folder.StartsWith(root + "/")), Is.True);
            }
        }

        private static Mesh BuildMeshWithTriangles(int triangles)
        {
            var vertices = new Vector3[] { Vector3.zero, Vector3.right, Vector3.up };
            var indices = new int[triangles * 3];
            for (var i = 0; i < triangles; i++)
            {
                indices[i * 3] = 0;
                indices[i * 3 + 1] = 1;
                indices[i * 3 + 2] = 2;
            }

            return new Mesh { vertices = vertices, triangles = indices };
        }

        [Test]
        public void EveryMaterialInArtFolders_UsesAnAllowlistedShader()
        {
            var offenders = new List<string>();

            foreach (var path in AssetPathsUnderArtFolders("t:Material"))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null || material.shader == null)
                {
                    continue;
                }

                if (!AllowedShaderPrefixes.Any(prefix => material.shader.name.StartsWith(prefix)))
                {
                    offenders.Add($"{path}: shader '{material.shader.name}' is not in the low-poly allowlist");
                }
            }

            Assert.That(offenders, Is.Empty,
                "Materials use non-allowlisted shaders:\n" + string.Join("\n", offenders));
        }
    }
}
