using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #993: the Map Builder (<c>docs/tools/map-builder.html</c>) gains a
    /// green-space ("Park") brush. Its export must load through the game's
    /// own <see cref="MapDefinition.Parse"/> + <see cref="MapLoader.Load"/>
    /// path, and the builder's tile catalog must give every Core
    /// <see cref="TileType"/> the same roadless/road edges the game uses, so
    /// the builder's mismatch check agrees with <see cref="TileMap.CanPlace"/>.
    /// </summary>
    public class MapBuilderGreenSpaceTests
    {
        // Shaped exactly like the builder's export: JSON.stringify(..., null, 2)
        // of {name, tiles:[{x, y, type}]}, tiles sorted by y then x.
        private const string ExportWithParksBesideRoadlessEdges =
            "{\n" +
            "  \"name\": \"Park fixture\",\n" +
            "  \"tiles\": [\n" +
            "    {\n      \"x\": 0,\n      \"y\": 0,\n      \"type\": \"FourWay\"\n    },\n" +
            "    {\n      \"x\": 1,\n      \"y\": 0,\n      \"type\": \"CulDeSacWest\"\n    },\n" +
            "    {\n      \"x\": 2,\n      \"y\": 0,\n      \"type\": \"GreenSpace\"\n    },\n" +
            "    {\n      \"x\": 1,\n      \"y\": 1,\n      \"type\": \"GreenSpace\"\n    },\n" +
            "    {\n      \"x\": 2,\n      \"y\": 1,\n      \"type\": \"GreenSpace\"\n    }\n" +
            "  ]\n" +
            "}";

        // (0,1) sits on the FourWay's north road edge: a park there must be rejected.
        private const string ExportWithParkBesideARoadEdge =
            "{\n" +
            "  \"name\": \"Bad park fixture\",\n" +
            "  \"tiles\": [\n" +
            "    {\n      \"x\": 0,\n      \"y\": 0,\n      \"type\": \"FourWay\"\n    },\n" +
            "    {\n      \"x\": 0,\n      \"y\": 1,\n      \"type\": \"GreenSpace\"\n    }\n" +
            "  ]\n" +
            "}";

        private static readonly TileCoordinate ParkBesideRoad = new TileCoordinate(0, 1);

        private static readonly TileCoordinate[] ParksBesideRoadlessEdges =
        {
            new TileCoordinate(2, 0), new TileCoordinate(1, 1), new TileCoordinate(2, 1),
        };

        // The builder's catalog: `const TYPES = { Name: "NSEW.", ... };`.
        private static readonly Regex TypesBlock =
            new Regex(@"const TYPES = \{(?<body>[^}]*)\};", RegexOptions.Singleline);

        private static readonly Regex TypeEntry =
            new Regex(@"(?<name>\w+):\s*""(?<code>[NSEW\-]{4}\.)""");

        [Test]
        public void BuilderExport_ParksBesideRoadlessEdges_LoadWithNoRejections()
        {
            var result = MapLoader.Load(MapDefinition.Parse(ExportWithParksBesideRoadlessEdges));

            Assert.That(result.RejectedCoordinates, Is.Empty,
                "a park beside a roadless edge or another park is a valid placement");
            foreach (var park in ParksBesideRoadlessEdges)
            {
                Assert.That(result.Map.GetTileAt(park), Is.EqualTo(TileType.GreenSpace));
            }
        }

        [Test]
        public void BuilderExport_ParkBesideARoadEdge_IsRejected()
        {
            var result = MapLoader.Load(MapDefinition.Parse(ExportWithParkBesideARoadEdge));

            Assert.That(result.RejectedCoordinates, Is.EquivalentTo(new[] { ParkBesideRoad }),
                "a park whose shared edge meets a road is a #109 adjacency mismatch");
        }

        [Test]
        public void BuilderCatalog_HasEveryCoreTileType_WithTheGamesRoadEdges()
        {
            var builderCodes = ReadBuilderCatalog();

            foreach (var type in TileCatalog.Types)
            {
                var name = type.ToString();
                Assert.That(builderCodes.ContainsKey(name), Is.True,
                    "the Map Builder's catalog has no brush code for " + name);
                Assert.That(builderCodes[name], Is.EqualTo(ExpectedCode(TileCatalog.Get(type))),
                    "the Map Builder's code for " + name + " disagrees with the game's road edges");
            }
        }

        private static string ExpectedCode(TileTypeDefinition definition)
        {
            return (definition.HasRoadOn(TileEdge.North) ? "N" : "-")
                + (definition.HasRoadOn(TileEdge.South) ? "S" : "-")
                + (definition.HasRoadOn(TileEdge.East) ? "E" : "-")
                + (definition.HasRoadOn(TileEdge.West) ? "W" : "-")
                + ".";
        }

        private static Dictionary<string, string> ReadBuilderCatalog()
        {
            var html = File.ReadAllText(MapBuilderPath());
            var block = TypesBlock.Match(html);
            Assert.That(block.Success, Is.True, "could not find the Map Builder's TYPES catalog");

            var codes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match entry in TypeEntry.Matches(block.Groups["body"].Value))
            {
                codes[entry.Groups["name"].Value] = entry.Groups["code"].Value;
            }

            return codes;
        }

        private static string MapBuilderPath([CallerFilePath] string thisFilePath = null)
        {
            var testFileDirectory = Path.GetDirectoryName(thisFilePath);
            var repoRoot = Path.GetFullPath(Path.Combine(testFileDirectory, "..", "..", ".."));
            return Path.Combine(repoRoot, "docs", "tools", "map-builder.html");
        }
    }
}
