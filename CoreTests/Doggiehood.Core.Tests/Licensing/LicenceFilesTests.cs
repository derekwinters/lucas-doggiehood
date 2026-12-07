using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Licensing
{
    /// <summary>
    /// #992 (the invariant): our own code is licensed only under Apache 2.0 and
    /// our own art and content is all rights reserved; no licence file in the
    /// repository grants rights to the Doggiehood name or icon. These tests
    /// keep the licence files at the repository root from going missing, and
    /// keep the README saying which licence covers what.
    /// </summary>
    public class LicenceFilesTests
    {
        private const string CopyrightLine = "Copyright 2026 The Doggiehood authors";

        [Test]
        public void License_IsTheApache2Text()
        {
            var text = Read("LICENSE");

            StringAssert.Contains("Apache License", text);
            StringAssert.Contains("Version 2.0, January 2004", text);
            StringAssert.Contains("6. Trademarks.", text,
                "LICENSE is the verbatim Apache 2.0 text, whose section 6 grants no trademark rights");
        }

        [Test]
        public void Notice_CarriesTheCopyrightLine()
        {
            StringAssert.Contains(CopyrightLine, Read("NOTICE"));
        }

        [Test]
        public void LicenseArt_ReservesAllRights()
        {
            var text = Read("LICENSE-ART");

            StringAssert.Contains(CopyrightLine, text);
            StringAssert.Contains("All rights reserved", text);
        }

        [Test]
        public void Readme_HasALicenceSectionNamingEachLicenceAndTheTrademark()
        {
            var readme = Read("README.md");
            var start = readme.IndexOf("## Licence");
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "README.md has a \"## Licence\" section");
            var section = readme.Substring(start);

            StringAssert.Contains("Apache License 2.0", section);
            StringAssert.Contains("[`LICENSE`](LICENSE)", section);
            StringAssert.Contains("all rights reserved", section);
            StringAssert.Contains("[`LICENSE-ART`](LICENSE-ART)", section);
            StringAssert.Contains("[`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)", section);
            StringAssert.Contains("The Doggiehood name and app icon are not licensed", section);
        }

        private static string Read(string repoPath)
        {
            var path = Path.Combine(RepoRoot(), repoPath);
            Assert.That(File.Exists(path), Is.True, repoPath + " exists at the repository root");
            return File.ReadAllText(path);
        }

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));
    }
}
