# Debug performance readout

*Wireframe issue: [#913](https://github.com/derekwinters/lucas-doggiehood/issues/913). Implements/covers: the debug performance readout ([#910](https://github.com/derekwinters/lucas-doggiehood/issues/910)), part of the world art upgrade epic [#795](https://github.com/derekwinters/lucas-doggiehood/issues/795). Approved: **not yet** — proposed for Derek's approval on [#913](https://github.com/derekwinters/lucas-doggiehood/issues/913); [#910](https://github.com/derekwinters/lucas-doggiehood/issues/910) does not start until it is.*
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

The strings above are **illustrative**. How each stat is rounded and which unit it carries is settled by #910's Core formatting test; this page fixes the **rows, their order and their label/value shape**, not the numbers.

Each row is a **label** on the left and its **value** on the right in tabular figures, so digits do not jitter as they change. A row never wraps: the widest expected line (`58 fps · worst 24 ms`) fits `PerfReadoutWidthPx` at `PerfValueFontPx` with room to spare.

## Where it sits, and how big it is

**Bottom-right**, because it is the one corner nothing else claims. The HUD owns top-right (gear, [currency chip](shared-components.md), next-quest countdown) and top-left (the [toast lane](toast.md)), and the [conversation panel](conversation-panel.md) and [coach bar](onboarding-overlay.md) own bottom-center. The readout stops short of bottom-center's horizontal span, so it never covers the HUD, a panel, or the toast lane.

**Invariant — the readout never covers an interactive HUD element.** It is placed only in the corner no HUD element occupies, and its width is capped so its left edge stays clear of the conversation panel's span. A test asserts the built readout's rect does not intersect the gear, chip, countdown or toast-lane rects, nor the conversation panel's.

**Size on a phone.** The readout is sized in reference pixels like every other overlay, so it scales with the canvas: at the reference it is `PerfReadoutWidthPx` × `PerfReadoutHeightPx` (**380 × 228**), about **one fifth of the screen in each direction**, and a phone's canvas scales it by the same factor as everything else. Its type is `PerfLabelFontPx` / `PerfValueFontPx` (24 / 26), a step below the tuning menu's 28 / 30, because the readout is read at a glance beside the world rather than operated. The mockup's third state shows the same readout at a 20:9 phone proportion.

## Non-modal behavior

**Invariant — the readout never consumes input.** It is not a modal: it has no scrim, it does **not** register with `ModalInputGate`, and its graphics are **not raycast targets**. Taps, drags, pinches, twists and scrolls that land on it — or anywhere else — go to the [input authority](../../engineering/input-authority.md) exactly as if it were not there, so a drag that starts over the readout still pans the camera. This is the opposite of the [tuning menu](debug-tuning-menu.md), which is modal precisely so a slider drag does not pan the world.

It is also **display-only**: nothing on it is tappable, so it never needs dismissing and cannot be toggled by accident while measuring. The one exception to "nothing is tappable" in the HUD family is the [toast](toast.md), which consumes the taps that land on its own pill; the readout does not follow it.

**Draw order.** The readout draws **beneath** every modal and its scrim. While Settings is open it is dimmed with the world, and it reads at full strength the moment Settings closes. It draws above the world, so it is never hidden behind a house or tree.

## Entry point

The two rows live on the Settings **Debug** pane, behind the 10-tap unlock, in a **new fourth sub-tab** (see [Decisions recorded on this page](#decisions-recorded-on-this-page)). Both rows are the existing debug row metrics ([settings.md](settings.md)): `DebugRowHeightPx` = 96, the switch is the same track/knob as **Show backyard fences**, the pill is the same size as **Add coins**.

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
| `PerfValueFontPx` | `26` | Row value (tabular figures) |
| `PerfSubTabCount` | `4` | Sub-tabs on the Debug pane once the **Perf** sub-tab is added (was 3) |

The two Debug rows add no constants of their own: they are `DebugRowHeightPx`, `DebugRowGapPx`, `DebugActionWidthPx`, `DebugActionHeightPx` and the toggle track/knob metrics from [settings.md](settings.md). The panel's fill and text colours are the tuning menu's utilitarian dev palette (dark panel, light text), not new decisions.

## Decisions recorded on this page

These are layout calls made while drafting, put here so Derek can overrule any of them at review. They are not yet part of any approved contract.

- **A fourth Debug sub-tab, named "Perf", holds both rows.** The Debug pane's three sub-tabs are at or near capacity: **General** and **Reports** are full (3 rows each), and **Visuals & Tools** has one free slot ([settings.md → Capacity](settings.md#capacity-computed-never-counted-by-eye)). The issue needs **two** rows. The standard [#716](https://github.com/derekwinters/lucas-doggiehood/issues/716) set is that a full group's fix is a **new sub-tab**, not a squeezed-in row and not two actions on one row, so that is what this proposes. Putting the toggle in **Visuals & Tools** and the fill action elsewhere would split two rows that are used together. **Open item for review:** four equal pills leave about 190 px each (the bar splits its width evenly), which is too narrow for **Visuals & Tools** at the current 36 px sub-tab font. Approving this page means also choosing how that label fits — a shorter name, a smaller sub-tab font, or a different home for these two rows. That is a taste call this page does not make.
- **Bottom-right, not bottom-left or top-center.** Bottom-left would put the readout 36 px from the conversation panel's left edge at any useful width; top-center collides with the toast lane and the countdown. Bottom-right is the one corner that is clear.
- **Display-only, no controls on the readout itself.** Hiding it is done from the Debug pane, not by tapping it. A control on the readout would make it a tap target and weaken the "never consumes input" invariant for no measurement benefit.
- **Hidden in release builds is not settled here.** #910 asks for the toggle to be **absent in release builds**, but [settings.md](settings.md#notes) (#656, Derek) keeps the whole Debug tab in shipping builds on purpose, behind the 10-tap unlock, "until we decide to remove it". This page places the rows in the Debug pane and takes no side; **which of the two rules governs this toggle needs Derek's answer on #913 or #910** before #910's "absent in release builds" test is written.
- **The readout's own cost is part of what it reports.** It draws a few UI elements, which are counted in the triangles and draw calls it shows. It is not subtracted; measure with it on and treat its small, constant share as part of the baseline.

## Notes

- **Reads, never writes.** The Unity layer only samples the engine's stats; the rolling window and the formatting are Core ([#910](https://github.com/derekwinters/lucas-doggiehood/issues/910)). The readout holds no game state, makes no network call and saves nothing.
- **What it measures.** The per-scene limits in the [art budget](../world/art-style.md#art-budget) — triangles, draw calls and texture memory on screen at the default camera — are exactly the four numbers shown. The limits themselves are set later from these measurements ([#911](https://github.com/derekwinters/lucas-doggiehood/issues/911), [#912](https://github.com/derekwinters/lucas-doggiehood/issues/912)); this page sets no budget number.
- **Settings pane amendment, applied on approval.** Adding the **Perf** sub-tab changes [settings.md](settings.md) (its sub-tab bar, **Row → sub-tab** table and capacity section) and its [mockup](mockups/settings.html). That amendment lands with approval, in the same step that distills this page, so the approved Settings contract is not changed by an unapproved proposal.
- **Reference resolution.** Constants are authored at 1920×1200 (16:10) per [Overview](index.md); a Unity `CanvasScaler` scales from it, so each px constant has a fixed meaning across tablets and phones.
- **Style is deliberately NOT Candy Cottage**, for the same reason as the [tuning menu](debug-tuning-menu.md): it is a developer instrument, and the exemption is intentional so a later reviewer does not "fix" it toward the game's art direction.
