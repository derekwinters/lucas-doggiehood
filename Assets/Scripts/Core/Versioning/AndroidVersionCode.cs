using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Doggiehood.Core.Versioning
{
    /// <summary>
    /// Derives a release build's Android <c>versionCode</c> from the version in
    /// the repo-root VERSION file (#864): <c>major * 10000 + minor * 100 + patch</c>,
    /// the same formula Simple Stretch uses. 0.18.0 encodes to 1800.
    ///
    /// The formula only rises strictly while minor and patch both stay below
    /// 100 — 0.1.100 would encode to 200, colliding with 0.2.0 — so such a
    /// version is rejected rather than encoded, as is any result above Google
    /// Play's ceiling (<see cref="PlayMaximum"/>). Debug PR/RC builds don't use
    /// this; they keep the commit count under the <c>.debug</c> id (see
    /// docs/engineering/versioning.md).
    /// </summary>
    public static class AndroidVersionCode
    {
        /// <summary>The largest versionCode Google Play accepts.</summary>
        public const long PlayMaximum = 2_100_000_000;

        /// <summary>Weight of the major component.</summary>
        private const long MajorWeight = 10_000;

        /// <summary>Weight of the minor component.</summary>
        private const long MinorWeight = 100;

        /// <summary>Minor and patch must each stay below this to keep the formula collision-free.</summary>
        private const long ComponentLimit = 100;

        /// <summary>VERSION's trailing release-please marker starts here (#114).</summary>
        private const char MarkerStart = '#';

        private static readonly Regex BareSemver =
            new Regex(@"^(?<major>\d+)\.(?<minor>\d+)\.(?<patch>\d+)$", RegexOptions.CultureInvariant);

        /// <summary>
        /// Encodes a bare <c>major.minor.patch</c> version (surrounding
        /// whitespace ignored). Throws <see cref="ArgumentException"/> for
        /// malformed input, a prerelease or build suffix, a minor or patch of
        /// 100 or more, or a result above <see cref="PlayMaximum"/>.
        /// </summary>
        public static int FromVersion(string version)
        {
            if (string.IsNullOrWhiteSpace(version))
            {
                throw new ArgumentException("A version is required.", nameof(version));
            }

            var match = BareSemver.Match(version.Trim());
            if (!match.Success)
            {
                throw new ArgumentException(
                    $"'{version.Trim()}' is not a bare major.minor.patch version.", nameof(version));
            }

            var major = ParseComponent(match, "major", version);
            var minor = ParseComponent(match, "minor", version);
            var patch = ParseComponent(match, "patch", version);

            if (minor >= ComponentLimit || patch >= ComponentLimit)
            {
                throw new ArgumentException(
                    $"'{version.Trim()}' has a minor or patch of {ComponentLimit} or more, which the "
                    + "versionCode formula cannot encode without colliding with a later version.",
                    nameof(version));
            }

            if (major > PlayMaximum / MajorWeight)
            {
                throw new ArgumentException(
                    $"'{version.Trim()}' encodes above Google Play's versionCode ceiling of {PlayMaximum}.",
                    nameof(version));
            }

            var code = major * MajorWeight + minor * MinorWeight + patch;
            if (code > PlayMaximum)
            {
                throw new ArgumentException(
                    $"'{version.Trim()}' encodes to {code}, above Google Play's versionCode ceiling of {PlayMaximum}.",
                    nameof(version));
            }

            return (int)code;
        }

        /// <summary>
        /// Encodes the contents of the VERSION file: everything from the
        /// <c># x-release-please-version</c> marker onward is dropped first.
        /// </summary>
        public static int FromVersionFile(string fileText)
        {
            if (fileText == null)
            {
                throw new ArgumentException("VERSION file text is required.", nameof(fileText));
            }

            var markerIndex = fileText.IndexOf(MarkerStart);
            var bare = markerIndex < 0 ? fileText : fileText.Substring(0, markerIndex);
            return FromVersion(bare);
        }

        private static long ParseComponent(Match match, string group, string version)
        {
            if (!long.TryParse(match.Groups[group].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
            {
                throw new ArgumentException(
                    $"'{version.Trim()}' has a {group} component too large to encode.", nameof(version));
            }

            return value;
        }
    }
}
