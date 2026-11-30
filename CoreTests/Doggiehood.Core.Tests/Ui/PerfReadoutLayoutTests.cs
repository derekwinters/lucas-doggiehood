using Doggiehood.Core.Ui;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Ui
{
    /// <summary>
    /// #910: the debug performance readout's approved geometry
    /// (docs/specs/ui/debug-performance-readout.md): its derived height, its
    /// bottom-right placement, and the invariant that it never covers an
    /// interactive HUD element or the conversation panel.
    /// </summary>
    public class PerfReadoutLayoutTests
    {
        private const float ReferenceWidthPx = 1920f;
        private const float ReferenceHeightPx = 1200f;

        // The HUD stand-ins the wireframe mockup draws at the 1920x1200 reference
        // (docs/specs/ui/mockups/debug-performance-readout.html). Each is
        // (left, top, width, height) in reference pixels, top-left origin.
        private static readonly PerfRect Gear = new PerfRect(1920f - 32f - 88f, 32f, 88f, 88f);
        private static readonly PerfRect Chip = new PerfRect(1920f - 152f - 260f, 32f, 260f, 88f);
        private static readonly PerfRect Countdown = new PerfRect(1920f - 448f - 200f, 44f, 200f, 64f);
        private static readonly PerfRect ToastLane = new PerfRect(36f, 32f, 1080f, 88f);
        private static readonly PerfRect ConversationPanel = new PerfRect(440f, 1200f - 64f - 210f, 1040f, 210f);

        [Test]
        public void TheHeight_IsDerivedFromRowsGapsAndPadding_NotTyped()
        {
            var expected = PerfReadoutLayout.RowCount * PerfReadoutLayout.RowHeightPx
                + (PerfReadoutLayout.RowCount - 1) * PerfReadoutLayout.RowGapPx
                + 2f * PerfReadoutLayout.PaddingPx;

            Assert.That(PerfReadoutLayout.HeightPx, Is.EqualTo(expected));
        }

        [Test]
        public void TheApprovedConstants_AreTheWireframesNumbers()
        {
            Assert.That(PerfReadoutLayout.Anchor, Is.EqualTo(PerfReadoutAnchor.BottomRight));
            Assert.That(PerfReadoutLayout.MarginRightPx, Is.EqualTo(36f));
            Assert.That(PerfReadoutLayout.MarginBottomPx, Is.EqualTo(32f));
            Assert.That(PerfReadoutLayout.WidthPx, Is.EqualTo(380f));
            Assert.That(PerfReadoutLayout.PaddingPx, Is.EqualTo(20f));
            Assert.That(PerfReadoutLayout.RowCount, Is.EqualTo(4));
            Assert.That(PerfReadoutLayout.RowHeightPx, Is.EqualTo(44f));
            Assert.That(PerfReadoutLayout.RowGapPx, Is.EqualTo(4f));
            Assert.That(PerfReadoutLayout.HeightPx, Is.EqualTo(228f));
            Assert.That(PerfReadoutLayout.BackgroundAlpha, Is.EqualTo(0.78f));
            Assert.That(PerfReadoutLayout.LabelFontPx, Is.EqualTo(24));
            Assert.That(PerfReadoutLayout.ValueFontPx, Is.EqualTo(24));
        }

        [Test]
        public void TheReadout_PinsToTheBottomRightCorner()
        {
            var rect = PerfReadoutLayout.RectAt(ReferenceWidthPx, ReferenceHeightPx);

            Assert.That(rect.Right, Is.EqualTo(ReferenceWidthPx - PerfReadoutLayout.MarginRightPx));
            Assert.That(rect.Bottom, Is.EqualTo(ReferenceHeightPx - PerfReadoutLayout.MarginBottomPx));
            Assert.That(rect.Width, Is.EqualTo(PerfReadoutLayout.WidthPx));
            Assert.That(rect.Height, Is.EqualTo(PerfReadoutLayout.HeightPx));
        }

        [Test]
        public void Invariant_TheReadoutNeverCoversAnInteractiveHudElement()
        {
            var rect = PerfReadoutLayout.RectAt(ReferenceWidthPx, ReferenceHeightPx);

            Assert.That(rect.Intersects(Gear), Is.False, "gear");
            Assert.That(rect.Intersects(Chip), Is.False, "currency chip");
            Assert.That(rect.Intersects(Countdown), Is.False, "next-quest countdown");
            Assert.That(rect.Intersects(ToastLane), Is.False, "toast lane");
            Assert.That(rect.Intersects(ConversationPanel), Is.False, "conversation panel");
        }

        [Test]
        public void Invariant_TheWidthIsCappedSoTheLeftEdgeClearsTheConversationPanel()
        {
            var rect = PerfReadoutLayout.RectAt(ReferenceWidthPx, ReferenceHeightPx);

            Assert.That(rect.Left, Is.GreaterThan(ConversationPanel.Right));
        }

        [Test]
        public void TheReadout_StaysInsideTheScreen()
        {
            var rect = PerfReadoutLayout.RectAt(ReferenceWidthPx, ReferenceHeightPx);

            Assert.That(rect.Left, Is.GreaterThanOrEqualTo(0f));
            Assert.That(rect.Top, Is.GreaterThanOrEqualTo(0f));
            Assert.That(rect.Right, Is.LessThanOrEqualTo(ReferenceWidthPx));
            Assert.That(rect.Bottom, Is.LessThanOrEqualTo(ReferenceHeightPx));
        }

        [Test]
        public void RowTop_StacksTheRowsFromThePaddingDown()
        {
            Assert.That(PerfReadoutLayout.RowTopPx(0), Is.EqualTo(PerfReadoutLayout.PaddingPx));
            Assert.That(PerfReadoutLayout.RowTopPx(1),
                Is.EqualTo(PerfReadoutLayout.PaddingPx + PerfReadoutLayout.RowHeightPx + PerfReadoutLayout.RowGapPx));
            Assert.That(PerfReadoutLayout.RowTopPx(PerfReadoutLayout.RowCount - 1) + PerfReadoutLayout.RowHeightPx
                + PerfReadoutLayout.PaddingPx, Is.EqualTo(PerfReadoutLayout.HeightPx));
        }

        [Test]
        public void TheWidestLine_FitsItsRow_AtTheSpecifiedFontAndWidth()
        {
            // The wireframe's FPS row wrapped onto a second line (#910): the value
            // text did not fit the row. A monospace-style estimate (the readout uses
            // tabular figures) must leave the widest expected line room to spare.
            const string widest = "58 fps · worst 24 ms";
            const string widestLabel = "Texture mem";

            Assert.That(PerfReadoutLayout.EstimatedRowTextWidthPx("FPS", widest, PerfReadoutLayout.LabelFontPx, PerfReadoutLayout.ValueFontPx),
                Is.LessThan(PerfReadoutLayout.RowContentWidthPx));
            Assert.That(PerfReadoutLayout.EstimatedRowTextWidthPx(widestLabel, "96.4 MB", PerfReadoutLayout.LabelFontPx, PerfReadoutLayout.ValueFontPx),
                Is.LessThan(PerfReadoutLayout.RowContentWidthPx));
        }
    }
}
