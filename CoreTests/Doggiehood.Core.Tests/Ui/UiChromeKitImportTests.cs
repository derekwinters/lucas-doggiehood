using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Doggiehood.Core.Art;
using Doggiehood.Core.Ui;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Ui
{
    /// <summary>#957: serialization guards for the imported chrome kit
    /// (docs/engineering/unity-serialization.md). Every catalog sprite is the
    /// approved 2x export from <c>art-source/ui/</c>, byte for byte, with a
    /// committed .meta that pins its GUID and Sprite ID and sets the checked
    /// import settings: Sprite (single), the README's 9-slice border at 2x,
    /// 200 pixels per unit (so it draws at 1x on the reference canvas), no
    /// mipmaps, clamped. The Unity-side import is checked by the EditMode
    /// <c>ChromeKitImportTests</c>.</summary>
    public class UiChromeKitImportTests
    {
        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        private static string SourcePng(UiKitSprite sprite)
        {
            // UiChrome/<theme>/<piece> -> art-source/ui/kit/<theme>/png/<piece>@2x.png
            // UiChrome/hud/<theme>/<piece> -> art-source/ui/hud/<theme>/png/<piece>@2x.png (#958)
            var parts = sprite.ResourcePath.Split('/');
            var set = parts.Length == 4 ? parts[1] : "kit";
            return Path.Combine(RepoRoot(), "art-source", "ui", set, parts[parts.Length - 2], "png",
                parts[parts.Length - 1] + "@" + UiChromeKit.ExportScale + "x.png");
        }

        private static string Meta(UiKitSprite sprite) =>
            File.ReadAllText(Path.Combine(RepoRoot(), UiChromeKit.AssetPath(sprite) + ".meta"));

        [Test]
        public void EveryCatalogSprite_IsTheApproved2xExport_ByteForByte()
        {
            foreach (var sprite in UiChromeKit.All)
            {
                var imported = Path.Combine(RepoRoot(), UiChromeKit.AssetPath(sprite));
                Assert.That(File.Exists(imported), Is.True, UiChromeKit.AssetPath(sprite) + " is not imported");
                Assert.That(File.ReadAllBytes(imported), Is.EqualTo(File.ReadAllBytes(SourcePng(sprite))),
                    UiChromeKit.AssetPath(sprite) + " differs from its art-source export; re-run art-source/ui/import_chrome_kit.py");
            }
        }

        [Test]
        public void EveryMeta_PinsTheGuidAndTheSpriteId()
        {
            foreach (var sprite in UiChromeKit.All)
            {
                var path = UiChromeKit.AssetPath(sprite);
                var meta = Meta(sprite);
                StringAssert.Contains("guid: " + ModelImportMeta.GuidForAssetPath(path) + "\n", meta, path);
                var name = Path.GetFileNameWithoutExtension(path);
                StringAssert.Contains("  internalIDToNameTable:\n  - first:\n      213: 21300000\n    second: " + name + "\n",
                    meta, path + " must pin its Sprite internal ID");
            }
        }

        [Test]
        public void EveryMeta_ImportsASingleSprite_NoMipmaps_Clamped_At200PixelsPerUnit()
        {
            foreach (var sprite in UiChromeKit.All)
            {
                var path = UiChromeKit.AssetPath(sprite);
                var meta = Meta(sprite);
                StringAssert.Contains("  textureType: 8\n", meta, path + " is a Sprite");
                StringAssert.Contains("  spriteMode: 1\n", meta, path + " is a single sprite");
                StringAssert.Contains("    enableMipMap: 0\n", meta, path + " has no mipmaps");
                StringAssert.Contains("    wrapU: 1\n    wrapV: 1\n", meta, path + " is clamped");
                StringAssert.Contains("  spritePixelsToUnits: " + (100 * UiChromeKit.ExportScale) + "\n", meta, path);
                StringAssert.Contains("  spriteMeshType: 0\n", meta, path + " uses a full-rect mesh for 9-slicing");
                StringAssert.Contains("  alphaIsTransparency: 1\n", meta, path);
            }
        }

        [Test]
        public void EveryMeta_CarriesTheReadmeBorderAt2x_InUnitysLeftBottomRightTopOrder()
        {
            foreach (var sprite in UiChromeKit.All)
            {
                var path = UiChromeKit.AssetPath(sprite);
                var s = UiChromeKit.ExportScale;
                var expected = "  spriteBorder: {x: " + sprite.BorderLeft * s + ", y: " + sprite.BorderBottom * s
                    + ", z: " + sprite.BorderRight * s + ", w: " + sprite.BorderTop * s + "}\n";
                StringAssert.Contains(expected, Meta(sprite), path);
            }
        }

        [Test]
        public void EveryFolderOnTheWay_HasACommittedFolderMeta()
        {
            var root = RepoRoot();
            var folders = UiChromeKit.All
                .Select(s => Path.GetDirectoryName(UiChromeKit.AssetPath(s)).Replace('\\', '/'))
                .Distinct()
                .SelectMany(Ancestors)
                .Distinct();
            foreach (var folder in folders)
            {
                var meta = Path.Combine(root, folder + ".meta");
                Assert.That(File.Exists(meta), Is.True, folder + ".meta is missing");
                Assert.That(File.ReadAllText(meta), Does.Contain("folderAsset: yes"), folder);
            }
        }

        private static System.Collections.Generic.IEnumerable<string> Ancestors(string folder)
        {
            for (var f = folder; f != "Assets/Art/UI" && f.Contains("/"); f = f.Substring(0, f.LastIndexOf('/')))
            {
                yield return f;
            }
        }

        [Test]
        public void OnlyTheCatalogsPngs_AreInTheChromeFolder()
        {
            var dir = Path.Combine(RepoRoot(), UiChromeKit.ResourcesRoot, UiChromeKit.ResourceFolder);
            var onDisk = Directory.EnumerateFiles(dir, "*.png", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(RepoRoot(), f).Replace('\\', '/'))
                .OrderBy(f => f, System.StringComparer.Ordinal);
            var expected = UiChromeKit.All.Select(UiChromeKit.AssetPath).OrderBy(f => f, System.StringComparer.Ordinal);
            Assert.That(onDisk, Is.EqualTo(expected), "no pressed or stray exports are imported");
        }
    }
}
