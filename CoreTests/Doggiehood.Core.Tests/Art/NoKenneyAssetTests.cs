using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>
    /// #1027 (the invariant): the shipped game contains no Kenney asset. Every
    /// model, texture and icon under <c>Assets/</c> is our own work or a credited
    /// third-party file, so nothing from a Kenney pack may come back. Matched two
    /// ways, so a re-import under a new name is still caught: by the pack folders
    /// the Kenney art was staged in, and by Kenney's own licence file, which
    /// every pack ships with.
    /// </summary>
    public class NoKenneyAssetTests
    {
        /// <summary>The folders the Kenney packs were staged in under
        /// <c>Assets/Art/</c>: Cube Pets, City Kit Suburban, City Kit Roads,
        /// Car Kit, and the two Game Icons resource folders.</summary>
        private static readonly string[] KenneyPackFolders =
        {
            "CubePets",
            "CityKitSuburban",
            "CityKitRoads",
            "CarKit",
            "ExpansionIndicator",
            "GestureArrow",
        };

        /// <summary>The author named in a Kenney pack's licence file (and in a
        /// file named after the pack's author).</summary>
        private const string KenneyLicenceMarker = "kenney";

        [Test]
        public void NoFolderUnderAssets_IsAKenneyPackFolder()
        {
            var offenders = Directory
                .EnumerateDirectories(AssetsRoot(), "*", SearchOption.AllDirectories)
                .Where(dir => KenneyPackFolders.Contains(Path.GetFileName(dir), StringComparer.OrdinalIgnoreCase))
                .Select(dir => Path.GetRelativePath(RepoRoot(), dir))
                .ToList();

            Assert.That(offenders, Is.Empty,
                "the shipped game contains no Kenney asset (#1027): delete these Kenney pack folders");
        }

        [Test]
        public void NoFileUnderAssets_IsAKenneyLicenceFile()
        {
            var offenders = Directory
                .EnumerateFiles(AssetsRoot(), "*", SearchOption.AllDirectories)
                .Where(IsLicenceFile)
                .Where(path => File.ReadAllText(path).IndexOf(KenneyLicenceMarker, StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(path => Path.GetRelativePath(RepoRoot(), path))
                .ToList();

            Assert.That(offenders, Is.Empty,
                "the shipped game contains no Kenney asset (#1027): a Kenney licence file means a Kenney pack is back");
        }

        [Test]
        public void NoFileUnderAssets_IsNamedAfterKenney()
        {
            var offenders = Directory
                .EnumerateFiles(AssetsRoot(), "*", SearchOption.AllDirectories)
                .Where(path => Path.GetFileName(path).IndexOf(KenneyLicenceMarker, StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(path => Path.GetRelativePath(RepoRoot(), path))
                .ToList();

            Assert.That(offenders, Is.Empty,
                "the shipped game contains no Kenney asset (#1027)");
        }

        private static bool IsLicenceFile(string path)
        {
            var name = Path.GetFileName(path);
            return name.StartsWith("license", StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);
        }

        private static string AssetsRoot()
        {
            var root = Path.Combine(RepoRoot(), "Assets");
            Assert.That(Directory.Exists(root), $"expected the Assets folder at {root}");
            return root;
        }

        private static string RepoRoot([CallerFilePath] string thisFile = null)
            => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", ".."));
    }
}
