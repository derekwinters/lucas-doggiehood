<!-- store: omit -->

# Shared UI Components

*Wireframe issue: [#173](https://github.com/derekwinters/lucas-doggiehood/issues/173) (stub established in [#172](https://github.com/derekwinters/lucas-doggiehood/issues/172)). Style source: [Art & UI Style](../world/art-style.md) ([#65](https://github.com/derekwinters/lucas-doggiehood/issues/65)).*
*Mockup: [mockups/shared-components.html](mockups/shared-components.html).*

**Reference resolution: 1920×1200 (16:10 tablet, landscape — [#22](https://github.com/derekwinters/lucas-doggiehood/issues/22)).** Every layout constant on this page is authored against that reference; a Unity `CanvasScaler` scales from it. See the [target platform note](index.md#target-platform-reference-resolution).

Atomic, reusable UI pieces are documented **once, here**, and referenced by every per-screen [wireframe](index.md) that uses them — never re-specified per screen. This page is the shared reference: a screen's page names a component and points here, rather than restating its shape, outline, or shadow.

The **style** of every component below comes from the **active UI theme** ([#966](https://github.com/derekwinters/lucas-doggiehood/issues/966)): Collar & Tag (default) or Jelly Toybox, both defined in [Art & UI Style](../world/art-style.md). This page pulls the rules that apply to *every* component forward as the shared baseline; the full rationale and the reference mockup live on that page. What this page adds on top of style is **layout**: each component's regions and its named layout constants (per [#161](../../engineering/tech-stack.md#geometry-layout-and-tuning-values-are-named-variables)), which implementation declares and EditMode tests assert against.

## Shared baseline: layout constants and per-theme paint

The baseline is split in two ([#966](https://github.com/derekwinters/lucas-doggiehood/issues/966)):

- **Layout constants are shared by every theme** and never vary with it: sizes, paddings, anchors, corner radii and tap targets (the tables below and on each screen's page). A theme cannot move or resize anything.
- **Paint is per theme:** fill and gradient, rim, drop shadow, shape (bone, pill, disc), decoration (collar band and studs, two-step ring), text colour and font. A screen asks for an element by role and the active theme supplies its paint; see [Art & UI Style](../world/art-style.md#ui-chrome-switchable-themes) for both looks and the three theme invariants.

Both themes keep a chunky, rounded, toy-like feel; neither uses a blurred shadow.

> **How the spec is changing ([#798](https://github.com/derekwinters/lucas-doggiehood/issues/798)).** This line used to give the world's **low-poly** look as a reason for the chrome style → it now ties that reason to the look the game had when the style was chosen → because the low-poly rule was retired on [#796](https://github.com/derekwinters/lucas-doggiehood/issues/796); the UI chrome rules themselves are unchanged.

### Shared baseline constants

Inherited by every component; a component's own table adds only what is specific to it.

| Constant | Value | Applies to |
|---|---|---|
| `PillRadiusPx` | 999 | buttons & chips (full pill) |
| `PanelRadiusPx` | 40 | dialogue box / panel chrome |

**Per-theme paint values** that used to sit in this table: `OutlineThicknessPx` = 6 is now Jelly Toybox's rim width (Collar & Tag draws no outline band on panels), and `ShadowOffsetPx` = 8 is the large drop-shadow offset both themes use (5 on small elements), straight down, no blur. They live in the theme definitions, not on screens.

These baseline constants are realized in code from this single source (no per-screen hand-picked values, [#161](../../engineering/tech-stack.md#geometry-layout-and-tuning-values-are-named-variables)): the IMGUI overlays draw them via `ThemedGui` (HUD chip [#296](https://github.com/derekwinters/lucas-doggiehood/issues/296), onboarding), and the retained-UGUI panels via `ThemedElement` (Settings [#298](https://github.com/derekwinters/lucas-doggiehood/issues/298)). *Status ([#957](https://github.com/derekwinters/lucas-doggiehood/issues/957)):* the pill button (all four roles, at 96 px and the small 72 / 56 px), chip, name tag, dialogue-box / panel shell, the pane, row and stat-tile cards, the modal scrim and, from [#958](https://github.com/derekwinters/lucas-doggiehood/issues/958), the HUD's currency chip, toast card, Settings gear and coin token ([#843](https://github.com/derekwinters/lucas-doggiehood/issues/843) art) are drawn from the active theme's approved vector sprites, 9-sliced around the element's rect where they stretch; everything else, and any sprite that fails to load, is still the theme's procedural paint. The sizes on this page are unchanged and remain the source of truth: the sprites hang their rim and shadow around the rect, never resize it.

> **How the spec is changing (#958).** This status used to leave the currency chip, toast, gear and coin on procedural paint → it now says they are drawn from the approved #843 HUD art too, with the same procedural fallback → because that art was approved and wired in; no layout constant moved.

> **How the spec is changing (#957).** This line used to say both chrome helpers are procedural, with no raster art asset → it now says the shared components are drawn from the approved vector kit sprites, with the procedural paint as the fallback → because the #842 kit art was approved and wired in; the layout constants here did not move.

#### Rim: a constant-width contour band ([#616](https://github.com/derekwinters/lucas-doggiehood/issues/616))

The rim (Jelly Toybox's white rim; the old Candy Cottage dark outline) is a **constant-width contour band** of the theme's rim width that follows the fill's rounded-rect contour exactly — the same even thickness on straight edges *and* around every corner. It is **not** the offset-copy `Outline` mesh effect (four diagonally-shifted stamps of the graphic), whose union is not constant-width around a curve — it bulges on-axis and thins/dips off-axis, the uneven look reported in [#616](https://github.com/derekwinters/lucas-doggiehood/issues/616). Both chrome helpers realize the band the same way: the same procedural rounded sprite, **inflated by the band width** (extents and corner radius each grow by `W`), drawn behind the fill — so a uniform `W` of Ink shows around the whole perimeter and the fill's own contour is the band's inner edge by construction (fill radius and outline inner radius can never drift).

**Tracking the fill ([#663](https://github.com/derekwinters/lucas-doggiehood/issues/663)).** The band is a *sibling drawn behind* the fill, not a component on it — UGUI draws children in front of their parents, so the band cannot be a child — which means it does not ride the fill's rect for free the way an effect component does. The band therefore **tracks its fill**: it mirrors the fill's anchors, pivot and rect (inflated by `W`) continuously, mirrors the fill's visibility, and is destroyed along with it. So chrome may be applied **before or after** a screen lays the element out — a panel that chromes an element at creation and positions it later is exactly as correct as one that positions first — hiding a chromed element never leaves its outline stranded on screen, and rebuilding part of a panel repeatedly cannot accumulate abandoned bands.

**Acceptance test (border-evenness invariant).** Chrome outline evenness is a *checkable* pixel-level spec, not an eyeballed one. Ray-marching outward from a rendered element's centre through densely-sampled angles (through each corner arc): the fill→ink transition traces a true rounded-rect contour (a round corner arc, no inward dip), and the perpendicular ink-band width is constant within an anti-aliasing tolerance (±1px) across **all** angles, corners included. The geometry is proved engine-free in `Doggiehood.Core.Ui.RoundedRectContour`; the Unity EditMode pixel test enforces it against the actually-baked chrome with **two complementary instruments**: (1) the ray-march checker measures the band on the baked alpha across each corner's curved span, marching along the analytic contour normal (a 9-slice bake's straight strips reach the clamped texture border, so near-axis texels cannot be cleanly *sampled* bilinearly); and (2) a per-texel bake-fidelity assertion pins every texel of the baked texture — border-hugging near-axis arc texels included — to the analytic contour coverage (`RoundedRectContour.Coverage`), which transfers the engine-free constant-band proof to the bake at all angles with no sampling involved.

**Acceptance test (tracking invariant).** Tracking is a *behavioural* spec, not a single-instant geometry snapshot — a band can measure a perfect `W` at apply time and still be stranded a moment later. Apply chrome, **then** move, resize, hide and destroy the fill, and assert the band followed each time: it surrounds the fill's new rect by a uniform `W` on all four sides, it is not drawn while the fill is hidden, it returns when the fill returns, and destroying the fill leaves no orphaned band object behind (so re-opening a panel repeatedly leaves the band count unchanged). Realized in UGUI by `OutlineBandFollower`, attached to every band by `CandyChromeUgui.AddOutline`.

### Palette

Palettes are per theme and live in [Art & UI Style](../world/art-style.md#ui-chrome-switchable-themes) and the theme definitions in code (`UiThemes`); screens never hold a colour. The role names below are the vocabulary every theme fills in.

| Role | Used for |
|---|---|
| Positive | confirm / accept fills |
| Primary | primary / spend fills |
| Neutral | decline / secondary fills |
| Disabled | disabled fills (rim and text dim together) |
| Panel | dialogue box / panel chrome fill |
| Name tag, coin | name tag and coin token |

**Role mapping** (used by the button and any tinted chrome): Positive, Primary/spend, Neutral/decline, Disabled (rim and text dim together).

### Player-facing text

Doggiehood is a kids' game, so on-screen words should be plain and obvious ([#1024](https://github.com/derekwinters/lucas-doggiehood/issues/1024)).

**Invariant — player-facing text spells words out in full ("Level", not "Lv"); abbreviations appear only on Debug screens.** The house profile's level badge (`Level N`) is the case that set this rule, and a Core test checks that its label never contains `Lv`.

> **How the spec is changing ([#1024](https://github.com/derekwinters/lucas-doggiehood/issues/1024)).** This page used to say nothing about wording → it now says player-facing text is spelled out in full, with abbreviations only on Debug screens → because Derek asked for plain words in a kids' game after the house profile showed its level as "Lv 2".

## Components

Each component's subsection gives its regions and its **named layout constants**, corresponding 1:1 with the [mockup](mockups/shared-components.html). Screens reuse these by name; they do not redefine them. Style itself is sourced from [Art & UI Style](../world/art-style.md) — the tables below are layout/constants only.

> **How the spec is changing (#966).** This page used to set one shared look for every component, Candy Cottage (6 px dark outline, 8 px hard shadow, one fixed palette, `PanelShadowPx` = 12 on the panel shell) → it now splits the baseline into **layout constants shared by every theme** and **paint supplied by the active theme** (rim, shadow, palette, shape, decoration, fonts), and the panel shell's shadow is a theme value rather than a layout constant → because two switchable themes need layout that cannot move when the paint changes; keeping the outline, shadow and palette here as shared "baseline" would have pinned every theme to Candy Cottage's look.

### Pill button (`PillButton`)

Decoration/gift choices, dialogue actions, menu buttons. One layout, painted by role: a full pill in Jelly Toybox, a dog-bone shape in Collar & Tag (bar about half the height, knobs sticking out; the tap target is the full rect either way). Pressing collapses the shadow and drops the button down by `ShadowOffsetPx`.

**Regions:** label (optional leading icon) inside a single pill; role tint applied to the fill.

| Constant | Value | Region |
|---|---|---|
| `HeightPx` | 96 | tap target |
| `PaddingXPx` | 48 | label inset |
| `FontSizePx` | 36 | label |
| `IconGapPx` | 16 | icon → label |

Role tints: Positive = leaf, Primary/spend = coral, Neutral/decline = cream, Disabled = grey (outline + text dim together).

### Currency chip (`CurrencyChip`)

The HUD coin indicator — a coin token plus the live balance. Sits in a screen corner (its anchor is fixed in the HUD wireframe, [#174](https://github.com/derekwinters/lucas-doggiehood/issues/174)).

*Status: **implemented** in the HUD ([#296](https://github.com/derekwinters/lucas-doggiehood/issues/296)) — `Assets/Scripts/Unity/HudOverlay.cs` draws the cream pill, Ink outline, hard drop-shadow, and gold coin token to the constants below; the balance is the bare tabular number (the coin token supplies the "coins" meaning). Sized to match the Settings gear beside it ([#440](https://github.com/derekwinters/lucas-doggiehood/issues/440)): the chip height equals `GearButtonSizePx` (88) and the interior is scaled ×1.375 to fill the taller pill. Since [#958](https://github.com/derekwinters/lucas-doggiehood/issues/958) the pill and coin are each theme's approved HUD art ([#843](https://github.com/derekwinters/lucas-doggiehood/issues/843)), placed at these constants (the art's coin slot sits `OutlineThicknessPx` + `PaddingLeftPx` = 20 px in), with the theme's procedural paint as the fallback.*

**Regions:** coin token (left) · balance number (right, tabular figures) · **floating delta label** (transient, appears below the chip on a balance change), inside a cream pill.

| Constant | Value | Region |
|---|---|---|
| `HeightPx` | 88 | chip (matches the Settings gear) |
| `CoinDiameterPx` | 60 | coin token |
| `PaddingLeftPx` | 14 | coin inset |
| `PaddingRightPx` | 36 | number inset |
| `FontSizePx` | 46 | balance (tabular) |
| `DeltaFontSizePx` | 32 | delta label text |
| `DeltaOffsetYPx` | 12 | gap: chip bottom edge → delta label start |
| `DeltaRiseDistancePx` | 48 | total rise distance before the label is discarded |
| `DeltaRiseDurationSec` | 0.9 | delta rise + fade duration |
| `CountUpDurationSec` | 0.5 | balance-number count-up (tween) duration |

**Balance-change animation ([#542](https://github.com/derekwinters/lucas-doggiehood/issues/542)).** On a `Wallet.Coins` change the chip spawns a **delta label** showing the signed amount — `+123` in **Leaf** (the palette's positive/confirm role) on a gain, `−45` in **Coral** (primary/spend) on a spend — starting `DeltaOffsetYPx` below the chip and centred under it. It rises `DeltaRiseDistancePx` while fading linearly to transparent over `DeltaRiseDurationSec`, then is discarded (no new colors are introduced — the delta reuses the shared palette). Independently, the displayed balance **counts up** from its prior displayed value to the new live `Wallet.Coins` value over `CountUpDurationSec` rather than snapping; a second change before the count-up finishes just re-targets it toward the newer value (from wherever it currently reads) rather than queuing. Each change spawns its own delta-label instance — there is no stacking/queue model for the label (unlike the [reward toast](toast.md), [#541](https://github.com/derekwinters/lucas-doggiehood/issues/541), which carries the *message*; this chip carries only the *running-total* motion). Purely decorative: it does not register with `ModalInputGate` and never blocks a tap. The count-up + rise/fade math is Unity-independent (`Doggiehood.Core.Economy.CoinChipAnimation`, plain-NUnit tested); `HudOverlay` only reads it each frame and paints it.

### Speech-bubble indicator (`SpeechBubbleIndicator`)

Floats over a dog that has something to say; tapping it opens the conversation. Bobs gently to draw the eye (motion only — the layout is the static bubble + tail).

**Regions:** round bubble body · downward tail (pointer) · three "…" dots inside.

| Constant | Value | Region |
|---|---|---|
| `DiameterPx` | 104 | bubble |
| `TailSizePx` | 24 | pointer |
| `DotDiameterPx` | 13 | "…" glyph ×3 |
| `BobAmplitudePx` | 8 | idle motion |

**In the world ([#959](https://github.com/derekwinters/lucas-doggiehood/issues/959)).** The bubble over a dog is the active theme's approved [#844](https://github.com/derekwinters/lucas-doggiehood/issues/844) speech-bubble art (`art-source/ui/markers/<theme>/speech-bubble`, the 104 px bubble at these sizes plus its 5 px shadow), drawn on a camera-facing quad that keeps facing the camera under free rotation ([#266](https://github.com/derekwinters/lucas-doggiehood/issues/266)). It is scaled uniformly to the bubble's existing 2 m world height (`DogView.BubbleWorldHeight`) and carries a tap box sized to the art, so tapping it still opens the conversation. A theme switch repaints live bubbles. If the art can't load, the bubble falls back to the white sphere it used to be. The HUD's next-quest icon is still painted in code from the same `UiElement.SpeechBubble` paint the art matches ([#1022](https://github.com/derekwinters/lucas-doggiehood/issues/1022)).

### Dialogue box (`DialogueBox`)

The shared panel **shell** for conversation ([#175](https://github.com/derekwinters/lucas-doggiehood/issues/175)) and onboarding ([#176](https://github.com/derekwinters/lucas-doggiehood/issues/176)) surfaces — name tag, body, action row. Screens fill the content; the chrome is defined once here.

**Regions:** name tag (overlapping tab at top) · body text · action row. The specific actions per screen (e.g. whether a decline button exists) are decided in that screen's wireframe, not here.

| Constant | Value | Region |
|---|---|---|
| `PaddingPx` | 40 | panel inset |
| `PanelRadiusPx` | 40 | panel corners |
| `NameTagOffsetPx` | 28 | tab overlap at top |
| `ActionGapPx` | 20 | between buttons |

The overall panel **width and placement** are settled per screen ([#175](https://github.com/derekwinters/lucas-doggiehood/issues/175)), not here; the mockup shows a representative wide tablet panel.

## Modal overlays block all input

> **How the spec is changing ([#670](https://github.com/derekwinters/lucas-doggiehood/issues/670)).** It used to say a modal blocks *taps* from reaching the world → it now says a modal blocks **every kind of input** from reaching the world *or the camera* → because "blocking" had only ever been built into the tap path: camera pan, pinch, twist and scroll never consulted the modal registry at all, so dragging a slider on the open debug tuning menu also panned the map underneath it.

**Invariant — while any modal is open, no input of any kind reaches the camera or the world.** Not taps, not drags, not pinches, not twists, not scroll. This is a rule about how input is wired, not a list of symptoms to fix: every gesture is resolved by the single [input authority](../../engineering/input-authority.md), which consults the modal registry once at press-down, so a new gesture kind cannot quietly arrive unblocked.

**Invariant — a gesture belongs to exactly one consumer, chosen at press-down, for its whole lifetime.** A drag that starts on a modal stays with that modal even after the pointer leaves it. A gesture already in flight when a modal opens keeps its owner until release; the modal blocks every gesture that *starts* after it opens.

Every dialog/menu overlay is **modal**: a tap that lands on it — on a button, on the panel's empty area, or on its dimmed backdrop — is consumed by the UI and **never** reaches a world interactable (a dog, a house, a lost item) behind it ([#422](https://github.com/derekwinters/lucas-doggiehood/issues/422)) — and, since [#670](https://github.com/derekwinters/lucas-doggiehood/issues/670), never reaches the camera either. Tapping **Accept** only accepts; tapping **Close** only closes; neither also fires whatever sat behind the button, and neither drags the neighborhood around under the panel.

This is why every **center-anchored** overlay (confirmation dialog, house profile, dog profile) carries a **full-screen raycast-blocking scrim/backdrop** under its card. A new center-anchored modal surface must include such a backdrop, or taps on its empty regions would fall through to the world. The bottom-center **conversation panel** is the exception — it has *no* scrim (tapping outside it does not dim the world), so it can rely only on the shared registry below, not on a backdrop; the `EventSystem.IsPointerOverGameObject` check covers just its own button/panel rects, and until [#568](https://github.com/derekwinters/lucas-doggiehood/issues/568) it was not on the registry at all (a tap just outside its rects leaked to the world).

The [input authority](../../engineering/input-authority.md) (see also [Camera & controls → Navigation](../world/camera-controls.md#navigation)) enforces the block two ways:

- **A shared modal registry (`ModalInputGate`, [#544](https://github.com/derekwinters/lucas-doggiehood/issues/544)).** Every modal surface — confirmation dialog, dog profile, house profile, welcome pop-up, onboarding reward, and the conversation panel ([#568](https://github.com/derekwinters/lucas-doggiehood/issues/568)) — registers itself as open on show and unregisters on close (and again if it is destroyed while open, so a torn-down overlay never leaves the block set). While any is registered (`IsBlocking`) the authority consumes the gesture at press-down, before any tier below it — world *or* camera — is offered it (#670; before that, only the tap-router asked). The registry also exposes a one-call reset used at hard boundaries — scene unload, or test isolation — so a stale registration can never leak past that boundary and leave world taps dead. This is a deterministic, frame-timing-independent flag: it is the authoritative guard, added because the original `EventSystem.IsPointerOverGameObject` signal alone could miss a fast **touch** tap-release over the scrim and leak that tap to the world object behind the panel (opening it and closing the profile).
- **A same-frame close latch (`ClosedThisFrame` / `EndFrame()`, [#568](https://github.com/derekwinters/lucas-doggiehood/issues/568)).** `IsBlocking` alone is a *live* snapshot of the open-token count, and a panel's `Unregister` runs **synchronously** while the `EventSystem` dispatches the very tap that dismissed it — but `EventSystem.Update()` and the camera rig's tap-routing `Update()` have no defined order. If the `EventSystem` runs first, `IsBlocking` already reads `false` for that same tap, which then falls through and fires whatever world object sat under the panel (the reported "one tap closes the window **and** opens the object underneath" bug). So `Unregister` of a still-open modal **latches** `ClosedThisFrame`, the tap-router blocks on `IsBlocking || ClosedThisFrame`, and `InputRouter.LateUpdate` calls `EndFrame()` to clear the latch — Unity runs every `LateUpdate` only after all `Update`s have completed, so the closing tap stays consumed for the rest of its frame regardless of ordering, while the next frame's genuinely-new tap routes normally. A no-op `Unregister` (unknown / already-removed / null token) does **not** latch, so a frame with no modal open never dead-ends a world tap.
- **`EventSystem.IsPointerOverGameObject`** on the backdrop remains as a belt-and-suspenders check for overlays not (yet) on the registry.

Blocking suppresses only the *pass-through to the world and the camera*. A scrim/backdrop's own close/cancel button still fires through UGUI, so a panel that intentionally **dismisses on scrim tap** keeps doing so — "dismiss this panel" and "pass the tap through to the world" stay distinct.

The one still-IMGUI affordance, the HUD Settings gear, sits outside the EventSystem and so is covered by an interim screen-space rect guard instead; it folds into this same rule once it migrates to UGUI ([#370](https://github.com/derekwinters/lucas-doggiehood/issues/370)).
