using Doggiehood.Core.Debugging;
using Doggiehood.Core.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #910: the debug performance readout — a small flat panel pinned to the
    /// bottom-right corner showing frames per second (with the worst frame in the
    /// window), triangles, draw calls and texture memory, so the art budget can be
    /// measured on a real phone (docs/specs/ui/debug-performance-readout.md).
    ///
    /// <para><b>Display-only and non-modal.</b> It has no scrim, does not register
    /// with <c>ModalInputGate</c>, and none of its graphics is a raycast target, so
    /// a drag that starts over it still pans the camera. It is switched on and off
    /// only from the Settings Debug pane's Perf sub-tab
    /// (<see cref="SettingsPanel"/>), starts hidden, and is never saved.</para>
    ///
    /// <para>Thin wiring: the rolling window and every string are Core
    /// (<see cref="FrameTimeWindow"/>, <see cref="PerfReadoutFormatter"/>), and the
    /// geometry is <see cref="PerfReadoutLayout"/>; this only samples the engine and
    /// draws.</para>
    /// </summary>
    public sealed class PerfReadoutOverlay : MonoBehaviour
    {
        /// <summary>How often the text is rewritten, in seconds. Frames feed the
        /// window every update; the text refreshes slower so digits are readable
        /// instead of a blur.</summary>
        public const float TextRefreshIntervalSeconds = 0.25f;

        private const float OutlineThicknessPx = PerfReadoutLayout.OutlinePx;
        private const string LabelFontResource = "DejaVuSans";

        // The tuning menu's utilitarian dev palette (dark panel, light text) —
        // deliberately not Candy Cottage (docs/specs/ui/debug-performance-readout.md).
        private static readonly Color PanelColor = new Color(0x33 / 255f, 0x30 / 255f, 0x2B / 255f, PerfReadoutLayout.BackgroundAlpha);
        private static readonly Color OutlineColor = new Color32(0x6D, 0x67, 0x5C, 0xFF);
        private static readonly Color LabelColor = new Color32(0xC9, 0xC3, 0xB6, 0xFF);
        private static readonly Color ValueColor = new Color32(0xF4, 0xF1, 0xEA, 0xFF);

        private static Font labelFont;

        private readonly FrameTimeWindow window = new FrameTimeWindow(FrameTimeWindow.DefaultSpanSeconds);
        private readonly PerfStatsSampler sampler = new PerfStatsSampler();
        private readonly Text[] valueTexts = new Text[PerfReadoutLayout.RowCount];
        private readonly Text[] labelTexts = new Text[PerfReadoutLayout.RowCount];
        private RectTransform panelRect;
        private GameObject panelRoot;
        private float sinceTextRefresh;

        /// <summary>Builds the overlay under <paramref name="parent"/> (the shared
        /// <see cref="UiCanvas"/>) as its <b>first</b> sibling, so it draws beneath
        /// every modal and its scrim. Starts hidden.</summary>
        public static PerfReadoutOverlay Create(Transform parent)
        {
            // A UI host needs a RectTransform from the start: a plain GameObject has a
            // Transform, which cannot be cast to RectTransform later.
            var host = new GameObject("PerfReadoutOverlay", typeof(RectTransform));
            host.transform.SetParent(parent, false);
            Stretch((RectTransform)host.transform, 0f);
            host.transform.SetAsFirstSibling();
            var overlay = host.AddComponent<PerfReadoutOverlay>();
            overlay.Init();
            return overlay;
        }

        public bool Visible => panelRoot != null && panelRoot.activeSelf;

        public RectTransform PanelRect => panelRect;

        /// <summary>The value text of one row (0 = FPS ... 3 = Texture mem).</summary>
        public string ValueText(int row) => valueTexts[row].text;

        /// <summary>The label text of one row.</summary>
        public string LabelText(int row) => labelTexts[row].text;

        /// <summary>Every graphic the overlay owns, for the "never consumes input"
        /// invariant to be asserted over.</summary>
        public Graphic[] Graphics => GetComponentsInChildren<Graphic>(true);

        /// <summary>Builds the panel hierarchy. Starts hidden; a fresh overlay is
        /// built each launch, so nothing persists.</summary>
        public void Init()
        {
            Build();
            panelRoot.SetActive(false);
        }

        /// <summary>Shows or hides the readout. Turning it on starts a fresh window
        /// and the engine counters; turning it off stops them.</summary>
        public void SetVisible(bool visible)
        {
            if (panelRoot == null || panelRoot.activeSelf == visible)
            {
                return;
            }

            panelRoot.SetActive(visible);
            if (visible)
            {
                window.Clear();
                sinceTextRefresh = TextRefreshIntervalSeconds;
                sampler.Start();
            }
            else
            {
                sampler.Stop();
            }
        }

        /// <summary>Feeds one frame and, when the refresh interval has passed,
        /// rewrites the text. Called by Update; EditMode tests call it directly with
        /// chosen numbers so no frame has to elapse.</summary>
        public void Tick(float frameSeconds, long triangles, long drawCalls, long textureBytes)
        {
            window.Add(frameSeconds);
            sinceTextRefresh += frameSeconds;
            if (sinceTextRefresh < TextRefreshIntervalSeconds)
            {
                return;
            }

            sinceTextRefresh = 0f;
            var lines = PerfReadoutFormatter.Lines(
                window.AverageFps, window.WorstFrameMs, triangles, drawCalls, textureBytes);
            for (var i = 0; i < lines.Length; i++)
            {
                valueTexts[i].text = lines[i];
            }
        }

        private void Update()
        {
            if (!Visible)
            {
                return;
            }

            Tick(Time.unscaledDeltaTime, sampler.Triangles, sampler.DrawCalls, sampler.TextureBytes);
        }

        private void OnDestroy()
        {
            sampler.Stop();
        }

        private void Build()
        {
            var host = (RectTransform)transform;
            panelRoot = new GameObject("PerfReadoutPanel", typeof(RectTransform));
            panelRoot.transform.SetParent(host, false);
            panelRect = (RectTransform)panelRoot.transform;
            panelRect.anchorMin = new Vector2(1f, 0f);
            panelRect.anchorMax = new Vector2(1f, 0f);
            panelRect.pivot = new Vector2(1f, 0f);
            panelRect.sizeDelta = new Vector2(PerfReadoutLayout.WidthPx, PerfReadoutLayout.HeightPx);
            panelRect.anchoredPosition = new Vector2(-PerfReadoutLayout.MarginRightPx, PerfReadoutLayout.MarginBottomPx);

            var outline = panelRoot.AddComponent<Image>();
            outline.color = OutlineColor;
            outline.sprite = CandyChromeUgui.RoundedSprite(PerfReadoutLayout.RadiusPx);
            outline.type = Image.Type.Sliced;
            outline.raycastTarget = false;

            var fillRect = NewRect("Fill", panelRect);
            Stretch(fillRect, OutlineThicknessPx);
            var fill = fillRect.gameObject.AddComponent<Image>();
            fill.color = PanelColor;
            fill.sprite = CandyChromeUgui.RoundedSprite(PerfReadoutLayout.RadiusPx - OutlineThicknessPx);
            fill.type = Image.Type.Sliced;
            fill.raycastTarget = false;

            var labels = PerfReadoutFormatter.RowLabels;
            for (var i = 0; i < PerfReadoutLayout.RowCount; i++)
            {
                BuildRow(i, labels[i]);
            }
        }

        private void BuildRow(int index, string label)
        {
            var row = NewRect("Row-" + label, panelRect);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(0f, 1f);
            row.pivot = new Vector2(0f, 1f);
            row.sizeDelta = new Vector2(PerfReadoutLayout.RowContentWidthPx, PerfReadoutLayout.RowHeightPx);
            row.anchoredPosition = new Vector2(PerfReadoutLayout.PaddingPx, -PerfReadoutLayout.RowTopPx(index));

            var labelRect = NewRect("Label", row);
            // The label hugs the left edge and the value the right; both span the
            // row so neither text is ever clipped to half of it (the FPS value is the
            // longest line), and the inner gap keeps them apart.
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            labelTexts[index] = AddText(labelRect, label, PerfReadoutLayout.LabelFontPx, TextAnchor.MiddleLeft, LabelColor);

            var valueRect = NewRect("Value", row);
            valueRect.anchorMin = Vector2.zero;
            valueRect.anchorMax = Vector2.one;
            valueRect.offsetMin = new Vector2(PerfReadoutLayout.RowInnerGapPx, 0f);
            valueRect.offsetMax = Vector2.zero;
            valueTexts[index] = AddText(valueRect, string.Empty, PerfReadoutLayout.ValueFontPx, TextAnchor.MiddleRight, ValueColor);
        }

        private static Text AddText(RectTransform rect, string value, int fontPx, TextAnchor anchor, Color color)
        {
            var text = rect.gameObject.AddComponent<Text>();
            text.text = value;
            text.fontSize = fontPx;
            text.alignment = anchor;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            if (labelFont == null)
            {
                labelFont = Resources.Load<Font>(LabelFontResource);
            }

            text.font = labelFont;
            return text;
        }

        private static RectTransform NewRect(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rect, float insetPx)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(insetPx, insetPx);
            rect.offsetMax = new Vector2(-insetPx, -insetPx);
        }
    }
}
