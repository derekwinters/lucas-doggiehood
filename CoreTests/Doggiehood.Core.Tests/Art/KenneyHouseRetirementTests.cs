using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>
    /// #789: the Kenney City Kit house models are retired. Every house draws its
    /// Blender base (#1111), so the per-level Kenney mesh ladder
    /// (<c>HouseLevelModelTable</c>), the Kenney model/tint tables and the
    /// <c>building-type-*</c> meshes themselves are gone, and nothing in the
    /// game's code still names one. A source scan as well as a type check: what
    /// it protects is "no future code loads a Kenney house", which exercising
    /// today's code cannot assert.
    /// </summary>
    public class KenneyHouseRetirementTests
    {
        /// <summary>The Kenney house tables #789 retires.</summary>
        private static readonly string[] RetiredTypeNames =
        {
            "Doggiehood.Core.Art.HouseLevelModelTable",
            "Doggiehood.Core.Art.HouseStyleTable",
            "Doggiehood.Core.World.HouseModelCatalog",
        };

        /// <summary>The Resources load key prefix every Kenney house mesh had.</summary>
        private const string KenneyHouseMeshPrefix = "building-type-";

        /// <summary>Any code that names a Kenney house mesh or the retired ladder.</summary>
        private static readonly Regex KenneyHouseReference =
            new Regex(@"building-type-|HouseLevelModelTable");

        [Test]
        public void TheKenneyHouseTables_AreRemovedFromCore()
        {
            var core = typeof(HouseBases).Assembly;
            foreach (var typeName in RetiredTypeNames)
            {
                Assert.That(core.GetType(typeName), Is.Null, $"{typeName} is retired (#789)");
            }
        }

        [Test]
        public void NoKenneyHouseMesh_IsLeftInTheProject()
        {
            var meshes = Directory
                .EnumerateFiles(AssetsRoot(), KenneyHouseMeshPrefix + "*", SearchOption.AllDirectories)
                .ToList();

            Assert.That(meshes, Is.Empty, "the Kenney house meshes are deleted from Resources (#789)");
        }

        [Test]
        public void NoGameCode_NamesAKenneyHouseMeshOrTheLevelLadder()
        {
            var scripts = Path.Combine(AssetsRoot(), "Scripts");
            var offenders = Directory.EnumerateFiles(scripts, "*.cs", SearchOption.AllDirectories)
                .Where(path => KenneyHouseReference.IsMatch(StripComments(File.ReadAllText(path))))
                .Select(path => Path.GetRelativePath(scripts, path))
                .ToList();

            Assert.That(offenders, Is.Empty,
                "every house draws its Blender base; no game code may load a Kenney house mesh (#789)");
        }

        private static string AssetsRoot()
        {
            var root = Path.Combine(RepoRoot(), "Assets");
            Assert.That(Directory.Exists(root), $"expected the Assets folder at {root}");
            return root;
        }

        private static string RepoRoot([CallerFilePath] string thisFile = null)
            => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", ".."));

        /// <summary>Drops line and block comments so a prose mention (history notes)
        /// cannot fail the scan — only real code counts.</summary>
        private static string StripComments(string code)
        {
            var withoutBlocks = Regex.Replace(code, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
            return Regex.Replace(withoutBlocks, @"//.*?$", string.Empty, RegexOptions.Multiline);
        }
    }
}
