<!-- store: omit -->

# Debug performance readout

*Wireframe issue: [#913](https://github.com/derekwinters/lucas-doggiehood/issues/913). Implements/covers: the debug performance readout ([#910](https://github.com/derekwinters/lucas-doggiehood/issues/910)), part of the world art upgrade epic [#795](https://github.com/derekwinters/lucas-doggiehood/issues/795). Approved: Derek, 2026-11-30, on [#913](https://github.com/derekwinters/lucas-doggiehood/issues/913). Status: **implemented** ([#910](https://github.com/derekwinters/lucas-doggiehood/issues/910)) — `PerfReadoutOverlay` (`Assets/Scripts/Unity/PerfReadoutOverlay.cs`), with the rolling window, formatting and layout in Core (`FrameTimeWindow`, `PerfReadoutFormatter`, `PerfReadoutLayout`).*
*Mockup: [mockups/debug-performance-readout.html](mockups/debug-performance-readout.html).*

## Purpose

A small **debug-only** overlay that shows what the world costs to draw — frames per second, on-screen triangles, draw calls and texture memory — so the [art budget](../world/art-style.md#art-budget) can be measured on a real phone instead of guessed. It is switched on from a row in the Settings **Debug** pane ([settings.md](settings.md)), sits in a corner clear of the HUD, and is **non-modal**: the player closes Settings, then pans and zooms the camera with the readout still showing, which is the whole point. A second Debug row fills every unlocked lot with a level-4 house so a "full neighborhood" can be measured without playing to it.

Like the [debug tuning menu](debug-tuning-menu.md) it is a developer instrument: styling is **deliberately utilitarian — explicitly NOT the [Candy Cottage](../world/art-style.md) art treatment** — and it is reached only through the existing 10-tap Debug unlock ([#219](https://github.com/derekwinters/lucas-doggiehood/issues/219)). Reference resolution is 1920×1200 per [Overview](index.md).

## Regions

| Region | Contains | Shared component |
|---|---|---|
| Readout panel | One small flat panel pinned to the **bottom-right** corner: four stacked rows, no header, no buttons, no close control. Hidden unless the Debug toggle is on | *(utilitarian — local, same flat look as the [tuning menu](debug-tuning-menu.md))* |
| FPS row | Label **FPS**, then the average frame rate over the rolling window and the **worst frame time** in that window, e.g. `58 fps · worst 24 ms` | — |
| Triangles row | Label **Triangles**, then the triangles rendered this frame, e.g. `184,320 tris` | — |
| Draw calls row | Label **Draw calls**, then the draw calls issued this frame, e.g. `142 calls` | — |
| Texture memory row | Label **Texture mem**, then the texture memory in use, e.g. `96.4 MB` | — |
| Debug entry row — toggle | **Show performance readout**, a switch (off by default) on the Settings Debug pane. It is the only way to show or hide the readout | Debug toggle row ([settings.md](settings.md): `DebugRowHeightPx`, `ToggleTrackWidthPx`) |
| Debug entry row — action | **Fill lots with level-4 houses**, a gold action pill (**Fill**) on the same pane | Debug action row ([settings.md](settings.md): `DebugRowHeightPx`, `DebugActionWidthPx`) |

The numbers above are **illustrative**, but the shape is real ([#910](https://github.com/derekwinters/lucas-doggiehood/issues/910), `PerfReadoutFormatter`): the FPS average and the worst frame time are rounded to whole numbers (`58 fps · worst 24 ms`); triangles and draw calls use thousands separators and a unit (`184,320 tris`, `142 calls`); texture memory is megabytes to one decimal (`96.4 MB`); formatting is culture-invariant. A stat the engine cannot report reads **`n/a`**, never a misleading `0`. The rolling window covers the last **3 seconds** (`FrameTimeWindow.DefaultSpanSeconds`); average FPS is frames over elapsed time, not the mean of per-frame rates, so one slow frame shows up in *worst* instead of being averaged away. This page fixes the **rows, their order and their label/value shape**.

Each row is a **label** on the left and its **value** on the right in tabular figures, so digits do not jitter as they change. A row never wraps: the widest expected line (`58 fps · worst 24 ms`) fits `PerfReadoutWidthPx` at `PerfValueFontPx` with room to spare — measured in the [mockup](mockups/debug-performance-readout.html) at about 308 of 336 px, and guarded by a Core test (`PerfReadoutLayout.EstimatedRowTextWidthPx`).

## Where it sits, and how big it is

**Bottom-right**, because it is the one corner nothing else claims. The HUD owns top-right (gear, [currency chip](shared-components.md), next-quest countdown) and top-left (the [toast lane](toast.md)), and the [conversation panel](conversation-panel.md) and [coach bar](onboarding-overlay.md) own bottom-center. The readout stops short of bottom-center's horizontal span, so it never covers the HUD, a panel, or the toast lane.

**Invariant — the readout never covers an interactive HUD element.** It is placed only in the corner no HUD element occupies, and its width is capped so its left edge stays clear of the conversation panel's span. A test asserts the built readout's rect does not intersect the gear, chip, countdown or toast-lane rects, nor the conversation panel's.

**Size on a phone.** The readout is sized in reference pixels like every other overlay, so it scales with the canvas: at the reference it is `PerfReadoutWidthPx` × `PerfReadoutHeightPx` (**380 × 228**), about **one fifth of the screen in each direction**, and a phone's canvas scales it by the same factor as everything else. Its type is `PerfLabelFontPx` / `PerfValueFontPx` (24 / 24), a step below the tuning menu's 28 / 30, because the readout is read at a glance beside the world rather than operated. The mockup's third state shows the same readout at a 20:9 phone proportion.

## Non-modal behavior

**Invariant — the readout never consumes input.** It is not a modal: it has no scrim, it does **not** register with `ModalInputGate`, and its graphics are **not raycast targets**. Taps, drags, pinches, twists and scrolls that land on it — or anywhere else — go to the [input authority](../../engineering/input-authority.md) exactly as if it were not there, so a drag that starts over the readout still pans the camera. This is the opposite of the [tuning menu](debug-tuning-menu.md), which is modal precisely so a slider drag does not pan the world.

It is also **display-only**: nothing on it is tappable, so it never needs dismissing and cannot be toggled by accident while measuring. The one exception to "nothing is tappable" in the HUD family is the [toast](toast.md), which consumes the taps that land on its own pill; the readout does not follow it.

**Draw order.** The readout draws **beneath** every modal and its scrim. While Settings is open it is dimmed with the world, and it reads at full strength the moment Settings closes. It draws above the world, so it is never hidden behind a house or tree.

## Entry point

The two rows live on the Settings **Debug** pane, behind the 10-tap unlock, in a **new fourth sub-tab**, **Perf** (see [Decisions on this page](#decisions-on-this-page)). Both rows are the existing debug row metrics ([settings.md](settings.md)): `DebugRowHeightPx` = 96, the switch is the same track/knob as **Show backyard fences**, the pill is the same size as **Add coins**.

| Row | Control | Behavior |
|---|---|---|
| **Show performance readout** | Switch, **off** by default | On: the readout appears and keeps updating. Off: it disappears. Not saved — it is off again on every launch |
| **Fill lots with level-4 houses** | Gold action pill **Fill** | Places a level-4 house on every unlocked lot, so a full neighborhood can be measured. It does not touch the save ([#910](https://github.com/derekwinters/lucas-doggiehood/issues/910)) |

The Settings panel is modal and covers the middle of the screen, so a measurement is taken in three steps: turn the readout on, optionally press **Fill**, close Settings, then pan and zoom with the numbers live.

## Anchors & layout constants

Every size, margin and anchor is a **named constant**, authored at the 1920×1200 reference, and these are the constants #910 declares (per [#161](../../engineering/tech-stack.md#geometry-layout-and-tuning-values-are-named-variables)). Like the tuning menu, the readout is exempt from the shared Candy Cottage chrome, so it does not inherit the shared outline/shadow/radius baseline.

| Constant | Value | Applies to |
|---|---|---|
| `PerfReadoutAnchor` | `BottomRight` | Corner the readout pins to |
| `PerfReadoutMarginRightPx` | `36` | Right inset — the HUD's safe-area edge inset (`HudToastLaneLeftMarginPx`) |
| `PerfReadoutMarginBottomPx` | `32` | Bottom inset — the HUD's top-row inset (`HudToastLaneTopMarginPx`), mirrored |
| `PerfReadoutWidthPx` | `380` | Panel width — capped so the left edge (x = 1504) clears the conversation panel's span (`PanelWidthPx` = 1040, centered: right edge x = 1480) |
| `PerfReadoutPaddingPx` | `20` | Panel inset (padding) |
| `PerfRowCount` | `4` | FPS · Triangles · Draw calls · Texture mem |
| `PerfRowHeightPx` | `44` | Each row |
| `PerfRowGapPx` | `4` | Between rows |
| `PerfReadoutHeightPx` | `228` | Panel height — **derived**, not typed: `PerfRowCount × PerfRowHeightPx + (PerfRowCount − 1) × PerfRowGapPx + 2 × PerfReadoutPaddingPx` |
| `PerfReadoutRadiusPx` | `16` | Panel corners — the tuning panel's utilitarian radius |
| `PerfReadoutOutlinePx` | `2` | Panel outline — thin, like the tuning panel |
| `PerfReadoutBackgroundAlpha` | `0.78` | Panel fill opacity — dark, but the world still shows through, and the text stays legible over bright ground and sky |
| `PerfLabelFontPx` | `24` | Row label |
| `PerfValueFontPx` | `24` | Row value (tabular figures) — was 26 in the proposal; at 26 the FPS line overran its row and wrapped onto the Triangles row ([#910](https://github.com/derekwinters/lucas-doggiehood/issues/910)) |
| `PerfRowInnerGapPx` | `8` | Gap between a row's label and its value — was an unnamed 12 in the proposal's mockup |
| `PerfSubTabCount` | `4` | Sub-tabs on the Debug pane once the **Perf** sub-tab is added (was 3) |

The two Debug rows add no constants of their own: they are `DebugRowHeightPx`, `DebugRowGapPx`, `DebugActionWidthPx`, `DebugActionHeightPx` and the toggle track/knob metrics from [settings.md](settings.md). The panel's fill and text colours are the tuning menu's utilitarian dev palette (dark panel, light text), not new decisions.

## Decisions on this page

Derek approved this page on [#913](https://github.com/derekwinters/lucas-doggiehood/issues/913) on 2026-11-30 and settled its two open items conservatively. The rest are layout calls made while drafting, now approved with it.

- **A fourth Debug sub-tab, named "Perf", holds both rows.** The Debug pane's other sub-tabs are full or near it: **General** and **Reports** hold 3 rows each, and **Visuals** has one free slot ([settings.md → Capacity](settings.md#capacity-computed-never-counted-by-eye)). The issue needs **two** rows used together, and the standard [#716](https://github.com/derekwinters/lucas-doggiehood/issues/716) set is that a full group's fix is a **new sub-tab**, not a squeezed-in row and not two actions on one row.
- **The sub-tab label fits by shortening it.** Four equal pills leave about 190 px each, which clipped **Visuals & Tools** at the 36 px sub-tab font. The conservative fix is a **shorter label, "Visuals"**, with no font or layout change; the other three labels already fit. This amends [settings.md](settings.md) and its [mockup](mockups/settings.html) in the same change ([#910](https://github.com/derekwinters/lucas-doggiehood/issues/910)), and a Core test asserts every sub-tab label fits its pill.
- **Release builds: the readout follows the Debug tab, it is not hidden by a build flag.** [#910](https://github.com/derekwinters/lucas-doggiehood/issues/910) asked for the toggle to be *absent in release builds*, but [settings.md](settings.md#notes) ([#656](https://github.com/derekwinters/lucas-doggiehood/issues/656), Derek) keeps the whole Debug tab in shipping builds on purpose, behind the 10-tap unlock, until the debug menu is removed in one later pass. Derek resolved it on [#913](https://github.com/derekwinters/lucas-doggiehood/issues/913): the Debug tab stays as settings.md says, the readout is **reachable only through the 10-tap-unlocked Debug tab**, its switch is **off by default and not saved**, and it goes when the debug menu goes. The "absent in release builds" test becomes "hidden until unlocked, off at every launch".
- **The FPS line fits its row by a smaller value font and a named gap.** The proposal's constants could not hold `58 fps · worst 24 ms` on one line: at the specified widths and fonts it needed about 338 px of a 336 px row, so it wrapped onto a second line and ran over the Triangles row. The minimal consistent fix keeps the width, rows and label size and changes two things: `PerfValueFontPx` 26 → **24** and the label-to-value gap, previously an unnamed 12, becomes `PerfRowInnerGapPx` = **8**. The line now needs about 308 px.
- **Bottom-right, not bottom-left or top-center.** Bottom-left would put the readout 36 px from the conversation panel's left edge at any useful width; top-center collides with the toast lane and the countdown. Bottom-right is the one corner that is clear.
- **Display-only, no controls on the readout itself.** Hiding it is done from the Debug pane, not by tapping it. A control on the readout would make it a tap target and weaken the "never consumes input" invariant for no measurement benefit.
- **Triangles and draw calls need a development build.** The engine's render counters are only reported by the Editor and by a **development** player; a release player reports them as unavailable and the readout shows `n/a` for those two rows (frames per second and texture memory always work). Measure the art budget on a development build.
- **The fill action is a preview.** **Fill lots with level-4 houses** renders a detached level-4 house on every unlocked lot (`DebugFillPlan`), replacing the empty-lot marker or the lower-level house, without building, charging or levelling anything in the game state. The preview houses are display-only (no tap wiring) and last until the app restarts, so the next launch is exactly the neighborhood the player earned.
- **The readout's own cost is part of what it reports.** It draws a few UI elements, which are counted in the triangles and draw calls it shows. It is not subtracted; measure with it on and treat its small, constant share as part of the baseline.

**Invariant — the fill never changes the save.** The plan is computed from the game state without writing to it and every house in it is a detached copy, so the autosave keeps writing exactly what the player earned. A Core test asserts the serialized save is identical before and after computing the plan, and an EditMode test asserts the same after the fill renders.

## Notes

- **Reads, never writes.** The Unity layer only samples the engine's stats; the rolling window and the formatting are Core ([#910](https://github.com/derekwinters/lucas-doggiehood/issues/910)). The readout holds no game state, makes no network call and saves nothing.
- **What it measures.** The per-scene limits in the [art budget](../world/art-style.md#art-budget) — triangles, draw calls and texture memory on screen at the default camera — are exactly the four numbers shown. The limits themselves are set later from these measurements ([#911](https://github.com/derekwinters/lucas-doggiehood/issues/911), [#912](https://github.com/derekwinters/lucas-doggiehood/issues/912)); this page sets no budget number.
- **Settings pane amendment.** Adding the **Perf** sub-tab and shortening **Visuals & Tools** to **Visuals** changed [settings.md](settings.md) (its sub-tab bar and **Row → sub-tab** table) and its [mockup](mockups/settings.html); both landed with [#910](https://github.com/derekwinters/lucas-doggiehood/issues/910).
- **Reference resolution.** Constants are authored at 1920×1200 (16:10) per [Overview](index.md); a Unity `CanvasScaler` scales from it, so each px constant has a fixed meaning across tablets and phones.
- **Style is deliberately NOT Candy Cottage**, for the same reason as the [tuning menu](debug-tuning-menu.md): it is a developer instrument, and the exemption is intentional so a later reviewer does not "fix" it toward the game's art direction.
