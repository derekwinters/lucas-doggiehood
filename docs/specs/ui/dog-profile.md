<!-- store: omit -->

# Dog profile

*Wireframe issue: [#177](https://github.com/derekwinters/lucas-doggiehood/issues/177). Implements/covers: dog profile view (opened per [#165](https://github.com/derekwinters/lucas-doggiehood/issues/165)). Approved: Derek, 2026-07-24 (in-session).*
*Mockup: [mockups/dog-profile.html](mockups/dog-profile.html).*
*Art: [#962](https://github.com/derekwinters/lucas-doggiehood/issues/962) draws the card from each theme's approved [#847](https://github.com/derekwinters/lucas-doggiehood/issues/847) art in both Collar & Tag and Jelly Toybox: the kit panel shell, breed chip, Age and Personality stat tiles and 96 px Positive **Home**, the shared close button, and the square `portrait-frame` around the portrait. The frame is hollow and 9-sliced, so the live render of the dog's model ([#464](https://github.com/derekwinters/lucas-doggiehood/issues/464)) still shows through its opening at the same 220 px box. The name, breed, age, personality, the **Home** label and the ✕ stay live text. A sprite that can't load falls back to the theme's procedural paint, and the layout below is unchanged and the same in both themes.*

## Purpose

Tapping a dog opens its profile ([#165](https://github.com/derekwinters/lucas-doggiehood/issues/165)) — a centered card over a dimmed scene showing who the dog is. This is the **dog-only** profile; the mirrored house profile is out of scope here and tracked in [#208](https://github.com/derekwinters/lucas-doggiehood/issues/208). Reference resolution is 1920×1200 per [Overview](index.md).

## Regions

| Region | Contains | Shared component |
|---|---|---|
| Header | Dog portrait · name · breed chip | [Shared panel chrome](shared-components.md) |
| Stats | Age tile · Personality tile | [Shared panel chrome](shared-components.md) |
| Footer action | The **Home** button (pans the camera to the dog's house) | [PillButton](shared-components.md#pill-button-pillbutton) |
| Close | Top-right ✕ dismiss affordance | [Shared panel chrome](shared-components.md) |

## Anchors & layout constants

| Constant | Value | Applies to |
|---|---|---|
| `ProfileAnchor` | `Center` | Card position — centered over a dim scrim so the neighborhood stays visible behind it |
| `ProfileWidthPx` | `900` | Card width |
| `ProfilePaddingPx` | `48` | Card inset (padding) |
| `PortraitSizePx` | `220` | Dog portrait |
| `CloseButtonSizePx` | `72` | Close (✕) button, top-right |

The panel **chrome** (outline 6 / corner radius 40 / drop-shadow 12–14) and the **Home** button (96 px [PillButton](shared-components.md#pill-button-pillbutton)) are owned by the shared components ([#173](https://github.com/derekwinters/lucas-doggiehood/issues/173)) — neither is re-specified here; this page only places those components and sizes the card, portrait, and close button.

*Status (historical: since [#962](https://github.com/derekwinters/lucas-doggiehood/issues/962) this code paint is only the fallback): the Candy Cottage chrome was **implemented** ([#465](https://github.com/derekwinters/lucas-doggiehood/issues/465)) — `Assets/Scripts/Unity/DogProfileOverlay.cs` draws the card (Panel fill, Ink outline, hard drop-shadow, `PanelRadiusPx` corners), the Cream close pill, and the Leaf Home `PillButton` via the shared UGUI `CandyChromeUgui` helper. The breed chip, the Age / Personality stat tiles, and the render-to-texture portrait frame ([#464](https://github.com/derekwinters/lucas-doggiehood/issues/464)) carry the Ink outline as inline elements (no drop-shadow); non-palette accent fills (sky, stage tan) are kept, remapping only the palette-role fills onto the named `CandyChromeUgui` constants ([#161](../../engineering/tech-stack.md#geometry-layout-and-tuning-values-are-named-variables)). Layout is unchanged.*

> **How the spec is changing (#962).** This status note used to describe the card as live Candy Cottage chrome drawn in code by `CandyChromeUgui` → the card is now drawn from the themed vector art (see the *Art* line above), with that code paint kept only as the fallback → because Candy Cottage is retired for the two switchable themes ([#966](https://github.com/derekwinters/lucas-doggiehood/issues/966)) and the #847 art is now wired in; the layout is unchanged.

## Notes

- **Home button behavior.** The **Home** button closes the profile and pans/zooms the camera to that dog's house, with a brief highlight on arrival. There is **no address text** — the world has no street names, so "home" is a place the camera flies to, not an address.
- **Portrait is a render-to-texture snapshot ([#464](https://github.com/derekwinters/lucas-doggiehood/issues/464), Derek's Option A, 2026-08-01).** The `PortraitSizePx` box shows a **live render of the dog's actual 3D model** — its own breed's model in its saved coat, posed on the first frame of its Idle clip ([#922](https://github.com/derekwinters/lucas-doggiehood/issues/922)) — not the flat placeholder color: an off-screen portrait camera (`PortraitCamera`) snapshots the model into the box **once on overlay-open**, not live every frame. This is a content-fill change within the already-approved box; the layout is unchanged.
- **Data.** Name, breed, age, and personality read from the dog's Core data (the authored roster — see [Dog Roster & Names](../dogs/roster-names.md)); this page fixes layout only. The field values shown in the mockup are placeholders.
- **Age = life stage ([#165](https://github.com/derekwinters/lucas-doggiehood/issues/165)).** No numeric age is authored anywhere in the roster; the only age-related Core datum is the puppy flag. The Age tile therefore reads the dog's life stage — **Puppy** or **Adult** — rather than a number of years (the mockup's "3 years" is a placeholder). If per-dog numeric ages are ever wanted, they need authoring in the roster first.
- **Opening the profile ([#165](https://github.com/derekwinters/lucas-doggiehood/issues/165)).** Tapping a dog's **body** opens this profile. The dog's **speech bubble** stays the conversation surface ([Conversation System](../quests/conversation-system.md), [#11](https://github.com/derekwinters/lucas-doggiehood/issues/11)) — the two affordances are split so the bubble remains the sole quest-discovery mechanism.
- **Scope.** Dog profile only — the reciprocal house profile (level, owners, dog links) is out of scope and tracked in [#208](https://github.com/derekwinters/lucas-doggiehood/issues/208).
- **Reference resolution.** Constants are authored at the 1920×1200 (16:10) reference per [Overview](index.md); a Unity `CanvasScaler` scales from this so each px constant has a fixed meaning across tablet sizes.
- Style itself (outlines, flat shadows, pill shapes, rounded type) lives in [Art & UI Style](../world/art-style.md); this page is layout only.
