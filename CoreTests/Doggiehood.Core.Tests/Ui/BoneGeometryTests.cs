using Doggiehood.Core.Ui;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Ui
{
    /// <summary>#966: the Collar & Tag dog-bone button — a thin middle bar with
    /// two knobs on each end that stick out above and below it.</summary>
    public class BoneGeometryTests
    {
        private const float ReferenceButtonHeightPx = 96f;
        private const float ReferenceBarHeightPx = 56f;
        private const float SmallButtonHeightPx = 40f;
        private const float WideButtonWidthPx = 300f;

        [Test]
        public void Bar_IsAboutHalfTheButtonHeight_AtTheReferenceSize()
        {
            Assert.That(BoneGeometry.BarHeight(ReferenceButtonHeightPx), Is.EqualTo(ReferenceBarHeightPx).Within(0.01f));
            var ratio = BoneGeometry.BarHeight(ReferenceButtonHeightPx) / ReferenceButtonHeightPx;
            Assert.That(ratio, Is.InRange(0.4f, 0.65f), "about half");
        }

        [Test]
        public void SmallButtons_ScaleTheSameWay()
        {
            Assert.That(BoneGeometry.BarHeight(SmallButtonHeightPx) / SmallButtonHeightPx,
                Is.EqualTo(BoneGeometry.BarHeight(ReferenceButtonHeightPx) / ReferenceButtonHeightPx).Within(0.0001f));
        }

        [Test]
        public void Knobs_ExtendPastTheBar_AboveAndBelow()
        {
            var layout = BoneGeometry.Layout(WideButtonWidthPx, ReferenceButtonHeightPx);
            Assert.That(layout.Knobs.Length, Is.EqualTo(4), "two round knobs on each end");
            foreach (var knob in layout.Knobs)
            {
                Assert.That(knob.Left, Is.GreaterThanOrEqualTo(0f));
                Assert.That(knob.Right, Is.LessThanOrEqualTo(WideButtonWidthPx));
                Assert.That(knob.Top, Is.GreaterThanOrEqualTo(0f));
                Assert.That(knob.Bottom, Is.LessThanOrEqualTo(ReferenceButtonHeightPx));
            }

            var topKnob = layout.Knobs[0];
            var bottomKnob = layout.Knobs[1];
            Assert.That(topKnob.Top, Is.LessThan(layout.Bar.Top), "the top knob sticks out above the bar");
            Assert.That(bottomKnob.Bottom, Is.GreaterThan(layout.Bar.Bottom), "the bottom knob sticks out below the bar");
        }

        [Test]
        public void Bar_IsCentredVertically()
        {
            var layout = BoneGeometry.Layout(WideButtonWidthPx, ReferenceButtonHeightPx);
            Assert.That(layout.Bar.Top, Is.EqualTo(ReferenceButtonHeightPx - layout.Bar.Bottom).Within(0.01f));
        }

        [Test]
        public void TapTarget_IsTheFullButtonRect_NotJustTheBar()
        {
            var tap = BoneGeometry.TapRect(WideButtonWidthPx, ReferenceButtonHeightPx);
            Assert.That(tap.Left, Is.EqualTo(0f));
            Assert.That(tap.Top, Is.EqualTo(0f));
            Assert.That(tap.Right, Is.EqualTo(WideButtonWidthPx));
            Assert.That(tap.Bottom, Is.EqualTo(ReferenceButtonHeightPx));
        }
    }
}
