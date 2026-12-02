using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #906: a Blender house and its pieces are repainted from the one scheme
    /// Core resolved for the house. Every material named after a scheme slot
    /// (or a derived shade) takes that scheme's colour, the roof's tint
    /// included; scheme-independent materials are left alone. Built from the
    /// real imported models in the house Resources folder, so it runs in CI.
    /// </summary>
    public class HouseSchemePainterTests
    {
        private const string BaseModel = "base-01-level1";
        private static readonly string[] PieceModels =
        {
            "piece-garage-base-01", "piece-deck-base-01", "piece-patio-base-01",
        };

        private const int SchemeA = 1;                 // Colonial White
        private const int SchemeB = 9;                 // Sage Cottage
        private const int UnknownScheme = 999;
        private const float ColourTolerance = 1f / 255f;

        private readonly List<GameObject> built = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in built)
                if (go != null) Object.DestroyImmediate(go);
            built.Clear();
        }

        /// <summary>A level-4 house: the base with all three pieces under one root.</summary>
        private GameObject BuildHouse()
        {
            var root = new GameObject("HouseSchemePainterTest");
            built.Add(root);
            foreach (var name in new[] { BaseModel }.Concat(PieceModels))
            {
                var prefab = Resources.Load<GameObject>(name);
                Assert.IsNotNull(prefab, name + " does not load");
                Object.Instantiate(prefab, root.transform);
            }

            return root;
        }

        private static IEnumerable<Material> Materials(GameObject root) =>
            root.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null);

        private static Color ExpectedColour(int schemeId, string materialName)
        {
            Assert.IsTrue(HouseSchemePainter.Schemes.Get(schemeId).TryGetMaterialHex(materialName, out var hex));
            return CoreColors.FromHex(hex);
        }

        private static void AssertColour(Material m, Color expected, string context)
        {
            var properties = HouseSchemePainter.ColourProperties.Where(m.HasProperty).ToList();
            Assert.IsNotEmpty(properties, context + ": " + m.name + " (" + m.shader.name + ") has no colour property");
            foreach (var p in properties)
            {
                var actual = m.GetColor(p);
                Assert.That(Mathf.Abs(actual.r - expected.r) <= ColourTolerance
                    && Mathf.Abs(actual.g - expected.g) <= ColourTolerance
                    && Mathf.Abs(actual.b - expected.b) <= ColourTolerance,
                    context + ": " + m.name + "." + p + " is " + actual + ", scheme says " + expected);
            }
        }

        private static List<string> AssertPaintedFrom(GameObject root, int schemeId)
        {
            var scheme = HouseSchemePainter.Schemes.Get(schemeId);
            var painted = new List<string>();
            foreach (var m in Materials(root))
            {
                if (!scheme.TryGetMaterialHex(m.name, out _)) continue;
                AssertColour(m, ExpectedColour(schemeId, m.name), "scheme " + schemeId);
                painted.Add(m.name);
            }

            return painted;
        }

        [Test]
        public void AHouseBuiltWithSchemeAShowsAsColoursOnEverySlotIncludingPiecesAndRoof()
        {
            var house = BuildHouse();
            HouseSchemePainter.Paint(house, SchemeA);
            var painted = AssertPaintedFrom(house, SchemeA);

            // Base slots, piece slots (deck boards, patio pavers) and the roof tint.
            foreach (var slot in new[] { "siding", "trim", "door", "roof", "deck", "patio_a", "patio_b" })
                CollectionAssert.Contains(painted, HouseColourSchemes.MaterialPrefix + slot);
        }

        [Test]
        public void TheSameBaseWithSchemeBShowsBsColours()
        {
            var a = BuildHouse();
            var b = BuildHouse();
            HouseSchemePainter.Paint(a, SchemeA);
            HouseSchemePainter.Paint(b, SchemeB);
            AssertPaintedFrom(a, SchemeA);
            AssertPaintedFrom(b, SchemeB);
            Assert.AreNotEqual(ExpectedColour(SchemeA, "DH_siding"), ExpectedColour(SchemeB, "DH_siding"));
        }

        [Test]
        public void RepaintingAHouseSwitchesItToTheNewScheme()
        {
            var house = BuildHouse();
            HouseSchemePainter.Paint(house, SchemeA);
            HouseSchemePainter.Paint(house, SchemeB);
            AssertPaintedFrom(house, SchemeB);
        }

        [Test]
        public void PaintingNeverChangesTheImportedModelsOwnMaterials()
        {
            var prefab = Resources.Load<GameObject>(BaseModel);
            var before = prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).ToList();
            HouseSchemePainter.Paint(BuildHouse(), SchemeB);
            var after = prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).ToList();
            CollectionAssert.AreEqual(before, after);
        }

        [Test]
        public void SchemeIndependentMaterialsAreLeftAlone()
        {
            var house = BuildHouse();
            var glassBefore = Materials(house).First(m => m.name == "DH_glass");
            HouseSchemePainter.Paint(house, SchemeB);
            Assert.IsTrue(Materials(house).Contains(glassBefore));
        }

        [Test]
        public void AnUnknownSchemeIdFallsBackToTheDefaultSchemeAndNeverThrows()
        {
            var house = BuildHouse();
            Assert.DoesNotThrow(() => HouseSchemePainter.Paint(house, UnknownScheme));
            AssertPaintedFrom(house, HouseColourSchemes.DefaultSchemeId);
        }
    }
}
