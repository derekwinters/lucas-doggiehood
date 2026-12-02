using Doggiehood.Core.Art;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>#921: a wet dog's coat reads slightly darker and glossier — a
    /// material change on its own coat, not a new texture set, so it works on
    /// every coat of every breed.</summary>
    public class WetCoatTests
    {
        [Test]
        public void AWetCoat_IsSlightlyDarker()
        {
            Assert.That(WetCoat.Darkening, Is.GreaterThan(0f).And.LessThan(1f));
            var (r, g, b) = WetCoat.Darken(0.8f, 0.6f, 0.4f);
            Assert.That(r, Is.EqualTo(0.8f * WetCoat.Darkening).Within(1e-6f));
            Assert.That(g, Is.EqualTo(0.6f * WetCoat.Darkening).Within(1e-6f));
            Assert.That(b, Is.EqualTo(0.4f * WetCoat.Darkening).Within(1e-6f));
        }

        [Test]
        public void AWetCoat_IsGlossier_ThanItIsDry()
        {
            Assert.That(WetCoat.Glossier(0.2f), Is.GreaterThan(0.2f));
            Assert.That(WetCoat.Glossier(0.2f), Is.LessThanOrEqualTo(1f));
            Assert.That(WetCoat.Glossier(0.95f), Is.GreaterThanOrEqualTo(0.95f), "never less glossy than dry");
        }
    }
}
