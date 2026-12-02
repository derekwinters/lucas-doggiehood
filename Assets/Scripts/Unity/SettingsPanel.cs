using System;
using System.Collections.Generic;
using Doggiehood.Core.Debugging;
using Doggiehood.Core.Diagnostics;
using Doggiehood.Core.Ui;
using Doggiehood.Core.World;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity
{
    /// <summary>
    /// The in-game Settings panel (#219): a centered panel over a dim scrim
    /// with a sidebar tab rail and a content pane, opened from the HUD gear.
    /// The About tab shows the build version (also the 10-tap Debug unlock
    /// target); the Debug tab is hidden until unlocked and hosts on-device
    /// toggles — the first drives the existing
    /// <see cref="WorldBuilder.ForceFencesVisible"/> seam (#152).
    ///
    /// This is thin wiring: the unlock gesture and the toggle registry are
    /// engine-free <see cref="Doggiehood.Core.Debugging"/> Core logic, and all
    /// layout numbers are the approved wireframe's named constants
    /// (docs/specs/ui/settings.md, #161/#218), asserted by EditMode tests.
    /// Built under the #256 <see cref="UiCanvas"/> CanvasScaler so each px
    /// constant keeps a fixed on-screen meaning across tablet sizes.
    ///
    /// Its chrome is the shared "Candy Cottage" direction (#298/#65): the panel,
    /// tabs, close button, debug rows, add-coins action and switch are drawn by
    /// <see cref="CandyChromeUgui"/> — thick Ink outlines, flat hard
    /// drop-shadows, rounded/pill shapes and the shared palette
    /// (docs/specs/ui/shared-components.md) — with the wireframe layout unchanged.
    /// The chrome is procedural and device-safe (no raster art; only the
    /// always-included <c>UI/Default</c> shader plus the bundled font, #291).
    ///
    /// The Debug pane itself is sub-tabbed (#716): a horizontal bar of
    /// <see cref="DebugSubTabRoster"/> groups across the top of the pane, one
    /// group's rows on screen at a time. It replaced a flat list that fit exactly
    /// five rows and already had five, so a sixth would have rendered off the
    /// panel over the scrim. Each group's capacity is computed by the engine-free
    /// <see cref="SettingsDebugPaneMetrics"/>, never counted by eye.
    /// </summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        // --- Layout constants from the approved #218 wireframe ---
        public const float SettingsPanelWidthPx = 1400f;
        public const float SettingsPanelHeightPx = 820f;
        public const float SettingsPanelPaddingPx = 48f;
        public const float SidebarWidthPx = 360f;
        public const float SidebarContentGapPx = 40f;
        public const float TabHeightPx = 96f;
        public const float TabGapPx = 16f;
        public const float TabRadiusPx = 24f;
        public const int VersionFontSizePx = 44;
        public const float ToggleTrackWidthPx = 104f;
        public const float ToggleTrackHeightPx = 56f;
        public const float ToggleKnobPx = 44f;
        public const float DebugRowHeightPx = 96f;
        public const float CloseButtonSizePx = 72f;

        // --- Theme tab (#966, settings.md): two equal cards side by side ---
        public const float ThemeCardGapPx = 32f;
        public const float ThemeCardRadiusPx = 28f;
        public const float ThemeCardPaddingPx = 28f;
        public const float ThemeCardTopPx = 96f;               // below the pane heading
        public const float ThemeCardHeightPx = 380f;
        public const float ThemePreviewButtonWidthPx = 220f;   // sample button, drawn in the card's theme
        public const float ThemePreviewButtonHeightPx = 72f;
        public const float ThemePreviewTagWidthPx = 190f;      // sample name tag
        public const float ThemePreviewTagHeightPx = 48f;
        public const float ThemePreviewGapPx = 24f;
        public const float ThemeCardNameTopPx = 220f;
        public const int ThemeHeadingFontSizePx = 52;
        public const int ThemeCardNameFontSizePx = 40;
        public const int ThemeCardSelectedFontSizePx = 26;
        public const int ThemePreviewFontSizePx = 30;

        // --- #286: the Debug-tab "Add coins" action ---
        // Grant amount is a named constant (#161); the wireframe's single
        // gold action is "+100" (docs/specs/ui/settings.md mockup).
        public const int DebugAddCoinsAmount = 100;
        public const float DebugRowGapPx = 20f;       // mockup .drow margin-bottom
        public const float DebugActionWidthPx = 200f; // graybox width for the gold action pill
        public const float DebugActionHeightPx = 72f; // mockup .action height

        // --- #716: the Debug pane's own sub-tab bar ---
        // The Debug pane was a single flat list that fit exactly five rows — and
        // it had five, so the next one hung off the panel over the scrim. The
        // approved wireframe splits the rows into named groups behind a small
        // horizontal bar at the top of the pane. Every value below is reused from
        // a metric this pane already uses; none is invented
        // (docs/specs/ui/settings.md, #161).
        public const float DebugSubTabHeightPx = DebugActionHeightPx; // the pill height the pane already uses
        public const float DebugSubTabGapPx = TabGapPx;               // the outer tab gap, one level in
        public const float DebugSubTabRadiusPx = TabRadiusPx;         // the outer tab shape, one level in
        public const float DebugSubTabBarGapPx = DebugRowGapPx;       // one row-gap above the first row

        // Type sizes read off the mockup CSS (#161 — no inline literals).
        private const int TitleFontSizePx = 52;
        private const int AppNameFontSizePx = 64;
        private const int TaglineFontSizePx = 26;
        private const int VersionCaptionFontSizePx = 22;
        private const int TabFontSizePx = 36;
        private const int CloseGlyphFontSizePx = 38;
        private const int DebugRowLabelFontSizePx = 34;
        private const int DebugRowSubtitleFontSizePx = 20;
        private const int DebugActionFontSizePx = 30; // mockup .action font-size
        private const float KnobInsetPx = 6f;

        // --- Candy Cottage chrome corner radii (#298) ---
        // Panel/pill radii come from the shared baseline (CandyChromeUgui:
        // PanelRadiusPx / PillRadiusPx). These two are the wireframe mockup's own
        // corner radii, transcribed off mockups/settings.html (#161 — no invented
        // values): the content pane and each debug row. The sidebar tabs keep
        // their locked wireframe corner radius (TabRadiusPx = 24).
        private const float PaneRadiusPx = 28f;      // mockup .pane border-radius
        private const float DebugRowRadiusPx = 22f;  // mockup .drow border-radius

        // --- Display strings ---
        private const string TitleText = "Settings";
        private const string AppNameText = "Doggiehood";
        private const string TaglineText = "Designed by Lucas";
        private const string AboutTabText = "About";
        private const string DebugTabText = "Debug";
        private const string ThemeTabText = "Theme";
        private const string ThemeHeadingText = "Theme";
        private const string ThemeSelectedText = "Selected";
        private const string ThemePreviewButtonText = "Play";
        private const string ThemePreviewTagText = "Biscuit";
        private const string VersionCaptionText = "Version";
        private const string CloseGlyphText = "✕"; // ✕
        private const string FenceRowLabelText = "Show backyard fences";
        private const string FenceRowSubtitleText = "Drives WorldBuilder.ForceFencesVisible (#152)";
        private const string AddCoinsRowLabelText = "Add coins";
        private const string AddCoinsRowSubtitleText = "Grant coins to test expansion (#286)";
        // ASCII "+" — the bundled UI font (DejaVu Sans, #291) does not carry the
        // mockup's fullwidth plus (U+FF0B), so it would draw nothing in the build.
        private const string AddCoinsGlyph = "+";
        // #457: the Debug-tab "Refresh quests now" action — a one-shot pill styled
        // like Add coins. ASCII-only glyph for the same bundled-font reason.
        private const string RefreshQuestsRowLabelText = "Refresh quests now";
        private const string RefreshQuestsRowSubtitleText = "Force new-quest randomization, skip the hourly timer (#457)";
        private const string RefreshQuestsGlyph = "Go";
        // #611: the debug-colours row — a toggle (like the fence switch) that
        // paints the ground and camera backstop in loud, distinct debug colours.
        // #716 groups it onto the Visuals & Tools sub-tab.
        private const string DebugColorsRowLabelText = "Show debug element colors";
        private const string DebugColorsRowSubtitleText = "Paint ground vs. backstop distinctly to find the seam (#611)";
        // #622: the tuning-menu row — the entry point to the balance tuning
        // menu (docs/specs/ui/debug-tuning-menu.md). Built like every other
        // Debug row, in every build, behind the 10-tap unlock alone (#656).
        // ASCII-only pill glyph for the same bundled-font reason as Add coins.
        private const string TuneBalanceRowLabelText = "Tune balance…";
        private const string TuneBalanceRowSubtitleText = "Live sliders over TuningConfig (#622)";
        private const string TuneBalanceGlyph = "Open";
        // #692: the two bug-report rows — one-shot actions styled exactly like
        // Add coins, grouped onto the #716 Reports sub-tab. ASCII-only pill
        // glyphs for the same bundled-font reason (#291).
        private const string CopyBugReportRowLabelText = "Copy bug report";
        private const string CopyBugReportRowSubtitleText = "Whole-game debug snapshot to the clipboard (#692)";
        private const string CopyBugReportGlyph = "Copy";
        private const string SaveBugReportRowLabelText = "Save bug report";
        private const string SaveBugReportRowSubtitleText = "Same snapshot to a file on this device (#692)";
        private const string SaveBugReportGlyph = "Save";
        private const string ShareBugReportRowLabelText = "Share bug report";
        private const string ShareBugReportRowSubtitleText = "Same snapshot to the Android share sheet (#695)";
        private const string ShareBugReportGlyph = "Share";

        // #910: the Perf sub-tab's two rows. Pill copy stays ASCII-only like the rows above.
        private const string PerfReadoutRowLabelText = "Show performance readout";
        private const string PerfReadoutRowSubtitleText = "FPS, triangles, draw calls, texture memory (#910)";
        private const string FillLotsRowLabelText = "Fill lots with level-4 houses";
        private const string FillLotsRowSubtitleText = "Preview only: never touches the save (#910)";
        private const string FillLotsGlyph = "Fill";

        /// <summary>#716: each neighbouring pair of sub-tab pills shares one
        /// <see cref="DebugSubTabGapPx"/>, so each pill gives up half of it.</summary>
        private const float SubTabGapShare = 0.5f;

        /// <summary>#716: the sub-tab the Debug pane opens on.</summary>
        private const DebugSubTab DefaultDebugSubTab = DebugSubTab.General;

        /// <summary>Debug-toggle registry key for the first on-device toggle,
        /// the show/hide backyard fences switch (#152).</summary>
        public const string FenceToggleKey = "show-backyard-fences";

        /// <summary>Debug-toggle registry key for the #611 diagnostic switch that
        /// paints the ground plane and camera backstop in loud, distinct debug
        /// colours so the bottom-of-screen "border" element is identifiable.</summary>
        public const string DebugColorsToggleKey = "show-debug-element-colors";

        /// <summary>#910: debug-toggle registry key for the performance readout
        /// switch. Off at every launch and never saved — the registry is
        /// in-memory.</summary>
        public const string PerfReadoutToggleKey = DebugSubTabRoster.ShowPerformanceReadoutRow;

        // --- Palette (#966) ---
        // Every chrome fill is the active theme's paint for a named element
        // (UiElement, docs/specs/world/art-style.md). Only the scrim (the
        // shared 46% ink dim) is not themed.
        private static readonly Color ScrimColor = new Color(46f / 255f, 42f / 255f, 38f / 255f, 0.46f);

        private GameState state;
        private DebugUnlockGesture gesture;
        private DebugToggleRegistry toggles;

        private GameObject content;
        private RectTransform panelRect;
        private RectTransform scrimRect;
        private RectTransform sidebarRect;
        private RectTransform aboutTabRect;
        private RectTransform debugTabRect;
        private RectTransform themeTabRect;
        private RectTransform themePaneRect;
        private readonly Dictionary<UiThemeId, RectTransform> themeCardRects =
            new Dictionary<UiThemeId, RectTransform>();
        private readonly Dictionary<UiThemeId, ThemedElement> themeCardThemed =
            new Dictionary<UiThemeId, ThemedElement>();
        private readonly Dictionary<UiThemeId, Text> themeCardSelectedLabels =
            new Dictionary<UiThemeId, Text>();
        private RectTransform closeButtonRect;
        private RectTransform aboutPaneRect;
        private RectTransform contentPaneRect;
        private RectTransform debugPaneRect;
        private RectTransform debugSubTabBarRect;
        private readonly Dictionary<DebugSubTab, RectTransform> subTabRects =
            new Dictionary<DebugSubTab, RectTransform>();
        private readonly Dictionary<DebugSubTab, RectTransform> subTabGroupRects =
            new Dictionary<DebugSubTab, RectTransform>();
        private readonly Dictionary<string, RectTransform> debugRowRects =
            new Dictionary<string, RectTransform>();
        private readonly List<string> builtDebugRowKeys = new List<string>();
        private DebugSubTab activeDebugSubTab = DefaultDebugSubTab;
        private RectTransform fenceToggleRect;
        private Image fenceToggleImage;
        private RectTransform fenceKnobRect;
        private RectTransform addCoinsRowRect;
        private RectTransform addCoinsButtonRect;
        private RectTransform refreshQuestsRowRect;
        private RectTransform refreshQuestsButtonRect;
        private RectTransform debugColorsRowRect;
        private Image debugColorsToggleImage;
        private RectTransform debugColorsToggleRect;
        private RectTransform debugColorsKnobRect;
        private RectTransform tuneBalanceRowRect;
        private RectTransform tuneBalanceButtonRect;
        private RectTransform copyBugReportRowRect;
        private RectTransform copyBugReportButtonRect;
        private RectTransform saveBugReportRowRect;
        private RectTransform saveBugReportButtonRect;
        private RectTransform shareBugReportRowRect;
        private RectTransform shareBugReportButtonRect;
        private RectTransform perfReadoutRowRect;
        private Image perfReadoutToggleImage;
        private RectTransform perfReadoutKnobRect;
        private RectTransform fillLotsRowRect;
        private RectTransform fillLotsButtonRect;
        private Text versionLabel;

        /// <summary>Rebuild hook the bootstrap wires so a fence-toggle flip
        /// actually rebuilds the world (fences show/hide on a live build).</summary>
        public Action WorldRebuild { get; set; }

        /// <summary>#611: refresh hook the bootstrap wires so a debug-colors-toggle
        /// flip repaints the ground plane and reconfigures the camera backstop on
        /// the live build, so the colour swap is visible on-device without a
        /// restart (the analogue of <see cref="WorldRebuild"/> for the fence
        /// toggle).</summary>
        public Action DebugColorsRefresh { get; set; }

        /// <summary>#622: raised by the "Tune balance…" Debug row. The bootstrap
        /// wires it to <see cref="TuningMenuOverlay.Open"/>, which layers the
        /// tuning panel OVER this still-open Settings panel — the row opens a
        /// sub-panel, it does not navigate away
        /// (docs/specs/ui/debug-tuning-menu.md).</summary>
        public Action TuneBalanceRequested { get; set; }

        /// <summary>#910: raised with the new state when the "Show performance
        /// readout" switch flips. The bootstrap wires it to
        /// <see cref="PerfReadoutOverlay.SetVisible"/>; nothing here knows how the
        /// readout is drawn.</summary>
        public Action<bool> PerfReadoutVisibleChanged { get; set; }

        /// <summary>#910: raised by the "Fill lots with level-4 houses" row. The
        /// bootstrap wires it to <see cref="DebugFillDirector.Fill"/>.</summary>
        public Action FillLotsRequested { get; set; }

        /// <summary>#692: supplies the rendered bug-report snapshot. The
        /// bootstrap wires this so the report can include the things only the
        /// live scene knows — the buffered log tail and where each dog is
        /// standing. Left unwired (in a test, or before the bootstrap runs) the
        /// panel still composes a report from the state it holds.</summary>
        public Func<string> BugReportProvider { get; set; }

        /// <summary>#692: raised with an already-assembled confirmation line when
        /// a bug report is copied or saved. The bootstrap wires it to the shared
        /// toast lane (docs/specs/ui/toast.md); nothing here knows what a toast
        /// is.</summary>
        public Action<string> ToastRequested { get; set; }

        /// <summary>#692: the file the last "Save bug report" tap wrote, or null
        /// if none has been saved this session.</summary>
        public string LastSavedBugReportPath { get; private set; }

        /// <summary>#695: where a shared bug report is handed to the OS. Set from
        /// <see cref="BugReportShareTargets.ForThisPlatform"/> at
        /// <see cref="Init"/>, and replaceable so EditMode can assert the whole
        /// path above the seam against a fake target.</summary>
        public IBugReportShareTarget ShareTarget { get; set; }

        /// <summary>#695: the file the last "Share bug report" tap handed to the
        /// share sheet, or null if none has been shared this session.</summary>
        public string LastSharedBugReportPath { get; private set; }

        /// <summary>#695: the one-line summary that travelled beside it.</summary>
        public string LastSharedBugReportSummary { get; private set; }

        /// <summary>#692: the report the last "Copy bug report" tap put on the
        /// clipboard, or null if none has been copied this session. Recorded
        /// because the clipboard itself is not readable everywhere the game runs
        /// — a headless <c>-nographics</c> editor has none — so this is what the
        /// EditMode tests assert the payload against.</summary>
        public string LastCopiedBugReport { get; private set; }

        public RectTransform PanelRect => panelRect;
        public RectTransform ScrimRect => scrimRect;
        public RectTransform SidebarRect => sidebarRect;
        public RectTransform AboutTabRect => aboutTabRect;
        public RectTransform DebugTabRect => debugTabRect;

        /// <summary>#966: the sidebar's Theme tab, between About and Debug.</summary>
        public RectTransform ThemeTabRect => themeTabRect;

        /// <summary>#966: the Theme tab's pane.</summary>
        public RectTransform ThemePaneRect => themePaneRect;

        /// <summary>#966: the tappable card for <paramref name="theme"/> in the
        /// Theme pane.</summary>
        public RectTransform ThemeCardRect(UiThemeId theme)
        {
            return themeCardRects.TryGetValue(theme, out var rect) ? rect : null;
        }

        /// <summary>#966: whether <paramref name="theme"/>'s card is marked as
        /// the active theme.</summary>
        public bool ThemeCardIsSelected(UiThemeId theme)
        {
            return themeCardThemed.TryGetValue(theme, out var themed)
                && themed.Element == UiElement.ThemeCardSelected;
        }

        /// <summary>#966: the "Selected" mark on <paramref name="theme"/>'s card
        /// (shown only on the active card, so the state never rests on colour
        /// alone).</summary>
        public Text ThemeCardSelectedLabel(UiThemeId theme)
        {
            return themeCardSelectedLabels.TryGetValue(theme, out var label) ? label : null;
        }

        /// <summary>#966: how the panel asks for the game to be saved after the
        /// player picks a theme. The bootstrap wires it to the save store;
        /// EditMode tests inject their own so no file is written.</summary>
        public Action<GameState> SaveRequested { get; set; }
        public RectTransform CloseButtonRect => closeButtonRect;
        public RectTransform FenceToggleRect => fenceToggleRect;
        public RectTransform FenceKnobRect => fenceKnobRect;
        public RectTransform AddCoinsRowRect => addCoinsRowRect;
        public RectTransform AddCoinsButtonRect => addCoinsButtonRect;
        public RectTransform RefreshQuestsRowRect => refreshQuestsRowRect;
        public RectTransform RefreshQuestsButtonRect => refreshQuestsButtonRect;
        public RectTransform DebugColorsRowRect => debugColorsRowRect;
        public RectTransform DebugColorsToggleRect => debugColorsToggleRect;
        public RectTransform DebugColorsKnobRect => debugColorsKnobRect;

        /// <summary>#622: the "Tune balance…" Debug row.</summary>
        public RectTransform TuneBalanceRowRect => tuneBalanceRowRect;

        /// <summary>#622: the "Tune balance…" action pill.</summary>
        public RectTransform TuneBalanceButtonRect => tuneBalanceButtonRect;

        /// <summary>#692: the "Copy bug report" Debug row and its action pill.</summary>
        public RectTransform CopyBugReportRowRect => copyBugReportRowRect;

        public RectTransform CopyBugReportButtonRect => copyBugReportButtonRect;

        /// <summary>#695: the "Share bug report" Debug row and its action pill.</summary>
        public RectTransform ShareBugReportRowRect => shareBugReportRowRect;

        public RectTransform ShareBugReportButtonRect => shareBugReportButtonRect;

        /// <summary>#692: the "Save bug report" Debug row and its action pill.</summary>
        public RectTransform SaveBugReportRowRect => saveBugReportRowRect;

        public RectTransform SaveBugReportButtonRect => saveBugReportButtonRect;

        public RectTransform AboutPaneRect => aboutPaneRect;
        public Text VersionLabel => versionLabel;

        /// <summary>The stage surface both tab bodies are built inside.</summary>
        public RectTransform ContentPaneRect => contentPaneRect;

        /// <summary>#716: the Debug tab's body — the box every Debug row must
        /// render inside.</summary>
        public RectTransform DebugPaneRect => debugPaneRect;

        /// <summary>#716: the horizontal sub-tab bar at the top of the Debug
        /// pane.</summary>
        public RectTransform DebugSubTabBarRect => debugSubTabBarRect;

        /// <summary>#716: the Debug sub-tab currently showing its rows.</summary>
        public DebugSubTab ActiveDebugSubTab => activeDebugSubTab;

        /// <summary>#716: the row keys this panel actually builds today — the
        /// roster's <see cref="DebugSubTabRoster.BuiltRows"/>.</summary>
        public IReadOnlyList<string> BuiltDebugRowKeys => builtDebugRowKeys;

        /// <summary>
        /// #716: the Debug pane's geometry, as engine-free Core arithmetic fed by
        /// this panel's own named constants. The flat list's fifth row only fit by
        /// spending the panel's incidental bottom margin, which is why capacity is
        /// computed strictly inside the pane's own box rather than eyeballed.
        /// </summary>
        public static SettingsDebugPaneMetrics DebugPaneMetrics =>
            new SettingsDebugPaneMetrics(
                panelHeightPx: SettingsPanelHeightPx,
                bodyTopInsetPx: BodyTopInset(),
                panelPaddingPx: SettingsPanelPaddingPx,
                paneInsetPx: SettingsPanelPaddingPx,
                rowHeightPx: DebugRowHeightPx,
                rowGapPx: DebugRowGapPx,
                subTabHeightPx: DebugSubTabHeightPx,
                subTabBarGapPx: DebugSubTabBarGapPx);

        /// <summary>#716: how many Debug rows one sub-tab may hold. Derived, never
        /// typed — a group holding one row too many fails the suite instead of
        /// floating a button over the scrim.</summary>
        public static int DebugSubTabRowCapacity => DebugPaneMetrics.RowCapacity;

        /// <summary>#716: one sub-tab's pill in the bar.</summary>
        public RectTransform SubTabRect(DebugSubTab tab)
        {
            RectTransform rect;
            return subTabRects.TryGetValue(tab, out rect) ? rect : null;
        }

        /// <summary>#716: one sub-tab's row list — the container its rows stack
        /// inside, and the container #692's bug-report rows build into.</summary>
        public RectTransform SubTabGroupRect(DebugSubTab tab)
        {
            RectTransform rect;
            return subTabGroupRects.TryGetValue(tab, out rect) ? rect : null;
        }

        /// <summary>#716: the built row for one <see cref="DebugSubTabRoster"/>
        /// key, or <c>null</c> for a row the roster places but this layer does not
        /// build yet (#692's bug-report rows).</summary>
        public RectTransform DebugRowRect(string rowKey)
        {
            RectTransform rect;
            return debugRowRects.TryGetValue(rowKey, out rect) ? rect : null;
        }

        /// <summary>Whether the panel is currently shown.</summary>
        public bool IsOpen => content != null && content.activeSelf;

        /// <summary>Whether the Debug tab has been revealed (unlock gesture).</summary>
        public bool DebugTabVisible => debugTabRect != null && debugTabRect.gameObject.activeSelf;

        /// <summary>Live state of the fence debug toggle.</summary>
        public bool FenceToggleOn => toggles != null && toggles.IsOn(FenceToggleKey);

        /// <summary>Live state of the #611 debug-element-colors toggle.</summary>
        public bool DebugColorsToggleOn => toggles != null && toggles.IsOn(DebugColorsToggleKey);

        /// <summary>#910: live state of the performance readout switch.</summary>
        public bool PerfReadoutToggleOn => toggles != null && toggles.IsOn(PerfReadoutToggleKey);

        public RectTransform PerfReadoutToggleRect => perfReadoutToggleImage != null ? perfReadoutToggleImage.rectTransform : null;
        public RectTransform FillLotsButtonRect => fillLotsButtonRect;

        /// <summary>The engine-free unlock gesture (fresh per session, #219).</summary>
        public DebugUnlockGesture Gesture => gesture;

        /// <summary>The engine-free debug-toggle registry (#219).</summary>
        public DebugToggleRegistry Toggles => toggles;

        /// <summary>
        /// Builds the panel hierarchy under this GameObject (expected to sit
        /// under a <see cref="UiCanvas"/>). <paramref name="state"/> is the
        /// live game state — the Debug tab's "Add coins" action (#286)
        /// deposits into its <see cref="GameState.Wallet"/>, mirroring how
        /// <see cref="HudOverlay"/> takes the state. <paramref name="version"/>
        /// is the build version string (the bootstrap passes
        /// <c>Application.version</c> — release-please owns the value, this
        /// only reads it). The panel starts closed and with the Debug tab
        /// hidden; both reset each session because a fresh panel is built on
        /// launch.
        /// </summary>
        public void Init(GameState state, string version)
        {
            this.state = state;
            // #695: whatever this platform can offer a bug report to — an Android
            // share sheet on the tablet, and nothing in the Editor, where the row
            // falls back to Save bug report's behaviour.
            ShareTarget = BugReportShareTargets.ForThisPlatform();
            gesture = new DebugUnlockGesture();
            toggles = new DebugToggleRegistry();
            toggles.Register(FenceToggleKey, WorldBuilder.ForceFencesVisible);
            toggles.Register(DebugColorsToggleKey, WorldBuilder.ShowDebugElementColors);
            toggles.Register(PerfReadoutToggleKey, false);
            toggles.Changed += OnToggleChanged;

            Build(version);
            content.SetActive(false);
        }

        /// <summary>Shows the panel.</summary>
        public void Open()
        {
            if (content != null)
            {
                content.SetActive(true);
            }
        }

        /// <summary>Hides the panel.</summary>
        public void Close()
        {
            if (content != null)
            {
                content.SetActive(false);
            }
        }

        /// <summary>
        /// Registers a tap on the version label at <paramref name="nowSeconds"/>
        /// (Unity feeds <c>Time.unscaledTimeAsDouble</c>). Ten taps within the
        /// gesture's rolling window reveal the Debug tab.
        /// </summary>
        public void TapVersion(double nowSeconds)
        {
            if (gesture.RegisterTap(nowSeconds) && !DebugTabVisible)
            {
                RevealDebugTab();
            }
        }

        /// <summary>Flips the fence debug toggle (drives the fence seam).</summary>
        public void ToggleFence()
        {
            toggles.Toggle(FenceToggleKey);
        }

        /// <summary>#611: flips the debug-element-colors toggle (drives the
        /// ground/backstop debug-colour seam).</summary>
        public void ToggleDebugColors()
        {
            toggles.Toggle(DebugColorsToggleKey);
        }

        /// <summary>#910: flips the performance readout switch.</summary>
        public void TogglePerfReadout()
        {
            toggles.Toggle(PerfReadoutToggleKey);
        }

        /// <summary>#910: the Perf sub-tab's "Fill lots with level-4 houses"
        /// action. Thin wiring: the plan is Core and the rendering is the scene's
        /// <see cref="DebugFillDirector"/>; the live save is never touched.</summary>
        public void FillLots()
        {
            FillLotsRequested?.Invoke();
        }

        /// <summary>#286: the Debug-tab "Add coins" action — grants
        /// <see cref="DebugAddCoinsAmount"/> coins to the live wallet so
        /// neighborhood expansion can be tested without grinding quests. A
        /// plain action (not a persisted toggle), so it doesn't go through the
        /// bool-only <see cref="DebugToggleRegistry"/>; it deposits straight
        /// through the Core wallet seam. The HUD chip reads the wallet live,
        /// so the new balance shows immediately.</summary>
        public void AddCoins()
        {
            state?.Wallet.Deposit(DebugAddCoinsAmount);
        }

        /// <summary>#457: the Debug-tab "Refresh quests now" action — forces the
        /// new-quest randomization immediately, skipping the hourly refresh timer, so
        /// quest content can be tested without waiting. Thin wiring: the decision
        /// lives in Core (<see cref="Doggiehood.Core.Quests.QuestManager.ForceRefresh"/>),
        /// which runs the same top-up + timestamp-record as a natural rotation but
        /// without the cadence gate. Uses a fresh <see cref="System.Random"/> like
        /// the launch seeding bootstrap, since this entry point has no
        /// caller-supplied one.</summary>
        public void RefreshQuests()
        {
            state?.Quests.ForceRefresh(DateTime.UtcNow, new System.Random());
        }

        private void OnToggleChanged(string key, bool value)
        {
            if (key == FenceToggleKey)
            {
                WorldBuilder.ForceFencesVisible = value;
                SyncFenceToggleVisual(value);
                WorldRebuild?.Invoke();
                return;
            }

            if (key == DebugColorsToggleKey)
            {
                // #611: drive the ground/backstop debug-colour seam, sync the
                // switch visual, and repaint+reconfigure live so the swap shows
                // on-device without a restart.
                WorldBuilder.ShowDebugElementColors = value;
                SyncToggleVisual(debugColorsToggleImage, debugColorsKnobRect, value);
                DebugColorsRefresh?.Invoke();
                return;
            }

            if (key == PerfReadoutToggleKey)
            {
                // #910: show/hide the non-modal readout and sync the switch visual.
                SyncToggleVisual(perfReadoutToggleImage, perfReadoutKnobRect, value);
                PerfReadoutVisibleChanged?.Invoke(value);
            }
        }

        private void RevealDebugTab()
        {
            if (debugTabRect != null)
            {
                debugTabRect.gameObject.SetActive(true);
            }
        }

        private void SelectAbout()
        {
            SetActiveTab(SettingsTab.About);
        }

        private void SelectDebug()
        {
            SetActiveTab(SettingsTab.Debug);
        }

        private void SelectThemeTab()
        {
            SetActiveTab(SettingsTab.Theme);
        }

        private void SetActiveTab(SettingsTab tab)
        {
            if (aboutPaneRect != null)
            {
                aboutPaneRect.gameObject.SetActive(tab == SettingsTab.About);
            }

            if (themePaneRect != null)
            {
                themePaneRect.gameObject.SetActive(tab == SettingsTab.Theme);
            }

            if (debugPaneRect != null)
            {
                debugPaneRect.gameObject.SetActive(tab == SettingsTab.Debug);
            }

            PaintTab(aboutTabRect, tab == SettingsTab.About);
            PaintTab(themeTabRect, tab == SettingsTab.Theme);
            PaintTab(debugTabRect, tab == SettingsTab.Debug);
        }

        /// <summary>#966: the three sidebar tabs.</summary>
        private enum SettingsTab
        {
            About,
            Theme,
            Debug,
        }

        /// <summary>#966: applies a theme chosen on a Theme card — the paint
        /// switches live (open UI repaints, no restart), the choice is stored on
        /// the game state, and a save is requested. Nothing else changes: the
        /// switch never touches gameplay or any other saved state.</summary>
        public void SelectTheme(UiThemeId theme)
        {
            if (state != null)
            {
                state.SetTheme(theme);
            }

            UiTheme.Set(theme);
            RefreshThemeCards();

            if (state != null)
            {
                SaveRequested?.Invoke(state);
            }
        }

        private void RefreshThemeCards()
        {
            foreach (var theme in UiThemeRegistry.All)
            {
                if (!themeCardThemed.TryGetValue(theme, out var themed))
                {
                    continue;
                }

                var selected = theme == UiTheme.Active;
                themed.SetElement(selected ? UiElement.ThemeCardSelected : UiElement.ThemeCard);
                if (themeCardSelectedLabels.TryGetValue(theme, out var label))
                {
                    label.gameObject.SetActive(selected);
                }
            }
        }

        // ---------------------------------------------------------------
        // Building (thin, geometry-only — every number is a named constant)
        // ---------------------------------------------------------------

        private void Build(string version)
        {
            content = new GameObject("SettingsContent");
            var contentRect = content.AddComponent<RectTransform>();
            contentRect.SetParent(transform, false);
            Stretch(contentRect);

            var scrimImage = CreateImage("Scrim", contentRect, ScrimColor);
            ThemedScrim.Apply(scrimImage, ScrimColor);
            scrimRect = scrimImage.rectTransform;
            Stretch(scrimRect);
            var scrimButton = scrimRect.gameObject.AddComponent<Button>();
            scrimButton.onClick.AddListener(Close);

            BuildPanel(contentRect, version);
        }

        private void BuildPanel(RectTransform parent, string version)
        {
            var panelImage = CreateImage("Panel", parent, Color.white);
            panelRect = panelImage.rectTransform;
            Center(panelRect, SettingsPanelWidthPx, SettingsPanelHeightPx);
            // Panel chrome: painted by the active theme at the shared
            // PanelRadiusPx corner radius (#298 / #966).
            ThemedElement.ApplyRounded(panelImage, UiElement.Panel, CandyChromeUgui.PanelRadiusPx);

            BuildCloseButton(panelRect);
            BuildTitle(panelRect);
            BuildSidebar(panelRect);
            BuildContentPane(panelRect, version);

            SelectAbout();
        }

        private void BuildCloseButton(RectTransform parent)
        {
            var closeImage = CreateImage("Close", parent, Color.white);
            closeButtonRect = closeImage.rectTransform;
            closeButtonRect.anchorMin = Vector2.one;
            closeButtonRect.anchorMax = Vector2.one;
            closeButtonRect.pivot = Vector2.one;
            closeButtonRect.sizeDelta = new Vector2(CloseButtonSizePx, CloseButtonSizePx);
            closeButtonRect.anchoredPosition = Vector2.zero;
            // Close chrome: the theme's close button (a 72px square is a full
            // circle) (#298 / #966).
            var closeThemed = ThemedElement.ApplyShaped(closeImage, UiElement.CloseButton, CloseButtonSizePx);

            CreateLabel("Glyph", closeButtonRect, CloseGlyphText, CloseGlyphFontSizePx, TextAnchor.MiddleCenter, UiTextRole.Button, closeThemed);
            closeImage.gameObject.AddComponent<Button>().onClick.AddListener(Close);
        }

        private void BuildTitle(RectTransform parent)
        {
            var title = CreateLabel("Title", parent, TitleText, TitleFontSizePx, TextAnchor.UpperLeft, UiTextRole.Heading);
            var rect = title.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(-SettingsPanelPaddingPx * 2f, TitleFontSizePx * 2f);
            rect.anchoredPosition = new Vector2(SettingsPanelPaddingPx, -SettingsPanelPaddingPx);
        }

        private void BuildSidebar(RectTransform parent)
        {
            var sidebar = CreateRect("Sidebar", parent);
            sidebarRect = sidebar;
            sidebarRect.anchorMin = new Vector2(0f, 0f);
            sidebarRect.anchorMax = new Vector2(0f, 1f);
            sidebarRect.pivot = new Vector2(0f, 1f);
            sidebarRect.sizeDelta = new Vector2(SidebarWidthPx, -BodyTopInset() - SettingsPanelPaddingPx);
            sidebarRect.anchoredPosition = new Vector2(SettingsPanelPaddingPx, -BodyTopInset());

            aboutTabRect = BuildTab(sidebarRect, AboutTabText, order: 0, () => SelectAbout());
            themeTabRect = BuildTab(sidebarRect, ThemeTabText, order: 1, () => SelectThemeTab());
            debugTabRect = BuildTab(sidebarRect, DebugTabText, order: 2, () => SelectDebug());
            debugTabRect.gameObject.SetActive(false);
        }

        private RectTransform BuildTab(RectTransform sidebar, string label, int order, UnityEngine.Events.UnityAction onClick)
        {
            var tabImage = CreateImage("Tab-" + label, sidebar, Color.white);
            var rect = tabImage.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, TabHeightPx);
            rect.anchoredPosition = new Vector2(0f, -order * (TabHeightPx + TabGapPx));
            // Tab chrome: the theme's tab label (a steel bone / a jelly pill) at
            // the wireframe's TabHeightPx; the role (active / inactive) is applied
            // by SetActiveTab (#298 / #966).
            var tabThemed = ThemedElement.ApplyShaped(tabImage, UiElement.TabInactive, TabHeightPx);

            var text = CreateLabel("Label", rect, label, TabFontSizePx, TextAnchor.MiddleLeft, UiTextRole.NameTag, tabThemed);
            // #467: stretch the label to the full tab bounds BEFORE the left inset,
            // mirroring the file's Stretch() helper. Without this the rect keeps
            // Unity's un-stretched default anchors, so MiddleLeft renders pinned
            // toward a corner ("top-right justified") and the un-clipped label
            // overflows past its own pill into the neighbor tab ("touching").
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(TabRadiusPx, 0f);

            tabImage.gameObject.AddComponent<Button>().onClick.AddListener(onClick);
            return rect;
        }

        private void BuildContentPane(RectTransform parent, string version)
        {
            var pane = CreateImage("ContentPane", parent, Color.white);
            var rect = pane.rectTransform;
            contentPaneRect = rect;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.offsetMin = new Vector2(SettingsPanelPaddingPx + SidebarWidthPx + SidebarContentGapPx, SettingsPanelPaddingPx);
            rect.offsetMax = new Vector2(-SettingsPanelPaddingPx, -BodyTopInset());
            // Content pane: a rounded surface inside the panel (an inset interior
            // surface, per the mockup), painted by the theme (#966).
            ThemedElement.ApplyRounded(pane, UiElement.Pane, PaneRadiusPx);

            BuildAboutPane(rect, version);
            BuildThemePane(rect);
            BuildDebugPane(rect);
        }

        private void BuildAboutPane(RectTransform parent, string version)
        {
            aboutPaneRect = CreateRect("AboutPane", parent);
            Stretch(aboutPaneRect);
            aboutPaneRect.offsetMin = new Vector2(SettingsPanelPaddingPx, SettingsPanelPaddingPx);
            aboutPaneRect.offsetMax = new Vector2(-SettingsPanelPaddingPx, -SettingsPanelPaddingPx);

            var appName = CreateLabel("AppName", aboutPaneRect, AppNameText, AppNameFontSizePx, TextAnchor.UpperLeft, UiTextRole.CardHeading);
            AnchorTop(appName.rectTransform, 0f, AppNameFontSizePx * 1.2f);

            var tagline = CreateLabel("Tagline", aboutPaneRect, TaglineText, TaglineFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(tagline.rectTransform, AppNameFontSizePx * 1.3f, TaglineFontSizePx * 1.5f);

            var caption = CreateLabel("VersionCaption", aboutPaneRect, VersionCaptionText, VersionCaptionFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(caption.rectTransform, AppNameFontSizePx * 2.6f, VersionCaptionFontSizePx * 1.5f);

            versionLabel = CreateLabel("Version", aboutPaneRect, version, VersionFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(versionLabel.rectTransform, AppNameFontSizePx * 2.6f + VersionCaptionFontSizePx * 1.6f, VersionFontSizePx * 1.4f);
            versionLabel.gameObject.AddComponent<Button>().onClick.AddListener(
                () => TapVersion(Time.unscaledTimeAsDouble));
        }

        /// <summary>#966: the Theme tab's pane — a "Theme" heading and one card per
        /// theme, side by side, each previewing a sample button and name tag
        /// drawn in that theme (pinned, so it keeps its own look whatever is
        /// active). Tapping a card applies and saves that theme at once; there is
        /// no confirm step.</summary>
        private void BuildThemePane(RectTransform parent)
        {
            themePaneRect = CreateRect("ThemePane", parent);
            Stretch(themePaneRect);
            themePaneRect.offsetMin = new Vector2(SettingsPanelPaddingPx, SettingsPanelPaddingPx);
            themePaneRect.offsetMax = new Vector2(-SettingsPanelPaddingPx, -SettingsPanelPaddingPx);

            var heading = CreateLabel("Heading", themePaneRect, ThemeHeadingText, ThemeHeadingFontSizePx,
                TextAnchor.UpperLeft, UiTextRole.CardHeading);
            AnchorTop(heading.rectTransform, 0f, ThemeHeadingFontSizePx * 1.3f);

            var themes = UiThemeRegistry.All;
            for (var i = 0; i < themes.Count; i++)
            {
                BuildThemeCard(themePaneRect, themes[i], i, themes.Count);
            }

            RefreshThemeCards();
            themePaneRect.gameObject.SetActive(false);
        }

        private void BuildThemeCard(RectTransform parent, UiThemeId theme, int index, int count)
        {
            var cardImage = CreateImage("ThemeCard-" + UiThemeRegistry.SaveKey(theme), parent, Color.white);
            var rect = cardImage.rectTransform;
            // Equal shares of the pane's width, each giving up half the shared
            // gap to its neighbour — no per-card width constant is invented.
            rect.anchorMin = new Vector2(index / (float)count, 1f);
            rect.anchorMax = new Vector2((index + 1) / (float)count, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(index == 0 ? 0f : ThemeCardGapPx * SubTabGapShare, -(ThemeCardTopPx + ThemeCardHeightPx));
            rect.offsetMax = new Vector2(index == count - 1 ? 0f : -ThemeCardGapPx * SubTabGapShare, -ThemeCardTopPx);
            var cardThemed = ThemedElement.ApplyRounded(cardImage, UiElement.ThemeCard, ThemeCardRadiusPx);
            themeCardRects[theme] = rect;
            themeCardThemed[theme] = cardThemed;

            var chosen = theme;
            cardImage.gameObject.AddComponent<Button>().onClick.AddListener(() => SelectTheme(chosen));

            // Preview: a sample button and name tag in THIS card's theme.
            var buttonImage = CreateImage("PreviewButton", rect, Color.white);
            var buttonRect = buttonImage.rectTransform;
            AnchorTopLeft(buttonRect, ThemeCardPaddingPx, ThemeCardPaddingPx, ThemePreviewButtonWidthPx, ThemePreviewButtonHeightPx);
            var buttonThemed = ThemedElement.ApplyShaped(buttonImage, UiElement.ButtonPrimary, ThemePreviewButtonHeightPx).PinTheme(theme);
            buttonImage.raycastTarget = false;
            var buttonLabel = CreateLabel("Label", buttonRect, ThemePreviewButtonText, ThemePreviewFontSizePx,
                TextAnchor.MiddleCenter, UiTextRole.Button, buttonThemed);
            buttonLabel.GetComponent<ThemedText>().PinTheme(theme);
            Stretch(buttonLabel.rectTransform);

            var tagImage = CreateImage("PreviewTag", rect, Color.white);
            var tagRect = tagImage.rectTransform;
            AnchorTopLeft(tagRect, ThemeCardPaddingPx + ThemePreviewButtonWidthPx + ThemePreviewGapPx,
                ThemeCardPaddingPx + (ThemePreviewButtonHeightPx - ThemePreviewTagHeightPx) / 2f,
                ThemePreviewTagWidthPx, ThemePreviewTagHeightPx);
            var tagThemed = ThemedElement.ApplyShaped(tagImage, UiElement.NameTag, ThemePreviewTagHeightPx).PinTheme(theme);
            tagImage.raycastTarget = false;
            var tagLabel = CreateLabel("Label", tagRect, ThemePreviewTagText, ThemePreviewFontSizePx,
                TextAnchor.MiddleCenter, UiTextRole.NameTag, tagThemed);
            tagLabel.GetComponent<ThemedText>().PinTheme(theme);
            Stretch(tagLabel.rectTransform);

            var name = CreateLabel("Name", rect, UiThemeRegistry.DisplayName(theme), ThemeCardNameFontSizePx,
                TextAnchor.UpperLeft, UiTextRole.CardHeading);
            AnchorTopLeft(name.rectTransform, ThemeCardPaddingPx, ThemeCardNameTopPx,
                rect.rect.width, ThemeCardNameFontSizePx * 1.3f);
            name.rectTransform.anchorMax = new Vector2(1f, 1f);
            name.rectTransform.offsetMax = new Vector2(-ThemeCardPaddingPx, name.rectTransform.offsetMax.y);
            // The name sits on the card, not on the panel, so it reads in the
            // card's own body colour in both themes.
            name.GetComponent<ThemedText>().PinTheme(theme);

            var selected = CreateLabel("Selected", rect, ThemeSelectedText, ThemeCardSelectedFontSizePx,
                TextAnchor.UpperLeft, UiTextRole.Body);
            AnchorTopLeft(selected.rectTransform, ThemeCardPaddingPx,
                ThemeCardNameTopPx + ThemeCardNameFontSizePx * 1.4f, ThemePreviewButtonWidthPx, ThemeCardSelectedFontSizePx * 1.4f);
            selected.GetComponent<ThemedText>().PinTheme(theme);
            themeCardSelectedLabels[theme] = selected;
        }

        private void BuildDebugPane(RectTransform parent)
        {
            debugPaneRect = CreateRect("DebugPane", parent);
            Stretch(debugPaneRect);
            debugPaneRect.offsetMin = new Vector2(SettingsPanelPaddingPx, SettingsPanelPaddingPx);
            debugPaneRect.offsetMax = new Vector2(-SettingsPanelPaddingPx, -SettingsPanelPaddingPx);

            BuildDebugSubTabBar(debugPaneRect);

            // Rows go into their sub-tab's row list, in the order the engine-free
            // roster assigns them (#716) — the panel never re-decides the grouping.
            BuildFenceRow(RowListFor(DebugSubTabRoster.ShowBackyardFencesRow));
            BuildAddCoinsRow(RowListFor(DebugSubTabRoster.AddCoinsRow));
            BuildRefreshQuestsRow(RowListFor(DebugSubTabRoster.RefreshQuestsRow));
            BuildDebugColorsRow(RowListFor(DebugSubTabRoster.ShowDebugElementColorsRow));
            BuildTuneBalanceRow(RowListFor(DebugSubTabRoster.TuneBalanceRow));
            BuildCopyBugReportRow(RowListFor(DebugSubTabRoster.CopyBugReportRow));
            BuildSaveBugReportRow(RowListFor(DebugSubTabRoster.SaveBugReportRow));
            BuildShareBugReportRow(RowListFor(DebugSubTabRoster.ShareBugReportRow));
            BuildPerfReadoutRow(RowListFor(DebugSubTabRoster.ShowPerformanceReadoutRow));
            BuildFillLotsRow(RowListFor(DebugSubTabRoster.FillLotsRow));

            SelectDebugSubTab(DefaultDebugSubTab);

            debugPaneRect.gameObject.SetActive(false);
        }

        /// <summary>#716: the sub-tab bar across the top of the Debug pane, plus
        /// one row-list container per sub-tab starting
        /// <see cref="DebugSubTabBarGapPx"/> below it. Only the active sub-tab's
        /// container is enabled, so an inactive group's rows are neither visible
        /// nor tappable.</summary>
        private void BuildDebugSubTabBar(RectTransform parent)
        {
            debugSubTabBarRect = CreateRect("DebugSubTabBar", parent);
            debugSubTabBarRect.anchorMin = new Vector2(0f, 1f);
            debugSubTabBarRect.anchorMax = new Vector2(1f, 1f);
            debugSubTabBarRect.pivot = new Vector2(0.5f, 1f);
            debugSubTabBarRect.sizeDelta = new Vector2(0f, DebugSubTabHeightPx);
            debugSubTabBarRect.anchoredPosition = Vector2.zero;

            var order = DebugSubTabRoster.Order;
            for (var i = 0; i < order.Count; i++)
            {
                var tab = order[i];
                subTabRects[tab] = BuildDebugSubTabPill(debugSubTabBarRect, tab, i, order.Count);
                subTabGroupRects[tab] = BuildDebugSubTabRowList(parent, tab);
            }
        }

        /// <summary>#716: one sub-tab pill. The pills split the bar into equal
        /// shares, each giving up half of the shared
        /// <see cref="DebugSubTabGapPx"/> to its neighbour, so no per-pill width
        /// constant is invented.</summary>
        private RectTransform BuildDebugSubTabPill(RectTransform bar, DebugSubTab tab, int index, int count)
        {
            var label = DebugSubTabRoster.LabelOf(tab);
            var pillImage = CreateImage("SubTab-" + label, bar, Color.white);
            var rect = pillImage.rectTransform;
            rect.anchorMin = new Vector2(index / (float)count, 0f);
            rect.anchorMax = new Vector2((index + 1) / (float)count, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(index == 0 ? 0f : DebugSubTabGapPx * SubTabGapShare, 0f);
            rect.offsetMax = new Vector2(index == count - 1 ? 0f : -DebugSubTabGapPx * SubTabGapShare, 0f);
            // Same tab chrome as the outer sidebar tabs, one level in, at the
            // sub-tab height (#298/#716/#966).
            var pillThemed = ThemedElement.ApplyShaped(pillImage, UiElement.TabInactive, DebugSubTabHeightPx);

            var text = CreateLabel("Label", rect, label, TabFontSizePx, TextAnchor.MiddleCenter, UiTextRole.NameTag, pillThemed);
            Stretch(text.rectTransform);

            var selected = tab;
            pillImage.gameObject.AddComponent<Button>().onClick.AddListener(
                () => SelectDebugSubTab(selected));
            return rect;
        }

        /// <summary>#716: one sub-tab's row list — a full-width container whose
        /// top edge sits <see cref="DebugSubTabBarGapPx"/> below the bar, so rows
        /// inside it keep stacking from their own order 0.</summary>
        private static RectTransform BuildDebugSubTabRowList(RectTransform parent, DebugSubTab tab)
        {
            var rect = CreateRect("SubTabRows-" + DebugSubTabRoster.LabelOf(tab), parent);
            Stretch(rect);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(0f, -(DebugSubTabHeightPx + DebugSubTabBarGapPx));
            return rect;
        }

        /// <summary>#716: shows one sub-tab's rows and hides every other group's,
        /// tinting the pills with the same active/inactive roles as the outer
        /// sidebar tabs.</summary>
        public void SelectDebugSubTab(DebugSubTab tab)
        {
            activeDebugSubTab = tab;

            foreach (var candidate in DebugSubTabRoster.Order)
            {
                var group = SubTabGroupRect(candidate);
                if (group != null)
                {
                    group.gameObject.SetActive(candidate == tab);
                }

                PaintTab(SubTabRect(candidate), candidate == tab);
            }
        }

        /// <summary>#716: the row-list container the roster assigns
        /// <paramref name="rowKey"/> to.</summary>
        private RectTransform RowListFor(string rowKey)
        {
            return SubTabGroupRect(DebugSubTabRoster.GroupOf(rowKey));
        }

        /// <summary>#716: records a built row against its roster key so the
        /// grouping can be asserted — none dropped, none duplicated.</summary>
        private void RegisterDebugRow(string rowKey, RectTransform rect)
        {
            debugRowRects[rowKey] = rect;
            builtDebugRowKeys.Add(rowKey);
        }

        /// <summary>Creates one full-width debug row, stacked from the top of
        /// its sub-tab's row list by <paramref name="order"/> (0 = the group's
        /// first row), each separated by <see cref="DebugRowGapPx"/>.</summary>
        private static RectTransform CreateDebugRow(RectTransform parent, string name, int order)
        {
            var image = CreateImage(name, parent, Color.white);
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, DebugRowHeightPx);
            rect.anchoredPosition = new Vector2(0f, -order * (DebugRowHeightPx + DebugRowGapPx));
            // Row chrome: a rounded theme card, matching the mockup .drow (#298/#966).
            ThemedElement.ApplyRounded(image, UiElement.Row, DebugRowRadiusPx);
            return rect;
        }

        private void BuildFenceRow(RectTransform parent)
        {
            var rect = CreateDebugRow(parent, "FenceRow", order: 0);
            RegisterDebugRow(DebugSubTabRoster.ShowBackyardFencesRow, rect);

            var label = CreateLabel("Label", rect, FenceRowLabelText, DebugRowLabelFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(label.rectTransform, KnobInsetPx, DebugRowLabelFontSizePx * 1.3f);
            label.rectTransform.offsetMin = new Vector2(TabRadiusPx, label.rectTransform.offsetMin.y);

            var subtitle = CreateLabel("Subtitle", rect, FenceRowSubtitleText, DebugRowSubtitleFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(subtitle.rectTransform, DebugRowLabelFontSizePx * 1.4f, DebugRowSubtitleFontSizePx * 1.3f);
            subtitle.rectTransform.offsetMin = new Vector2(TabRadiusPx, subtitle.rectTransform.offsetMin.y);

            fenceToggleImage = CreateImage("Toggle", rect, Color.white);
            fenceToggleRect = fenceToggleImage.rectTransform;
            fenceToggleRect.anchorMin = new Vector2(1f, 0.5f);
            fenceToggleRect.anchorMax = new Vector2(1f, 0.5f);
            fenceToggleRect.pivot = new Vector2(1f, 0.5f);
            fenceToggleRect.sizeDelta = new Vector2(ToggleTrackWidthPx, ToggleTrackHeightPx);
            fenceToggleRect.anchoredPosition = new Vector2(-KnobInsetPx, 0f);
            // Switch track: a full pill with the Ink outline, no drop-shadow — the
            // Candy Cottage switch styling (#298, checklist item 3). The on/off
            // fill (Leaf/Disabled) is driven by SyncFenceToggleVisual.
            ThemedElement.ApplyShaped(fenceToggleImage, UiElement.ToggleTrackOff, ToggleTrackHeightPx);

            var knobImage = CreateImage("Knob", fenceToggleRect, Color.white);
            fenceKnobRect = knobImage.rectTransform;
            fenceKnobRect.sizeDelta = new Vector2(ToggleKnobPx, ToggleKnobPx);
            fenceKnobRect.anchorMin = new Vector2(0f, 0.5f);
            fenceKnobRect.anchorMax = new Vector2(0f, 0.5f);
            fenceKnobRect.pivot = new Vector2(0f, 0.5f);
            // Knob: a round Panel-fill cap with the Ink outline (no drop-shadow).
            ThemedElement.ApplyShaped(knobImage, UiElement.ToggleKnob, ToggleKnobPx);

            fenceToggleImage.gameObject.AddComponent<Button>().onClick.AddListener(ToggleFence);
            SyncFenceToggleVisual(FenceToggleOn);
        }

        private void BuildAddCoinsRow(RectTransform parent)
        {
            addCoinsRowRect = CreateDebugRow(parent, "AddCoinsRow", order: 1);
            RegisterDebugRow(DebugSubTabRoster.AddCoinsRow, addCoinsRowRect);

            var label = CreateLabel("Label", addCoinsRowRect, AddCoinsRowLabelText, DebugRowLabelFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(label.rectTransform, KnobInsetPx, DebugRowLabelFontSizePx * 1.3f);
            label.rectTransform.offsetMin = new Vector2(TabRadiusPx, label.rectTransform.offsetMin.y);

            var subtitle = CreateLabel("Subtitle", addCoinsRowRect, AddCoinsRowSubtitleText, DebugRowSubtitleFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(subtitle.rectTransform, DebugRowLabelFontSizePx * 1.4f, DebugRowSubtitleFontSizePx * 1.3f);
            subtitle.rectTransform.offsetMin = new Vector2(TabRadiusPx, subtitle.rectTransform.offsetMin.y);

            var actionImage = CreateImage("Action", addCoinsRowRect, Color.white);
            addCoinsButtonRect = actionImage.rectTransform;
            addCoinsButtonRect.anchorMin = new Vector2(1f, 0.5f);
            addCoinsButtonRect.anchorMax = new Vector2(1f, 0.5f);
            addCoinsButtonRect.pivot = new Vector2(1f, 0.5f);
            addCoinsButtonRect.sizeDelta = new Vector2(DebugActionWidthPx, DebugActionHeightPx);
            addCoinsButtonRect.anchoredPosition = new Vector2(-KnobInsetPx, 0f);
            // Add-coins action: a Gold pill with the Ink outline + hard shadow
            // (#298, checklist item 3).
            var actionThemed = ThemedElement.ApplyShaped(actionImage, UiElement.ButtonPrimary, DebugActionHeightPx);

            // "+100" built from the named amount — no bare literal (#161).
            CreateLabel("Glyph", addCoinsButtonRect, AddCoinsGlyph + DebugAddCoinsAmount, DebugActionFontSizePx, TextAnchor.MiddleCenter, UiTextRole.Button, actionThemed);
            actionImage.gameObject.AddComponent<Button>().onClick.AddListener(AddCoins);
        }

        /// <summary>#457: the "Refresh quests now" action pill, styled exactly
        /// like <see cref="BuildAddCoinsRow"/> (same
        /// <see cref="DebugActionWidthPx"/>/<see cref="DebugActionHeightPx"/> Gold
        /// pill), stacked one row below Add coins on the #716 General sub-tab via the existing
        /// <see cref="DebugRowHeightPx"/>/<see cref="DebugRowGapPx"/> constants
        /// (#161 — no new named layout values). Wired to the Core forced-refresh
        /// seam so the hourly timer can be skipped for playtesting.</summary>
        private void BuildRefreshQuestsRow(RectTransform parent)
        {
            refreshQuestsRowRect = CreateDebugRow(parent, "RefreshQuestsRow", order: 2);
            RegisterDebugRow(DebugSubTabRoster.RefreshQuestsRow, refreshQuestsRowRect);

            var label = CreateLabel("Label", refreshQuestsRowRect, RefreshQuestsRowLabelText, DebugRowLabelFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(label.rectTransform, KnobInsetPx, DebugRowLabelFontSizePx * 1.3f);
            label.rectTransform.offsetMin = new Vector2(TabRadiusPx, label.rectTransform.offsetMin.y);

            var subtitle = CreateLabel("Subtitle", refreshQuestsRowRect, RefreshQuestsRowSubtitleText, DebugRowSubtitleFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(subtitle.rectTransform, DebugRowLabelFontSizePx * 1.4f, DebugRowSubtitleFontSizePx * 1.3f);
            subtitle.rectTransform.offsetMin = new Vector2(TabRadiusPx, subtitle.rectTransform.offsetMin.y);

            var actionImage = CreateImage("Action", refreshQuestsRowRect, Color.white);
            refreshQuestsButtonRect = actionImage.rectTransform;
            refreshQuestsButtonRect.anchorMin = new Vector2(1f, 0.5f);
            refreshQuestsButtonRect.anchorMax = new Vector2(1f, 0.5f);
            refreshQuestsButtonRect.pivot = new Vector2(1f, 0.5f);
            refreshQuestsButtonRect.sizeDelta = new Vector2(DebugActionWidthPx, DebugActionHeightPx);
            refreshQuestsButtonRect.anchoredPosition = new Vector2(-KnobInsetPx, 0f);
            // Refresh action: a Gold pill with the Ink outline + hard shadow,
            // matching the Add coins action (#457/#298).
            var actionThemed = ThemedElement.ApplyShaped(actionImage, UiElement.ButtonPrimary, DebugActionHeightPx);

            CreateLabel("Glyph", refreshQuestsButtonRect, RefreshQuestsGlyph, DebugActionFontSizePx, TextAnchor.MiddleCenter, UiTextRole.Button, actionThemed);
            actionImage.gameObject.AddComponent<Button>().onClick.AddListener(RefreshQuests);
        }

        /// <summary>#611: the "Show debug element colors" switch — built exactly
        /// like <see cref="BuildFenceRow"/> (same
        /// <see cref="ToggleTrackWidthPx"/>/<see cref="ToggleTrackHeightPx"/> track
        /// and knob), first on the #716 Visuals &amp; Tools sub-tab, via the existing
        /// <see cref="DebugRowHeightPx"/>/<see cref="DebugRowGapPx"/> constants
        /// (#161 — no new named layout values). Wired to the diagnostic seam so
        /// the ground and camera backstop paint in loud, distinct debug colours.</summary>
        private void BuildDebugColorsRow(RectTransform parent)
        {
            debugColorsRowRect = CreateDebugRow(parent, "DebugColorsRow", order: 0);
            RegisterDebugRow(DebugSubTabRoster.ShowDebugElementColorsRow, debugColorsRowRect);

            var label = CreateLabel("Label", debugColorsRowRect, DebugColorsRowLabelText, DebugRowLabelFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(label.rectTransform, KnobInsetPx, DebugRowLabelFontSizePx * 1.3f);
            label.rectTransform.offsetMin = new Vector2(TabRadiusPx, label.rectTransform.offsetMin.y);

            var subtitle = CreateLabel("Subtitle", debugColorsRowRect, DebugColorsRowSubtitleText, DebugRowSubtitleFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(subtitle.rectTransform, DebugRowLabelFontSizePx * 1.4f, DebugRowSubtitleFontSizePx * 1.3f);
            subtitle.rectTransform.offsetMin = new Vector2(TabRadiusPx, subtitle.rectTransform.offsetMin.y);

            debugColorsToggleImage = CreateImage("Toggle", debugColorsRowRect, Color.white);
            debugColorsToggleRect = debugColorsToggleImage.rectTransform;
            debugColorsToggleRect.anchorMin = new Vector2(1f, 0.5f);
            debugColorsToggleRect.anchorMax = new Vector2(1f, 0.5f);
            debugColorsToggleRect.pivot = new Vector2(1f, 0.5f);
            debugColorsToggleRect.sizeDelta = new Vector2(ToggleTrackWidthPx, ToggleTrackHeightPx);
            debugColorsToggleRect.anchoredPosition = new Vector2(-KnobInsetPx, 0f);
            // Switch track: same Candy Cottage pill styling as the fence switch (#298).
            ThemedElement.ApplyShaped(debugColorsToggleImage, UiElement.ToggleTrackOff, ToggleTrackHeightPx);

            var knobImage = CreateImage("Knob", debugColorsToggleRect, Color.white);
            debugColorsKnobRect = knobImage.rectTransform;
            debugColorsKnobRect.sizeDelta = new Vector2(ToggleKnobPx, ToggleKnobPx);
            debugColorsKnobRect.anchorMin = new Vector2(0f, 0.5f);
            debugColorsKnobRect.anchorMax = new Vector2(0f, 0.5f);
            debugColorsKnobRect.pivot = new Vector2(0f, 0.5f);
            ThemedElement.ApplyShaped(knobImage, UiElement.ToggleKnob, ToggleKnobPx);

            debugColorsToggleImage.gameObject.AddComponent<Button>().onClick.AddListener(ToggleDebugColors);
            SyncToggleVisual(debugColorsToggleImage, debugColorsKnobRect, DebugColorsToggleOn);
        }

        /// <summary>#622: the "Tune balance…" entry row for the balance tuning
        /// menu, second on the #716 Visuals &amp; Tools sub-tab. Structurally an action row like
        /// <see cref="BuildAddCoinsRow"/> (same
        /// <see cref="DebugActionWidthPx"/>/<see cref="DebugActionHeightPx"/>
        /// pill, stacked by the shared
        /// <see cref="DebugRowHeightPx"/>/<see cref="DebugRowGapPx"/> metrics —
        /// no new named layout values), but tinted with the wireframe's sky
        /// accent because it opens a sub-panel instead of performing a one-shot
        /// action. Built in every build like the rows above it (#656): the
        /// Debug tab's 10-tap unlock is its only gate.</summary>
        private void BuildTuneBalanceRow(RectTransform parent)
        {
            tuneBalanceRowRect = CreateDebugRow(parent, "TuneBalanceRow", order: 1);
            RegisterDebugRow(DebugSubTabRoster.TuneBalanceRow, tuneBalanceRowRect);

            var label = CreateLabel("Label", tuneBalanceRowRect, TuneBalanceRowLabelText, DebugRowLabelFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(label.rectTransform, KnobInsetPx, DebugRowLabelFontSizePx * 1.3f);
            label.rectTransform.offsetMin = new Vector2(TabRadiusPx, label.rectTransform.offsetMin.y);

            var subtitle = CreateLabel("Subtitle", tuneBalanceRowRect, TuneBalanceRowSubtitleText, DebugRowSubtitleFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(subtitle.rectTransform, DebugRowLabelFontSizePx * 1.4f, DebugRowSubtitleFontSizePx * 1.3f);
            subtitle.rectTransform.offsetMin = new Vector2(TabRadiusPx, subtitle.rectTransform.offsetMin.y);

            var actionImage = CreateImage("Action", tuneBalanceRowRect, Color.white);
            tuneBalanceButtonRect = actionImage.rectTransform;
            tuneBalanceButtonRect.anchorMin = new Vector2(1f, 0.5f);
            tuneBalanceButtonRect.anchorMax = new Vector2(1f, 0.5f);
            tuneBalanceButtonRect.pivot = new Vector2(1f, 0.5f);
            tuneBalanceButtonRect.sizeDelta = new Vector2(DebugActionWidthPx, DebugActionHeightPx);
            tuneBalanceButtonRect.anchoredPosition = new Vector2(-KnobInsetPx, 0f);
            var actionThemed = ThemedElement.ApplyShaped(actionImage, UiElement.ButtonNeutral, DebugActionHeightPx);

            CreateLabel("Glyph", tuneBalanceButtonRect, TuneBalanceGlyph, DebugActionFontSizePx, TextAnchor.MiddleCenter, UiTextRole.Button, actionThemed);
            actionImage.gameObject.AddComponent<Button>().onClick.AddListener(OpenTuningMenu);
        }

        /// <summary>#692: the "Copy bug report" row — first on the #716 Reports
        /// sub-tab. Structurally an action row like
        /// <see cref="BuildAddCoinsRow"/> (the same
        /// <see cref="DebugActionWidthPx"/>/<see cref="DebugActionHeightPx"/>
        /// gold pill, stacked by the shared
        /// <see cref="DebugRowHeightPx"/>/<see cref="DebugRowGapPx"/> metrics —
        /// no new named layout values, #161).</summary>
        private void BuildCopyBugReportRow(RectTransform parent)
        {
            copyBugReportRowRect = CreateDebugRow(parent, "CopyBugReportRow", order: 0);
            RegisterDebugRow(DebugSubTabRoster.CopyBugReportRow, copyBugReportRowRect);
            copyBugReportButtonRect = BuildActionRowBody(
                copyBugReportRowRect,
                CopyBugReportRowLabelText,
                CopyBugReportRowSubtitleText,
                CopyBugReportGlyph,
                CopyBugReport);
        }

        /// <summary>#692: the "Save bug report" row — second on the Reports
        /// sub-tab, built exactly like the Copy row above it.</summary>
        private void BuildSaveBugReportRow(RectTransform parent)
        {
            saveBugReportRowRect = CreateDebugRow(parent, "SaveBugReportRow", order: 1);
            RegisterDebugRow(DebugSubTabRoster.SaveBugReportRow, saveBugReportRowRect);
            saveBugReportButtonRect = BuildActionRowBody(
                saveBugReportRowRect,
                SaveBugReportRowLabelText,
                SaveBugReportRowSubtitleText,
                SaveBugReportGlyph,
                SaveBugReport);
        }

        /// <summary>#695: the "Share bug report" row — third and last on the
        /// Reports sub-tab, which this row takes to its full
        /// <see cref="DebugSubTabRowCapacity"/>. Built exactly like the Copy and
        /// Save rows above it.</summary>
        private void BuildShareBugReportRow(RectTransform parent)
        {
            shareBugReportRowRect = CreateDebugRow(parent, "ShareBugReportRow", order: 2);
            RegisterDebugRow(DebugSubTabRoster.ShareBugReportRow, shareBugReportRowRect);
            shareBugReportButtonRect = BuildActionRowBody(
                shareBugReportRowRect,
                ShareBugReportRowLabelText,
                ShareBugReportRowSubtitleText,
                ShareBugReportGlyph,
                ShareBugReport);
        }

        /// <summary>#910: the "Show performance readout" switch — first on the Perf
        /// sub-tab, built exactly like <see cref="BuildDebugColorsRow"/> (the same
        /// track/knob and row metrics, no new layout values). Off at every launch.</summary>
        private void BuildPerfReadoutRow(RectTransform parent)
        {
            perfReadoutRowRect = CreateDebugRow(parent, "PerfReadoutRow", order: 0);
            RegisterDebugRow(DebugSubTabRoster.ShowPerformanceReadoutRow, perfReadoutRowRect);

            var label = CreateLabel("Label", perfReadoutRowRect, PerfReadoutRowLabelText, DebugRowLabelFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(label.rectTransform, KnobInsetPx, DebugRowLabelFontSizePx * 1.3f);
            label.rectTransform.offsetMin = new Vector2(TabRadiusPx, label.rectTransform.offsetMin.y);

            var subtitle = CreateLabel("Subtitle", perfReadoutRowRect, PerfReadoutRowSubtitleText, DebugRowSubtitleFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(subtitle.rectTransform, DebugRowLabelFontSizePx * 1.4f, DebugRowSubtitleFontSizePx * 1.3f);
            subtitle.rectTransform.offsetMin = new Vector2(TabRadiusPx, subtitle.rectTransform.offsetMin.y);

            perfReadoutToggleImage = CreateImage("Toggle", perfReadoutRowRect, Color.white);
            var track = perfReadoutToggleImage.rectTransform;
            track.anchorMin = new Vector2(1f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.pivot = new Vector2(1f, 0.5f);
            track.sizeDelta = new Vector2(ToggleTrackWidthPx, ToggleTrackHeightPx);
            track.anchoredPosition = new Vector2(-KnobInsetPx, 0f);
            ThemedElement.ApplyShaped(perfReadoutToggleImage, UiElement.ToggleTrackOff, ToggleTrackHeightPx);

            var knobImage = CreateImage("Knob", track, Color.white);
            perfReadoutKnobRect = knobImage.rectTransform;
            perfReadoutKnobRect.sizeDelta = new Vector2(ToggleKnobPx, ToggleKnobPx);
            perfReadoutKnobRect.anchorMin = new Vector2(0f, 0.5f);
            perfReadoutKnobRect.anchorMax = new Vector2(0f, 0.5f);
            perfReadoutKnobRect.pivot = new Vector2(0f, 0.5f);
            ThemedElement.ApplyShaped(knobImage, UiElement.ToggleKnob, ToggleKnobPx);

            perfReadoutToggleImage.gameObject.AddComponent<Button>().onClick.AddListener(TogglePerfReadout);
            SyncToggleVisual(perfReadoutToggleImage, perfReadoutKnobRect, PerfReadoutToggleOn);
        }

        /// <summary>#910: the "Fill lots with level-4 houses" action — second on the
        /// Perf sub-tab, built like the Copy/Save/Share rows (a gold pill on the shared
        /// action-row body).</summary>
        private void BuildFillLotsRow(RectTransform parent)
        {
            fillLotsRowRect = CreateDebugRow(parent, "FillLotsRow", order: 1);
            RegisterDebugRow(DebugSubTabRoster.FillLotsRow, fillLotsRowRect);
            fillLotsButtonRect = BuildActionRowBody(
                fillLotsRowRect,
                FillLotsRowLabelText,
                FillLotsRowSubtitleText,
                FillLotsGlyph,
                FillLots);
        }

        /// <summary>The shared body of a one-shot Debug action row: label,
        /// subtitle, and a gold action pill at the row's right edge. Returns the
        /// pill's rect.</summary>
        private static RectTransform BuildActionRowBody(
            RectTransform row,
            string labelText,
            string subtitleText,
            string glyph,
            UnityEngine.Events.UnityAction onClick)
        {
            var label = CreateLabel("Label", row, labelText, DebugRowLabelFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(label.rectTransform, KnobInsetPx, DebugRowLabelFontSizePx * 1.3f);
            label.rectTransform.offsetMin = new Vector2(TabRadiusPx, label.rectTransform.offsetMin.y);

            var subtitle = CreateLabel("Subtitle", row, subtitleText, DebugRowSubtitleFontSizePx, TextAnchor.UpperLeft);
            AnchorTop(subtitle.rectTransform, DebugRowLabelFontSizePx * 1.4f, DebugRowSubtitleFontSizePx * 1.3f);
            subtitle.rectTransform.offsetMin = new Vector2(TabRadiusPx, subtitle.rectTransform.offsetMin.y);

            var actionImage = CreateImage("Action", row, Color.white);
            var rect = actionImage.rectTransform;
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(DebugActionWidthPx, DebugActionHeightPx);
            rect.anchoredPosition = new Vector2(-KnobInsetPx, 0f);
            var actionThemed = ThemedElement.ApplyShaped(actionImage, UiElement.ButtonPrimary, DebugActionHeightPx);

            CreateLabel("Glyph", rect, glyph, DebugActionFontSizePx, TextAnchor.MiddleCenter, UiTextRole.Button, actionThemed);
            actionImage.gameObject.AddComponent<Button>().onClick.AddListener(onClick);
            return rect;
        }

        /// <summary>#692: the "Copy bug report" action — renders the whole
        /// snapshot and puts it on the system clipboard, then confirms with the
        /// report's size. The clipboard is the one destination that also works in
        /// the Editor, where there is no share sheet (#695).</summary>
        public void CopyBugReport()
        {
            var report = ComposeBugReport();
            LastCopiedBugReport = report;
            GUIUtility.systemCopyBuffer = report;
            ToastRequested?.Invoke(BugReportCopy.Copied(report.Length));
        }

        /// <summary>#692: the "Save bug report" action — writes the same snapshot
        /// to a timestamped file under <c>persistentDataPath/bug-reports/</c> and
        /// confirms with the file name. Local disk only: no network call, ever
        /// (docs/specs/product-scope.md).</summary>
        public void SaveBugReport()
        {
            LastSavedBugReportPath = BugReportFile.Write(ComposeBugReport(), DateTime.UtcNow);
            ToastRequested?.Invoke(
                BugReportCopy.Saved(System.IO.Path.GetFileName(LastSavedBugReportPath)));
        }

        /// <summary>#695: the "Share bug report" action — writes the same
        /// timestamped file the Save row does, then hands <i>that file</i> to the
        /// OS share sheet with a short summary line beside it, so a report can
        /// reach Derek without a USB cable.
        ///
        /// <para><b>Invariant — a shared bug report is never silently
        /// truncated.</b> The report is handed over as the file; the summary is a
        /// one-line label (see <see cref="BugReportSummary"/>). The game still
        /// makes no network call of its own — it hands a file to the OS and the
        /// player picks the destination app (docs/specs/product-scope.md).</para>
        ///
        /// <para>Where the OS has no share sheet — the Editor, a desktop build —
        /// there is no target, and the row falls back to the Save row's
        /// behaviour and toast rather than throwing.</para></summary>
        public void ShareBugReport()
        {
            var now = DateTime.UtcNow;
            var path = BugReportFile.Write(ComposeBugReport(), now);
            LastSavedBugReportPath = path;
            var fileName = System.IO.Path.GetFileName(path);

            if (ShareTarget == null)
            {
                ToastRequested?.Invoke(BugReportCopy.Saved(fileName));
                return;
            }

            LastSharedBugReportSummary = BugReportSummary.Line(BugReportBuilder.Environment(now));
            LastSharedBugReportPath = path;
            ShareTarget.Share(path, LastSharedBugReportSummary);
            ToastRequested?.Invoke(BugReportCopy.Sharing(fileName));
        }

        /// <summary>The snapshot both rows deliver. The bootstrap-supplied
        /// <see cref="BugReportProvider"/> is preferred because it can reach the
        /// live scene (the log tail, the dogs' positions); without one the panel
        /// still reports everything it holds itself.</summary>
        private string ComposeBugReport()
        {
            if (BugReportProvider != null)
            {
                return BugReportProvider();
            }

            return BugReportBuilder.Build(state, toggles, null, null, DateTime.UtcNow);
        }

        /// <summary>#622: raises <see cref="TuneBalanceRequested"/> so the
        /// bootstrap-owned tuning overlay opens over this panel. Settings stays
        /// open on the Debug tab behind it.</summary>
        public void OpenTuningMenu()
        {
            TuneBalanceRequested?.Invoke();
        }

        private void SyncFenceToggleVisual(bool on)
        {
            SyncToggleVisual(fenceToggleImage, fenceKnobRect, on);
        }

        /// <summary>Drives one switch's on/off visual — the track's Leaf/Disabled
        /// fill and the knob's left/right slide. Shared by the fence toggle and
        /// the #611 debug-colors toggle so both switches behave identically.</summary>
        private static void SyncToggleVisual(Image track, RectTransform knob, bool on)
        {
            if (track == null || knob == null)
            {
                return;
            }

            track.GetComponent<ThemedElement>().SetElement(on ? UiElement.ToggleTrackOn : UiElement.ToggleTrackOff);
            knob.anchorMin = new Vector2(on ? 1f : 0f, 0.5f);
            knob.anchorMax = knob.anchorMin;
            knob.pivot = new Vector2(on ? 1f : 0f, 0.5f);
            knob.anchoredPosition = new Vector2(on ? -KnobInsetPx : KnobInsetPx, 0f);

            // #616: the knob's rim band is a sibling that does not auto-follow the
            // knob's RectTransform, so re-paint it at the knob's new slide
            // position, keeping the band a uniform width around the knob whichever
            // side it rests on.
            knob.GetComponent<ThemedElement>().Repaint();
        }

        // --- small UGUI helpers ---

        private static float BodyTopInset()
        {
            // Title band + panel padding above the sidebar/content body.
            return SettingsPanelPaddingPx + TitleFontSizePx * 2f;
        }

        private static RectTransform CreateRect(string name, RectTransform parent)
        {
            var go = new GameObject(name);
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static Image CreateImage(string name, RectTransform parent, Color color)
        {
            var image = CreateRect(name, parent).gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static Text CreateLabel(string name, RectTransform parent, string value, int fontSize, TextAnchor anchor,
            UiTextRole role = UiTextRole.Body, ThemedElement colorSource = null)
        {
            var text = CreateRect(name, parent).gameObject.AddComponent<Text>();
            text.text = value;
            text.fontSize = fontSize;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            ThemedText.Apply(text, role, colorSource);
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void Center(RectTransform rect, float width, float height)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = Vector2.zero;
        }

        private static void AnchorTopLeft(RectTransform rect, float x, float yFromTop, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, -yFromTop);
        }

        private static void AnchorTop(RectTransform rect, float topOffset, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = new Vector2(0f, -topOffset);
        }

        /// <summary>#966: gives a tab its active or inactive role, which the theme
        /// paints (a collar-red or steel bone, an orange or neutral pill).</summary>
        private static void PaintTab(RectTransform rect, bool active)
        {
            if (rect == null)
            {
                return;
            }

            var themed = rect.GetComponent<ThemedElement>();
            if (themed != null)
            {
                themed.SetElement(active ? UiElement.TabActive : UiElement.TabInactive);
            }
        }
    }
}
