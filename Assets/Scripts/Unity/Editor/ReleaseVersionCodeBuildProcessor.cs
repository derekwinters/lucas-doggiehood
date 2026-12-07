using System;
using System.Collections.Generic;
using System.IO;
using Doggiehood.Core.Versioning;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Doggiehood.Unity.Editor
{
    /// <summary>
    /// Sets a release build's Android versionCode from the repo-root VERSION
    /// file (#864), using <see cref="AndroidVersionCode"/>'s
    /// <c>major * 10000 + minor * 100 + patch</c> formula, so every release's
    /// versionCode is tied to its release number and strictly greater than the
    /// one before it. A build is a release unless it asks for the debug
    /// variant (<see cref="ApplicationIdSuffix.IsDebugBuildRequested(string, IReadOnlyList{string})"/>);
    /// the emulator variant is release-signed, so it counts as a release.
    /// Debug PR/RC builds keep the commit count their workflow passes in.
    ///
    /// <c>ProjectSettings.asset</c> is never edited (CLAUDE.md rule #4): the
    /// committed value is captured before the build and put back after it.
    /// A VERSION the formula cannot encode (a minor or patch of 100 or more)
    /// fails the build rather than shipping a colliding code.
    /// </summary>
    public class ReleaseVersionCodeBuildProcessor : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        /// <summary>The release-please-owned version file, at the repo root (one level above Assets/).</summary>
        public const string VersionFileName = "VERSION";

        /// <summary>Grep-able marker for the build log line written when the code applies.</summary>
        private const string AppliedVersionCodeLogPrefix = "[Doggiehood] Release versionCode applied:";

        /// <summary>Runs after the `.debug` suffix (0) and emulator profile (1) hooks.</summary>
        private const int ReleaseVersionCodeCallbackOrder = 2;

        private static bool _versionCodeApplied;
        private static int _originalVersionCode;

        public int callbackOrder => ReleaseVersionCodeCallbackOrder;

        /// <summary>The repo-root VERSION file this processor reads.</summary>
        public static string VersionFilePath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", VersionFileName));

        public void OnPreprocessBuild(BuildReport report)
        {
            try
            {
                ApplyIfRelease();
            }
            catch (ArgumentException exception)
            {
                throw new BuildFailedException(exception);
            }
        }

        public void OnPostprocessBuild(BuildReport report) => RestoreIfApplied();

        /// <summary>
        /// Applies the release versionCode using this build's real
        /// environment, command line and VERSION file.
        /// </summary>
        public static void ApplyIfRelease()
        {
            var debugEnvValue = Environment.GetEnvironmentVariable(DebugApplicationIdBuildProcessor.DebugBuildEnvironmentVariable);
            var commandLineArgs = Environment.GetCommandLineArgs();

            // A debug build never reads VERSION, so it can't fail on it.
            if (IsDebugBuild(debugEnvValue, commandLineArgs))
            {
                _versionCodeApplied = false;
                return;
            }

            ApplyIfRelease(debugEnvValue, commandLineArgs, File.ReadAllText(VersionFilePath));
        }

        /// <summary>
        /// Sets <c>PlayerSettings.Android.bundleVersionCode</c> to the formula
        /// value for <paramref name="versionFileText"/> unless either debug
        /// channel requests a debug build. Throws
        /// <see cref="ArgumentException"/> (leaving the setting untouched) if
        /// the VERSION text can't be encoded.
        ///
        /// Every input is injected so EditMode tests can drive it; public
        /// rather than internal because Unity's Bee build strips non-public
        /// members from the ref.dll the test assembly compiles against.
        /// </summary>
        public static void ApplyIfRelease(string debugEnvValue, IReadOnlyList<string> commandLineArgs, string versionFileText)
        {
            if (IsDebugBuild(debugEnvValue, commandLineArgs))
            {
                _versionCodeApplied = false;
                return;
            }

            var versionCode = AndroidVersionCode.FromVersionFile(versionFileText);

            _originalVersionCode = PlayerSettings.Android.bundleVersionCode;
            _versionCodeApplied = true;
            PlayerSettings.Android.bundleVersionCode = versionCode;

            // Leaves a trace in the Unity build log, so a CI run's own output
            // says which versionCode the release carries.
            Debug.Log($"{AppliedVersionCodeLogPrefix} {versionCode}.");
        }

        /// <summary>
        /// Restores the versionCode captured by <see cref="ApplyIfRelease()"/>,
        /// if one was applied. A no-op otherwise.
        /// </summary>
        public static void RestoreIfApplied()
        {
            if (!_versionCodeApplied)
            {
                return;
            }

            PlayerSettings.Android.bundleVersionCode = _originalVersionCode;
            _versionCodeApplied = false;
        }

        private static bool IsDebugBuild(string debugEnvValue, IReadOnlyList<string> commandLineArgs)
        {
            return ApplicationIdSuffix.IsDebugBuildRequested(debugEnvValue, commandLineArgs);
        }
    }
}
