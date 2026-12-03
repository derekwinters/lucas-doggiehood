using System;
using System.Collections.Generic;

namespace Doggiehood.Core.Ui
{
    /// <summary>
    /// #957: the chrome sprite catalog. Maps (theme, chrome element, height) to
    /// the approved vector-kit export (#842) the theme painters draw, with its
    /// 9-slice border and artboard. Engine-free: the Unity painters load the
    /// sprite by <see cref="UiKitSprite.ResourcePath"/> and fall back to the
    /// theme's procedural paint (#966) when it is missing. Sizes are copied from
    /// <c>art-source/ui/README.md</c> ("9-slice borders"), which a Core test
    /// reads to keep them in step. Paint only: nothing here sizes or places an
    /// element; the screens' layout constants still do.
    /// #958 adds the HUD art (#843): the currency chip, toast card, Settings
    /// gear button and coin token, under <c>UiChrome/hud/&lt;theme&gt;/</c>.
    /// #959 adds the world markers (#844): the speech bubble and the gold and
    /// grey expansion locks, under <c>UiChrome/markers/&lt;theme&gt;/</c>.
    /// #960 adds the onboarding coach (#845): the coach bar (the
    /// <see cref="UiElement.CoachCard"/>) and the paw badge under
    /// <c>UiChrome/onboarding/&lt;theme&gt;/</c>, and the one gesture arrow
    /// under <c>UiChrome/onboarding/shared/</c>.
    /// #961 adds the popups' own pieces (#846 composes the rest from the kit,
    /// the scrim and the coin): the close button and the two round portrait
    /// rings (the welcome medal, the member chips) that #847 drew, under
    /// <c>UiChrome/shared/&lt;theme&gt;/</c>. The rings are hollow: the
    /// portrait still draws in their opening.
    /// #962 adds the profile cards' own pieces (#847; the rest of each card is
    /// kit art): the square, hollow portrait frame under
    /// <c>UiChrome/shared/&lt;theme&gt;/</c> (<see cref="TryGetFrame"/>) and
    /// the filled and empty level pips under
    /// <c>UiChrome/profiles/&lt;theme&gt;/</c>.
    /// #963 adds the Settings menu's own pieces (#848; the panel, pane, rows,
    /// action pills and close button are kit and #961 art): the sidebar tab
    /// (96 px) and Debug sub-tab (72 px) in active and inactive paint, the
    /// toggle track on and off, the toggle knob, and the plain and selected
    /// theme card, under <c>UiChrome/settings/&lt;theme&gt;/</c>. The debug
    /// tuning menu stays drawn in code and has no art here.
    /// </summary>
    public static class UiChromeKit
    {
        /// <summary>The folder under a <c>Resources</c> folder that holds the kit.</summary>
        public const string ResourceFolder = "UiChrome";

        /// <summary>Where that <c>Resources</c> folder is in the project.</summary>
        public const string ResourcesRoot = "Assets/Art/UI/Chrome/Resources/";

        public const string PngExtension = ".png";

        /// <summary>The imported PNGs are the 2x exports, for crisp edges when
        /// the canvas scales up from the 1920x1200 reference.</summary>
        public const int ExportScale = 2;

        /// <summary>The scrim's baked colour and opacity (not themed).</summary>
        public const string ScrimHex = "#2E2A26";
        public const float ScrimAlpha = 0.46f;

        private const string SharedFolder = "shared";

        // --- Every export shares this artboard margin around its tap rect ---
        private const int EdgeMarginPx = 6;
        private const int NoMarginPx = 0;

        // --- Buttons (PillButton 96 and the small 72 / 56), README "9-slice borders" ---
        private const int Button96HeightPx = 96;
        private const int Button96WidthPx = 320;
        private const int Button96BorderPx = 54;
        private const int Button96BottomPx = 62;
        private const int Button96DisabledBottomPx = 59;

        private const int Button72HeightPx = 72;
        private const int Button72WidthPx = 240;
        private const int Button72BorderPx = 42;
        private const int Button72BottomPx = 50;
        private const int Button72DisabledBottomPx = 47;

        private const int Button56HeightPx = 56;
        private const int Button56WidthPx = 192;
        private const int Button56BorderPx = 34;
        private const int Button56BottomPx = 42;
        private const int Button56DisabledBottomPx = 39;

        // --- Chip and name tag (56 px) ---
        private const int SmallPieceHeightPx = 56;
        private const int SmallPieceBorderPx = 34;
        private const int ChipWidthPx = 160;
        private const int ChipBottomPx = 34;
        private const int NameTagWidthPx = 200;
        private const int NameTagBottomPx = 39;

        // --- Panel shell and content cards ---
        private const int PanelWidthPx = 640;
        private const int PanelHeightPx = 360;
        private const int PanelBorderPx = 46;
        private const int PanelBottomPx = 54;

        private const int PaneWidthPx = 320;
        private const int PaneHeightPx = 200;
        private const int PaneBorderPx = 28;

        private const int RowWidthPx = 480;
        private const int RowHeightPx = 96;
        private const int RowBorderPx = 24;

        private const int StatTileWidthPx = 200;
        private const int StatTileHeightPx = 120;
        private const int StatTileBorderPx = 24;

        // --- HUD pieces (#843), under UiChrome/hud/<theme>/: README "HUD pieces" ---
        private const string HudFolder = "hud";
        private const int HudHeightPx = 88;
        private const int HudBorderPx = 50;
        private const int HudBottomPx = 55;
        private const int HudChipWidthPx = 205;   // the hud.html "128" chip; stretches sideways
        private const int ToastWidthPx = 640;     // the toast.html toast; stretches up to ToastMaxWidthPx
        private const int GearSizePx = 88;        // not stretched
        private const int CoinSizePx = 60;        // coin-60, exactly its size: the HUD chip and toast token
        private const int HudShadowPx = HudBottomPx - HudBorderPx;   // the 5 px drop shadow below the gear

        // --- World markers (#844), under UiChrome/markers/<theme>/: README "World markers" ---
        private const string MarkersFolder = "markers";
        private const int SpeechBubbleDiscPx = 104;    // shared-components.md SpeechBubbleIndicator DiameterPx
        private const int SpeechBubbleShadowPx = 5;    // below the disc
        private const int LockBoxPx = 100;             // the gold and grey locks share one artboard

        // --- Onboarding coach (#845), under UiChrome/onboarding/<theme>/: README
        // "Conversation panel and onboarding coach" and "9-slice borders" ---
        private const string OnboardingFolder = "onboarding";
        private const int CoachBarWidthPx = 900;      // OnboardingOverlay.CoachWidthPx
        private const int CoachBarHeightPx = 88;      // OnboardingOverlay.CoachHeightPx
        private const int CoachBarBorderPx = 50;
        private const int CoachBarBottomPx = 58;
        private const int PawBadgeDiscPx = 52;        // OnboardingOverlay.PawDiameterPx
        private const int PawBadgeShadowPx = 5;       // below the disc
        private const int GestureArrowLengthPx = 200; // OnboardingOverlay.ArrowLengthPx
        private const int GestureArrowHeadPx = 56;    // OnboardingOverlay.ArrowHeadSizePx
        private const int GestureArrowStrokeMarginPx = 3; // half the 6 px ink outline, centred on the edge

        // --- Popups (#846): the shared pieces #847 drew, under
        // UiChrome/shared/<theme>/: README "Profile cards and the shared close
        // button and portrait frames" ---
        private const int CloseButtonSizePx = 72;      // WelcomePopup.CloseButtonSizePx (and the profiles')
        private const int CloseButtonShadowPx = 5;     // below the disc
        private const int MedalRingOpeningPx = 176;    // WelcomePopup.PortraitDiameterPx
        private const int MedalRingMarginPx = 16;      // Collar & Tag's 8 px ring plus its 8 px outer step
        private const int MemberRingOpeningPx = 72;    // WelcomePopup.MemberChipDiameterPx
        private const int MemberRingMarginPx = 10;     // the 5 px ring plus its 5 px outer step

        // --- Profile cards (#847): the square portrait frame under
        // UiChrome/shared/<theme>/ and the level pips under
        // UiChrome/profiles/<theme>/: README "Profile cards ..." and "9-slice borders" ---
        private const string ProfilesFolder = "profiles";
        private const int PortraitFrameOpeningPx = 220;  // DogProfileOverlay.PortraitSizePx (the house thumbnail too)
        private const int PortraitFrameMarginPx = 12;    // Collar & Tag's 6 px rim plus its 12 px outer step behind it
        private const int PipSizePx = 28;                // HouseProfileOverlay.LevelPipDiameterPx

        // --- Settings menu (#848), under UiChrome/settings/<theme>/: README
        // "Settings menu" and "9-slice borders". Paired states share one artboard ---
        private const string SettingsFolder = "settings";
        private const int SidebarTabHeightPx = 96;      // SettingsPanel.TabHeightPx
        private const int SidebarTabWidthPx = 360;      // SettingsPanel.SidebarWidthPx
        private const int SubTabHeightPx = 72;          // SettingsPanel.DebugSubTabHeightPx
        private const int SubTabWidthPx = 190;          // a quarter of the pane content less three gaps
        private const int ToggleTrackWidthPx = 104;     // SettingsPanel.ToggleTrackWidthPx
        private const int ToggleTrackHeightPx = 56;     // SettingsPanel.ToggleTrackHeightPx
        private const int ToggleTrackBorderPx = 34;
        private const int ToggleKnobSizePx = 44;        // SettingsPanel.ToggleKnobPx, not stretched
        private const int ThemeCardWidthPx = 388;       // half the pane content less the card gap
        private const int ThemeCardHeightPx = 380;      // SettingsPanel.ThemeCardHeightPx
        private const int ThemeCardBorderPx = 36;
        private const int ThemeCardMarginPx = 8;        // room for the selected card's 8 px rim

        // --- Collar & Tag collar band, as ThemedElement paints it and the
        // panel and coach-bar SVGs draw it: studs centred at sixths of the band ---
        private const float CollarBandTopInsetPx = 12f;
        private const float CollarBandHeightPx = 16f;
        private const float CollarBandSideInsetPx = 18f;
        private const int CollarStudCount = 5;
        private const float Half = 2f;

        // --- Scrim and collar stud ---
        private const int ScrimSizePx = 16;
        private const int CollarStudSizePx = 8;

        private static readonly int[] ButtonHeights = { Button96HeightPx, Button72HeightPx, Button56HeightPx };

        private static readonly UiElement[] ButtonElements =
        {
            UiElement.ButtonPositive, UiElement.ButtonPrimary, UiElement.ButtonNeutral, UiElement.ButtonDisabled,
        };

        private static readonly Dictionary<(UiThemeId, UiElement, int), UiKitSprite> Buttons =
            new Dictionary<(UiThemeId, UiElement, int), UiKitSprite>();

        // #963: the Settings sidebar tab (96) and Debug sub-tab (72), by role and height.
        private static readonly int[] TabHeights = { SidebarTabHeightPx, SubTabHeightPx };

        private static readonly Dictionary<(UiThemeId, UiElement, int), UiKitSprite> Tabs =
            new Dictionary<(UiThemeId, UiElement, int), UiKitSprite>();

        private static readonly Dictionary<(UiThemeId, UiElement), UiKitSprite> Pieces =
            new Dictionary<(UiThemeId, UiElement), UiKitSprite>();

        private static readonly Dictionary<(UiThemeId, UiMarker), UiKitSprite> Markers =
            new Dictionary<(UiThemeId, UiMarker), UiKitSprite>();

        private static readonly Dictionary<UiThemeId, UiKitSprite> PawBadges = new Dictionary<UiThemeId, UiKitSprite>();

        // #961: the round portrait rings by opening diameter. Exact sizes only:
        // the square profile frames are not round rings.
        private static readonly Dictionary<(UiThemeId, int), UiKitSprite> PortraitRings =
            new Dictionary<(UiThemeId, int), UiKitSprite>();

        // #962: the square, hollow portrait frame around the profiles' live
        // renders, by element (only the PortraitRing has one).
        private static readonly Dictionary<(UiThemeId, UiElement), UiKitSprite> Frames =
            new Dictionary<(UiThemeId, UiElement), UiKitSprite>();

        private static readonly List<UiKitSprite> Everything = new List<UiKitSprite>();

        // #960: one arrow for both themes; the game rotates it to the four
        // directions and applies the see-through itself.
        private static readonly UiKitSprite GestureArrowSprite = new UiKitSprite(
            ResourceFolder + "/" + OnboardingFolder + "/" + SharedFolder + "/gesture-arrow",
            NoMarginPx, NoMarginPx, NoMarginPx, NoMarginPx,
            GestureArrowLengthPx + GestureArrowStrokeMarginPx + GestureArrowStrokeMarginPx,
            GestureArrowHeadPx + GestureArrowStrokeMarginPx + GestureArrowStrokeMarginPx,
            GestureArrowStrokeMarginPx, GestureArrowStrokeMarginPx, GestureArrowLengthPx, GestureArrowHeadPx,
            fixedHeight: true);

        private static readonly UiKitSprite ScrimSprite = new UiKitSprite(
            ResourceFolder + "/" + SharedFolder + "/scrim",
            NoMarginPx, NoMarginPx, NoMarginPx, NoMarginPx,
            ScrimSizePx, ScrimSizePx, NoMarginPx, NoMarginPx, ScrimSizePx, ScrimSizePx, fixedHeight: false);

        private static readonly UiKitSprite CollarStudSprite = new UiKitSprite(
            ResourceFolder + "/" + UiThemeRegistry.SaveKey(UiThemeId.CollarAndTag) + "/collar-stud",
            NoMarginPx, NoMarginPx, NoMarginPx, NoMarginPx,
            CollarStudSizePx, CollarStudSizePx, NoMarginPx, NoMarginPx, CollarStudSizePx, CollarStudSizePx,
            fixedHeight: false);

        static UiChromeKit()
        {
            foreach (var theme in UiThemeRegistry.All)
            {
                foreach (var element in ButtonElements)
                {
                    AddButton(theme, element, Button96HeightPx, Button96WidthPx, Button96BorderPx,
                        element == UiElement.ButtonDisabled ? Button96DisabledBottomPx : Button96BottomPx);
                    AddButton(theme, element, Button72HeightPx, Button72WidthPx, Button72BorderPx,
                        element == UiElement.ButtonDisabled ? Button72DisabledBottomPx : Button72BottomPx);
                    AddButton(theme, element, Button56HeightPx, Button56WidthPx, Button56BorderPx,
                        element == UiElement.ButtonDisabled ? Button56DisabledBottomPx : Button56BottomPx);
                }

                AddPiece(theme, UiElement.Chip, "chip-56", ChipWidthPx, SmallPieceHeightPx,
                    SmallPieceBorderPx, ChipBottomPx, EdgeMarginPx, fixedHeight: true);
                AddPiece(theme, UiElement.NameTag, "name-tag-56", NameTagWidthPx, SmallPieceHeightPx,
                    SmallPieceBorderPx, NameTagBottomPx, EdgeMarginPx, fixedHeight: true);
                AddPiece(theme, UiElement.Panel, "panel", PanelWidthPx, PanelHeightPx,
                    PanelBorderPx, PanelBottomPx, EdgeMarginPx, fixedHeight: false);
                AddPiece(theme, UiElement.Pane, "pane", PaneWidthPx, PaneHeightPx,
                    PaneBorderPx, PaneBorderPx, NoMarginPx, fixedHeight: false);
                AddPiece(theme, UiElement.Row, "row", RowWidthPx, RowHeightPx,
                    RowBorderPx, RowBorderPx, NoMarginPx, fixedHeight: false);
                AddPiece(theme, UiElement.StatTile, "stat-tile", StatTileWidthPx, StatTileHeightPx,
                    StatTileBorderPx, StatTileBorderPx, NoMarginPx, fixedHeight: false);

                AddPiece(theme, UiElement.HudChip, HudFolder + "/", "hud-chip", HudChipWidthPx, HudHeightPx,
                    HudBorderPx, HudBottomPx, EdgeMarginPx, fixedHeight: true);
                AddPiece(theme, UiElement.Toast, HudFolder + "/", "toast", ToastWidthPx, HudHeightPx,
                    HudBorderPx, HudBottomPx, EdgeMarginPx, fixedHeight: true);
                AddUnstretched(theme, UiElement.GearButton, "gear-button", GearSizePx, EdgeMarginPx,
                    HudShadowPx, fixedHeight: true);
                AddUnstretched(theme, UiElement.Coin, "coin-60", CoinSizePx, NoMarginPx, NoMarginPx, fixedHeight: false);

                AddMarker(theme, UiMarker.SpeechBubble, "speech-bubble", SpeechBubbleDiscPx, SpeechBubbleShadowPx);
                AddMarker(theme, UiMarker.LockGold, "lock-gold", LockBoxPx, NoMarginPx);
                AddMarker(theme, UiMarker.LockGrey, "lock-grey", LockBoxPx, NoMarginPx);

                AddPiece(theme, UiElement.CoachCard, OnboardingFolder + "/", "coach-bar", CoachBarWidthPx, CoachBarHeightPx,
                    CoachBarBorderPx, CoachBarBottomPx, EdgeMarginPx, fixedHeight: false);
                AddPawBadge(theme);

                AddCloseButton(theme);
                AddPortraitRing(theme, MedalRingOpeningPx, MedalRingMarginPx);
                AddPortraitRing(theme, MemberRingOpeningPx, MemberRingMarginPx);

                AddPortraitFrame(theme);
                AddPip(theme, UiElement.PipFilled, "pip-filled");
                AddPip(theme, UiElement.PipEmpty, "pip-empty");

                AddSettingsPieces(theme);
            }

            Everything.Add(ScrimSprite);
            Everything.Add(CollarStudSprite);
            Everything.Add(GestureArrowSprite);
        }

        /// <summary>#960: the onboarding coach's paw badge (#845) in
        /// <paramref name="theme"/>: the emblem disc with its paw baked in, drawn
        /// whole. Not the <see cref="UiElement.Emblem"/> mapping, so other
        /// emblems (the reward medal) keep their own paint.</summary>
        public static UiKitSprite PawBadge(UiThemeId theme)
        {
            return PawBadges[theme];
        }

        /// <summary>#960: the onboarding gesture arrow (#845), pointing right:
        /// one export for both themes, drawn whole and rotated. Its tap rect is
        /// the wireframe arrow, <c>ArrowLengthPx</c> by <c>ArrowHeadSizePx</c>.</summary>
        public static UiKitSprite GestureArrow => GestureArrowSprite;

        /// <summary>#960: where the five Collar &amp; Tag studs go on a band
        /// baked into a 9-sliced panel or coach bar whose own (tap) rect is
        /// <paramref name="tap"/>, at <paramref name="scale"/>: centred at
        /// sixths of the band, which sits <c>12</c> px down and <c>18</c> px in
        /// from each side, <c>16</c> px tall (the same band
        /// <c>ThemedElement</c> paints in UGUI).</summary>
        public static IReadOnlyList<UiRect> CollarStudRects(UiRect tap, float scale)
        {
            var bandLeft = tap.Left + CollarBandSideInsetPx * scale;
            var bandWidth = tap.Width - CollarBandSideInsetPx * scale * Half;
            var centreY = tap.Top + (CollarBandTopInsetPx + CollarBandHeightPx / Half) * scale;
            var half = CollarStudSizePx * scale / Half;

            var studs = new List<UiRect>(CollarStudCount);
            for (var i = 1; i <= CollarStudCount; i++)
            {
                var centreX = bandLeft + bandWidth * i / (CollarStudCount + 1);
                studs.Add(new UiRect(centreX - half, centreY - half, centreX + half, centreY + half));
            }

            return studs;
        }

        /// <summary>Every export the game imports, for the import guards.</summary>
        public static IReadOnlyList<UiKitSprite> All => Everything;

        /// <summary>The dim behind every centred modal: one flat swatch shared by
        /// both themes, baked at <see cref="ScrimAlpha"/>.</summary>
        public static UiKitSprite Scrim => ScrimSprite;

        /// <summary>The kit sprite that draws <paramref name="element"/> in
        /// <paramref name="theme"/>. A button picks the export whose height is
        /// nearest <paramref name="heightPx"/> (a tie goes to the larger one).
        /// False for an element the kit does not draw: it keeps the theme's
        /// procedural paint.</summary>
        public static bool TryGet(UiThemeId theme, UiElement element, float heightPx, out UiKitSprite sprite)
        {
            if (Array.IndexOf(ButtonElements, element) >= 0)
            {
                return Buttons.TryGetValue((theme, element, NearestHeight(ButtonHeights, heightPx)), out sprite);
            }

            if (element == UiElement.TabActive || element == UiElement.TabInactive)
            {
                return Tabs.TryGetValue((theme, element, NearestHeight(TabHeights, heightPx)), out sprite);
            }

            if (element == UiElement.PortraitRing)
            {
                return PortraitRings.TryGetValue((theme, (int)Math.Round(heightPx)), out sprite);
            }

            return Pieces.TryGetValue((theme, element), out sprite);
        }

        /// <summary>#962: the square frame (#847) drawn around a live render
        /// (a profile portrait, the house thumbnail, a resident avatar) framed as
        /// <paramref name="element"/> in <paramref name="theme"/>: hollow, and
        /// 9-sliced both ways so one export fits every box size with the bands
        /// at their own width. False for any element that is not a portrait
        /// frame: it keeps the theme's procedural rim.</summary>
        public static bool TryGetFrame(UiThemeId theme, UiElement element, out UiKitSprite sprite)
        {
            return Frames.TryGetValue((theme, element), out sprite);
        }

        /// <summary>The steel stud placed five times along the Collar &amp; Tag
        /// collar band (it is left out of the panel PNG so 9-slicing cannot
        /// smear it). Jelly Toybox has no collar.</summary>
        public static bool TryGetCollarStud(UiThemeId theme, out UiKitSprite sprite)
        {
            sprite = CollarStudSprite;
            return theme == UiThemeId.CollarAndTag;
        }

        /// <summary>#959: the world marker (#844) drawn in <paramref name="theme"/>:
        /// the speech bubble over a dog, or the gold or grey expansion lock.
        /// Every marker exists in both themes. A marker is drawn whole, never
        /// 9-sliced.</summary>
        public static UiKitSprite Marker(UiThemeId theme, UiMarker marker)
        {
            return Markers[(theme, marker)];
        }

        /// <summary>The project path of the imported PNG.</summary>
        public static string AssetPath(UiKitSprite sprite)
        {
            return ResourcesRoot + sprite.ResourcePath + PngExtension;
        }

        private static int NearestHeight(int[] heights, float heightPx)
        {
            var best = heights[0];
            foreach (var candidate in heights)
            {
                if (Math.Abs(candidate - heightPx) < Math.Abs(best - heightPx))
                {
                    best = candidate;
                }
            }

            return best;
        }

        private static void AddButton(UiThemeId theme, UiElement element, int heightPx, int widthPx, int borderPx, int bottomPx)
        {
            var sprite = Make(theme, string.Empty, ButtonFile(element) + "-" + heightPx, widthPx, heightPx, borderPx, bottomPx,
                EdgeMarginPx, fixedHeight: true);
            Buttons[(theme, element, heightPx)] = sprite;
            Everything.Add(sprite);
        }

        private static void AddPiece(UiThemeId theme, UiElement element, string file, int tapWidthPx, int tapHeightPx,
            int borderPx, int bottomPx, int marginPx, bool fixedHeight)
        {
            AddPiece(theme, element, string.Empty, file, tapWidthPx, tapHeightPx, borderPx, bottomPx, marginPx, fixedHeight);
        }

        private static void AddPiece(UiThemeId theme, UiElement element, string set, string file, int tapWidthPx,
            int tapHeightPx, int borderPx, int bottomPx, int marginPx, bool fixedHeight)
        {
            var sprite = Make(theme, set, file, tapWidthPx, tapHeightPx, borderPx, bottomPx, marginPx, fixedHeight);
            Pieces[(theme, element)] = sprite;
            Everything.Add(sprite);
        }

        // #958: a HUD piece drawn whole, never 9-sliced (the gear button and the
        // coin): a square tap rect, the rim margin on each side and the shadow
        // below, and no border.
        private static void AddUnstretched(UiThemeId theme, UiElement element, string file, int sizePx, int marginPx,
            int shadowPx, bool fixedHeight)
        {
            var side = sizePx + marginPx + marginPx;
            var sprite = new UiKitSprite(
                ResourcePath(theme, HudFolder + "/", file),
                NoMarginPx, NoMarginPx, NoMarginPx, NoMarginPx,
                side, side + shadowPx, marginPx, marginPx, sizePx, sizePx, fixedHeight);
            Pieces[(theme, element)] = sprite;
            Everything.Add(sprite);
        }

        // #959: a world marker, drawn whole: a square tap rect at the artboard's
        // top-left with only the drop shadow below it, and no border.
        private static void AddMarker(UiThemeId theme, UiMarker marker, string file, int sizePx, int shadowPx)
        {
            var sprite = new UiKitSprite(
                ResourcePath(theme, MarkersFolder + "/", file),
                NoMarginPx, NoMarginPx, NoMarginPx, NoMarginPx,
                sizePx, sizePx + shadowPx, NoMarginPx, NoMarginPx, sizePx, sizePx, fixedHeight: false);
            Markers[(theme, marker)] = sprite;
            Everything.Add(sprite);
        }

        // #960: the coach's paw badge, drawn whole: the 52 px disc at the
        // artboard's top-left (any rim is inside it) with its shadow below.
        private static void AddPawBadge(UiThemeId theme)
        {
            var sprite = new UiKitSprite(
                ResourcePath(theme, OnboardingFolder + "/", "paw-badge"),
                NoMarginPx, NoMarginPx, NoMarginPx, NoMarginPx,
                PawBadgeDiscPx, PawBadgeDiscPx + PawBadgeShadowPx, NoMarginPx, NoMarginPx, PawBadgeDiscPx, PawBadgeDiscPx,
                fixedHeight: true);
            PawBadges[theme] = sprite;
            Everything.Add(sprite);
        }

        // #961: the close button (#847), drawn whole: the 72 px disc with the
        // rim margin around it and the shadow below, as a kit button is.
        private static void AddCloseButton(UiThemeId theme)
        {
            var side = CloseButtonSizePx + EdgeMarginPx + EdgeMarginPx;
            var sprite = new UiKitSprite(
                ResourcePath(theme, SharedFolder + "/", "close-button"),
                NoMarginPx, NoMarginPx, NoMarginPx, NoMarginPx,
                side, side + CloseButtonShadowPx, EdgeMarginPx, EdgeMarginPx, CloseButtonSizePx, CloseButtonSizePx,
                fixedHeight: true);
            Pieces[(theme, UiElement.CloseButton)] = sprite;
            Everything.Add(sprite);
        }

        // #961: a round portrait ring (#847), drawn whole and hollow: the
        // opening is the portrait's own rect, centred, with the ring around it.
        private static void AddPortraitRing(UiThemeId theme, int openingPx, int marginPx)
        {
            var side = openingPx + marginPx + marginPx;
            var sprite = new UiKitSprite(
                ResourcePath(theme, SharedFolder + "/", "portrait-ring-" + openingPx),
                NoMarginPx, NoMarginPx, NoMarginPx, NoMarginPx,
                side, side, marginPx, marginPx, openingPx, openingPx,
                fixedHeight: true, hollow: true);
            PortraitRings[(theme, openingPx)] = sprite;
            Everything.Add(sprite);
        }

        // #962: the square portrait frame (#847), hollow and 9-sliced: the
        // opening is the live render's own rect and the border is just the
        // bands, so it stretches to any box (the opening has square corners).
        private static void AddPortraitFrame(UiThemeId theme)
        {
            var side = PortraitFrameOpeningPx + PortraitFrameMarginPx + PortraitFrameMarginPx;
            var sprite = new UiKitSprite(
                ResourcePath(theme, SharedFolder + "/", "portrait-frame"),
                PortraitFrameMarginPx, PortraitFrameMarginPx, PortraitFrameMarginPx, PortraitFrameMarginPx,
                side, side, PortraitFrameMarginPx, PortraitFrameMarginPx, PortraitFrameOpeningPx, PortraitFrameOpeningPx,
                fixedHeight: false, hollow: true);
            Frames[(theme, UiElement.PortraitRing)] = sprite;
            Everything.Add(sprite);
        }

        // #962: a level pip (#847), drawn whole and exactly its size: any rim
        // is inside the art.
        private static void AddPip(UiThemeId theme, UiElement element, string file)
        {
            var sprite = new UiKitSprite(
                ResourcePath(theme, ProfilesFolder + "/", file),
                NoMarginPx, NoMarginPx, NoMarginPx, NoMarginPx,
                PipSizePx, PipSizePx, NoMarginPx, NoMarginPx, PipSizePx, PipSizePx, fixedHeight: true);
            Pieces[(theme, element)] = sprite;
            Everything.Add(sprite);
        }

        // #963: the Settings menu's own pieces (#848). The tabs are bones or
        // pills like the kit buttons, with the same borders at each height;
        // the toggle track's borders cover its whole height; the knob is drawn
        // whole; the theme cards stretch both ways, with room on every side
        // for the selected card's rim.
        private static void AddSettingsPieces(UiThemeId theme)
        {
            const string set = SettingsFolder + "/";
            foreach (var element in new[] { UiElement.TabActive, UiElement.TabInactive })
            {
                var file = element == UiElement.TabActive ? "tab-active-" : "tab-inactive-";
                AddTab(theme, element, Make(theme, set, file + SidebarTabHeightPx, SidebarTabWidthPx, SidebarTabHeightPx,
                    Button96BorderPx, Button96BottomPx, EdgeMarginPx, fixedHeight: true), SidebarTabHeightPx);
                AddTab(theme, element, Make(theme, set, file + SubTabHeightPx, SubTabWidthPx, SubTabHeightPx,
                    Button72BorderPx, Button72BottomPx, EdgeMarginPx, fixedHeight: true), SubTabHeightPx);
            }

            AddPiece(theme, UiElement.ToggleTrackOn, set, "toggle-track-on", ToggleTrackWidthPx, ToggleTrackHeightPx,
                ToggleTrackBorderPx, ToggleTrackBorderPx, EdgeMarginPx, fixedHeight: true);
            AddPiece(theme, UiElement.ToggleTrackOff, set, "toggle-track-off", ToggleTrackWidthPx, ToggleTrackHeightPx,
                ToggleTrackBorderPx, ToggleTrackBorderPx, EdgeMarginPx, fixedHeight: true);

            var knob = new UiKitSprite(
                ResourcePath(theme, set, "toggle-knob"),
                NoMarginPx, NoMarginPx, NoMarginPx, NoMarginPx,
                ToggleKnobSizePx, ToggleKnobSizePx, NoMarginPx, NoMarginPx, ToggleKnobSizePx, ToggleKnobSizePx,
                fixedHeight: true);
            Pieces[(theme, UiElement.ToggleKnob)] = knob;
            Everything.Add(knob);

            AddPiece(theme, UiElement.ThemeCard, set, "theme-card", ThemeCardWidthPx, ThemeCardHeightPx,
                ThemeCardBorderPx, ThemeCardBorderPx, ThemeCardMarginPx, fixedHeight: false);
            AddPiece(theme, UiElement.ThemeCardSelected, set, "theme-card-selected", ThemeCardWidthPx, ThemeCardHeightPx,
                ThemeCardBorderPx, ThemeCardBorderPx, ThemeCardMarginPx, fixedHeight: false);
        }

        private static void AddTab(UiThemeId theme, UiElement element, UiKitSprite sprite, int heightPx)
        {
            Tabs[(theme, element, heightPx)] = sprite;
            Everything.Add(sprite);
        }

        // Every export's artboard is its tap rect plus the rim margin on each
        // side; the drop shadow adds the bottom border's extra below.
        private static UiKitSprite Make(UiThemeId theme, string set, string file, int tapWidthPx, int tapHeightPx,
            int borderPx, int bottomPx, int marginPx, bool fixedHeight)
        {
            var artboardWidth = tapWidthPx + marginPx + marginPx;
            var artboardHeight = tapHeightPx + marginPx + marginPx + (bottomPx - borderPx);

            return new UiKitSprite(
                ResourcePath(theme, set, file),
                borderPx, borderPx, borderPx, bottomPx,
                artboardWidth, artboardHeight, marginPx, marginPx, tapWidthPx, tapHeightPx, fixedHeight);
        }

        // UiChrome/<theme>/<file> for the kit, UiChrome/hud/<theme>/<file> for
        // the HUD pieces (mirroring art-source/ui/kit/ and art-source/ui/hud/).
        private static string ResourcePath(UiThemeId theme, string set, string file)
        {
            return ResourceFolder + "/" + set + UiThemeRegistry.SaveKey(theme) + "/" + file;
        }

        private static string ButtonFile(UiElement element)
        {
            switch (element)
            {
                case UiElement.ButtonPositive:
                    return "button-positive";
                case UiElement.ButtonPrimary:
                    return "button-primary";
                case UiElement.ButtonNeutral:
                    return "button-neutral";
                default:
                    return "button-disabled";
            }
        }
    }
}
