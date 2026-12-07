<!-- store: omit -->

# UI Wireframes

*Epic: [#171](https://github.com/derekwinters/lucas-doggiehood/issues/171). Process: [UI Design Process](../../engineering/ui-design-process.md).*

This section is the **layout contract** for the game's UI. Where [Art & UI Style](../world/art-style.md) settles visual *style* (two switchable themes, Collar & Tag and Jelly Toybox — [#966](https://github.com/derekwinters/lucas-doggiehood/issues/966); older per-screen pages that say "Candy Cottage" describe the retired look, whose layout constants still hold), the pages here settle *layout* — the regions each screen has, how they're anchored, and their sizes/margins as named constants.

Every page here is a distilled, **approved** wireframe. Nothing lands in this section until it has gone through the [UI Design Process](../../engineering/ui-design-process.md) loop (propose → review → approve → distill). A development agent implementing a UI screen treats the matching page here as authoritative for layout; if a screen has no page here yet, that's the [gate](../../engineering/ui-design-process.md#the-gate) — stop and flag rather than inventing a layout.

## Target platform & reference resolution

Doggiehood is primarily a **tablet** game, **landscape-locked** ([#22](https://github.com/derekwinters/lucas-doggiehood/issues/22)). Every UI wireframe's layout constants are authored against a **1920×1200 (16:10)** reference resolution — the pixel values on each page and in each mockup are the component's true size at that reference. On device, a Unity `CanvasScaler` scales from this reference so the same composition holds across the supported range of tablet sizes and aspect ratios.

The landscape lock (portrait disabled, auto-rotating between the two landscape orientations) and the `CanvasScaler` that pins this reference resolution are wired in Unity per [#256](https://github.com/derekwinters/lucas-doggiehood/issues/256); see [Camera, Navigation & Controls → Orientation](../world/camera-controls.md#orientation) for the origin of the landscape decision ([#22](https://github.com/derekwinters/lucas-doggiehood/issues/22)).

## Structure

- **`docs/specs/ui/<screen>.md`** — one page per distinct screen, panel, or overlay: the structured text spec.
- **`docs/specs/ui/mockups/<screen>.html`** — the visual HTML mockup for that screen, corresponding 1:1 with its text spec.
- **[Shared UI Components](shared-components.md)** — atomic reusable pieces (pill button, currency chip, chip shape) documented once and referenced by every screen, rather than re-specified per screen.

## Wireframes

- [Shared UI Components](shared-components.md) — the shared reference every per-screen wireframe points to.
- [HUD](hud.md) — the persistent HUD; currency chip placement ([#174](https://github.com/derekwinters/lucas-doggiehood/issues/174)).
- [Conversation Panel](conversation-panel.md) — the dialogue panel opened by tapping a dog's speech bubble ([#175](https://github.com/derekwinters/lucas-doggiehood/issues/175)).
- [Onboarding Overlay](onboarding-overlay.md) — the first-launch bottom-center coach prompt guiding pan/zoom/tap/complete ([#176](https://github.com/derekwinters/lucas-doggiehood/issues/176)).
- [Dog Profile](dog-profile.md) — the centered profile card opened by tapping a dog ([#177](https://github.com/derekwinters/lucas-doggiehood/issues/177)).
- [Settings menu](settings.md) — sidebar tabs with an About tab (version) and a hidden Debug tab revealed by a 10-tap unlock ([#218](https://github.com/derekwinters/lucas-doggiehood/issues/218)).
- [House profile](house-profile.md) — the centered profile card opened by tapping a house: level, resident-dog links, and an upgrade entry point ([#293](https://github.com/derekwinters/lucas-doggiehood/issues/293), unblocks [#208](https://github.com/derekwinters/lucas-doggiehood/issues/208)).
- [Confirmation dialog](confirmation-dialog.md) — a reusable Yes/No confirmation overlay with dynamic text and an optional coin cost on Yes; first used by the map-expansion zone unlock ([#344](https://github.com/derekwinters/lucas-doggiehood/issues/344), consumer [#343](https://github.com/derekwinters/lucas-doggiehood/issues/343)).
- [Onboarding reward panel](onboarding-reward.md) — a bespoke celebration panel raised on completing each onboarding step, calling out the coin reward; the one standard reward surface reused across all onboarding flows ([#374](https://github.com/derekwinters/lucas-doggiehood/issues/374), consumer [#372](https://github.com/derekwinters/lucas-doggiehood/issues/372)).
- [Welcome pop-up](welcome-popup.md) — a modal celebration panel raised when a new dog or household moves into a vacant house; reuses the reward-panel composition, adds a per-dog member-chip row, and its "Say hi!" button pans the camera to the new house ([#439](https://github.com/derekwinters/lucas-doggiehood/issues/439)).
- [Toast notification](toast.md) — a non-modal top-left toast celebrating quest completion and onboarding reward-chain step completion; auto-timeout + tap-to-dismiss, a single sequential-queue slot ([#562](https://github.com/derekwinters/lucas-doggiehood/issues/562), consumer [#541](https://github.com/derekwinters/lucas-doggiehood/issues/541)).
- [Debug tuning menu](debug-tuning-menu.md) — a utilitarian overlay exposing the Core `TuningConfig` balance values as grouped sliders (Pacing · Economy · Expansion · Move-in), with per-group and global reset; reached from a "Tune balance…" row in the Settings Debug tab behind the 10-tap Debug unlock — its only gate ([#656](https://github.com/derekwinters/lucas-doggiehood/issues/656)) — and layered over Settings as a centered modal ([#621](https://github.com/derekwinters/lucas-doggiehood/issues/621), consumer [#622](https://github.com/derekwinters/lucas-doggiehood/issues/622), over `TuningConfig` [#620](https://github.com/derekwinters/lucas-doggiehood/issues/620)).
- [Debug performance readout](debug-performance-readout.md) — a small non-modal, display-only overlay (FPS with worst frame time, triangles, draw calls, texture memory) pinned bottom-right, switched on from a new Perf sub-tab of the Settings Debug pane beside a fill-lots-with-level-4-houses action; **approved by Derek, 2026-11-30**, implemented in [#910](https://github.com/derekwinters/lucas-doggiehood/issues/910) ([#913](https://github.com/derekwinters/lucas-doggiehood/issues/913), consumer [#910](https://github.com/derekwinters/lucas-doggiehood/issues/910)).

*Per-screen wireframes are added here as they're approved (tracked under epic [#171](https://github.com/derekwinters/lucas-doggiehood/issues/171): [#173](https://github.com/derekwinters/lucas-doggiehood/issues/173) shared components, [#174](https://github.com/derekwinters/lucas-doggiehood/issues/174) HUD currency chip, [#175](https://github.com/derekwinters/lucas-doggiehood/issues/175) conversation panel, [#176](https://github.com/derekwinters/lucas-doggiehood/issues/176) onboarding overlay, [#177](https://github.com/derekwinters/lucas-doggiehood/issues/177) dog profile view, [#218](https://github.com/derekwinters/lucas-doggiehood/issues/218) settings menu, [#293](https://github.com/derekwinters/lucas-doggiehood/issues/293) house profile view, [#344](https://github.com/derekwinters/lucas-doggiehood/issues/344) confirmation dialog, [#374](https://github.com/derekwinters/lucas-doggiehood/issues/374) onboarding reward panel).*

## Per-screen page template

Every new per-screen wireframe page follows this shape. Copy it, fill each section, and commit the matching `mockups/<screen>.html` alongside.

```markdown
# <Screen name>

*Wireframe issue: #NN. Implements/covers: `<UnityTypeName>`. Approved: <link to approval comment>.*
*Mockup: [mockups/<screen>.html](mockups/<screen>.html).*

## Purpose

One or two sentences: what this screen/panel/overlay is for and when it appears.

## Regions

The composition, top-level region by region. For each region, name it, say what it
contains, and reference any [shared component](shared-components.md) it reuses rather
than re-specifying it.

| Region | Contains | Shared component |
|---|---|---|
| ... | ... | ... |

## Anchors & layout constants

Every size, margin, and anchor as a **named constant** — never a fixed pixel position,
so the layout holds across Android aspect ratios. These are the exact constants the
implementation declares (per [#161](../../engineering/tech-stack.md#geometry-layout-and-tuning-values-are-named-variables));
EditMode tests assert the built UI against them.

| Constant | Value | Applies to |
|---|---|---|
| `ExampleMarginPx` | ... | ... |

## Notes

Anything the mockup shows that the tables don't capture — behavior on the smallest
supported aspect ratio, empty/overflow states, etc. Style itself lives in
[Art & UI Style](../world/art-style.md); this page is layout only.
```
