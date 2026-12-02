using System.IO;
using System.Runtime.CompilerServices;
using Doggiehood.Core.Art;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>The colour-scheme table Unity repaints houses from (#906),
    /// loaded from the committed colour-schemes.json (and its Resources copy,
    /// which must stay identical).</summary>
    public class HouseColourSchemesTests
    {
        private const string SourcePath = "art-source/blender/colour-schemes.json";
        private const string ResourcesCopyPath = "Assets/Art/Houses/Doggiehood/Resources/colour-schemes.json";

        // The slots every house and piece export paints through
        // (docs/specs/world/house-design.md, Colour schemes).
        private static readonly string[] ExportSlots =
        {
            "siding", "roof", "roof_style", "trim", "shutter", "door", "chimney",
            "flowerbox", "flower_a", "flower_b", "deck", "patio_a", "patio_b",
        };

        private static readonly string[] DerivedShades = { "roof_cap", "door_panel", "deck_dark", "roof_seam" };

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        private static string Read(string relative) => File.ReadAllText(Path.Combine(RepoRoot(), relative));

        private static HouseColourSchemes Committed() => HouseColourSchemes.Parse(Read(ResourcesCopyPath));

        [Test]
        public void AllTwelveSchemesLoad()
        {
            var table = Committed();
            Assert.AreEqual(HouseBases.SchemeCount, table.Count);
            Assert.AreEqual("Colonial White", table.Get(1).Name);
            Assert.AreEqual("Cedar Lodge", table.Get(12).Name);
        }

        [Test]
        public void EverySchemeDefinesEverySlotTheExportsUse()
        {
            var table = Committed();
            CollectionAssert.AreEquivalent(ExportSlots, table.Slots);
            for (var id = HouseBases.FirstSchemeId; id <= HouseBases.SchemeCount; id++)
            {
                var scheme = table.Get(id);
                foreach (var slot in ExportSlots)
                    Assert.IsTrue(scheme.TryGetSlotValue(slot, out var value) && value.Length > 0,
                        scheme.Name + " has no " + slot);
                foreach (var material in ExportSlots)
                {
                    if (material == HouseColourSchemes.RoofStyleSlot) continue;
                    Assert.IsTrue(scheme.TryGetMaterialHex(HouseColourSchemes.MaterialPrefix + material, out _),
                        scheme.Name + " cannot paint " + material);
                }
                foreach (var shade in DerivedShades)
                    Assert.IsTrue(scheme.TryGetMaterialHex(HouseColourSchemes.MaterialPrefix + shade, out _),
                        scheme.Name + " cannot paint " + shade);
            }
        }

        [Test]
        public void TheResourcesCopyIsIdenticalToTheSource()
        {
            Assert.AreEqual(Read(SourcePath), Read(ResourcesCopyPath));
        }

        [Test]
        public void ASlotMaterialTakesTheSchemesColour()
        {
            var colonial = Committed().Get(1);
            Assert.IsTrue(colonial.TryGetMaterialHex("DH_siding", out var siding));
            Assert.AreEqual("#F2F0EA", siding);
            Assert.IsTrue(colonial.TryGetMaterialHex("DH_chimney", out var chimney));
            Assert.AreEqual("#9C4A3A", chimney);
        }

        [Test]
        public void ADerivedShadeIsItsSlotTimesItsFactorTruncated()
        {
            // Colonial White roof #4A4D53 x 0.8 = (59.2, 61.6, 66.4) -> #3B3D42,
            // the same truncation as darken() in dh_house_kit.py.
            var colonial = Committed().Get(1);
            Assert.IsTrue(colonial.TryGetMaterialHex("DH_roof_cap", out var cap));
            Assert.AreEqual("#3B3D42", cap);
            // The roof seam brightens: roof x 1.22 = (90.28, 93.94, 101.26) -> #5A5D65.
            Assert.IsTrue(colonial.TryGetMaterialHex("DH_roof_seam", out var seam));
            Assert.AreEqual("#5A5D65", seam);
        }

        [Test]
        public void FixedAndForeignMaterialsAreNotPainted()
        {
            var colonial = Committed().Get(1);
            Assert.IsFalse(colonial.TryGetMaterialHex("DH_glass", out _));
            Assert.IsFalse(colonial.TryGetMaterialHex("DH_roof_style", out _));
            Assert.IsFalse(colonial.TryGetMaterialHex("siding", out _));
            Assert.IsFalse(colonial.TryGetMaterialHex(null, out _));
        }

        [Test]
        public void AnUnknownSchemeIdFallsBackToTheDefaultScheme()
        {
            var table = Committed();
            Assert.IsFalse(table.Contains(0));
            Assert.IsFalse(table.Contains(HouseBases.SchemeCount + 1));
            Assert.AreEqual(HouseColourSchemes.DefaultSchemeId, table.Get(0).Id);
            Assert.AreEqual(HouseColourSchemes.DefaultSchemeId, table.Get(999).Id);
            Assert.AreEqual(HouseColourSchemes.DefaultSchemeId, table.Get(-3).Id);
        }
    }
}
