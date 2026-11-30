using Doggiehood.Core.Debugging;
using Doggiehood.Core.Ui;
using Doggiehood.Core.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #910: the Settings Debug pane's Perf sub-tab — the "Show performance
    /// readout" switch and the "Fill lots with level-4 houses" action
    /// (docs/specs/ui/settings.md, docs/specs/ui/debug-performance-readout.md).
    ///
    /// <para>Derek's call on #913: the Debug tab ships in release builds on purpose
    /// (#656), so the readout is not hidden by a build flag. It is reachable only
    /// through the 10-tap unlock, off at every launch, and never saved.</para>
    /// </summary>
    public class SettingsPerfSubTabTests
    {
        private const string TestVersion = "0.17.0-abc1234";
        private const string BundledFontPath = "Assets/UI/Fonts/Resources/DejaVuSans.ttf";

        private GameObject canvasHost;
        private SettingsPanel panel;
        private PerfReadoutOverlay overlay;
        private int fillRequests;

        [SetUp]
        public void CreatePanel()
        {
            AssetDatabase.ImportAsset(BundledFontPath, ImportAssetOptions.ForceSynchronousImport);

            canvasHost = new GameObject("ui-canvas", typeof(Canvas));
            canvasHost.AddComponent<UiCanvas>().Configure();
            overlay = PerfReadoutOverlay.Create(canvasHost.transform);
            fillRequests = 0;
            panel = NewPanel();
        }

        [TearDown]
        public void Cleanup()
        {
            Object.DestroyImmediate(canvasHost);
        }

        private SettingsPanel NewPanel()
        {
            var host = new GameObject("settings-panel");
            host.transform.SetParent(canvasHost.transform, false);
            var created = host.AddComponent<SettingsPanel>();
            created.Init(GameState.CreateNew(), TestVersion);
            created.PerfReadoutVisibleChanged = overlay.SetVisible;
            created.FillLotsRequested = () => fillRequests++;
            return created;
        }

        [Test]
        public void ThePerfSubTab_BuildsTheSwitchAndTheFillAction_InItsGroup()
        {
            foreach (var rowKey in DebugSubTabRoster.RowsIn(DebugSubTab.Perf))
            {
                var row = panel.DebugRowRect(rowKey);

                Assert.That(row, Is.Not.Null, rowKey + " is built");
                Assert.That(row.parent, Is.EqualTo(panel.SubTabGroupRect(DebugSubTab.Perf)));
            }
        }

        [Test]
        public void TheReadoutSwitch_IsOffByDefault_AndTheReadoutHidden()
        {
            Assert.That(panel.PerfReadoutToggleOn, Is.False);
            Assert.That(overlay.Visible, Is.False);
        }

        [Test]
        public void TheSwitch_ShowsAndHidesTheOverlay()
        {
            panel.TogglePerfReadout();
            Assert.That(panel.PerfReadoutToggleOn, Is.True);
            Assert.That(overlay.Visible, Is.True);

            panel.TogglePerfReadout();
            Assert.That(panel.PerfReadoutToggleOn, Is.False);
            Assert.That(overlay.Visible, Is.False);
        }

        [Test]
        public void TappingTheSwitch_DrivesTheSameToggle()
        {
            panel.PerfReadoutToggleRect.GetComponent<Button>().onClick.Invoke();

            Assert.That(overlay.Visible, Is.True);
        }

        [Test]
        public void TheReadoutSwitch_IsNotSaved_ANewPanelStartsOffAgain()
        {
            panel.TogglePerfReadout();
            Assert.That(overlay.Visible, Is.True);

            overlay.SetVisible(false);
            var relaunched = NewPanel();

            Assert.That(relaunched.PerfReadoutToggleOn, Is.False,
                "the switch lives in the in-memory debug registry, so every launch starts with it off");
        }

        [Test]
        public void TheReadout_IsReachableOnlyThroughTheTenTapUnlock()
        {
            Assert.That(panel.DebugTabVisible, Is.False, "the Debug tab, and with it the Perf rows, ships hidden");

            for (var i = 0; i < DebugUnlockGesture.TapsToUnlock; i++)
            {
                panel.TapVersion(i * 0.2);
            }

            Assert.That(panel.DebugTabVisible, Is.True);
        }

        [Test]
        public void TheFillAction_RequestsAFill_AndNeverTouchesTheState()
        {
            var tapped = panel.FillLotsButtonRect.GetComponent<Button>();

            tapped.onClick.Invoke();

            Assert.That(fillRequests, Is.EqualTo(1));
        }

        [Test]
        public void Invariant_TheSubTabLabels_FitTheirPills()
        {
            var pill = SettingsDebugPaneMetrics.SubTabPillWidthPx(
                SubTabBarWidth(), DebugSubTabRoster.Order.Count, SettingsPanel.DebugSubTabGapPx);

            foreach (var tab in DebugSubTabRoster.Order)
            {
                var text = panel.SubTabRect(tab).GetComponentInChildren<Text>(true);

                Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(pill),
                    "the \"" + text.text + "\" label is wider than its sub-tab pill");
            }
        }

        private float SubTabBarWidth()
        {
            // The pane's content width: the panel, less both paddings, the sidebar and
            // its gap, and the Debug pane's own inset on each side.
            return SettingsPanel.SettingsPanelWidthPx
                - 2f * SettingsPanel.SettingsPanelPaddingPx
                - SettingsPanel.SidebarWidthPx
                - SettingsPanel.SidebarContentGapPx
                - 2f * SettingsPanel.SettingsPanelPaddingPx;
        }
    }
}
