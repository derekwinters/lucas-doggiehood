using Doggiehood.Core.Art;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>#975 (spec #970): which level of detail a model shows is decided by its height on
    /// screen at the 1,200-px reference height: LOD1 below 35 px, LOD2 below 12 px. On-screen
    /// height is world height × <c>600 / zoom</c> px per metre.</summary>
    public class LodSwitchTests
    {
        [Test]
        public void TheSwitchPointsAreTheSpecsPixelsAtTheReferenceHeight()
        {
            Assert.That(LodSwitch.ReferenceScreenHeightPx, Is.EqualTo(1200f));
            Assert.That(LodSwitch.Lod1BelowPx, Is.EqualTo(35f));
            Assert.That(LodSwitch.Lod2BelowPx, Is.EqualTo(12f));
        }

        [TestCase(36f, 0)]
        [TestCase(35f, 0)]
        [TestCase(34f, 1)]
        public void TheLod0ToLod1Boundary(float px, int level)
        {
            Assert.That(LodSwitch.LevelFor(px), Is.EqualTo(level));
        }

        [TestCase(13f, 1)]
        [TestCase(12f, 1)]
        [TestCase(11f, 2)]
        public void TheLod1ToLod2Boundary(float px, int level)
        {
            Assert.That(LodSwitch.LevelFor(px), Is.EqualTo(level));
        }

        [TestCase(6f)]
        [TestCase(18f)]
        [TestCase(54f)]
        [TestCase(84f)]
        public void PixelsPerMetre_Is600OverZoom(float zoom)
        {
            Assert.That(LodSwitch.PixelsPerMetre(zoom), Is.EqualTo(600f / zoom).Within(1e-4f));
        }

        [Test]
        public void PixelsPerMetre_AtTheNamedZooms()
        {
            Assert.That(LodSwitch.PixelsPerMetre(6f), Is.EqualTo(100f).Within(1e-4f));
            Assert.That(LodSwitch.PixelsPerMetre(18f), Is.EqualTo(33.3333f).Within(1e-3f));
            Assert.That(LodSwitch.PixelsPerMetre(54f), Is.EqualTo(11.1111f).Within(1e-3f));
            Assert.That(LodSwitch.PixelsPerMetre(84f), Is.EqualTo(7.142857f).Within(1e-4f));
        }

        [Test]
        public void OnScreenHeight_IsWorldHeightTimesPixelsPerMetre()
        {
            // A 1.2 m model at the default zoom (18) is 40 px: LOD0.
            Assert.That(LodSwitch.OnScreenHeightPx(1.2f, 18f), Is.EqualTo(40f).Within(1e-3f));
            Assert.That(LodSwitch.LevelFor(LodSwitch.OnScreenHeightPx(1.2f, 18f)), Is.EqualTo(0));
            // At zoom 54 the same model is 13.3 px: LOD1.
            Assert.That(LodSwitch.LevelFor(LodSwitch.OnScreenHeightPx(1.2f, 54f)), Is.EqualTo(1));
            // At zoom 84 it is 8.6 px: LOD2.
            Assert.That(LodSwitch.LevelFor(LodSwitch.OnScreenHeightPx(1.2f, 84f)), Is.EqualTo(2));
        }

        [Test]
        public void TheEnginesScreenFractionsAreTheSwitchPointsOverTheReferenceHeight()
        {
            Assert.That(LodSwitch.Lod1ScreenFraction, Is.EqualTo(35f / 1200f));
            Assert.That(LodSwitch.Lod2ScreenFraction, Is.EqualTo(12f / 1200f));
        }

        [Test]
        public void TheScreenFraction_AgreesWithTheLevelForEveryHeight()
        {
            // A model's screen fraction is its on-screen pixels over the reference height; the
            // engine shows LOD0 while that fraction is at least Lod1ScreenFraction.
            for (var px = 1f; px <= 60f; px += 1f)
            {
                var fraction = px / LodSwitch.ReferenceScreenHeightPx;
                var engineLevel = fraction >= LodSwitch.Lod1ScreenFraction ? 0
                    : fraction >= LodSwitch.Lod2ScreenFraction ? 1 : 2;
                Assert.That(engineLevel, Is.EqualTo(LodSwitch.LevelFor(px)), px + " px");
            }
        }
    }
}
