# Art & UI Style

*Issues: [#64](https://github.com/derekwinters/lucas-doggiehood/issues/64) (world/house style), [#65](https://github.com/derekwinters/lucas-doggiehood/issues/65) (UI chrome)*

The house and world palette below is implemented: the neighborhood renders real [Kenney City Kit Suburban](https://kenney.nl/assets/city-kit-suburban) (CC0) models, staged under `Assets/Art/Houses/CityKitSuburban/`. The UI chrome is a switchable theme system with two themes, **Collar & Tag** (default) and **Jelly Toybox** ([#966](https://github.com/derekwinters/lucas-doggiehood/issues/966)); it replaces the earlier "Candy Cottage" look.

## Art direction

**Clean, stylized 3D with realistic colours and real textures; cozy, not photoreal** ([#796](https://github.com/derekwinters/lucas-doggiehood/issues/796)). Detail comes from real surface textures (shingles, bark, painted metal, concrete) on moderate geometry, not from polygon count. That is how the approved concept houses ([#814](https://github.com/derekwinters/lucas-doggiehood/issues/814)), textured trees ([#816](https://github.com/derekwinters/lucas-doggiehood/issues/816)) and street props ([#821](https://github.com/derekwinters/lucas-doggiehood/issues/821)) under `art-source/blender/` are built.

The world art upgrade moves the game in two steps:

- **From Kenney kit textures to Blender models with real surface textures.** World models are written as Blender Python scripts under `art-source/blender/` and exported from there, replacing the Kenney City Kit Suburban houses described below.
- **From the bright, saturated palette to realistic colour schemes.** Houses use the 12 realistic American-suburban schemes approved with the house concepts (`art-source/blender/colour-schemes.json`), in place of the bright/saturated palette below.

Until the upgrade lands, the sections below describe what the game ships today. This change covers the world art only; the UI chrome themes below are unaffected.

## Art budget

The game has to run smoothly on Android phones, so models are bounded by a **per-scene budget measured on the target device** ([#796](https://github.com/derekwinters/lucas-doggiehood/issues/796), option B):

- **What is capped:** what is on screen at the default camera — **triangles**, **draw calls** and **texture memory** — on a real phone.
- **Backstop:** a **per-mesh sanity cap**, so one runaway model is caught without measuring a whole scene. It is **provisionally 6,000 triangles** (`ArtBudget.ProvisionalMaxTrianglesPerMesh`, [#799](https://github.com/derekwinters/lucas-doggiehood/issues/799)): 6,000 passes, 6,001 fails. The largest model going in is base 10's framing at 4,820 triangles; the largest tree is 4,740.
- **Shaders:** every material under `Assets/Art` must use an allowlisted shader (`ArtBudget.AllowedShaderPrefixes`: `Standard`, `Unlit/`, `Mobile/`, `UI/`, `Sprites/` and glTFast's `glTF/PbrMetallicRoughness`).
- **How it is checked:** an EditMode test for the static limits, and a frame-time check on a real phone.
- **How it is measured on a phone ([#910](https://github.com/derekwinters/lucas-doggiehood/issues/910)):** the Settings Debug pane's **Perf** sub-tab ([debug performance readout](../ui/debug-performance-readout.md)) turns on a small bottom-right overlay showing **frames per second** (with the worst frame in the last few seconds), **triangles**, **draw calls** and **texture memory**, and a **Fill lots with level-4 houses** action that renders a "full neighborhood" without playing to it or touching the save. Take the readings at the **default camera** on a **development build**: the engine reports triangles and draw calls only there, and a release player shows `n/a` for those two. The readout's own few UI elements are counted in what it reports and are left in as a constant baseline.

The **per-scene numbers are not set yet**: they come from the phone-measurement follow-ups (debug overlay [#910](https://github.com/derekwinters/lucas-doggiehood/issues/910), on-device measurement [#911](https://github.com/derekwinters/lucas-doggiehood/issues/911), per-scene limits [#912](https://github.com/derekwinters/lucas-doggiehood/issues/912)). The EditMode sweep (`LowPolyBudgetTests`) enforces the backstop over everything under `Assets/Art`, including `Assets/Art/Houses/Doggiehood/` and the world art folders.

**Invariant — Every model ships within the art budget; a model over budget is changed, not exempted.**

> **How the spec is changing ([#798](https://github.com/derekwinters/lucas-doggiehood/issues/798)).** This page used to describe the world only as Kenney kit models in a **bright & saturated** palette under a **low-poly** rule, with the only budget a per-mesh triangle cap → it now states the new direction (**clean, stylized 3D with realistic colours and real textures; cozy, not photoreal**), the move to Blender models with real textures and realistic colour schemes, and a **per-scene art budget measured on the device** with a per-mesh backstop and an invariant that over-budget models are changed, not exempted → because Derek retired the low-poly rule on [#796](https://github.com/derekwinters/lucas-doggiehood/issues/796) and chose this direction and budget option B there.

> **How the spec is changing ([#799](https://github.com/derekwinters/lucas-doggiehood/issues/799)).** The per-mesh backstop used to be the old 2,000-triangle low-poly cap, which several approved Blender models exceed → it is now a **provisional 6,000-triangle backstop**, with the per-scene limits still to come → because the real budget needs phone measurements, and Derek agreed in v0.17 triage (2026-11-26) to unblock the new models in the meantime.

> **How the spec is changing ([#776](https://github.com/derekwinters/lucas-doggiehood/issues/776)).** The material shader allowlist was only in a test and covered `Standard`, `Unlit/`, `Mobile/`, `UI/` and `Sprites/` → it is now written here and in `ArtBudget`, and adds `glTF/PbrMetallicRoughness` → because glTFast assigns that shader to every imported glTF material, which would otherwise fail all 50 house models.

## Color palette

**Bright & saturated** (the current palette, which the [art direction](#art-direction) replaces with realistic colour schemes). Bold, punchy colors that read clearly at a distance and skew playful rather than naturalistic — not the muted/earthy or soft-pastel alternatives that were considered. ([#64](https://github.com/derekwinters/lucas-doggiehood/issues/64))

Environment surfaces (grass, street, sidewalk, crosswalk) carry this palette as hex constants on `Doggiehood.Core.Art.Palette`. Dogs wear their breed model's own textured coats ([#922](https://github.com/derekwinters/lucas-doggiehood/issues/922), see [Dogs](#dogs) below); the per-breed hex tints remain only for the graybox fallback. Houses carry it through the kit's own hand-painted textures (below), not through Core-owned hex color data.

## House architecture

> **How the spec is changing ([#773](https://github.com/derekwinters/lucas-doggiehood/issues/773), [#800](https://github.com/derekwinters/lucas-doggiehood/issues/800)).** This section used to be the whole house spec: Kenney City Kit models, one per house, with kit texture variants and a per-level model swap → houses are now specified in [House Design](house-design.md): Blender bases with framing and finished versions, upgrade pieces on a fixed path and 12 realistic colour schemes → because Derek decided to replace the Kenney houses with our own models ([#769](https://github.com/derekwinters/lucas-doggiehood/issues/769)). The text below still describes what the game renders today, until [#789](https://github.com/derekwinters/lucas-doggiehood/issues/789) lands.

**Real kit models, one per house, painted with the kit's own texture variants.** Each of the 4 starting houses ([World & Neighborhood](world.md)) renders as one of the 21 Kenney City Kit Suburban house meshes — chosen so no two starting houses share a model — giving each dog's home its own silhouette, rather than a uniform tract-house look. ([#64](https://github.com/derekwinters/lucas-doggiehood/issues/64))

Per-house color comes from swapping in one of the kit's own hand-painted texture variants (`colormap` — the kit's default — plus `variation-a`/`variation-b`/`variation-c`) as the model's main texture, rather than from procedural roof/porch geometry or Core-owned hex colors. `Doggiehood.Core.Art.HouseStyleTable` is the single source of truth for both which model (`HouseStyle.ModelName`) and which texture variant (`HouseStyle.TintVariant`) each starting house gets; `WorldBuilder.BuildHouseModel` applies the tint by cloning the model's renderer materials and setting `.mainTexture` to the loaded variant texture — a real texture swap, since the kit's variant textures are distinct hand-painted alternates, not a white base meant to be color-multiplied. The specific 4 model letters assigned are r/h/k/q: the Level-1 (as-built) mesh of each house's proposed [#59](https://github.com/derekwinters/lucas-doggiehood/issues/59) upgrade path, so homes start small and visibly grow as they level up. This is Derek's call (2026-07-25) resolving the earlier placeholder picks flagged in [#122](https://github.com/derekwinters/lucas-doggiehood/issues/122); each house keeps its original tint variant (the tint is independent of the model). The per-house front-door anchors for the new starters r/h/q are provisional placeholders (centered on X, toward the street) pending a gallery authoring pass, unlike the door data for the retained meshes, which is authored. Swapping which of the 21 letters is used is a config change to `HouseStyleTable`, not a rebuild.

Because r/h/k/q are each house's *Level-1* mesh, upgrading a house ([#59](https://github.com/derekwinters/lucas-doggiehood/issues/59)) swaps in the next rung of its per-house model ladder — the full L1→L4 ladders and their "anchored on L1" rule live in [Neighborhood Expansion → House leveling](../expansion.md#house-leveling), backed by `Doggiehood.Core.Art.HouseLevelModelTable`. As of the v0.6 de-graybox pass every rung has a full `HouseModelCatalog` entry, so all four levels render their chosen kit mesh at the fixed uniform `HousePlacement.KitScale` — a house visibly grows as it levels up while every ladder mesh still fits the shared lot envelope (no per-model normalization, no lot resize). The only thing still deferred is the door anchor of each non-L1 ladder mesh (and the r/h/q L1 starters), which stays a provisional placeholder pending a gallery authoring pass; the models are final. The graybox fallback remains only for a genuinely-unknown mesh (e.g. an expansion house with no ladder).

**Zone-built houses get a rolled look, not a fixed one ([#299](https://github.com/derekwinters/lucas-doggiehood/issues/299)).** The 4 starters above have hand-picked ladders and tints; every house the player builds on an unlocked zone lot (id ≥ 5) instead **rolls its own** — one of **five** model ladders and one of a **generated 20-color palette** of tints — settled by Derek (2026-07-28). The roll happens **when the zone unlocks** (the lot first appears), not lazily at build time ([#434](https://github.com/derekwinters/lucas-doggiehood/issues/434), moving #299's original build-time timing earlier), so the empty lot already knows the house that will stand on it — driving its house-sized foundation footprint and pre-placed yard trees (see the [#57 build note](../expansion.md#the-loop)). The five ladders are the four starter ladders plus a new 5th ladder (`HouseLevelModelTable` id key 5, size-ordered L1→L4 `o → p → a → m`, all catalogued via [#348](https://github.com/derekwinters/lucas-doggiehood/issues/348)). The pick is a **deterministic seeded RNG keyed on the house id** (`Doggiehood.Core.Art.HouseVariantAssignment`), so it's stable across sessions and iteration order, **assigned once** at `GameState.TryUnlockNextZone` (stored in `GameState.AssignedLotVariants`; `TryBuildHouse` reads that pre-assignment, falling back to the deterministic `HouseVariantAssignment.ForHouse` roll for a legacy save with no persisted entry) and **persisted** (ladder id + tint *index*) through `SaveCodec` — a `lotvariant=` line for an assigned-but-unbuilt lot, or the `house=` line once built — so it survives relaunch and the house's L1→L4 upgrades — leveling swaps the mesh within the rolled ladder, never re-rolls. The tint palette is a **curated, hand-picked 20-entry list** (`Palette.HouseTintHex`), settled by Derek & Lucas (2026-08-02, [#519](https://github.com/derekwinters/lucas-doggiehood/issues/519)) after an earlier generated even-18°-hue / fixed `S = 0.70`, `V = 0.90` rule produced an unpleasant electric violet/blue: 10 slots are kept from those generated values and the 10 flagged (electric) ones are softened — mostly desaturated, with the cool blues/violets nudged lighter. It stays **index-stable** at 20 entries, and each house stores its tint **index** (0–19), so the retune re-colors every existing house onto the approved palette for free with **no save migration**. Unlike the starters' `.mainTexture` variant swap, the tint is applied as a **material color-multiply** over the mesh (the same `ApplyVacancyTint` technique, via `WorldBuilder.ApplyPaletteTint`) — and the vacancy grey ([#58](https://github.com/derekwinters/lucas-doggiehood/issues/58)) still wins while the house is vacant, with the palette color showing on move-in.

The **placement, footprint, and fence** call sites resolve a zone house through that same rolled ladder ([#414](https://github.com/derekwinters/lucas-doggiehood/issues/414)). `HouseModelCatalog.ForHouse(houseId)` is the one zone-aware chokepoint: for a starter id (1–4) it resolves via `HouseStyleTable` as before, and for a zone id (≥ 5) it returns the rolled ladder's **level-1** mesh (`HouseVariantAssignment` → `HouseLevelModelTable.ForHouseLevel(ladderId, 1)` → `ForModel`) instead of throwing through `HouseStyleTable.ForHouse`. That keeps `HousePlacement.HouseFootprint`/`Position`, `LotFence`, and the yard/quest placement that reuses the footprint zone-safe once a zone lot has a front walkway — which it does once `WalkNetwork` spans zone tiles ([#398](https://github.com/derekwinters/lucas-doggiehood/issues/398)). These call sites carry only a `HouseLot` (no `house.Level`), and leveling never resizes or moves the lot (every ladder mesh fits the shared lot envelope), so the fixed level-1 footprint is a valid, level-invariant placement input; the rendered *visual* level is resolved separately from `house.Level` in `WorldBuilder.BuildHouse`.

When the kit model can't be loaded (an EditMode test seam, `WorldBuilder.ForcePrimitiveFallback`), houses fall back to a single plain graybox primitive with no per-house color or roof/porch detail — the graybox path exists to keep the world buildable/testable without the art assets, not to preserve the style spec on its own. A zone house with no rolled variant (an unknown expansion id, or one constructed directly in a test) likewise falls back to graybox.

## Delivery trucks

**Trucks carry standard car colors, assigned per-spawn ([#601](https://github.com/derekwinters/lucas-doggiehood/issues/601)).** A delivery truck renders the single Kenney Car Kit "delivery" mesh, tinted with one of a small **curated real-world car spread** — white, black, silver, gray, red, dark blue, dark green (`Palette.CarColorHex`, settled by Derek 2026-08-05) — so trucks aren't all identical. This is deliberately **not** the broad decorative 20-tint house table (`Palette.HouseTintHex`); it's the tight, believable spread of colors actual cars come in. The tint is applied the same way houses are — a **material color-multiply** over the model's renderers (`DeliveryTruckView` mirroring `WorldBuilder.ApplyPaletteTint`).

Unlike a house — whose tint is a **deterministic per-id roll** (`HouseVariantAssignment.ForHouse`) that `SaveCodec` **persists** — a truck is transient and never saved, so its color is picked **at spawn** from an incrementing spawn seed (`Doggiehood.Core.Art.CarColorAssignment`, a pure function of that seed so it stays unit-testable), and the pick **avoids the colors currently on the road** so two concurrent trucks don't look alike. Nothing about a truck's color survives its trip off-map; each new truck rolls fresh.

## Yard objects

**The backyard pool is a graybox placeholder ([#740](https://github.com/derekwinters/lucas-doggiehood/issues/740)).** A delivered `pool` gift renders as a two-part primitive — a gray open-topped shell with a blue interior surface inset within it and sitting slightly below the rim — sized from the rendered adult dog rather than from hand-picked meters, and coloured from named `Palette` entries (`PoolShellHex`, `PoolWaterHex`) the way `DecorationView` picks its graybox colours. It is a stand-in in the same spirit as the graybox yard decorations and the lost-item sphere: the real pool model is a separate art-asset task, like the [toy](https://github.com/derekwinters/lucas-doggiehood/issues/332)/[ball](https://github.com/derekwinters/lucas-doggiehood/issues/410) meshes. The placement rules and the yard-item invariant it obeys live in [World & Neighborhood → Backyard pool](world.md#backyard-pool).

## Dogs

**Every breed is its own Blender model ([#922](https://github.com/derekwinters/lucas-doggiehood/issues/922)).** The dog kit (`art-source/blender/dogs/`) builds each approved breed with its coats, a low-detail (LOD1) model and its motion clips. The one command (`python3 art-source/blender/export_all.py`) copies each breed's coat models, LOD, motion file and the textures they use into `Assets/Art/Dogs/<breed>/Resources/<breed>/`, keeping the kit's `exports/`, `motion/exports/` and `textures/` layout so every `.gltf`'s relative texture paths still resolve; the extra `<breed>` folder keeps Resources load paths unique, because every breed's textures share file names. Review renders, stats and the fur masks stay in `art-source/`. glTFast imports them with committed settings (`write_unity_meta.py`): the coat and LOD models import meshes only, like the houses; each breed's `*_anim.gltf` imports its clips as generic (Mecanim) clips (`instantiationSettings.mask` 6 = Mesh | Animation, `importSettings.animationMethod` 2), which `DogView` plays on the coat and LOD models through a `PlayableGraph`. Which model, coat, size, clip and detail level a dog shows is decided in Core (`DogModelCatalog`, `DogSizes`, `DogClips`, `DogModelLod`); see [Dog Behavior → Breeds & personality](../dogs/behavior.md#breeds-personality).

## UI chrome: switchable themes

This section owns UI *style* only. UI **layout** — a screen's regions, anchors, and named size/margin constants — lives in the [UI Wireframes](../ui/index.md) section and follows the [UI Design Process](../../engineering/ui-design-process.md) (wireframe approved before any code). The style rules below are the shared baseline on [Shared UI Components](../ui/shared-components.md); every per-screen wireframe references them rather than restating them.

The game's 2D layer (every dialog, popup, button, chip, marker and the HUD) is **laid out once and painted by the active theme** ([#966](https://github.com/derekwinters/lucas-doggiehood/issues/966)). Two themes ship, the player switches between them on the [Settings Theme tab](../ui/settings.md), the choice is saved with the local save (one `theme=` line, **Collar & Tag** when absent), and it applies live: open UI repaints at once, with no restart. Dev-only overlays (the tuning menu and the performance readout) are not themed.

**Invariant — A theme changes how a screen is painted, never how it is laid out.** Every wireframe's regions, anchors, sizes and tap targets are identical under every theme. A test builds each overlay under both themes and asserts the same rects.

**Invariant — Every themed element has a definition in every theme.** A screen asks for an element by role (panel, primary button, name tag, coin, …), never for a colour. Adding an element to one theme without the other fails a Core test rather than a playtest.

**Invariant — Switching theme never changes gameplay or any saved state other than the theme choice.** A Core test asserts the save differs by exactly the `theme=` line.

### Theme 1: Collar & Tag (default)

The UI is made of dog gear.

- **Buttons are dog bones:** a thin middle bar about half the button height (56 px on a 96 px button at the 1920x1200 reference) with two round knobs on each end that stick out above and below the bar. Small buttons scale the same way, and the **tap target is the full button rect**, not just the bar. Role colours: positive leaf `#78AE34`, primary/spend collar red `#D64545`, neutral bone `#EFE0C2`, disabled `#DCD6CB` with dimmed text.
- **Name tags and tab labels** are thin brushed-steel bones (light `#F4F7F9` to `#AEB9C4`) with the same proportions.
- **Panels:** cream `#FFF6E5` fill, a red `#D64545` collar band across the top with a row of steel studs, soft drop shadow, no outline band. Navy `#22313F` text, collar-red headings.
- **Coin:** a brass [Bone Coin](#coin-token-bone-coin) — a round coin with a raised rim and an embossed bone.
- **Emblems** (lock, star) are brass dog tags (`#F8DE90` to `#C69628`) hanging from a small steel ring. The star carries an embossed paw; the **lock** carries an **embossed padlock** in the paw colour `#8A6410`, and is drawn twice: **gold** (the brass tag, when the player can afford the unlock) and **grey** (the same tag, ring and padlock in the disabled paint `#DCD6CB` with a `#8E949B` padlock, when they can't).
- **HUD:** the coin chip and toast are brushed-steel pills; the Settings gear sits on a tennis ball; switches use a tennis-ball knob on a leaf track.
- **Portraits** (welcome medal, profile, resident rows) get a two-step steel ring.
- **Type:** Lilita One for names, headings and buttons; Nunito for body.

### Theme 2: Jelly Toybox

A glossy candy-toy look.

- **Buttons and chips:** full pills with a vertical gradient, a top highlight and bottom bevel, a white rim and a dark-blue drop shadow. Positive lime `#A2EE62` to `#3FAD27`, primary orange `#FFC861` to `#FF7A1A`, neutral `#F6F8FC` to `#BCC8DB`.
- **Panels:** sky-blue gradient `#6CCBFF` to `#2F87E6` with a white rim, holding white content cards; white headings with a `#1A5DB5` drop.
- **Name tags:** a pink pill `#FF8CD9` to `#D63AA8`. Coin: a glossy gold [Bone Coin](#coin-token-bone-coin) with an orange bone. Emblems: glossy gold; the lock is a glossy gold disc with the white rim and a `#1A5DB5` padlock, and its can't-afford version is the same disc in the disabled grey `#E4E8EE` to `#BFC6D1`, no gloss, with a `#8A93A1` padlock. Settings gear: a glossy blue disc.
- **Type:** Baloo 2 extra-bold throughout.

> **How the spec is changing (#844).** This page used to give the expansion lock the same embossed paw as every other emblem, in one look → it now says the lock carries an **embossed padlock** and is drawn **twice per theme**, gold when the player can afford the unlock and grey when they can't → because Derek decided on 2026-12-01 that the lock's face should read as "locked" and that the can't-afford lock is its own grey drawing rather than the gold one greyed out at runtime. The vector art is in `art-source/ui/markers/`.

### Coin token: Bone Coin

The coin (`UiElement.Coin`) is the **Bone Coin**, approved by Derek on 2026-11-30 ([#1023](https://github.com/derekwinters/lucas-doggiehood/issues/1023)) after two review rounds. It is one token everywhere a coin appears: the HUD [currency chip](../ui/shared-components.md#currency-chip-currencychip) and the [toast](../ui/toast.md) (60 px), the [onboarding reward](../ui/onboarding-reward.md) button (56 px), and the cost on the [confirmation dialog](../ui/confirmation-dialog.md)'s **Yes** (40 px). Those sizes belong to the UI pages; this section owns only how the coin is painted.

![The approved Bone Coin, close up: Collar & Tag (top) and Jelly Toybox (bottom)](images/coin-bone.png)

![The Bone Coin at true in-game size (60, 56 and 40 px) and in context on the HUD chip and a Yes button, in both themes](images/coin-bone-true-size.png)

**Shape (both themes).** Coordinates are in a 100×100 box.

- A **round coin**: circle centred at (50, 50), radius 46. Not a tag, no hanging ring, no notched or milled edge.
- A **raised inner rim**: a thin ring at radius ≈ 38, inside the edge.
- One **chunky dog bone** stamped across the face, rotated **35°** so it rises from lower-left to upper-right: a 48×14 bar with two round knobs (radius 8.5) at each end, spanning about **70%** of the coin's diameter, centred on the coin.
- **No numbers, letters or words** on the coin.

**Collar & Tag paint (brass).**

- Face: a top-to-bottom brass gradient `#F8DE90` → `#C69628`, with a soft pale sheen at the top-left.
- Outer edge: an outline in `#8F6610`.
- Inner rim: a line in `#9C7212` with a `#FFF6D2` highlight just below it.
- Bone, embossed: fill gradient `#EDC965` → `#B5841C`; a highlight copy of the bone in `#FFF6D2` offset up-left, and a shadow copy in `#8F6610` at about 75% opacity offset down-right.
- No drop shadow: the coin's shadow offset stays 0, as it is today.

**Jelly Toybox paint (glossy gold).**

- Face: a top-to-bottom gradient `#FFE27A` → `#F2A81A` (the existing gold top and bottom).
- A white rim about 3.5% of the coin's diameter, and a dark-navy `#12306B` drop edge below the coin.
- Inner rim: a line in `#E0900E` with a `#FFF3B0` highlight.
- Bone: fill gradient `#F08A12` → `#C85A06`, with a soft `#A84A00` shadow below it.
- Gloss: a glossy white highlight band over the top of the coin, plus a small white specular glint at the upper-left.

**Invariant — The coin's emblem is a single shape that stays recognisable at 40 px; it never carries numbers or words.** The balance and every amount stay live text beside the coin, never baked into it.

> **How the spec is changing (#1023).** This page used to say the Collar & Tag coin was a brass dog tag with an embossed paw (sharing one line with the lock and star emblems), and the Jelly Toybox coin was just "glossy gold" → it now specifies the coin on its own as a **round coin with a raised rim and a stamped bone**, with its shape and paint for both themes, while the emblems keep their old description → because Derek and Lucas reviewed seven original coin concepts over two rounds and chose the Bone Coin, and the face of the coin had never been specified, so [#843](https://github.com/derekwinters/lucas-doggiehood/issues/843) had nothing to draw.

### Fonts

Lilita One, Nunito and Baloo 2 are bundled under `Assets/UI/Fonts/Resources/` (all SIL Open Font License, credited in `THIRD_PARTY_NOTICES.md`) and loaded at runtime through `Resources.Load` — never an editor-only built-in font ([#291](https://github.com/derekwinters/lucas-doggiehood/issues/291) precedent). DejaVu Sans stays bundled as the fallback for glyphs the theme fonts lack.

> **How the spec is changing (#966).** This section used to specify one UI look, "Candy Cottage" (thick dark outlines on everything, flat hard drop-shadows, chunky pills, one palette), and every screen was painted that way directly → it now specifies a **theme system** with two looks, Collar & Tag (the default) and Jelly Toybox, where each screen is laid out once and the active theme paints it, plus three invariants (layout never changes with theme, every element is defined in every theme, switching never touches anything but the theme choice) → because Derek chose two new looks and wanted the player to be able to switch between them, and without "paint, not layout" as a rule a second look would have meant a second copy of every screen. Candy Cottage is retired as a player-facing look: its layout constants stay shared, and its outline-and-hard-shadow paint lives on as part of Jelly Toybox's rim and shadow. The UI-art rebuild issues ([#842](https://github.com/derekwinters/lucas-doggiehood/issues/842) to [#849](https://github.com/derekwinters/lucas-doggiehood/issues/849), epic [#850](https://github.com/derekwinters/lucas-doggiehood/issues/850)) still describe recreating Candy Cottage and are untouched here; retargeting them is a separate decision.

## Build checklist

- [x] Defined color palette (bright/saturated hex values, or the kit's equivalent hand-painted textures for houses) applied consistently across houses, dogs, UI
- [x] 4 distinct house silhouettes (real kit models, one per house, painted with a distinct kit texture variant per house — the Level-1 mesh r/h/k/q of each house's [#59](https://github.com/derekwinters/lucas-doggiehood/issues/59) upgrade path, per Derek's 2026-07-25 call resolving the [#122](https://github.com/derekwinters/lucas-doggiehood/issues/122) placeholder picks; r/h/q door anchors provisional pending a gallery pass)
- [x] Zone-built houses (id ≥ 5) render a real kit model — a deterministic rolled ladder (one of five) plus a curated-palette color-multiply tint (one of 20), assigned once and persisted across upgrades ([#299](https://github.com/derekwinters/lucas-doggiehood/issues/299)) — instead of the graybox box
- [x] Delivery trucks render the Car Kit mesh tinted with a curated standard car color (`Palette.CarColorHex`) picked per-spawn and kept distinct between concurrent trucks — a material color-multiply, not persisted like a house tint ([#601](https://github.com/derekwinters/lucas-doggiehood/issues/601))
- [ ] Backyard pool renders a real model instead of the graybox gray-shell/blue-interior primitive pair ([#740](https://github.com/derekwinters/lucas-doggiehood/issues/740) ships the placeholder; the real mesh is a separate art task)
- [x] UI components (buttons, chips, dialogue box) are painted by the active theme ([#966](https://github.com/derekwinters/lucas-doggiehood/issues/966)); history of the earlier Candy Cottage pass *(: the HUD currency chip lands the full chrome — thick Ink outline + hard drop-shadow — in [#296](https://github.com/derekwinters/lucas-doggiehood/issues/296); the confirmation dialog [#343](https://github.com/derekwinters/lucas-doggiehood/issues/343), the conversation dialogue box + action/choice buttons [#408](https://github.com/derekwinters/lucas-doggiehood/issues/408), and the [house profile](../ui/house-profile.md) + [dog profile](../ui/dog-profile.md) [#465](https://github.com/derekwinters/lucas-doggiehood/issues/465) now carry it; remaining screens' buttons still to come)*
- [ ] Currency chip, speech bubble icon, dialogue box, and choice buttons all follow the active theme *(currency chip done — [#296](https://github.com/derekwinters/lucas-doggiehood/issues/296); dialogue box and choice buttons done — [#408](https://github.com/derekwinters/lucas-doggiehood/issues/408); the house/dog profiles done — [#465](https://github.com/derekwinters/lucas-doggiehood/issues/465); speech bubble icon remains)*
- [x] Menus/settings screens follow the same UI chrome for consistency *(the Settings panel landed the themed chrome — thick Ink outlines, flat hard drop-shadows, rounded panel + pill tabs/close/action and the shared palette — in [#298](https://github.com/derekwinters/lucas-doggiehood/issues/298), via the UGUI `CandyChromeUgui` helper)*
- [x] Provisional 6,000-triangle per-mesh backstop, enforced by the EditMode sweep ([#799](https://github.com/derekwinters/lucas-doggiehood/issues/799))
- [ ] Per-scene limits (triangles, draw calls and texture memory on screen at the default camera) set from on-device measurement and enforced by an EditMode test and a phone frame-time check ([#912](https://github.com/derekwinters/lucas-doggiehood/issues/912))
- [x] Two switchable UI themes, Collar & Tag (default) and Jelly Toybox, with a Settings Theme tab, a saved `theme=` choice, live repaint, the three invariants enforced by tests, and the bundled fonts ([#966](https://github.com/derekwinters/lucas-doggiehood/issues/966))
- [ ] The coin token is drawn as the approved [Bone Coin](#coin-token-bone-coin) in both themes, legible at 60, 56 and 40 px ([#843](https://github.com/derekwinters/lucas-doggiehood/issues/843); design approved in [#1023](https://github.com/derekwinters/lucas-doggiehood/issues/1023))
