using System;
using System.IO;
using Doggiehood.Core.Versioning;
using Doggiehood.Unity.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// Covers the release versionCode wiring (#864): a release build's
    /// <c>PlayerSettings.Android.bundleVersionCode</c> is set from VERSION with
    /// the Core formula, and put back after the build. PlayerSettings and the
    /// debug environment variable are process-global, so every test saves and
    /// restores them (same pattern as DebugApplicationIdBuildProcessorTests).
    /// </summary>
    public class ReleaseVersionCodeBuildProcessorTests
    {
        private const int CommittedVersionCode = 1;
        private const string VersionFileText = "0.18.0 # x-release-please-version\n";
        private const int ExpectedReleaseVersionCode = 1800;

        private static readonly string[] ReleaseCommandLine = { "unity-editor", "-batchmode", "-buildTarget", "Android" };

        private int _originalVersionCode;
        private string _originalDebugEnvValue;

        [SetUp]
        public void SaveGlobalState()
        {
            _originalVersionCode = PlayerSettings.Android.bundleVersionCode;
            _originalDebugEnvValue = Environment.GetEnvironmentVariable(DebugApplicationIdBuildProcessor.DebugBuildEnvironmentVariable);
            PlayerSettings.Android.bundleVersionCode = CommittedVersionCode;
        }

        [TearDown]
        public void RestoreGlobalState()
        {
            ReleaseVersionCodeBuildProcessor.RestoreIfApplied();
            PlayerSettings.Android.bundleVersionCode = _originalVersionCode;
            Environment.SetEnvironmentVariable(DebugApplicationIdBuildProcessor.DebugBuildEnvironmentVariable, _originalDebugEnvValue);
        }

        [Test]
        public void ApplyIfRelease_SetsTheFormulaVersionCode_OnAReleaseBuild()
        {
            ReleaseVersionCodeBuildProcessor.ApplyIfRelease(null, ReleaseCommandLine, VersionFileText);

            Assert.That(PlayerSettings.Android.bundleVersionCode, Is.EqualTo(ExpectedReleaseVersionCode));
        }

        [Test]
        public void ApplyIfRelease_SetsTheFormulaVersionCode_OnTheEmulatorReleaseVariant()
        {
            // The emulator variant is release-signed and attached to the
            // release, so it counts as a release build.
            ReleaseVersionCodeBuildProcessor.ApplyIfRelease(
                null,
                new[] { "unity-editor", EmulatorBuildProfile.CommandLineFlag },
                VersionFileText);

            Assert.That(PlayerSettings.Android.bundleVersionCode, Is.EqualTo(ExpectedReleaseVersionCode));
        }

        [Test]
        public void RestoreIfApplied_RestoresTheOriginalVersionCode_AfterARelease()
        {
            ReleaseVersionCodeBuildProcessor.ApplyIfRelease(null, ReleaseCommandLine, VersionFileText);
            ReleaseVersionCodeBuildProcessor.RestoreIfApplied();

            Assert.That(PlayerSettings.Android.bundleVersionCode, Is.EqualTo(CommittedVersionCode));
        }

        [Test]
        public void ApplyIfRelease_LeavesTheVersionCodeAlone_WhenTheCommandLineRequestsADebugBuild()
        {
            ReleaseVersionCodeBuildProcessor.ApplyIfRelease(
                null,
                new[] { "unity-editor", ApplicationIdSuffix.CommandLineFlag },
                VersionFileText);

            Assert.That(PlayerSettings.Android.bundleVersionCode, Is.EqualTo(CommittedVersionCode));
        }

        [Test]
        public void ApplyIfRelease_LeavesTheVersionCodeAlone_WhenTheEnvironmentRequestsADebugBuild()
        {
            ReleaseVersionCodeBuildProcessor.ApplyIfRelease("true", ReleaseCommandLine, VersionFileText);

            Assert.That(PlayerSettings.Android.bundleVersionCode, Is.EqualTo(CommittedVersionCode));
        }

        [Test]
        public void RestoreIfApplied_IsANoOp_AfterADebugBuild()
        {
            ReleaseVersionCodeBuildProcessor.ApplyIfRelease("true", ReleaseCommandLine, VersionFileText);
            PlayerSettings.Android.bundleVersionCode = CommittedVersionCode + 1;

            ReleaseVersionCodeBuildProcessor.RestoreIfApplied();

            Assert.That(PlayerSettings.Android.bundleVersionCode, Is.EqualTo(CommittedVersionCode + 1));
        }

        [Test]
        public void ApplyIfRelease_RejectsAVersionTheFormulaCannotEncode_AndLeavesTheVersionCodeAlone()
        {
            // Invariant: a version whose minor or patch is 100 or more is
            // rejected, never encoded — the release build fails instead.
            Assert.That(
                () => ReleaseVersionCodeBuildProcessor.ApplyIfRelease(null, ReleaseCommandLine, "0.1.100 # x-release-please-version\n"),
                Throws.TypeOf<ArgumentException>());

            Assert.That(PlayerSettings.Android.bundleVersionCode, Is.EqualTo(CommittedVersionCode));
        }

        [Test]
        public void VersionFilePath_IsTheRepoRootVersionFile()
        {
            Assert.That(File.Exists(ReleaseVersionCodeBuildProcessor.VersionFilePath), Is.True,
                $"Expected the release-please VERSION file at {ReleaseVersionCodeBuildProcessor.VersionFilePath}");
            Assert.That(
                AndroidVersionCode.FromVersionFile(File.ReadAllText(ReleaseVersionCodeBuildProcessor.VersionFilePath)),
                Is.GreaterThan(0));
        }
    }
}
