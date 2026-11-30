using System.Linq;
using Doggiehood.Core.Debugging;
using Doggiehood.Core.Ui;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #910: the debug performance readout overlay
    /// (docs/specs/ui/debug-performance-readout.md) — hidden by default, shown and
    /// hidden by its switch, laid out from the approved constants, and display-only:
    /// none of its graphics takes input.
    /// </summary>
    public class PerfReadoutOverlayTests
    {
        private const float SixtyFpsFrame = 1f / 60f;
        private const long Triangles = 184320;
        private const long DrawCalls = 142;
        private const long TextureBytes = 101088666;

        private GameObject canvasHost;
        private PerfReadoutOverlay overlay;

        [SetUp]
        public void CreateOverlay()
        {
            canvasHost = new GameObject("ui-canvas", typeof(Canvas));
            canvasHost.AddComponent<UiCanvas>().Configure();
            overlay = PerfReadoutOverlay.Create(canvasHost.transform);
        }

        [TearDown]
        public void Cleanup()
        {
            Object.DestroyImmediate(canvasHost);
        }

        [Test]
        public void TheReadout_StartsHidden()
        {
            Assert.That(overlay.Visible, Is.False);
            Assert.That(overlay.PanelRect.gameObject.activeInHierarchy, Is.False);
        }

        [Test]
        public void SetVisible_ShowsAndHidesTheOverlay()
        {
            overlay.SetVisible(true);
            Assert.That(overlay.Visible, Is.True);
            Assert.That(overlay.PanelRect.gameObject.activeInHierarchy, Is.True);

            overlay.SetVisible(false);
            Assert.That(overlay.Visible, Is.False);
            Assert.That(overlay.PanelRect.gameObject.activeInHierarchy, Is.False);
        }

        [Test]
        public void TheRows_AreLabelledInTheApprovedOrder()
        {
            var labels = Enumerable.Range(0, PerfReadoutLayout.RowCount).Select(overlay.LabelText).ToArray();

            Assert.That(labels, Is.EqualTo(PerfReadoutFormatter.RowLabels));
        }

        [Test]
        public void Tick_WritesTheFormattedStats_IntoEachRow()
        {
            overlay.SetVisible(true);
            for (var i = 0; i < 60; i++)
            {
                overlay.Tick(SixtyFpsFrame, Triangles, DrawCalls, TextureBytes);
            }

            Assert.That(overlay.ValueText(0), Is.EqualTo("60 fps · worst 17 ms"));
            Assert.That(overlay.ValueText(1), Is.EqualTo("184,320 tris"));
            Assert.That(overlay.ValueText(2), Is.EqualTo("142 calls"));
            Assert.That(overlay.ValueText(3), Is.EqualTo("96.4 MB"));
        }

        [Test]
        public void TheText_RefreshesOnAnIntervalNotEveryFrame()
        {
            overlay.SetVisible(true);
            overlay.Tick(SixtyFpsFrame, Triangles, DrawCalls, TextureBytes);
            var first = overlay.ValueText(1);

            overlay.Tick(SixtyFpsFrame, Triangles + 1, DrawCalls, TextureBytes);

            Assert.That(overlay.ValueText(1), Is.EqualTo(first),
                "a frame well inside the refresh interval leaves the digits steady");
        }

        [Test]
        public void ThePanel_IsPinnedBottomRightAtTheApprovedSize()
        {
            var rect = overlay.PanelRect;

            Assert.That(rect.anchorMin, Is.EqualTo(new Vector2(1f, 0f)));
            Assert.That(rect.anchorMax, Is.EqualTo(new Vector2(1f, 0f)));
            Assert.That(rect.pivot, Is.EqualTo(new Vector2(1f, 0f)));
            Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(PerfReadoutLayout.WidthPx, PerfReadoutLayout.HeightPx)));
            Assert.That(rect.anchoredPosition,
                Is.EqualTo(new Vector2(-PerfReadoutLayout.MarginRightPx, PerfReadoutLayout.MarginBottomPx)));
        }

        [Test]
        public void Invariant_TheReadoutNeverConsumesInput_NoGraphicIsARaycastTarget()
        {
            Assert.That(overlay.Graphics, Is.Not.Empty);
            foreach (var graphic in overlay.Graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False,
                    graphic.name + " must not be a raycast target, so a drag over the readout still pans the camera");
            }

            Assert.That(overlay.GetComponentsInChildren<Button>(true), Is.Empty, "display-only: nothing on it is tappable");
            Assert.That(overlay.GetComponentsInChildren<Selectable>(true), Is.Empty);
        }

        [Test]
        public void Invariant_TheReadoutDrawsBeneathEveryModal_ItIsTheCanvasFirstChild()
        {
            var later = new GameObject("a-modal", typeof(RectTransform));
            later.transform.SetParent(canvasHost.transform, false);
            var secondOverlay = PerfReadoutOverlay.Create(canvasHost.transform);

            Assert.That(secondOverlay.transform.GetSiblingIndex(), Is.EqualTo(0));
            Assert.That(later.transform.GetSiblingIndex(), Is.GreaterThan(secondOverlay.transform.GetSiblingIndex()));
        }

        [Test]
        public void ThePanel_FitsItsRowsAndRowsStayInsideThePanel()
        {
            var panelSize = overlay.PanelRect.sizeDelta;
            var rowCount = 0;
            foreach (RectTransform child in overlay.PanelRect)
            {
                if (!child.name.StartsWith("Row-"))
                {
                    continue;
                }

                rowCount++;
                Assert.That(child.anchoredPosition.x + child.sizeDelta.x + PerfReadoutLayout.PaddingPx,
                    Is.LessThanOrEqualTo(panelSize.x + 0.01f));
                Assert.That(-child.anchoredPosition.y + child.sizeDelta.y + PerfReadoutLayout.PaddingPx,
                    Is.LessThanOrEqualTo(panelSize.y + 0.01f));
            }

            Assert.That(rowCount, Is.EqualTo(PerfReadoutLayout.RowCount));
        }
    }
}
