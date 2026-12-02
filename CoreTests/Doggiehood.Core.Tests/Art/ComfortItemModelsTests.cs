using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Doggiehood.Core.Art;
using Doggiehood.Core.Decorations;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>#932: each comfort item (bed #411, cushion #412, blanket #413)
    /// maps to its approved Blender model, its footprint, its rest spot and its
    /// colours. Every figure is checked against the committed exports and the
    /// art kit's colour lists, so a re-export that resizes the bed or renames a
    /// colour fails here rather than leaving a dog floating over a cushion.</summary>
    public class ComfortItemModelsTests
    {
        private const float Tolerance = 0.001f;

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        private static JsonElement Json(string repoPath) =>
            JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), repoPath))).RootElement;

        private static JsonElement GltfJson(string assetPath)
        {
            var path = Path.Combine(RepoRoot(), assetPath);
            if (assetPath.EndsWith(".gltf", StringComparison.Ordinal))
            {
                return JsonDocument.Parse(File.ReadAllText(path)).RootElement;
            }

            var bytes = File.ReadAllBytes(path);
            var jsonLength = BitConverter.ToInt32(bytes, 12);
            return JsonDocument.Parse(Encoding.UTF8.GetString(bytes, 20, jsonLength)).RootElement;
        }

        private static string[] MaterialNames(JsonElement gltf) =>
            gltf.GetProperty("materials").EnumerateArray().Select(m => m.GetProperty("name").GetString()).ToArray();

        private static ComfortItemModel Model(string itemName)
        {
            Assert.That(ComfortItemModels.TryGet(itemName, out var model), Is.True, itemName + " has a model");
            return model;
        }

        [Test]
        public void BedCushionAndBlanket_EachMapToTheirOwnModel()
        {
            Assert.That(ComfortDecorations.ItemNames, Is.EquivalentTo(new[] { "bed", "cushion", "blanket" }));
            foreach (var itemName in ComfortDecorations.ItemNames)
            {
                var model = Model(itemName);
                Assert.That(model.ItemName, Is.EqualTo(itemName));
                Assert.That(model.Colours, Is.Not.Empty);
                foreach (var colour in model.Colours)
                {
                    Assert.That(colour.AssetPath, Does.StartWith("Assets/Art/Items/" + itemName + "/Resources/"));
                    Assert.That(colour.AssetPath, Does.Contain("/Resources/" + colour.ResourcePath + "."));
                    Assert.That(File.Exists(Path.Combine(RepoRoot(), colour.AssetPath)), Is.True,
                        colour.AssetPath + " is committed");
                }
            }

            Assert.That(Model("bed").Colours.Select(c => c.ResourcePath).Distinct(), Is.EqualTo(new[] { "exports/dog_bed" }));
            Assert.That(Model("cushion").Colours.Select(c => c.ResourcePath).Distinct(),
                Is.EqualTo(new[] { "exports/item_cushion" }));
            Assert.That(Model("blanket").Colours.Select(c => c.ResourcePath), Is.EquivalentTo(new[]
            {
                "exports/blanket_navy", "exports/blanket_red", "exports/blanket_green", "exports/blanket_purple",
            }));
        }

        [Test]
        public void AnItemThatIsNotAComfortItem_HasNoModel()
        {
            Assert.That(ComfortItemModels.TryGet("pool", out _), Is.False);
            Assert.That(ComfortItemModels.TryGet(null, out _), Is.False);
            Assert.That(ComfortItemModels.PickColourId("pool", new Random(1)), Is.Null);
        }

        [Test]
        public void EachFootprint_IsTheApprovedModelsFootprint_AndItsRadiusIsHalfItsDiagonal()
        {
            var bed = Json("art-source/blender/items/bed/exports/bed_stats.json").GetProperty("footprint_m");
            var cushion = Json("art-source/blender/items/cushion/exports/cushion_stats.json").GetProperty("footprint_m");
            var blanket = Json("art-source/blender/items/blanket/exports/blanket_stats.json").GetProperty("footprint_m");

            foreach (var (name, footprint) in new[] { ("bed", bed), ("cushion", cushion), ("blanket", blanket) })
            {
                var model = Model(name);
                Assert.That(model.FootprintX, Is.EqualTo(footprint[0].GetSingle()).Within(Tolerance), name);
                Assert.That(model.FootprintZ, Is.EqualTo(footprint[1].GetSingle()).Within(Tolerance), name);
                var halfDiagonal = (float)Math.Sqrt(model.FootprintX * model.FootprintX
                    + model.FootprintZ * model.FootprintZ) / 2f;
                Assert.That(model.FootprintRadius, Is.EqualTo(halfDiagonal).Within(Tolerance), name);
            }

            Assert.That(ComfortItemModels.LargestFootprintRadius, Is.EqualTo(Model("blanket").FootprintRadius));
            Assert.That(ComfortItemModels.LargestFootprintRadius,
                Is.EqualTo(ComfortDecorations.ItemNames.Max(n => Model(n).FootprintRadius)));
        }

        [Test]
        public void TheRestSpot_IsTheModelsRestSurface_AboveTheItemsCentre()
        {
            // The bed carries an ATTACH_REST point; the cushion's top and the
            // blanket's height are in their stats. Every rest point is over the
            // pivot, so a dog rests on the item's position as it did on the slab.
            var bedGltf = GltfJson(Model("bed").Colours[0].AssetPath);
            var rest = bedGltf.GetProperty("nodes").EnumerateArray()
                .Single(n => n.GetProperty("name").GetString() == ComfortItemModels.BedRestPointName)
                .GetProperty("translation");
            Assert.That(ComfortItemModels.BedRestPointName, Is.EqualTo("ATTACH_REST"));
            Assert.That(rest[0].GetSingle(), Is.EqualTo(0f).Within(Tolerance));
            Assert.That(rest[2].GetSingle(), Is.EqualTo(0f).Within(Tolerance));
            Assert.That(Model("bed").RestHeight, Is.EqualTo(rest[1].GetSingle()).Within(Tolerance));

            var cushionTop = Json("art-source/blender/items/cushion/exports/cushion_stats.json")
                .GetProperty("rest_top_m").GetSingle();
            Assert.That(Model("cushion").RestHeight, Is.EqualTo(cushionTop).Within(Tolerance));

            var blanketTop = Json("art-source/blender/items/blanket/exports/blanket_stats.json")
                .GetProperty("colourways").GetProperty("navy").GetProperty("bounds_max_m")[2].GetSingle();
            Assert.That(Model("blanket").RestHeight, Is.EqualTo(blanketTop).Within(Tolerance));

            Assert.That(ComfortItemModels.RestHeightFor("pool"), Is.EqualTo(0f), "no model, rest on the ground");
            Assert.That(ComfortItemModels.RestHeightFor("bed"), Is.EqualTo(Model("bed").RestHeight));
        }

        [Test]
        public void TheBedsTenColours_AreTheKitsPalette_TintingCoverAndBaseOnly()
        {
            var palette = Json("art-source/blender/items/bed/bed_colours.json").GetProperty("colours")
                .EnumerateArray().ToArray();
            var bed = Model("bed");
            var materials = MaterialNames(GltfJson(bed.Colours[0].AssetPath));

            Assert.That(bed.Colours.Select(c => c.Name), Is.EqualTo(palette.Select(p => p.GetProperty("name").GetString())));
            for (var i = 0; i < palette.Length; i++)
            {
                var tints = bed.Colours[i].MaterialTints;
                Assert.That(tints.Keys, Is.EquivalentTo(new[] { "DH_Item_Bed_Cover", "DH_Item_Bed_Base" }));
                Assert.That(tints["DH_Item_Bed_Cover"], Is.EqualTo(palette[i].GetProperty("cover").GetString()));
                Assert.That(tints["DH_Item_Bed_Base"], Is.EqualTo(palette[i].GetProperty("base").GetString()));
                Assert.That(materials, Is.SupersetOf(tints.Keys));
            }
        }

        [Test]
        public void TheCushionsTenColours_AreTheKitsPalette_TintingTheFabricOnly()
        {
            var colours = Json("art-source/blender/items/cushion/cushion_colours.json");
            var palette = colours.GetProperty("colours").EnumerateArray().ToArray();
            var tintMaterial = colours.GetProperty("tint_material").GetString();
            var cushion = Model("cushion");
            var materials = MaterialNames(GltfJson(cushion.Colours[0].AssetPath));

            Assert.That(cushion.Colours.Select(c => c.Name),
                Is.EqualTo(palette.Select(p => p.GetProperty("name").GetString())));
            Assert.That(materials, Does.Contain(tintMaterial));
            for (var i = 0; i < palette.Length; i++)
            {
                var tints = cushion.Colours[i].MaterialTints;
                Assert.That(tints.Keys, Is.EqualTo(new[] { tintMaterial }));
                Assert.That(tints[tintMaterial], Is.EqualTo(palette[i].GetProperty("fabric").GetString()));
            }

            Assert.That(cushion.Colours.Select(c => c.Id), Is.EqualTo(Model("bed").Colours.Select(c => c.Id)),
                "the cushion's colours are the bed's");
        }

        [Test]
        public void TheBlanketsFourColourways_AreItsFourExports_EachUntinted()
        {
            var colourways = Json("art-source/blender/items/blanket/exports/blanket_stats.json").GetProperty("colourways");
            var blanket = Model("blanket");

            Assert.That(blanket.Colours, Has.Count.EqualTo(4));
            foreach (var colour in blanket.Colours)
            {
                var key = colour.ResourcePath.Substring("exports/blanket_".Length);
                Assert.That(colour.Name, Is.EqualTo(colourways.GetProperty(key).GetProperty("label").GetString()));
                Assert.That(colour.MaterialTints, Is.Empty, "each colourway is its own textured export");
            }
        }

        [Test]
        public void EveryColourId_IsAStableUniqueSlugOfItsName()
        {
            var slug = new Regex("^[a-z]+(-[a-z]+)*$");
            foreach (var itemName in ComfortDecorations.ItemNames)
            {
                var ids = Model(itemName).Colours.Select(c => c.Id).ToList();
                Assert.That(ids, Is.Unique, itemName);
                foreach (var colour in Model(itemName).Colours)
                {
                    Assert.That(colour.Id, Does.Match(slug));
                    var words = Regex.Replace(colour.Name.ToLowerInvariant(), "[^a-z]+", "-").Trim('-');
                    Assert.That(colour.Id, Is.EqualTo(words), colour.Name);
                }
            }

            Assert.That(Model("bed").Colours.Select(c => c.Id), Does.Contain("heather-plum"));
            Assert.That(Model("blanket").Colours.Select(c => c.Id), Does.Contain("red-green-tartan"));
        }

        [Test]
        public void PickingAColour_DrawsOneOfTheItemsColours_FromTheGivenRandom()
        {
            foreach (var itemName in ComfortDecorations.ItemNames)
            {
                var ids = Model(itemName).Colours.Select(c => c.Id).ToList();
                var seen = Enumerable.Range(0, 400)
                    .Select(seed => ComfortItemModels.PickColourId(itemName, new Random(seed)))
                    .ToList();

                Assert.That(seen.Distinct(), Is.SubsetOf(ids), itemName + ": only its own colours");
                Assert.That(seen.Distinct().Count(), Is.EqualTo(ids.Count), itemName + ": every colour can come up");
                Assert.That(ComfortItemModels.PickColourId(itemName, new Random(7)),
                    Is.EqualTo(ComfortItemModels.PickColourId(itemName, new Random(7))), "deterministic per seed");
            }
        }

        [Test]
        public void ResolvingASavedColour_KeepsAKnownId_AndDerivesAMissingOrUnknownOneFromTheHouse()
        {
            Assert.That(ComfortItemModels.ResolveColourId("bed", "teal", 3), Is.EqualTo("teal"));
            Assert.That(ComfortItemModels.ResolveColourId("blanket", "green-cream", 3), Is.EqualTo("green-cream"));

            foreach (var itemName in ComfortDecorations.ItemNames)
            {
                var ids = Model(itemName).Colours.Select(c => c.Id).ToList();
                for (var houseId = 1; houseId <= 12; houseId++)
                {
                    var missing = ComfortItemModels.ResolveColourId(itemName, null, houseId);
                    Assert.That(ids, Does.Contain(missing));
                    Assert.That(ComfortItemModels.ResolveColourId(itemName, null, houseId), Is.EqualTo(missing),
                        "the same on every load");
                    Assert.That(ComfortItemModels.ResolveColourId(itemName, "not-a-colour", houseId), Is.EqualTo(missing));
                    Assert.That(ComfortItemModels.ResolveColourId(itemName, "", houseId), Is.EqualTo(missing));
                }

                Assert.That(Enumerable.Range(1, 12).Select(h => ComfortItemModels.ResolveColourId(itemName, null, h))
                    .Distinct().Count(), Is.GreaterThan(1), itemName + ": neighbours don't all share one colour");
            }

            Assert.That(ComfortItemModels.ResolveColourId("pool", null, 3), Is.Null, "no model, no colour");
        }
    }
}
