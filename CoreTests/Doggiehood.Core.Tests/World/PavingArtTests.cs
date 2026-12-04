using System;
using System.IO;
using System.Text.Json;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#810: the P1 concrete material the world draws every paving slab with comes from
    /// a staged paving export, whose textures resolve beside it.</summary>
    public class PavingArtTests
    {
        private const string Resources = "Assets/Art/World/paving/Resources";

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets")))
            {
                dir = dir.Parent;
            }

            Assert.IsNotNull(dir, "Assets/ not found above the test binaries");
            return dir.FullName;
        }

        [Test]
        public void TheMaterialModel_IsAStagedP1PavingExport_WithOneConcreteMaterial()
        {
            var path = Path.Combine(RepoRoot(), Resources, PavingArt.MaterialModelResource + ".gltf");
            Assert.That(File.Exists(path), Is.True, path);
            var gltf = JsonDocument.Parse(File.ReadAllText(path)).RootElement;
            var materials = gltf.GetProperty("materials");
            Assert.That(materials.GetArrayLength(), Is.EqualTo(1));
            Assert.That(materials[0].GetProperty("name").GetString(), Is.EqualTo(PavingArt.MaterialName));
            foreach (var image in gltf.GetProperty("images").EnumerateArray())
            {
                var texture = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path), image.GetProperty("uri").GetString()));
                Assert.That(File.Exists(texture), Is.True, texture);
            }
        }
    }
}
