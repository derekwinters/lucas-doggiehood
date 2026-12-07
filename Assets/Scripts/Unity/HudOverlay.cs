using System;
using Doggiehood.Core.Economy;
using Doggiehood.Core.Quests;
using Doggiehood.Core.Ui;
using Doggiehood.Core.World;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>The two HUD corners the persistent HUD pins to (hud.md): the
    /// currency chip/gear reserve <see cref="TopRight"/>, and the non-modal toast
    /// lane (#562) reserves <see cref="TopLeft"/> — mirrored reservations in
    /// opposite corners.</summary>
    public enum HudCorner
    {
        TopLeft,
        TopRight,
    }

    /// <summary>
    /// Persistent HUD (#159): the currency chip in the top-right, with the
    /// Settings gear (#219) owning the very corner and the chip nudged just
    /// inboard to its left (settings.md decision ①). The chip now wears the full
    /// Candy Cottage chrome (#65/#296) — a cream pill with a thick Ink outline,
    /// a hard straight-down drop-shadow, and a gold coin token beside the live
    /// tabular balance — restyling the graybox <c>GUI.Box</c> without re-laying
    /// it out (hud.md wireframe #174 keeps the top-right anchor and the shared
    /// <c>CurrencyChip</c> constants).
    ///
    /// Kept on IMGUI (the gear is already IMGUI). #958: the chip, coin token and
    /// gear are drawn from the active theme's approved HUD art (#843) through
    /// <see cref="ThemedGui"/>, 9-sliced where they stretch; when a sprite
    /// cannot load they fall back to the theme's procedural paint (a runtime
    /// white circle texture, tinted per layer and capped-and-stretched into a
    /// stadium). No decision logic here — the balance text comes from Core,
    /// read live off the wallet each frame (never cached). Every geometry/style
    /// value is a named constant (#161), asserted by EditMode tests.
    /// </summary>
    public sealed class HudOverlay : MonoBehaviour
    {
        // --- CurrencyChip layout constants (shared-components.md #173) ---
        // #440: the chip height matches the Settings gear (GearButtonSizePx 88),
        // and its interior is scaled by x1.375 (=88/64) so the taller pill stays
        // balanced rather than gaining dead vertical padding.
        public const float HeightPx = 88f;
        public const float CoinDiameterPx = 60f;
        public const float PaddingLeftPx = 14f;   // coin inset
        public const float PaddingRightPx = 36f;  // number inset
        public const float IconGapPx = 17f;        // coin -> number (mockup gap)
        public const int FontSizePx = 46;          // balance (tabular)

        // --- Shared Candy Cottage baseline (shared-components.md #65) ---
        public const float OutlineThicknessPx = 6f;      // Ink outline on all chrome
        public const float ShadowOffsetPx = 8f;          // hard drop-shadow, straight down, no blur
        public const float PillRadiusPx = 999f;          // full pill (stadium) ends
        public const float CoinOutlineThicknessPx = 4f;  // coin token's ink ring (mockup .coin)

        // Content-width model: with tabular figures every glyph advances the same
        // amount, so the chip width derives deterministically from the label
        // length rather than needing headless font metrics.
        public const float DigitAdvancePx = 22f;

        // --- HUD placement (hud.md #174) ---
        public const float HudEdgeMarginPx = 36f;  // inset from the safe-area top to the chip
        public const float ChipGearGapPx = 16f;    // gap between the chip's right edge and the gear

        // --- Reserved toast lane (hud.md #562 / toast.md) ---
        // The top-left corner is reserved for the single non-modal toast
        // notification, mirroring the top-right CurrencyChip reservation in the
        // opposite corner. HudOverlay only reserves the lane — nothing else
        // renders top-left; the toast itself is drawn by ToastView, whose own size
        // constants (ToastHeightPx / ToastMaxWidthPx) this reservation reads. The
        // lane margins match the toast's own ToastLaneTopMarginPx / LeftMarginPx.
        public const HudCorner HudChipAnchor = HudCorner.TopRight;
        public const HudCorner HudToastLaneAnchor = HudCorner.TopLeft;
        public const float HudToastLaneTopMarginPx = 32f;
        public const float HudToastLaneLeftMarginPx = 36f;

        // --- Next-quest countdown (hud.md #683) ---
        // A smaller CurrencyChip-shaped pill pinned just inboard-left of the
        // currency chip, on the chip/gear centreline, showing HH:MM until the
        // next quest lands. The five wireframe constants are below; the pill's
        // interior insets are the CurrencyChip's own, scaled to the smaller
        // height (and the digit advance to the smaller font), so the pill is the
        // same component one size down rather than a new set of numbers.
        public const HudCorner HudNextQuestAnchor = HudCorner.TopRight;
        public const float HudNextQuestGapPx = 36f;        // countdown right edge -> chip left edge
        public const float NextQuestChipHeightPx = 64f;    // one size below the 88 px chip and gear
        public const float NextQuestIconDiameterPx = 44f;  // quest speech-bubble icon
        public const int NextQuestFontPx = 36;             // tabular HH:MM digits

        public const float NextQuestPaddingLeftPx = PaddingLeftPx * NextQuestChipHeightPx / HeightPx;
        public const float NextQuestPaddingRightPx = PaddingRightPx * NextQuestChipHeightPx / HeightPx;
        public const float NextQuestIconGapPx = IconGapPx * NextQuestChipHeightPx / HeightPx;
        public const float NextQuestCharAdvancePx = DigitAdvancePx * NextQuestFontPx / FontSizePx;

        // The icon is the shared SpeechBubbleIndicator (shared-components.md:
        // bubble 104, tail 24, dots 13) drawn at NextQuestIconDiameterPx, so the
        // HUD reads as "quests" with the same mark the dogs wear.
        public const float SpeechBubbleDiameterPx = 104f;
        public const float SpeechBubbleTailSizePx = 24f;
        public const float SpeechBubbleDotDiameterPx = 13f;
        public const int SpeechBubbleDotCount = 3;
        public const float SpeechBubbleDotPitchDiameters = 2f;   // dot centre spacing, in dot diameters
        public const float NextQuestIconScale = NextQuestIconDiameterPx / SpeechBubbleDiameterPx;

        // --- Floating coin-delta label (#542, shared-components.md CurrencyChip) ---
        // The rise distance / rise+fade duration / count-up duration are pure
        // animation math and live on the Core CoinChipAnimation type; these two
        // are the label's render layout (font size, and the gap from the chip's
        // bottom edge to where the label starts). Named constants, no inline
        // literals (#161).
        public const int DeltaFontSizePx = 32;
        public const float DeltaOffsetYPx = 12f;

        // Settings gear entry point, from the #218 wireframe constants
        // (settings.md: GearButtonSizePx 88, GearMarginPx 32).
        private const float GearButtonSizePx = 88f;
        private const float GearMarginPx = 32f;

        // --- Procedural gear icon (#370) ---
        // The gear was the last HUD affordance still drawn as a default IMGUI
        // button with a font glyph (⚙, U+2699); the bundled DejaVuSans font has
        // no coverage for it, so on device it fell back to an empty gray box
        // (the #291 font/shader-stripping risk). It now wears the shared Candy
        // Cottage chrome and a procedural ink toothed-disc icon — no font glyph,
        // no raster art — mirroring the coach-bar paw badge (#297). Toothed disc:
        // GearToothCount ink tooth-discs orbiting the hub at GearToothOrbitRadiusPx
        // (poking past the ink body disc), with a cream hub hole. No inline
        // geometry literals (#161).
        public const int GearToothCount = 8;
        public const float GearBodyDiameterPx = 46f;       // central ink cog disc
        public const float GearToothDiameterPx = 14f;      // each radial tooth disc
        public const float GearToothOrbitRadiusPx = 26f;   // tooth center distance from the hub
        public const float GearHubDiameterPx = 18f;        // cream hub hole

        // Procedural chrome is drawn by the shared CandyChrome helper (#297) —
        // the same white-AA-circle routine established here in #296, extracted
        // so the onboarding coach bar draws identical chrome without duplication.
        private static GUIStyle labelStyle;
        private static GUIStyle deltaLabelStyle;
        private static GUIStyle nextQuestLabelStyle;

        private GameState state;

        // #542: the currently-playing balance-change animation (null when the
        // chip is at rest), plus the elapsed seconds driving it. Set by the
        // wallet-change handler; ticked in Update; read by OnGUI to draw the
        // count-up value and the floating delta label.
        private Wallet subscribedWallet;
        private CoinChipAnimation animation;
        private float animElapsedSec;

        /// <summary>Raised when the HUD gear is tapped — the bootstrap wires
        /// this to open the Settings panel (#219).</summary>
        public event Action GearTapped;

        public void Init(GameState state)
        {
            if (subscribedWallet != null)
            {
                subscribedWallet.CoinsChanged -= OnCoinsChanged;
            }

            this.state = state;
            subscribedWallet = state == null ? null : state.Wallet;
            if (subscribedWallet != null)
            {
                subscribedWallet.CoinsChanged += OnCoinsChanged;
            }
        }

        private void OnDestroy()
        {
            if (subscribedWallet != null)
            {
                subscribedWallet.CoinsChanged -= OnCoinsChanged;
                subscribedWallet = null;
            }
        }

        /// <summary>The active balance-change animation, or <c>null</c> when the
        /// chip is at rest. #542 — exposed so the wiring can be asserted.</summary>
        public CoinChipAnimation CurrentDelta => animation;

        /// <summary>#542: on a wallet change, start a fresh animation counting
        /// from whatever balance is currently displayed (so a change mid-tween
        /// re-targets rather than snapping) to the new live total, and spawn the
        /// floating delta label for the signed change.</summary>
        private void OnCoinsChanged(int delta)
        {
            var newBalance = state.Wallet.Coins;
            var currentDisplayed = animation == null
                ? newBalance - delta
                : animation.DisplayedBalance(animElapsedSec);
            animation = new CoinChipAnimation(currentDisplayed, newBalance, delta);
            animElapsedSec = 0f;
        }

        private void Update()
        {
            if (animation == null)
            {
                return;
            }

            animElapsedSec += Time.unscaledDeltaTime;
            if (animation.IsFinished(animElapsedSec))
            {
                animation = null;
            }
        }

        /// <summary>The chip's current balance, straight off the live wallet
        /// (bare tabular number — the coin token supplies the meaning).</summary>
        public string Label
        {
            get { return state == null ? string.Empty : CurrencyChip.Label(state.Wallet.Coins); }
        }

        /// <summary>#542: the balance to paint on the chip at
        /// <paramref name="elapsedSec"/> into the current animation — the
        /// count-up tween value while a change is in flight, otherwise the raw
        /// live balance. This is what the chip draws, so the number counts up
        /// instead of snapping to the new total.</summary>
        public string DisplayedLabel(float elapsedSec)
        {
            if (state == null)
            {
                return string.Empty;
            }

            return animation == null
                ? CurrencyChip.Label(state.Wallet.Coins)
                : CurrencyChip.Label(animation.DisplayedBalance(elapsedSec));
        }

        /// <summary>#542/#966: the active theme's colour for a delta role — its
        /// positive (leaf / lime) button colour for a gain, its primary
        /// (collar red / orange) for a spend. The deeper end of each button's
        /// gradient, so the number reads over the world.</summary>
        public static Color DeltaColor(CoinDeltaRole role)
        {
            var element = role == CoinDeltaRole.Gain ? UiElement.ButtonPositive : UiElement.ButtonPrimary;
            return UiTheme.ToColor(UiTheme.Style(element).FillBottom);
        }

        /// <summary>#542: the floating delta label's rect for a given rise
        /// offset. It starts <c>DeltaOffsetYPx</c> below the chip's bottom edge,
        /// centred horizontally under the chip, and rises (moves up — decreasing
        /// y in IMGUI's top-left origin) by <paramref name="riseOffsetPx"/> as
        /// the animation plays.</summary>
        public static Rect ComputeDeltaLabelRect(Rect chip, float riseOffsetPx)
        {
            var y = chip.yMax + DeltaOffsetYPx - riseOffsetPx;
            return new Rect(chip.x, y, chip.width, DeltaFontSizePx);
        }

        /// <summary>The Settings gear rect: the top-right corner of the HUD,
        /// inset by <c>GearMarginPx</c> from the raw screen edge (wireframe
        /// decision ① — gear furthest right; kept as-is by #296).</summary>
        public static Rect ComputeGearRect(float screenWidth, float screenHeight)
        {
            return new Rect(
                screenWidth - GearButtonSizePx - GearMarginPx,
                GearMarginPx,
                GearButtonSizePx,
                GearButtonSizePx);
        }

        /// <summary>The chip's total width, derived from its regions (never a
        /// magic number): outline both sides + coin inset + coin + gap + the
        /// tabular number + number inset.</summary>
        public static float ComputeChipWidth(string label)
        {
            var digits = label == null ? 0 : label.Length;
            return 2f * OutlineThicknessPx + PaddingLeftPx + CoinDiameterPx + IconGapPx
                + digits * DigitAdvancePx + PaddingRightPx;
        }

        /// <summary>The reserved top-left toast lane rect (hud.md #562): a corner
        /// rect at the lane margins, sized to the toast's full reserved footprint
        /// (<see cref="ToastView.ToastMaxWidthPx"/> × <see cref="ToastView.ToastHeightPx"/>).
        /// Nothing else in the HUD renders here — <see cref="ToastView"/> owns it.
        /// IMGUI top-left origin, mirroring <see cref="ComputeGearRect"/> in the
        /// opposite corner.</summary>
        public static Rect ComputeToastLaneRect()
        {
            return new Rect(
                HudToastLaneLeftMarginPx,
                HudToastLaneTopMarginPx,
                ToastView.ToastMaxWidthPx,
                ToastView.ToastHeightPx);
        }

        /// <summary>The currency chip rect. Its right edge sits inboard-left of
        /// the gear so the gear owns the corner (decision ①), and it shares the
        /// gear's <b>vertical centreline</b> (#440) so the two read as one clean
        /// row — its <c>y</c> is derived from the gear's on-screen middle and the
        /// chip's own height rather than a separate safe-area top inset (which is
        /// superseded now that the chip matches the gear's height). IMGUI/top-left
        /// origin; <paramref name="safeArea"/> is Unity's bottom-left-origin
        /// <c>Screen.safeArea</c>.</summary>
        public static Rect ComputeChipRect(float screenWidth, float screenHeight, Rect safeArea, float chipWidth)
        {
            var gear = ComputeGearRect(screenWidth, screenHeight);
            var y = gear.center.y - HeightPx / 2f;
            var rightEdge = gear.xMin - ChipGearGapPx;
            var x = rightEdge - chipWidth;
            return new Rect(x, y, chipWidth, HeightPx);
        }

        /// <summary>#683: the next-quest countdown text at
        /// <paramref name="nowUtc"/> — <c>HH:MM</c> until the next quest lands,
        /// or <c>null</c> when the readout is hidden (no empty quest slot, or
        /// onboarding still running). Core decides both the wait and whether it
        /// shows; this only asks.</summary>
        public string NextQuestLabel(DateTime nowUtc)
        {
            if (state == null)
            {
                return null;
            }

            var wait = state.Quests.TimeUntilNextQuestAt(nowUtc);
            return wait.HasValue ? NextQuestCountdown.Label(wait.Value) : null;
        }

        /// <summary>#683: the countdown pill's width, derived from its regions
        /// the same way as <see cref="ComputeChipWidth"/>: outline both sides +
        /// icon inset + icon + gap + the tabular text + text inset.</summary>
        public static float ComputeNextQuestWidth(string label)
        {
            var chars = label == null ? 0 : label.Length;
            return 2f * OutlineThicknessPx + NextQuestPaddingLeftPx + NextQuestIconDiameterPx
                + NextQuestIconGapPx + chars * NextQuestCharAdvancePx + NextQuestPaddingRightPx;
        }

        /// <summary>#683: the countdown pill rect — its right edge
        /// <see cref="HudNextQuestGapPx"/> inboard-left of the currency chip's
        /// left edge, and vertically centred on the chip's (and so the gear's)
        /// centreline, so the three read as one row. Grows leftward. IMGUI
        /// top-left origin.</summary>
        public static Rect ComputeNextQuestRect(Rect chip, float width)
        {
            var rightEdge = chip.xMin - HudNextQuestGapPx;
            var y = chip.center.y - NextQuestChipHeightPx / 2f;
            return new Rect(rightEdge - width, y, width, NextQuestChipHeightPx);
        }

        /// <summary>Raises <see cref="GearTapped"/>; the IMGUI gear button
        /// calls this, and tests drive it directly.</summary>
        public void TapGear()
        {
            GearTapped?.Invoke();
        }

        /// <summary>#868: where the HUD reads "now" for the next-quest
        /// countdown. The device clock in play; a staged store shot pins it to
        /// the showcase's fixed time (STORE-SHOT-016).</summary>
        public Func<DateTime> Clock { get; set; } = () => DateTime.UtcNow;

        private void OnGUI()
        {
            Paint();
        }

        /// <summary>Draws the HUD for the current IMGUI event. Called from
        /// <c>OnGUI</c> in play; #868's store capture calls it from its own
        /// IMGUI pass, since a camera render does not include IMGUI.</summary>
        public void Paint()
        {
            if (state == null)
            {
                return;
            }

            var label = DisplayedLabel(animElapsedSec);
            var width = ComputeChipWidth(label);
            var chip = ComputeChipRect(Screen.width, Screen.height, Screen.safeArea, width);
            DrawChip(chip, label);
            DrawDelta(chip);

            // #683: painted only while Core says a slot is open; no hit target
            // (a label, not a button), so it never blocks a tap on the world.
            // The HH:MM text changes at most once a minute by construction.
            var nextQuest = NextQuestLabel(Clock());
            if (nextQuest != null)
            {
                DrawNextQuest(ComputeNextQuestRect(chip, ComputeNextQuestWidth(nextQuest)), nextQuest);
            }

            var gear = ComputeGearRect(Screen.width, Screen.height);
            DrawGear(gear);
            // Device-safe tap region: a transparent hit target over the drawn
            // gear (GUIStyle.none carries no default skin, no font glyph).
            if (GUI.Button(gear, GUIContent.none, GUIStyle.none))
            {
                TapGear();
            }
        }

        /// <summary>#958: whether the gear's glyph is drawn in code. The approved
        /// gear art (#843) has the glyph baked in, so it is only drawn in code
        /// over the procedural fallback disc, when that art cannot load.</summary>
        public static bool DrawsProceduralGearGlyph(Rect gear)
        {
            return !ThemedGui.TryKit(gear, UiElement.GearButton, out _);
        }

        /// <summary>Draws the gear button in the active theme (#966): a tennis
        /// ball in Collar &amp; Tag, a glossy blue disc in Jelly Toybox. #958: from
        /// the theme's approved gear art, glyph included; when that cannot load,
        /// the procedural disc plus the procedural toothed-disc glyph in the
        /// element's text colour (CandyChrome, no font glyph).</summary>
        private void DrawGear(Rect gear)
        {
            var proceduralGlyph = DrawsProceduralGearGlyph(gear);
            ThemedGui.Draw(gear, UiElement.GearButton);
            if (proceduralGlyph)
            {
                DrawGearIcon(gear.center);
            }
        }

        /// <summary>The procedural gear icon: <c>GearToothCount</c> tooth-discs
        /// orbiting the hub (poking past the body), a solid body disc fusing them
        /// into one cog, then a hub hole in the button's fill. No emoji glyph or
        /// raster art, so it renders identically on device.</summary>
        private static void DrawGearIcon(Vector2 center)
        {
            for (var i = 0; i < GearToothCount; i++)
            {
                var angle = (Mathf.PI * 2f) * i / GearToothCount;
                var tx = center.x + Mathf.Cos(angle) * GearToothOrbitRadiusPx;
                var ty = center.y + Mathf.Sin(angle) * GearToothOrbitRadiusPx;
                DrawInkDisc(tx, ty, GearToothDiameterPx);
            }

            DrawInkDisc(center.x, center.y, GearBodyDiameterPx);

            var gearStyle = UiTheme.Style(UiElement.GearButton);
            var hub = new Rect(
                center.x - GearHubDiameterPx / 2f,
                center.y - GearHubDiameterPx / 2f,
                GearHubDiameterPx,
                GearHubDiameterPx);
            CandyChrome.DrawCircle(hub, UiTheme.ToColor(gearStyle.FillTop));
        }

        private static void DrawInkDisc(float centerX, float centerY, float diameter)
        {
            CandyChrome.DrawCircle(
                new Rect(centerX - diameter / 2f, centerY - diameter / 2f, diameter, diameter),
                UiTheme.ToColor(UiTheme.Style(UiElement.GearButton).TextColor));
        }

        /// <summary>Draws the currency chip in the active theme (#966): a brushed
        /// steel pill (Collar &amp; Tag) or a jelly pill, the brass / glossy gold
        /// coin token at its fixed spot, then the tabular balance. Positions are
        /// layout constants, identical under every theme.</summary>
        private void DrawChip(Rect chip, string label)
        {
            ThemedGui.Draw(chip, UiElement.HudChip);

            var coinX = chip.x + OutlineThicknessPx + PaddingLeftPx;
            var coinY = chip.center.y - CoinDiameterPx / 2f;
            ThemedGui.Draw(new Rect(coinX, coinY, CoinDiameterPx, CoinDiameterPx), UiElement.Coin);

            var numX = coinX + CoinDiameterPx + IconGapPx;
            var numRight = chip.xMax - OutlineThicknessPx - PaddingRightPx;
            var numRect = new Rect(numX, chip.y, Mathf.Max(0f, numRight - numX), chip.height);
            GUI.Label(numRect, label, LabelStyle());
        }

        /// <summary>#542: draws the transient floating delta label below the
        /// chip when a balance-change animation is playing — the signed "+N"/"−N"
        /// in its role color, rising and fading per the Core animation state.
        /// Purely decorative: no hit target, never blocks a tap.</summary>
        private void DrawDelta(Rect chip)
        {
            if (animation == null)
            {
                return;
            }

            var rect = ComputeDeltaLabelRect(chip, animation.RiseOffsetPx(animElapsedSec));
            var style = DeltaLabelStyle();
            style.normal.textColor = DeltaColor(animation.Role);

            var previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, animation.Alpha(animElapsedSec));
            GUI.Label(rect, animation.DeltaText, style);
            GUI.color = previous;
        }

        /// <summary>#683/#966: draws the next-quest countdown pill — the same chip
        /// chrome as the currency chip, one size down, in the active theme — the
        /// speech-bubble icon, then the tabular <c>HH:MM</c>. Decorative only —
        /// no hit target.</summary>
        private void DrawNextQuest(Rect pill, string label)
        {
            ThemedGui.Draw(pill, UiElement.HudChip);

            var iconX = pill.x + OutlineThicknessPx + NextQuestPaddingLeftPx;
            var iconY = pill.center.y - NextQuestIconDiameterPx / 2f;
            DrawSpeechBubbleIcon(new Rect(iconX, iconY, NextQuestIconDiameterPx, NextQuestIconDiameterPx));

            var textX = iconX + NextQuestIconDiameterPx + NextQuestIconGapPx;
            var textRight = pill.xMax - OutlineThicknessPx - NextQuestPaddingRightPx;
            var textRect = new Rect(textX, pill.y, Mathf.Max(0f, textRight - textX), pill.height);
            GUI.Label(textRect, label, NextQuestLabelStyle());
        }

        /// <summary>#683/#966: the SpeechBubbleIndicator mark at icon size — a
        /// themed bubble with a tail at its lower left and three "…" dots, every
        /// size scaled from the shared component's constants by
        /// <see cref="NextQuestIconScale"/>.</summary>
        private static void DrawSpeechBubbleIcon(Rect icon)
        {
            var bubble = UiTheme.Style(UiElement.SpeechBubble);
            var tail = SpeechBubbleTailSizePx * NextQuestIconScale;
            var tailColor = UiTheme.ToColor(bubble.RimWidthPx > 0f ? bubble.RimColor : bubble.TextColor);
            CandyChrome.DrawCircle(new Rect(icon.x, icon.yMax - tail, tail, tail), tailColor);
            ThemedGui.Draw(icon, UiElement.SpeechBubble);

            var dot = SpeechBubbleDotDiameterPx * NextQuestIconScale;
            var pitch = dot * SpeechBubbleDotPitchDiameters;
            var firstX = icon.center.x - pitch * (SpeechBubbleDotCount - 1) / 2f;
            for (var i = 0; i < SpeechBubbleDotCount; i++)
            {
                DrawDot(firstX + i * pitch, icon.center.y, dot, UiTheme.ToColor(bubble.TextColor));
            }
        }

        private static void DrawDot(float centerX, float centerY, float diameter, Color color)
        {
            CandyChrome.DrawCircle(
                new Rect(centerX - diameter / 2f, centerY - diameter / 2f, diameter, diameter), color);
        }

        private static GUIStyle NextQuestLabelStyle()
        {
            if (nextQuestLabelStyle == null)
            {
                nextQuestLabelStyle = new GUIStyle
                {
                    fontSize = NextQuestFontPx,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                };
            }

            return ThemedGui.ApplyText(nextQuestLabelStyle, UiTextRole.Button, UiElement.HudChip);
        }

        private static GUIStyle DeltaLabelStyle()
        {
            if (deltaLabelStyle == null)
            {
                deltaLabelStyle = new GUIStyle
                {
                    fontSize = DeltaFontSizePx,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                };
            }

            return ThemedGui.ApplyText(deltaLabelStyle, UiTextRole.Button);
        }

        private static GUIStyle LabelStyle()
        {
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle
                {
                    fontSize = FontSizePx,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                };
            }

            return ThemedGui.ApplyText(labelStyle, UiTextRole.Button, UiElement.HudChip);
        }
    }
}
