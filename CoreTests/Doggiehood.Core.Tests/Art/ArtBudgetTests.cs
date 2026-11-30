using Doggiehood.Core.Art;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    public class ArtBudgetTests
    {
        [Test]
        public void ProvisionalMaxTrianglesPerMesh_IsTheSixThousandBackstop()
        {
            // #799: provisional per-mesh backstop (v0.17 triage). Largest
            // model going in is 4,820 tris. Per-scene limits come later
            // from phone measurements (#910, #911, #912).
            Assert.That(ArtBudget.ProvisionalMaxTrianglesPerMesh, Is.EqualTo(6000));
        }

        [Test]
        public void BackstopCoversTheLargestApprovedModels()
        {
            Assert.That(ArtBudget.IsWithinBudget(4820), Is.True);
            Assert.That(ArtBudget.IsWithinBudget(4740), Is.True);
        }

        [TestCase(0, true)]
        [TestCase(2001, true)]
        [TestCase(5999, true)]
        [TestCase(6000, true)]
        [TestCase(6001, false)]
        [TestCase(50000, false)]
        public void IsWithinBudget_ComparesTriangleCountAgainstTheBudget(int triangles, bool expected)
        {
            Assert.That(ArtBudget.IsWithinBudget(triangles), Is.EqualTo(expected));
        }

        [Test]
        public void ShaderAllowlist_KeepsTheExistingShadersAndAddsGltfastsPbr()
        {
            // #776: glTFast's importer assigns glTF/PbrMetallicRoughness to
            // every imported glb material; it must be allowlisted, and the
            // shaders the project already allowed must stay.
            Assert.That(ArtBudget.AllowedShaderPrefixes, Does.Contain("glTF/PbrMetallicRoughness"));
            Assert.That(ArtBudget.AllowedShaderPrefixes,
                Is.SupersetOf(new[] { "Standard", "Unlit/", "Mobile/", "UI/", "Sprites/" }));
        }

        [Test]
        public void ShaderAllowlist_DoesNotAllowEveryGltfShader()
        {
            // Only what the import can actually produce, not a "glTF/" wildcard.
            Assert.That(ArtBudget.AllowedShaderPrefixes, Does.Not.Contain("glTF/"));
        }
    }
}
