using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// Guard (#105): the 7 locked <see cref="WorldDimensions"/> values must
    /// be declared exactly once, in WorldDimensions.cs.
    ///
    /// This can't be a reflection-over-compiled-values scan like
    /// <see cref="NoPlayerCharacterTests"/> / <see cref="LightingPresetTests"/>'s
    /// <c>CoreContainsNoTimeOfDayOrWeatherTypes</c>: C# <c>const</c> fields
    /// are inlined at compile time, so a legitimate alias such as
    /// <c>NeighborhoodLayout.StreetWidth = WorldDimensions.RoadWidth</c>
    /// becomes reflectively indistinguishable from a real duplicate literal
    /// <c>6f</c> — both just report the value 6. Nor can it be a whole-Core
    /// scan for these 7 numbers: Core already has coincidentally
    /// same-valued constants that are semantically unrelated (e.g.
    /// <c>CameraController.MinZoom = 6f</c> is a zoom level, not a road
    /// width; <c>WanderBehavior.StepLength = 3f</c> is a movement step, not
    /// a crosswalk width) and those would false-positive.
    ///
    /// So this scans *source text*: every <c>.cs</c> file in
    /// <c>Assets/Scripts/Core/World/</c> (found relative to this test
    /// file's own path via <see cref="CallerFilePathAttribute"/>, since the
    /// World folder is exactly 3 levels above CoreTests) except
    /// WorldDimensions.cs itself, looking for a
    /// <c>float &lt;Name&gt; = &lt;number&gt;f</c> field-declaration shape
    /// whose number matches one of the 7 locked values. Scoping the scan to
    /// the World folder — rather than all of Core — is what avoids the
    /// CameraController/WanderBehavior false positives: those live in
    /// Cameras/ and Dogs/ respectively, domains this guard doesn't touch.
    /// </summary>
    public class WorldDimensionsGuardTests
    {
        // GrassVergeWidth is back in the locked list: it was intentionally
        // absent while Derek's first 2026-07-13 decision put it at 0m (a
        // locked 0 would false-positive every ordinary `float x = 0f`
        // initializer), but his same-day midpoint follow-up made it 0.75m
        // — a real dimension again, so the duplicate-literal guard applies.
        private static readonly float[] LockedValues =
        {
            WorldDimensions.TileSize,
            WorldDimensions.RoadWidth,
            WorldDimensions.GrassVergeWidth,
            WorldDimensions.SidewalkWidth,
            WorldDimensions.CrosswalkWidth,
            WorldDimensions.CulDeSacBulbRadius,
            WorldDimensions.RoadBendCornerRadius,
        };

        // Matches "float SomeName = 6f" / "float SomeName = 1.5f" style
        // field-declaration initializers, wherever they sit on the line
        // (const/readonly/access modifiers, if present, come before
        // "float" and aren't required by the pattern). Group 1 is the field
        // name, group 2 the literal value.
        private static readonly Regex FloatFieldDeclaration =
            new Regex(@"float\s+(\w+)\s*=\s*(\d+(?:\.\d+)?)f\b", RegexOptions.Compiled);

        // Known coincidental collisions: an in-folder constant whose value
        // happens to equal a locked dimension but is semantically unrelated, so
        // it isn't a duplicate of a WorldDimensions value. This is the same
        // class of false positive the class doc describes for out-of-folder
        // constants (CameraController.MinZoom = 6f, WanderBehavior.StepLength =
        // 3f), except these live in the World folder and so can't be excluded by
        // scope. Each entry is "<file>: <fieldName>".
        //
        // - FenceTiling.Scale (5f): the uniform fence-piece render scale (#129),
        //   coincidentally equal to RoadBendCornerRadius (5m, #581) — a fence
        //   scale, not a road-bend radius.
        //
        // - HousePieces.GarageDepth / DeckWidth (6f): the garage's length along the
        //   house wall and the deck's width (#778, from bases_stats.json), both
        //   coincidentally 6 m like RoadWidth — house piece sizes, not a road width.
        //
        // - HousePieces.FarmhouseWrapPorchDepth (2f): how far base 7's wrap porch
        //   stands out from its side wall (#783, porch_depth in bases_stats.json),
        //   coincidentally 2 m like SidewalkWidth — a porch, not a sidewalk.
        //
        // - PoolModels.OvalWaterHalfLength (3f): half the oval pool's 6 m water (#741,
        //   water_m in pool_oval_stats.json, #926), coincidentally a locked 3 m
        //   dimension — a pool's water, not a street dimension.
        private static readonly HashSet<string> AllowedCollisions = new HashSet<string>
        {
            "PoolShape.cs: OvalWaterHalfLength",
            "FenceTiling.cs: Scale",
            "HousePieces.cs: GarageDepth",
            "HousePieces.cs: DeckWidth",
            "HousePieces.cs: FarmhouseWrapPorchDepth",
        };

        private static string GetCoreWorldSourceDirectory([CallerFilePath] string thisFilePath = null)
        {
            // thisFilePath: .../CoreTests/Doggiehood.Core.Tests/World/WorldDimensionsGuardTests.cs
            // Three levels up from its directory is the repo root.
            var testFileDirectory = Path.GetDirectoryName(thisFilePath);
            var repoRoot = Path.GetFullPath(Path.Combine(testFileDirectory, "..", "..", ".."));
            return Path.Combine(repoRoot, "Assets", "Scripts", "Core", "World");
        }

        [Test]
        public void CoreWorldFolder_DeclaresEachLockedDimensionExactlyOnceInWorldDimensions()
        {
            var worldSourceDirectory = GetCoreWorldSourceDirectory();
            Assert.That(Directory.Exists(worldSourceDirectory), Is.True,
                $"Expected to find Core World source folder at {worldSourceDirectory}");

            var offenders = new List<string>();

            foreach (var file in Directory.GetFiles(worldSourceDirectory, "*.cs"))
            {
                if (string.Equals(Path.GetFileName(file), "WorldDimensions.cs", StringComparison.Ordinal))
                {
                    continue;
                }

                var sourceText = File.ReadAllText(file);

                foreach (Match match in FloatFieldDeclaration.Matches(sourceText))
                {
                    var fieldName = match.Groups[1].Value;
                    var declaredValue = float.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);

                    if (AllowedCollisions.Contains($"{Path.GetFileName(file)}: {fieldName}"))
                    {
                        continue;
                    }

                    if (LockedValues.Any(locked => Math.Abs(locked - declaredValue) < 0.0001f))
                    {
                        offenders.Add($"{Path.GetFileName(file)}: '{match.Value}'");
                    }
                }
            }

            Assert.That(offenders, Is.Empty,
                "World dimension values must be defined exactly once, in WorldDimensions.cs (#105); "
                    + "found duplicate literal declaration(s): " + string.Join(", ", offenders));
        }
    }
}
