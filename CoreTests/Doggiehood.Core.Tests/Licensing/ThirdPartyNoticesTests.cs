using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Licensing
{
    /// <summary>
    /// #990: the game ships two third-party pieces whose licences require a
    /// notice to go with every copy — the DejaVu Sans UI font (Bitstream Vera
    /// licence, with the Arev glyph licence) and androidx.core (Apache 2.0).
    /// <b>Invariant — a release never ships a third-party file without the
    /// notice its licence requires.</b> This is the source-tree half of the
    /// guard: the full licence texts are committed in StreamingAssets (which
    /// Unity copies untouched into the APK and app bundle) with their
    /// <c>.meta</c> files, and <c>THIRD_PARTY_NOTICES.md</c> lists both pieces,
    /// with the androidx.core version read from the plug-in's
    /// <c>build.gradle</c> so a version bump can't leave a stale entry. The
    /// built-output half is <c>.github/scripts/verify_third_party_notices.py</c>.
    /// A source scan because what it protects is files on disk, not behaviour.
    /// </summary>
    public class ThirdPartyNoticesTests
    {
        private const string StreamingAssetsFolder = "Assets/StreamingAssets";
        private const string NoticesFolder = StreamingAssetsFolder + "/ThirdPartyNotices";
        private const string DejaVuLicence = NoticesFolder + "/DejaVuSans-LICENSE.txt";
        private const string AndroidxLicence = NoticesFolder + "/androidx.core-LICENSE.txt";
        private const string NoticesFile = "THIRD_PARTY_NOTICES.md";
        private const string ShareGradle =
            "Assets/Plugins/Android/doggiehood-share.androidlib/build.gradle";

        /// <summary>The dependency line whose version the notice must match.</summary>
        private static readonly Regex AndroidxDependency =
            new Regex(@"implementation\s+'androidx\.core:core:(?<version>[^']+)'");

        /// <summary>A pinned 32-hex-digit GUID line, as every hand-authored <c>.meta</c> carries.</summary>
        private static readonly Regex MetaGuid = new Regex(@"^guid: [0-9a-f]{32}$", RegexOptions.Multiline);

        /// <summary>Phrases only the full Bitstream Vera + Arev licence carries.</summary>
        private static readonly string[] DejaVuLicencePhrases =
        {
            "Bitstream Vera Fonts Copyright",
            "Copyright (c) 2003 by Bitstream, Inc. All Rights Reserved.",
            "The above copyright and trademark notices and this permission notice shall",
            "Arev Fonts Copyright",
            "Copyright (c) 2006 by Tavmjong Bah. All Rights Reserved.",
            "DejaVu changes are in public domain",
        };

        /// <summary>Phrases only the full Apache License 2.0 text carries.</summary>
        private static readonly string[] ApacheLicencePhrases =
        {
            "Apache License",
            "Version 2.0, January 2004",
            "TERMS AND CONDITIONS FOR USE, REPRODUCTION, AND DISTRIBUTION",
            "4. Redistribution.",
            "END OF TERMS AND CONDITIONS",
        };

        [TestCase(DejaVuLicence)]
        [TestCase(AndroidxLicence)]
        public void EachLicenceText_IsBundledWithAPinnedTextMeta(string repoPath)
        {
            var path = FromRoot(repoPath);
            Assert.That(File.Exists(path), Is.True, $"{repoPath} must ship with the game (#990)");
            Assert.That(File.Exists(path + ".meta"), Is.True, $"{repoPath} needs a committed .meta");

            var meta = File.ReadAllText(path + ".meta");
            Assert.That(MetaGuid.IsMatch(meta), Is.True, $"{repoPath}.meta has no pinned GUID");
            Assert.That(meta, Does.Contain("TextScriptImporter:"), $"{repoPath}.meta is not a text asset");
        }

        [TestCase(StreamingAssetsFolder)]
        [TestCase(NoticesFolder)]
        public void EachNoticesFolder_HasAFolderMeta(string repoPath)
        {
            var meta = FromRoot(repoPath) + ".meta";
            Assert.That(File.Exists(meta), Is.True, $"{repoPath} needs a committed folder .meta");
            var text = File.ReadAllText(meta);
            Assert.That(MetaGuid.IsMatch(text), Is.True);
            Assert.That(text, Does.Contain("folderAsset: yes"));
        }

        [Test]
        public void TheDejaVuNotice_IsTheFullBitstreamVeraAndArevLicence()
        {
            var text = File.ReadAllText(FromRoot(DejaVuLicence));
            foreach (var phrase in DejaVuLicencePhrases)
            {
                Assert.That(text, Does.Contain(phrase), "the DejaVu Sans notice is incomplete");
            }
        }

        [Test]
        public void TheAndroidxNotice_IsTheFullApacheLicence()
        {
            var text = File.ReadAllText(FromRoot(AndroidxLicence));
            foreach (var phrase in ApacheLicencePhrases)
            {
                Assert.That(text, Does.Contain(phrase), "the androidx.core notice is incomplete");
            }
        }

        [Test]
        public void TheNoticesFile_ListsDejaVuSans_PointingAtItsBundledLicence()
        {
            var section = Section(File.ReadAllText(FromRoot(NoticesFile)), "DejaVu Sans");
            Assert.That(section, Is.Not.Null, $"{NoticesFile} has no DejaVu Sans entry");
            Assert.That(section, Does.Contain(DejaVuLicence));
        }

        [Test]
        public void TheNoticesFile_ListsAndroidxCore_AtTheVersionTheBuildShips()
        {
            var dependency = AndroidxDependency.Match(File.ReadAllText(FromRoot(ShareGradle)));
            Assert.That(dependency.Success, Is.True, $"{ShareGradle} no longer declares androidx.core");
            var version = dependency.Groups["version"].Value;

            var section = Section(File.ReadAllText(FromRoot(NoticesFile)), "androidx.core");
            Assert.That(section, Is.Not.Null, $"{NoticesFile} has no androidx.core entry");
            Assert.That(section, Does.Contain($"**Version:** {version}"),
                $"the androidx.core entry must name the version build.gradle ships ({version})");
            Assert.That(section, Does.Contain(AndroidxLicence));
        }

        /// <summary>The <c>## </c> section whose heading names <paramref name="subject"/>, or null.</summary>
        private static string Section(string markdown, string subject)
        {
            var match = Regex.Match(markdown,
                @"^## [^\n]*" + Regex.Escape(subject) + @"[^\n]*\n(?<body>.*?)(?=^## |\z)",
                RegexOptions.Multiline | RegexOptions.Singleline);
            return match.Success ? match.Value : null;
        }

        private static string FromRoot(string repoPath) => Path.Combine(RepoRoot(), repoPath);

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));
    }
}
