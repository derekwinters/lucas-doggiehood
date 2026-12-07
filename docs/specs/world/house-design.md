<!-- store: omit -->

# House Design

*Epic: [#767](https://github.com/derekwinters/lucas-doggiehood/issues/767). Spec: [#773](https://github.com/derekwinters/lucas-doggiehood/issues/773). Decisions: [#768](https://github.com/derekwinters/lucas-doggiehood/issues/768), [#769](https://github.com/derekwinters/lucas-doggiehood/issues/769), [#770](https://github.com/derekwinters/lucas-doggiehood/issues/770), [#771](https://github.com/derekwinters/lucas-doggiehood/issues/771), [#772](https://github.com/derekwinters/lucas-doggiehood/issues/772), [#789](https://github.com/derekwinters/lucas-doggiehood/issues/789), [#817](https://github.com/derekwinters/lucas-doggiehood/issues/817)*

Houses are our own Blender models. A house is a **base** (the main shell) plus the **upgrade pieces** it has earned, each attached at a named point on the house. A newly built house shows only its **framing**, as if it is still being built, and becomes the **finished** house when a dog moves in. Each upgrade adds the next piece on one fixed path: a **garage**, then a **deck**, then a **patio**.

!!! warning "This is the contract, not yet the code"
    This page describes the house system being built in epic [#767](https://github.com/derekwinters/lucas-doggiehood/issues/767). Since [#1111](https://github.com/derekwinters/lucas-doggiehood/issues/1111) every house draws its own finished Blender base (`base-NN-level1`) at its Blender placement, painted in its colour scheme, and since [#609](https://github.com/derekwinters/lucas-doggiehood/issues/609) a vacant house shows its framing (`base-NN-framing`) instead. Since [#783](https://github.com/derekwinters/lucas-doggiehood/issues/783) each installed piece is drawn beside its base. Until the remaining issues land, the Kenney house meshes stay in the project, unused by houses, until [#789](https://github.com/derekwinters/lucas-doggiehood/issues/789) removes them. No Unity work starts before Derek approves every model on [#784](https://github.com/derekwinters/lucas-doggiehood/issues/784). The Core issues (#777, #778, #779) do not wait for it, because they use only data the approved concepts already fix.

The approved concept models, colour schemes and the measurements on this page are committed as source under `art-source/blender/` ([#814](https://github.com/derekwinters/lucas-doggiehood/issues/814)); its `README.md` has the full dimensions, triangle counts and concerns.

## How the models are made

Every base and piece is a **Blender Python script** written by Claude and reviewed by Derek ([#768](https://github.com/derekwinters/lucas-doggiehood/issues/768)). How the scripts, exports and renders work is on [Blender Asset Pipeline](../../engineering/blender-pipeline.md). All models are built and approved before any Unity work starts. Core work does not wait on the models.

> **How the spec is changing ([#777](https://github.com/derekwinters/lucas-doggiehood/issues/777)).** This page used to say no Core or Unity work starts until every model is approved on #784 → it now says only Unity work waits, and the Core issues can go ahead → because Core needs only the base ids, footprints and front lines, which the concepts Derek approved on 2026-11-21 already fix. The pipeline conventions (export format, naming, axis convention, import settings) are **Open** on [#774](https://github.com/derekwinters/lucas-doggiehood/issues/774), [#775](https://github.com/derekwinters/lucas-doggiehood/issues/775) and [#776](https://github.com/derekwinters/lucas-doggiehood/issues/776). Every model stays within the [art budget](art-style.md#art-budget).

Model conventions the concepts already follow:

- 1 Blender unit is 1 m at in-game size. No kit scale factor is applied.
- A base's **pivot** is the centre of its wall footprint, on the ground.
- The **front door faces the street** (−Y in Blender). The piece side is +X and the back is +Y.
- Slab top 0.35 m, finished floor 0.65 m, walls 0.22 m thick, on every base.

## Anatomy: a base plus pieces at attach points

A house is one **base** plus zero to three **upgrade pieces**. Each piece sits at an **attach point**: a named position on the house where that piece's origin goes.

| Attach point | Declared by | Where | Piece |
|---|---|---|---|
| Side | every base | on the ground at the piece-side wall (in the concepts, the addition's centre sits 3.75 m in front of the back wall) | Garage (level 2) |
| Back | every base | on the ground at the back wall's outer face, centred on the back door | Deck (level 3) |
| Patio | the garage piece | the back edge of the garage's slab, centred on it | Patio (level 4) |

The concept scripts name these `ATTACH_ADDITION`, `ATTACH_DECK` and `ATTACH_PATIO`; each base's coordinates are in `art-source/blender/README.md`. In Core they are **Side**, **Back** and **Patio**, the names in the table above ([#778](https://github.com/derekwinters/lucas-doggiehood/issues/778)).

**Room for later.** Toys, pools and real dog models will reuse the same Blender pipeline and conventions in their own milestones. This page does not specify any of them.

## The 10 bases

Ten bases replace the Kenney houses everywhere ([#769](https://github.com/derekwinters/lucas-doggiehood/issues/769), raised from 5 to 10). Every base has a **framing** and a **finished** version built from the same dimensions.

| # | Base | Style | Wall footprint (m) | Front line (`FRONT_Y`) |
|---|---|---|---|---|
| 1 | Side-gable cottage | Small side-gabled cottage, shuttered windows, outside chimney | 7.5 × 7.0 | Facade, −3.5 |
| 2 | Ranch | Long, low, hipped | 11.4 × 7.2 | Facade, −3.6 |
| 3 | Two-storey colonial | Tall symmetrical box, full-width porch | 8.4 × 7.0, plus a 1.8 m porch | **Porch front**, −5.3 |
| 4 | Craftsman bungalow | Front gable over an inset porch | 8.6 × 10.0 (includes a 2.2 m inset porch) | **Porch front**, −5.0 |
| 5 | Dutch colonial | Gambrel roof with a front shed dormer | 8.4 × 8.0 | Facade, −4.0 |
| 6 | Split-level | Tall front-gabled wing beside a low side-gabled wing | 11.0 × 7.8 | Tall wing's front wall, −3.9 |
| 7 | Modern farmhouse | Steep front gable over a wrap porch | 7.2 × 9.0, plus a 2.0 m wrap porch | **Porch front**, −6.5 |
| 8 | Storybook Tudor | Steep side gable, steeper front cross-gable | 9.6 × 7.6, plus a cross-gable 1.4 m forward | **Cross-gable front**, −5.2 |
| 9 | Spanish mission | Low hip, arched loggia, curved parapet | 10.4 × 7.4, plus a 4.8 × 2.0 m loggia | **Loggia / courtyard wall front**, −5.7 |
| 10 | Queen Anne | Two storeys, steep front gable, corner turret | 8.0 × 8.6, plus a turret and a 2.0 m porch | **Porch front**, −6.3 |

**The ranch changes ([#817](https://github.com/derekwinters/lucas-doggiehood/issues/817)).** The concept ranch has a built-in garage. The base ranch loses it, and its garage arrives as the level-2 piece like on every other base. The rebuilt ranch is in `art-source/blender/` as a reference asset ([#785](https://github.com/derekwinters/lucas-doggiehood/issues/785)). It keeps its 11.4 × 7.2 m footprint: the old garage bay is living space with two front windows, so its front line and attach points are unchanged.

### Framing and finished versions

- **Finished:** the complete house: siding, roof covering, trim, windows, doors, chimney and porch.
- **Framing:** the house mid-build: slab, floor framing, stud walls with plates and headers, gable studs, rafters and ridge board, and a few temporary braces. No siding, roof covering, trim or chimney.

The slab, porch decks, steps and footings are identical in both versions, so the two line up exactly. Only the roof overhangs and exterior trim differ.

## Build states

A house is in one of two build states:

- **Framing** while the house is **vacant**.
- **Finished** once a dog **moves in**.

Vacancy (`House.IsVacant`) stays the single source; the build state adds no new timers or saved state ([#777](https://github.com/derekwinters/lucas-doggiehood/issues/777)). Move-ins are permanent, so a house never goes back to framing.

**Pieces appear finished right away** ([#772](https://github.com/derekwinters/lucas-doggiehood/issues/772)). Only the base shows framing, and each piece needs only a finished model. The house profile offers no Upgrade for a vacant house ([House Profile](../ui/house-profile.md)), so in practice a framing house has no pieces yet.

**Invariant — a vacant house always renders its framing version, never the finished shell or a tint.** This replaces the greyscale vacancy tint ([#58](https://github.com/derekwinters/lucas-doggiehood/issues/58)).

**Invariant — a house's appearance is a pure function of its Core state.** Its base, colour scheme, installed pieces and occupancy decide what it looks like. The view draws what Core resolves and never decides on its own.

**Each base declares its footprint as its wall rectangle** (the "Wall footprint" column above), centred on its pivot, rather than measured mesh bounds, because framing and finished meshes have different bounds ([#777](https://github.com/derekwinters/lucas-doggiehood/issues/777)). Overhangs, steps, porches and pieces count only in the level-4 footprint used to fit the lot ([#778](https://github.com/derekwinters/lucas-doggiehood/issues/778)).

**Core's resolved appearance carries the house's colour scheme id** alongside its base, build state and pieces ([#777](https://github.com/derekwinters/lucas-doggiehood/issues/777)). Which scheme a house gets is decided by [#1110](https://github.com/derekwinters/lucas-doggiehood/issues/1110) (see [Which base and scheme a house gets](#which-base-and-scheme-a-house-gets)).

> **How the spec is changing ([#777](https://github.com/derekwinters/lucas-doggiehood/issues/777)).** The footprint definition used to be Open between the slab and the wall rectangle, and no Core issue owned the scheme → the declared footprint is now the wall rectangle and #777 carries the scheme id → because Derek agreed on 2026-11-24; the wall rectangle matches the table above and the pivot.

**Core stores each house's base id and colour scheme id on the house** (`House.BaseId`, `House.SchemeId`), and `HouseAppearance.Resolve(house)` reads them with the vacancy flag ([#777](https://github.com/derekwinters/lucas-doggiehood/issues/777)). Since [#1110](https://github.com/derekwinters/lucas-doggiehood/issues/1110) each house is created with its own base and scheme (below), and [#779](https://github.com/derekwinters/lucas-doggiehood/issues/779) saves them. The catalog (`HouseBases`) names each base's models `base-NN-framing` and `base-NN-level1` and declares its wall rectangle, front line and the Side and Back attach points.

**Invariant — framing and finished versions share one footprint and pivot.** Swapping one for the other never moves the house or changes where its pieces attach.

## Upgrade pieces: the fixed path

Every house follows one fixed path; the player never picks a piece ([#770](https://github.com/derekwinters/lucas-doggiehood/issues/770), [#771](https://github.com/derekwinters/lucas-doggiehood/issues/771), changed by [#817](https://github.com/derekwinters/lucas-doggiehood/issues/817)):

| Level | Piece added | Upgrade cost |
|---|---|---|
| 1 | none (the base) | built for the [house build price](../expansion.md#pricing) |
| 2 | **Garage** | 100 |
| 3 | **Deck** | 200 |
| 4 | **Patio** | 400 |

Costs are unchanged from [House leveling](../expansion.md#house-leveling). Levels add no decoration slots: a house holds one comfort item at any level ([#968](https://github.com/derekwinters/lucas-doggiehood/issues/968)).

> **How the spec is changing (#968).** This table used to carry a decoration-slots column (1/2/3/4) → the column is gone → because a house holds one comfort item at every level. A house at level N has the first N−1 pieces of the path. The existing Upgrade button on the [house profile](../ui/house-profile.md) installs the next piece, so no new screen is needed.

### Garage (level 2)

Decided on [#817](https://github.com/derekwinters/lucas-doggiehood/issues/817):

- **Attached** to the house, on the piece side (where the concept addition went).
- **One car.** The garage ships on its own; cars are a separate, later feature that will build on it.
- **The door faces the street**, with a **driveway** from the curb across the front yard and sidewalk.
- The patio sits **behind** the garage.
- The driveway is **ground decoration only**, in front of the garage. It adds no walk-network edge; dogs still reach the front door by the front walkway ([#128](https://github.com/derekwinters/lucas-doggiehood/issues/128)). See [World Art](world-art.md#sidewalks-front-walkways-and-driveways).

**Built:** the garage model is in `art-source/blender/` as a reference asset (`piece_garage.py`, exported as `piece-garage.glb` and as level 2–4 of every base; [#780](https://github.com/derekwinters/lucas-doggiehood/issues/780), [#817](https://github.com/derekwinters/lucas-doggiehood/issues/817)). It is 3.5 m out × 6.0 m along the wall, with a 2.6 × 2.3 m sectional door, a short sloped apron and a back door onto the patio. Its roof keeps each base's tie-in, with its pitch lowered so its ridge matches the concept addition's. It attaches at the existing side attach point, so it sits 0.25–4.25 m behind the front line rather than flush with it.

**Driveway ([#803](https://github.com/derekwinters/lucas-doggiehood/issues/803), [#810](https://github.com/derekwinters/lucas-doggiehood/issues/810)):** straight, 3.0 m wide (two 1.5 m concrete slabs), centred on the garage, from the garage apron to the sidewalk's outer edge, with an apron of the same width across the verge to the road edge. The sidewalk runs straight across it, and its two edges and centre joint fall on sidewalk joints. It appears when the garage is installed, and the sidewalk's joints move to meet it. See [World Art](world-art.md#sidewalks-front-walkways-and-driveways). The reference assets' separate `driveway-base-NN.glb` proposal stays in `art-source/` as reference.

> **How the spec is changing ([#810](https://github.com/derekwinters/lucas-doggiehood/issues/810)).** The driveway geometry used to be **Open**, with a reference proposal that skipped the sidewalk → it is now a straight 3.0 m concrete driveway the sidewalk runs across, its edges and centre on sidewalk joints → because Derek approved paving option P1 with aligned joints on #803 (2026-11-23).

### Deck (level 3)

A raised wooden deck at the back door: 6.0 × 4.0 m on every base, surface 0.60 m (just under the back door), railing in the trim colour. Its stairs leave the deck's piece-side edge and **land on the patio**. Each base solves the stair position so they do.

### Patio (level 4)

Pavers 8 cm tall, directly behind the garage at the garage's patio attach point. It takes the garage's width and keeps its 5.5 m depth: **3.5 × 5.5 m** ([#817](https://github.com/derekwinters/lucas-doggiehood/issues/817)).

**The patio holds the house's comfort item ([#967](https://github.com/derekwinters/lucas-doggiehood/issues/967)).** A delivered bed, cushion or blanket stands in the patio corner next to the house, on the paver top (`HousePieces.PatioHeight`), turned with the house; see [Decorations → Placement](../decorations.md#placement). Only a house at level 4 is offered one, and an older save with a comfort item at a lower level loads that house at level 4 for free, as a fenced house gets its garage ([#907](https://github.com/derekwinters/lucas-doggiehood/issues/907)).

**The stair landing.** The deck's stairs come down onto the patio's house-side edge, `HousePieces.DeckStairWidth` (1.6 m) wide, centred where `dh_scene.fit_pieces` solves them: midway between the deck's and patio's shared depth range, each end inset by half the stair width plus `HousePieces.DeckStairEndClearance` (0.15 m). Core's `HousePieces.StairLanding` is that band taken across the whole patio, and a Core test pins its centre to each base's `stair_y` in `bases_stats.json`.

**Invariant — a house with a comfort item is always at least level 4.**

**Invariant — a comfort item never overlaps the house, its pieces, or the deck-stair landing.**

> **How the spec is changing (#967).** The patio used to be only pavers the deck's stairs land on → it now also holds the house's comfort item, clear of the stair landing, and a house with a comfort item is always at level 4 → because Derek decided comfort items belong on the patio.

> **How the spec is changing ([#817](https://github.com/derekwinters/lucas-doggiehood/issues/817)).** This page used to list the garage model, the ranch rebuild and the patio's size with the garage as Open, and its clearances used the concept addition → it now says the garage and the garage-less ranch are built as reference assets, the patio is as wide as the garage (3.5 × 5.5 m), and the clearances below are measured with the garage → because Derek approved the garage concept as shown.

**Pieces are fitted per base.** The garage's roof pitch and wall height and the deck's stair position are solved for each base, so each piece is exported once per base (`piece-garage-base-NN.glb` and the same for the deck and patio) rather than as one shared model ([#780](https://github.com/derekwinters/lucas-doggiehood/issues/780)).

**Invariant — a piece attaches only at an attach point its house declares.** The garage and deck use points their base declares; the patio uses the point the garage declares. A base that does not declare a point cannot take that piece.

**Invariant — an upgrade piece never extends outside its lot's envelope, and never covers the front walkway, the sidewalk or a neighbour's lot.** The garage's driveway is the one planned crossing of the sidewalk, and its geometry is Open above. **The driveway is not part of the garage piece's footprint**, so this invariant applies to the garage in full; the driveway is a ground surface owned by [#803](https://github.com/derekwinters/lucas-doggiehood/issues/803) and [#810](https://github.com/derekwinters/lucas-doggiehood/issues/810) ([#778](https://github.com/derekwinters/lucas-doggiehood/issues/778)).

> **How the spec is changing ([#800](https://github.com/derekwinters/lucas-doggiehood/issues/800)).** This page used to leave open how the garage's driveway joins the walk network → it now says the driveway is ground decoration only and adds no walk-network edge → because Derek confirmed that dogs keep reaching the door by the front walkway.

## Colour schemes

Every house is painted in one of **12 realistic colour schemes** ([#814](https://github.com/derekwinters/lucas-doggiehood/issues/814)), defined once as data in `art-source/blender/colour-schemes.json`. A base and its pieces paint only through the scheme's slots, so pieces always match their house. **In the game, exports carry one material per scheme slot and Unity repaints them from the house's scheme**; roofs use a neutral texture tinted by the scheme's roof colour ([#906](https://github.com/derekwinters/lucas-doggiehood/issues/906)).

> **How the spec is changing ([#906](https://github.com/derekwinters/lucas-doggiehood/issues/906)).** How schemes are applied in Unity used to be Open (by material slot or by one export per scheme) → it is now by named material slot, repainted by Unity from `colour-schemes.json` → because Derek agreed on 2026-11-26; one export per scheme would multiply every model by 12.

| Slot | Paints |
|---|---|
| `siding` | Main wall colour |
| `roof`, `roof_style` | Roof colour, and `shingle`, `tile` or `metal` |
| `trim` | Window and door frames, fascia, corner boards, deck railing |
| `shutter` | Window shutters |
| `door` | Front and back doors |
| `chimney` | Chimney masonry |
| `flowerbox`, `flower_a`, `flower_b` | Window boxes and their two flower colours |
| `deck` | Deck boards and stairs |
| `patio_a`, `patio_b` | The two paver tones |

The 12 schemes are Colonial White, Cream & Forest, Adobe Tile, Greige Modern, Dove Gray, Charcoal Craftsman, Coastal Blue, Navy Saltbox, Sage Cottage, Red Farmhouse, Buttercream and Cedar Lodge. Their hex values are in the JSON file. Scheme ids 1–12 are their order in that file, and an unknown id paints as scheme 1, the default a save falls back to.

**How a house is repainted ([#906](https://github.com/derekwinters/lucas-doggiehood/issues/906)).** Every material in a house or piece export is named `DH_<name>`, where `<name>` is one of three kinds:

- **A colour slot** from the table above (`DH_siding`, `DH_roof`, `DH_patio_a`, …). Unity sets it to the slot's colour in the house's scheme.
- **A derived shade**, which is a slot colour times a factor: `roof_cap` and `door_panel` (× 0.8), `deck_dark` (× 0.78) and `roof_seam` (× 1.22). The factors are listed in `colour-schemes.json`, so Unity reads them from the same data. Unity repaints these too.
- **A scheme-independent material**: `glass`, `concrete`, `metal`, `leaf`, `stone`, `stone_c` and the framing materials. Unity leaves these as exported.

A shingle or tile roof embeds the neutral greyscale mask for its style, and the roof colour multiplies it, so one export serves every roof colour. Unity reads the schemes from a copy of `colour-schemes.json` in the house `Resources/` folder, which the one-command export writes and a test keeps identical to the source.

**Simpler levels repaint the same way ([#972](https://github.com/derekwinters/lucas-doggiehood/issues/972)).** A house's LOD1 and LOD2 ([art style](art-style.md#level-of-detail-on-zoom-out)) keep these same slot materials. The facade detail they drop (windows, doors, shutters, trim) is baked into one **colour-neutral greyscale detail texture** per base, version and level, and every material of that level multiplies its scheme colour by it, the way the roof mask is tinted. So every level repaints with the house's scheme like LOD0, and the detail shows as darker siding rather than in its own colour. Driveways have no simpler levels.

**Invariant — a house and its pieces are always painted from the one scheme Core resolved for that house.** The view never chooses a colour on its own: Core maps each material name to its colour, and the view only applies it.

## Which base and scheme a house gets

Decided on [#789](https://github.com/derekwinters/lucas-doggiehood/issues/789):

- **The four starter houses** stay on **bases 1–4**.
- **Zone-built houses** roll from **all 10 bases** plus a **random colour scheme**. The pick is made once and kept through upgrades.
- **Existing saves:** each of the 5 original house ladders maps to one base (ladder 1 → base 1 … ladder 5 → base 5), and a level-N house gets the first N−1 pieces. A zone house from an existing save gets a colour scheme picked from its house id, so it is the same on every load ([#779](https://github.com/derekwinters/lucas-doggiehood/issues/779)); a starter house keeps its approved scheme ([#1110](https://github.com/derekwinters/lucas-doggiehood/issues/1110)).

**What a save stores ([#779](https://github.com/derekwinters/lucas-doggiehood/issues/779)).** Each house saves its **base id** and **colour scheme id**, added as new save lines that fall back to a default when missing, like the save's other additive fields. The line is `housedesign=houseId|baseId|schemeId`, one per house, and an unknown base or scheme id loads as the migrated default rather than failing. Installed pieces are **not** saved: the path is fixed, so they are derived from the house level, which the save already stores. [#628](https://github.com/derekwinters/lucas-doggiehood/issues/628) folds these lines into the frozen v1.0 schema later.

**Migration.** A house with no `housedesign` line comes from a level-only save: a zone house's ladder becomes its base and its scheme is `(house id − 1) mod 12 + 1` (a starter keeps its fixed base and scheme, [#1110](https://github.com/derekwinters/lucas-doggiehood/issues/1110)), and a fenced level-1 house loads at level 2 at no cost, so it has the garage the fence needs ([#779](https://github.com/derekwinters/lucas-doggiehood/issues/779)).

**Invariant — a house's installed pieces are always derived from its level, never stored separately.** One source of truth means a save can never hold a level and a piece list that disagree.

> **How the spec is changing ([#779](https://github.com/derekwinters/lucas-doggiehood/issues/779)).** The Build checklist used to say bases, schemes and installed pieces all save and load, and #779 waited on the v1.0 save-format work in #628 → only the base and scheme are saved, pieces come from the level, and #779 adds its lines the existing additive way → because Derek agreed on 2026-11-24; it avoids two records that could disagree and keeps the house switch-over in v0.17.

- **Starter schemes:** each starter house uses the scheme its base was approved in: base 1 Sage Cottage, base 2 Dove Gray, base 3 Colonial White, base 4 Charcoal Craftsman ([#789](https://github.com/derekwinters/lucas-doggiehood/issues/789)).
- **When a zone house is picked:** its base and scheme are rolled **when its tile unlocks**, as today's rule does ([#434](https://github.com/derekwinters/lucas-doggiehood/issues/434)), so the empty lot already knows its house's level-4 footprint for placement and fences. The pick is kept through building and upgrades.
- **How it is built ([#1110](https://github.com/derekwinters/lucas-doggiehood/issues/1110)).** Core's `HouseDesignAssignment.For(houseId)` gives a starter its fixed base and scheme and a zone house its roll. The roll is a seeded pick from the house id, like the Kenney variant roll, so it is the same whenever it is made. `GameState` makes it when a tile unlocks (`AssignedLotDesigns`, for the lots not yet built) and copies it onto the house when it is built (`House.BaseId`, `House.SchemeId`), which is where placement reads it. The roll is not saved for an unbuilt lot: reloading the tile makes the same pick. A built house saves its pick on its `housedesign` line, so a house migrated by #779 (base = its old ladder) keeps that base and is never re-rolled.
- **A starter's design is fixed** ([#1110](https://github.com/derekwinters/lucas-doggiehood/issues/1110)). A starter ignores the base and scheme on its `housedesign` line, so an older save that gave it a migrated scheme (`(house id − 1) mod 12 + 1`) loads it in its approved scheme. Its level and fence upgrade still migrate as usual.

**Invariant — a house's base and scheme never change after its tile unlocks, and a starter's never change at all.** Building, upgrading and save/load keep the pick, so the footprint placement relies on never moves. Core tests (`HouseDesignAssignmentTests`) check a zone house through building, every upgrade and a save/load, and a starter against an older save's migrated scheme.

> **How the spec is changing ([#1110](https://github.com/derekwinters/lucas-doggiehood/issues/1110)).** The migration rule used to apply to every house, and it said #789 "may still set the starter houses' schemes on purpose" → a starter now always keeps base N and its approved scheme, whatever an older save says, while zone houses keep their saved or migrated design → because Derek split #789 on 2026-12-03 and settled that starters keep their fixed design.

> **How the spec is changing ([#789](https://github.com/derekwinters/lucas-doggiehood/issues/789)).** The starter schemes and the roll timing used to be Open, with #789 saying "chosen once at build" → starters use their approved render schemes, and zone houses roll at tile unlock → because Derek agreed on 2026-11-26; placement needs the footprint before the house is built.

**Mirroring ([#778](https://github.com/derekwinters/lucas-doggiehood/issues/778), [#980](https://github.com/derekwinters/lucas-doggiehood/issues/980), [#981](https://github.com/derekwinters/lucas-doggiehood/issues/981)).** Every base is modelled with its pieces on its +X side. A house can also be **mirrored** left to right, which puts the garage, deck and patio on its other side, for more variety from the same 10 models. The patio is always behind the garage either way.

- **Starter houses** are never mirrored.
- **Zone houses** roll their mirror 50/50 **when their tile unlocks**, at the same moment as their base and scheme, and save it with them. Corner lots and cul-de-sac lots roll the same way. Like the base and scheme, the roll is a pure function of the house id (`HouseDesignAssignment`), so an unbuilt lot gets the same roll back when a save is loaded. A built house saves its mirror on its own additive line (`housemirror=houseId|1` or `|0`). A save without the mirror line loads every house as not mirrored.
- Which side fence the piece side faces follows from that: the house's facing plus its mirror. Every base at level 4 fits its lot with its pieces on either side, mirrored or not.
- **The garage side is the house's mirror, never the side street** ([#980](https://github.com/derekwinters/lucas-doggiehood/issues/980)). The [lot layout](world.md#lot-layout) takes the house's rolled, saved mirror: unmirrored, the pieces are on the side its base was modelled with; mirrored, on the other side. So on a corner lot the garage may face the side street, and the driveway, walkway, fence connectors and yard slots follow the mirror. A starter house is never mirrored ([#1034](https://github.com/derekwinters/lucas-doggiehood/issues/1034)), so starter lots 1 and 4 have their garage and driveway on the side-street side, and the open part of the back yard (the pool side) faces the neighbour.

**Invariant — a house's mirror never changes after its tile unlocks.** Building and upgrading never flip a house, so nothing moves. A Core test (`HouseMirrorTests.AZoneHousesMirror_IsRolledAtTileUnlock_AndKeptThroughBuildingEveryUpgradeAndSaveLoad`) checks it through building, every upgrade and a save and load.

**Invariant — a lot's layout takes its house's mirror, never its side street.** A Core test (`HouseMirrorTests.ALotLayout_TakesTheHousesSavedMirror_NeverItsSideStreet`) puts both mirrors on every corner lot and checks that the garage follows the mirror, including onto the side-street side ([#980](https://github.com/derekwinters/lucas-doggiehood/issues/980)).

**Invariant — a starter house is never mirrored.** Its lot layout keeps the garage, deck and patio on the side its base was modelled with, whichever side its side street is on ([#1034](https://github.com/derekwinters/lucas-doggiehood/issues/1034)). Core tests check it at the roll and the save (`HouseMirrorTests.TheFourStarterHouses_AreNeverMirrored`) and in the layout, which never mirrors a starter lot even when handed a mirror (`LotLayoutTests.AStarterLayout_IsNeverMirrored_EvenWhenHandedAMirror`).

> **How the spec is changing ([#980](https://github.com/derekwinters/lucas-doggiehood/issues/980)).** This section used to say the garage goes on the neighbour side, away from the side street, with a seeded pick on a lot with no side street → the garage side is now the house's own 50/50 mirror, rolled at tile unlock and saved, so on a corner lot the garage may face the side street → because Derek decided on 2026-12-01 that the spec's 50/50 roll wins over the "garage away from the side street" rule, for more variety.

> **How the spec is changing ([#1034](https://github.com/derekwinters/lucas-doggiehood/issues/1034)).** This section used to say both that starter houses are never mirrored and that the garage always goes on the neighbour side, away from the side street, which contradict each other on starter lots 1 and 4 → on a starter lot the never-mirror rule now wins, so lots 1 and 4 have their garage on the side-street side → because Derek confirmed on 2026-12-01 that starter houses keep their approved renders.

> **How the spec is changing ([#778](https://github.com/derekwinters/lucas-doggiehood/issues/778)).** Which side fence the piece side faces used to be Open, and nothing said whether a house could be flipped → bases stay as modelled, but a zone house can be mirrored by a roll at tile unlock that never changes afterwards, while starter houses are never mirrored → because Derek decided on 2026-11-28 after seeing every base rendered both ways; mirroring gives more variety at little cost, and a fixed roll keeps each house's side constant.

## Placement on the lot

**The lot positions the level-4 house** ([#773](https://github.com/derekwinters/lucas-doggiehood/issues/773)). The house is placed by its **level-4 footprint**: the base plus every piece on the path, including roof overhangs, chimneys and steps.

- **Across the lot:** that footprint sits **1 m** (`HouseLotPlacement.GarageSideFenceClearance`) from the side run of the backyard fence on its **garage side**, so the opposite side of the back yard is as wide as it can be ([#978](https://github.com/derekwinters/lucas-doggiehood/issues/978)).
- **Front to back:** the base's **front line** sits at the front setback.
- **Nothing moves when a piece is added.** This replaces the old fixed lot anchor (`NeighborhoodLayout.LotDistanceFromCenter` = 14 m) and the per-level re-alignment of [#454](https://github.com/derekwinters/lucas-doggiehood/issues/454).

**The real lot, not the worst case ([#1111](https://github.com/derekwinters/lucas-doggiehood/issues/1111)).** In the world, each lot's envelope comes from the lot itself, and its garage side from its house's mirror ([#980](https://github.com/derekwinters/lucas-doggiehood/issues/980)): its side and rear fences are the road-aware fence rectangle of [Backyard fences](world.md#backyard-fences), traced from the lot's own roads (`LotBounds.RoadsFor`), and its front is the sidewalk's outer edge. A side edge that borders a road is the lot's side street. So a zone lot between two neighbours is 26 m wide, not the 20.25 m worst case in [Lot envelopes](#lot-envelopes), and its house still stands 1 m from its garage-side fence. Core's `LotFrame` derives this, and `HouseSite` turns the [lot layout](world.md#lot-layout) into world positions.

**The drawn house ([#1111](https://github.com/derekwinters/lucas-doggiehood/issues/1111)).** Each house draws its base's finished model (`base-NN-level1`) at its placement, at 1 : 1 scale, turned to face its street with the Blender axis convention (`BlenderModelAxes`, no extra yaw), painted in its scheme. When the lot layout puts the pieces on the lot's other side, the base is drawn mirrored left to right, so the door the walkway meets is the door on screen. While the house is vacant it draws its base's framing model (`base-NN-framing`) in the same place, as exported, with no tint ([#609](https://github.com/derekwinters/lucas-doggiehood/issues/609)). The model name comes from Core's resolved appearance (`HouseModelResolver`, through `HouseAppearance`), so the world and the [house profile](../ui/house-profile.md) thumbnail always draw the same model. The thumbnail is mirrored exactly when the world's house is: Core's `HouseModelResolver.ResolveMirrored` gives the house's saved mirror, never for a starter, which always matches its site's ([#981](https://github.com/derekwinters/lucas-doggiehood/issues/981)). A mirrored house, in the world and in the thumbnail, is its base and pieces drawn under a frame with X scale −1, so Unity reverses the triangle winding with the scale and every face lights and casts shadows the right way out, with no extra meshes. When a household moves in, that same house view swaps its framing for the finished model in place: nothing is rebuilt and nothing around the house moves. The fence connectors and everything fitted around the house keep using the finished outline, because framing and finished share one footprint and pivot. If a house's model cannot load, a plain graybox stands in; a vacant house's graybox keeps the flat vacancy grey so it still reads as empty.

> **How the spec is changing ([#609](https://github.com/derekwinters/lucas-doggiehood/issues/609)).** This paragraph used to say a vacant house drew its finished model under the grey vacancy tint until #609 → a vacant house now draws its own framing model, untinted, and a move-in swaps it to the finished model in place → because #609 lands the framing that the [Build states](#build-states) invariant asks for. The grey survives only on the graybox fallback, for when a model cannot load.

**Invariant — a house sits 1 m from its garage-side fence.** Its level-4 footprint's garage-side edge is `HouseLotPlacement.GarageSideFenceClearance` from that side fence on the real lot, whatever the lot's width.

**Invariant — nothing placed around a house overlaps its level-4 outline.** The front walkway, yard trees, the pool slot, the toy slots, the back-door spot and quest hiding spots all stay clear of the base, garage, deck and patio outlines, whether or not those pieces are built yet.

**The drawn pieces ([#783](https://github.com/derekwinters/lucas-doggiehood/issues/783)).** Beside its base, a house draws each installed piece's per-base fitted model (`piece-garage-base-NN`, `piece-deck-base-NN`, `piece-patio-base-NN`) with the model's origin on the piece's attach point, in the base model's own frame, so the pieces turn and mirror with the base. Core names each model and its position (`HouseModelResolver.ResolvePieceModels`, from `HouseAppearance`'s installed pieces), and the world and the house profile thumbnail both draw that list. Pieces are painted in the house's scheme like the base. Installing a piece rebuilds only that house's view (and its fence), never the whole world; nothing moves, because placement already allowed for the level-4 house.

> **How the spec is changing ([#783](https://github.com/derekwinters/lucas-doggiehood/issues/783)).** This section used to carry a temporary invariant that a fence connector ends at the drawn base's outline while the pieces were not drawn → the pieces are now drawn, and the connectors follow the garage and side-wall rule below → because the temporary rule only stood until the garage was on screen.

> **How the spec is changing ([#1111](https://github.com/derekwinters/lucas-doggiehood/issues/1111)).** This page used to say the game drew the Kenney houses at the old 14 m lot anchor until #789, and measured placement against a worst-case lot width → every house now draws its Blender base at its Blender placement, on its real lot's width and garage side, with everything around it fitted to its level-4 outline, and the fence connectors end at the drawn base until #783 → because Derek decided on 2026-12-03 to swap the house models together with the placement, so what is drawn matches what is fitted around it.

**A fence needs a garage ([#907](https://github.com/derekwinters/lucas-doggiehood/issues/907)).** The backyard fence quest is only offered to a house with a garage, and an older save with a fenced level-1 house loads that house at level 2 for free ([#779](https://github.com/derekwinters/lucas-doggiehood/issues/779)). So the piece-side fence connector always ends at the garage's outer wall and the garage forms part of the backyard enclosure; the other connector ends at the side wall ([#783](https://github.com/derekwinters/lucas-doggiehood/issues/783)). Both stay on the depth line through the middle of the base's finished outline, which meets the garage's end wall on every base, except where a side porch or outside chimney is in the way: there the connector moves back to the side wall just behind the porch ([#979](https://github.com/derekwinters/lucas-doggiehood/issues/979)). Only the modern farmhouse (base 7) has a side porch: its wrap porch runs 2.0 m out down the non-piece side and stops `wrap_back_gap` (3.5 m) in front of the back wall, so its connector meets the side wall at house-local y = +1.0, about 2 m further back than the depth line, and the whole porch sits outside the backyard. The base catalog declares the side porch (`HousePieces.SidePorch`), and a Core test checks it against the Blender source. An **outside chimney** in the way is treated the same ([#829](https://github.com/derekwinters/lucas-doggiehood/issues/829)): on the Colonial (base 3) and the Dutch colonial (base 5) the chimney stands on the non-piece side wall at its middle, its footing 1.0 m out and 1.6 m long (house-local y −0.8 to +0.8), so the connector meets the side wall at the footing's rear end, y = +0.8, and the chimney sits outside the backyard. The catalog declares that footing (`HousePieces.SideChimney`; `HousePieces.SideObstruction` is the porch or chimney the connector moves behind), and a Core test checks it against the base scripts. The cottage (base 1) and bases 4 and 8 also have an outside chimney on that wall, but it stands behind the connector, so their connectors keep the depth line and the chimney stays inside the backyard. Before the garage is installed the piece-side connector ends at the side wall; a level-1 house never shows its fence. On a mirrored house the connectors follow the mirror: the piece-side connector is on the other side and still ends at the garage's outer wall, and the other ends at the side wall, behind the porch or chimney on whichever side it now is ([#981](https://github.com/derekwinters/lucas-doggiehood/issues/981)). The details are in [World → Backyard fences](world.md#backyard-fences).

**Invariant — a fenced house always has a garage.**

**Invariant — a fence connector ends exactly at the house's current outline, never inside it and never short of it.** Core tests (`FenceConnectorOutlineTests`) check every base, mirrored or not, against `bases_stats.json`.

**Invariant — a fence connector never ends against a porch or an outside chimney. Where one stands in the connector's way, the connector meets the side wall just behind it.** Ending at its back corner, where it meets the wall, is fine. Core tests (`FenceConnectorOutlineTests`) check every base, mirrored or not, at every level: no connector ends partway along a porch, the connector ends at the rear end of the porch or chimney the base declares, and no fence run passes through the house's walls, its installed pieces, a side porch or any outside chimney the Blender source builds.

> **How the spec is changing ([#829](https://github.com/derekwinters/lucas-doggiehood/issues/829)).** It used to say only a side porch moves the non-garage connector back, and the invariant covered porches alone → it now says a side porch or an outside chimney in the connector's way moves it back to the side wall just behind it, so on the Colonial and the Dutch colonial the chimney sits outside the back yard → because on those two bases the connector ran into the outside brick chimney, and Derek decided on 2026-11-29 that the fence should meet the wall just behind it, the same way it does behind the farmhouse porch.

> **How the spec is changing ([#979](https://github.com/derekwinters/lucas-doggiehood/issues/979)).** It used to say the non-piece-side connector ends at the side wall, or at the porch edge on the farmhouse's wrap porch, on the same depth line as every other house → it now says the connector ends at the side wall, and where a side porch is in the way, at the side wall just behind the porch (on the farmhouse, about 2 m further back than other houses' connectors) → because on the farmhouse that depth line met the porch partway along its side, and Derek decided on 2026-11-28 that a fence meeting the middle of the porch looks wrong.

> **How the spec is changing ([#783](https://github.com/derekwinters/lucas-doggiehood/issues/783), [#907](https://github.com/derekwinters/lucas-doggiehood/issues/907)).** Where the side-fence connector meets a garage or the farmhouse's wrap porch used to be Open, and a fence could be bought for any house → a fence now needs a garage, so the piece-side connector ends at the garage's outer wall, and the other at the side wall or porch edge → because Derek decided on 2026-11-26 that the fence shouldn't exist as a quest request until a garage exists.

**Invariant — a fully upgraded house always fits its lot.** Placement uses the level-4 footprint, so the house fits before any piece is bought and no piece can push it out later.

### Front line and setback

Each base declares its **front line** (`FRONT_Y` in the table above): the facade on most bases, and the porch, cross-gable or loggia front where one stands forward. The front line, not the main wall, sits at the setback, so a porch never pokes into the front yard.

**The front setback grows by 1.0 m, from 2.75 m to 3.75 m from the sidewalk's outer edge** (9.5 m from the street centreline), to make room for front landscaping. Derek asked to push houses back "slightly" ([#773](https://github.com/derekwinters/lucas-doggiehood/issues/773)); 1.0 m is this spec's proposal for that.

**Invariant — the front setback is set once, in this spec: Core and every Blender concept scene place a base's front line exactly 3.75 m from the sidewalk's outer edge, and neither may carry its own value** ([#852](https://github.com/derekwinters/lucas-doggiehood/issues/852)). A Core test reads `FRONT_SETBACK` from `dh_scene.py` and checks it against `HouseLotPlacement.FrontSetback`, and checks every base at level 4, mirrored and not, on every lot kind: the front line at the setback, and the front-most point at the "Front → sidewalk" distance below. A plain-Python test in `art-source/blender/tests/` checks `dh_scene.py`'s `FRONT_SETBACK` (3.75) and `FRONT_D` (9.5) against this page. Since [#1111](https://github.com/derekwinters/lucas-doggiehood/issues/1111) no house is placed by the old 2.75 m Kenney facade setback (`HousePlacement.FrontSetback`).

### Clearances on the tightest starter lot

The "Each side fence" column below is the **centred** measurement from Blender. With the house moved to 1 m from its garage-side fence ([#978](https://github.com/derekwinters/lucas-doggiehood/issues/978)), the garage side is 1.00 m and the open side is the two sides' total minus 1 m: for a Craftsman at a starter corner lot, 5.76 m instead of 3.38 m. The front and rear columns do not change.

All 4 starting lots are corner lots with the same envelope. These are the clearances for each base at level 4 with the new 3.75 m setback, measured with `level4_placement()` in `art-source/blender/dh_scene.py`. They come out the same with the pieces on the road side or the neighbour side.

| Base | Level-4 width × depth (m) | Each side fence | Front → sidewalk | Rear → fence |
|---|---|---|---|---|
| 1 Cottage | 12.39 × 13.50 | 3.93 | 2.15 | 6.60 |
| 2 Ranch | 15.92 × 13.50 | **2.17** | 2.35 | 6.40 |
| 3 Colonial | 13.29 × 14.34 | 3.48 | 3.11 | 4.80 |
| 4 Craftsman | 13.49 × 15.54 | 3.38 | 3.11 | 3.60 |
| 5 Dutch colonial | 13.29 × 14.30 | 3.48 | 2.35 | 5.60 |
| 6 Split-level | 15.39 × 13.09 | 2.43 | 3.36 | 5.80 |
| 7 Farmhouse | 13.43 × 16.54 | 3.41 | 3.11 | **2.60** |
| 8 Tudor | 14.49 × 15.20 | 2.88 | 2.45 | 4.60 |
| 9 Mission | 14.86 × 14.70 | 2.69 | 3.35 | 4.20 |
| 10 Queen Anne | 13.40 × 16.14 | 3.43 | 3.11 | 3.00 |

"Front → sidewalk" is measured from the front-most thing (steps, stoop or porch front); a base's front line itself is 3.75 m from the sidewalk. These numbers use the **garage** as the level-2 piece ([#817](https://github.com/derekwinters/lucas-doggiehood/issues/817)). Every base still fits. The tightest side clearance is the ranch at 2.17 m, and the tightest rear clearance is the farmhouse at 2.60 m. Compared with the concept addition, every base gains 0.25 m per side (the garage is 0.5 m narrower) and loses 0.75 m at the rear (the garage is 1.5 m deeper, so the patio behind it starts further back). Zone and cul-de-sac lots are derived in [Lot envelopes](#lot-envelopes) below, and [#778](https://github.com/derekwinters/lucas-doggiehood/issues/778) adds a Core test that every base at level 4 fits every lot kind; if one does not, the build stops and flags it to Derek rather than shrinking or moving anything.

**Core computes each house's placement** from its level-4 footprint, 1 m from its garage-side fence with its front line at the setback ([#778](https://github.com/derekwinters/lucas-doggiehood/issues/778)); the Unity issues draw the house at that position.

> **How the spec is changing ([#778](https://github.com/derekwinters/lucas-doggiehood/issues/778)).** The attach-point names in Core and the zone and cul-de-sac lot check used to be Open, and the driveway's relation to the no-sidewalk rule was unstated → Core names the points Side, Back and Patio, a Core test checks every lot kind, the driveway sits outside the garage's footprint, and Core owns the placement calculation → because Derek agreed on 2026-11-24.

### Lot envelopes

The **lot envelope** is the rectangle a house and its pieces must stay inside: between the two side runs of the backyard fence, from the sidewalk's outer edge to the rear fence. It is derived from the same numbers the fence and the walk network already use, so Core never invents a lot size ([#778](https://github.com/derekwinters/lucas-doggiehood/issues/778), Derek 2026-11-29: "figure them out").

| Number | Value | Where it comes from |
|---|---|---|
| Quadrant side | 30 m | `WorldDimensions.TileSize` / 2; every lot is one tile quadrant (`LotBounds.QuadrantBounds`) |
| Sidewalk's outer edge, from the faced road's centreline | 5.75 m | `LotBounds.StreetCorridorInset` (road half-width 3 + verge 0.75 + sidewalk 2); `SIDEWALK_D` in `dh_scene.py` |
| Fence offset from a quadrant edge | 2 m | `LotFence.BoundaryOffset` |
| Rear fence, from the faced road's centreline | 28 m | quadrant side − fence offset (`FENCE_D_REAR`) |
| Side fence next to a side road | 7.75 m from that road's centreline | corridor 5.75 + fence offset (`FENCE_S_ROAD`) |
| Side fence next to a neighbour or open space | 2 m inside the quadrant edge | fence offset |
| Front line | 9.5 m from the faced road's centreline | sidewalk's outer edge + the 3.75 m setback (`FRONT_D`) |

Three lot kinds, by what borders the lot's two side edges:

| Lot kind | Which lots | Side edges | Envelope width | Depth, sidewalk edge to rear fence |
|---|---|---|---|---|
| **Starter** | The 4 lots on the origin four-way | A side road on one edge, a neighbour on the other | **20.25 m** (28 − 7.75) | 22.25 m (5.75 → 28) |
| **Zone** | Lots on unlocked tiles that are not dead ends | Worst case a corner lot at a four-way or tee, which is geometrically the starter lot | **20.25 m**; a lot between two neighbours (straight, bend) is wider at 26 m, so the corner case governs | 22.25 m |
| **Cul-de-sac** | The two kept quadrants of a dead-end tile | A neighbour or open space on both edges: the cul-de-sac's bulb and its sidewalk arc lie entirely on the tile's open-space side of the quadrant edge (the arc bulges 1.36 m past the stub's end, away from the lots), so no road borders the lot's sides | **26 m** (30 − 2 × 2) | 22.25 m |

The envelope is symmetric, and mirroring changes only which side the pieces are on. The house is not centred in it: it stands 1 m from its garage-side fence ([#978](https://github.com/derekwinters/lucas-doggiehood/issues/978)). The values are the named constants in `LotEnvelopes` (Core). Starter and zone are the same size, because a zone corner lot has the same quadrant, road corridor and fence offsets as a starter lot; they are separate kinds so a later change to either lot is a one-line edit.

**Invariant — a lot envelope is derived from the fence and street numbers, never typed in.** Its width and depth are computed from `WorldDimensions`, `LotBounds.StreetCorridorInset` and `LotFence.BoundaryOffset`, and a test pins the starter envelope against the real fence geometry of a starting lot.

**The front walkway** is the door-to-sidewalk strip: 2 m wide (`WorldDimensions.SidewalkWidth`), centred on the base's front door, from the sidewalk's outer edge to the house's front-most step (or stoop, or porch front), so its length is the "Front → sidewalk" column in [Clearances on the tightest starter lot](#clearances-on-the-tightest-starter-lot) ([#852](https://github.com/derekwinters/lucas-doggiehood/issues/852)). The door's position across the house is per base in the base scripts (`DOOR_X`: ranch +0.3 m, split-level +4.0 m, Tudor −3.45 m, Queen Anne +0.9 m, the others centred), and flips with a mirrored house. In the walk network the front walkway's house end is this strip's house end, on the door's line at the front-most step ([#1111](https://github.com/derekwinters/lucas-doggiehood/issues/1111)), so dogs reach the door along the drawn walkway and the walkway never runs under the house.

> **How the spec is changing ([#852](https://github.com/derekwinters/lucas-doggiehood/issues/852)).** The front walkway used to run from the sidewalk to the front line → it now runs from the sidewalk to the front-most step, stoop or porch front, which is the "Front → sidewalk" distance in the clearances table → because on bases whose steps stand forward of the front line (the ranch's step is 1.4 m forward), a walkway ending at the front line would run under the steps; the concept scenes and the paving concept already end it at the bottom step. Derek also confirmed that this spec's 3.75 m setback, not the concept scenes' own numbers, is the one source of truth; the scenes already matched it.

### Piece footprints

Each piece's footprint is a rectangle in house-local metres (X across, piece side +X; Y front to back), derived per base from the committed numbers in `art-source/blender/bases_stats.json` ([#778](https://github.com/derekwinters/lucas-doggiehood/issues/778), Derek 2026-11-29):

| Part | Footprint |
|---|---|
| Base | `bounds_finished` (X and Y): the finished mesh with its roof overhangs, chimney, steps and porch |
| Garage | From the Side attach point out to its end wall plus 0.39 m of roof and slab (the 0.24 m roof past the 0.15 m slab, the same on every base); from its apron's front edge (0.8 m apron + 0.15 m slab) to 0.40 m of eave past the back wall |
| Deck | 6.0 × 4.0 m at the Back attach point, plus the stair gap (0.9 m) on the piece side, where the stairs land on the patio |
| Patio | 3.5 × 5.5 m at the garage's Patio attach point, the back edge of the garage's slab |

The union of these four is the **level-4 footprint**, and a test pins its outline to the `composite` bounds that `dh_scene.level4_placement()` measured for every base, so the Core numbers and the Blender numbers cannot drift apart.

> **How the spec is changing ([#978](https://github.com/derekwinters/lucas-doggiehood/issues/978)).** Placement used to centre the level-4 house between the side fences, a 1 m offset from the garage-side fence had been dropped on 2026-11-29, and which side fence the piece side faces was left to the mirror flag → the house now stands 1 m from its garage-side fence, and the garage goes on the neighbour side, away from the side street → because Derek's decision on #978 (2026-11-28, approved after the 2026-11-29 note below) makes the open side of the back yard as wide as possible for the pool and toys, and puts it on the side street where the player can see it. This supersedes the note below that dropped the offset.

> **How the spec is changing ([#778](https://github.com/derekwinters/lucas-doggiehood/issues/778)).** The zone and cul-de-sac lots used to be "not measured yet", and the lot envelope and the piece footprints were not written down anywhere Core could read → they are now derived above (starter and zone 20.25 m wide, cul-de-sac 26 m wide, all 22.25 m deep) and the footprints come from `bases_stats.json` → because Derek asked on 2026-11-29 for them to be worked out from the existing fence, street and Blender numbers. The earlier idea from [#978](https://github.com/derekwinters/lucas-doggiehood/issues/978) of putting the house 1 m from the garage-side fence was dropped the same day: the house stays centred between the side fences, and the `Mirrored` flag alone decides which side the pieces are on.

## Open items

Besides those marked above:

- **Axis convention** between Blender and the game's model yaw ([#774](https://github.com/derekwinters/lucas-doggiehood/issues/774)).
- **Roof style in another scheme.** Each export keeps the roof style of the scheme it was exported in: shingle or tile texture, or the raised seams of a metal roof, which are geometry. Repainting changes only the roof's colour. So a house in Adobe Tile shows tile only on a base exported with tile, and a metal-roof scheme shows its colour on shingles elsewhere. Whether the roof style should follow the house's scheme, and how (swap the mask, export a roof per style), is not decided ([#906](https://github.com/derekwinters/lucas-doggiehood/issues/906)).

## Build checklist

- [x] Concept models for all 10 bases and the 3 pieces, and the 12 colour schemes, committed as source ([#814](https://github.com/derekwinters/lucas-doggiehood/issues/814))
- [ ] Blender pipeline conventions page and one-command export ([#774](https://github.com/derekwinters/lucas-doggiehood/issues/774), [#775](https://github.com/derekwinters/lucas-doggiehood/issues/775))
- [ ] Garage model replaces the addition ([#780](https://github.com/derekwinters/lucas-doggiehood/issues/780)), and the ranch's built-in garage moves to its level-2 piece ([#785](https://github.com/derekwinters/lucas-doggiehood/issues/785))
- [ ] Derek approves every house model ([#784](https://github.com/derekwinters/lucas-doggiehood/issues/784))
- [x] Unity import settings and load checks for house parts ([#776](https://github.com/derekwinters/lucas-doggiehood/issues/776))
- [x] Core resolves each house's appearance (base, scheme, build state); a vacant house resolves to framing, an occupied one to finished. Installed pieces join the appearance in [#778](https://github.com/derekwinters/lucas-doggiehood/issues/778) ([#777](https://github.com/derekwinters/lucas-doggiehood/issues/777))
- [x] A vacant house renders its own framing version, not a tint, in the world and the profile thumbnail, and swaps to its finished model in place on move-in ([#609](https://github.com/derekwinters/lucas-doggiehood/issues/609))
- [x] Each upgrade installs the next piece on the fixed path (garage, deck, patio) at its attach point; costs unchanged ([#778](https://github.com/derekwinters/lucas-doggiehood/issues/778))
- [x] Houses are placed by their level-4 footprint, 1 m from the garage-side fence ([#978](https://github.com/derekwinters/lucas-doggiehood/issues/978)), front line at the 3.75 m setback; nothing moves on upgrade ([#778](https://github.com/derekwinters/lucas-doggiehood/issues/778), [#789](https://github.com/derekwinters/lucas-doggiehood/issues/789))
- [x] Installed pieces draw in the world and the house-profile thumbnail, with fences, walkway and trees fitting around them ([#783](https://github.com/derekwinters/lucas-doggiehood/issues/783))
- [x] Bases and schemes save and load, and installed pieces are derived from the level ([#779](https://github.com/derekwinters/lucas-doggiehood/issues/779))
- [x] Starters on bases 1–4 in their approved schemes; zone houses roll a base from all 10 and a scheme from all 12 at tile unlock and keep them; migrated saves keep their base ([#1110](https://github.com/derekwinters/lucas-doggiehood/issues/1110))
- [x] Every house draws its Blender base at its Blender placement on its real lot, with the door, walkway, fence connectors, trees, pool, back-door spot and quest hiding spots fitted around it ([#1111](https://github.com/derekwinters/lucas-doggiehood/issues/1111))
- [x] The Kenney house meshes and `HouseLevelModelTable` are retired ([#789](https://github.com/derekwinters/lucas-doggiehood/issues/789))
- [x] Placement, attach points and lot validation handle a mirrored house ([#778](https://github.com/derekwinters/lucas-doggiehood/issues/778))
- [x] A starter house is never mirrored in its lot layout, whichever side its side street is on ([#1034](https://github.com/derekwinters/lucas-doggiehood/issues/1034))
- [x] Zone houses roll and save their mirror at tile unlock, starters never mirror, and the lot layout takes the saved mirror rather than the side street ([#980](https://github.com/derekwinters/lucas-doggiehood/issues/980))
- [x] Mirrored houses draw correctly with fences, walkway and driveway following them ([#981](https://github.com/derekwinters/lucas-doggiehood/issues/981))
- [x] No fence connector ends partway along a porch: the farmhouse's porch-side connector meets the side wall just behind its side porch, mirrored or not, and the base catalog declares the side porch, checked against the Blender source ([#979](https://github.com/derekwinters/lucas-doggiehood/issues/979))
- [x] No fence connector ends against an outside chimney: on the Colonial and the Dutch colonial the chimney-side connector meets the side wall at the chimney footing's rear end, mirrored or not, with the chimney outside the backyard; the base catalog declares that chimney, checked against the base scripts; every other base keeps its connector depth; and no fence run passes through the house, its pieces, a porch or a chimney ([#829](https://github.com/derekwinters/lucas-doggiehood/issues/829))
- [x] Exports carry one material per scheme slot, roofs use the neutral mask, and Unity repaints a house and its pieces from the scheme Core resolved ([#906](https://github.com/derekwinters/lucas-doggiehood/issues/906))
- [x] Every base (framing and levels 1–4) and piece has a LOD1 and a LOD2 in the house kit, within their ceilings, keeping LOD0's pivot and footprint, and tinted by the scheme through a neutral detail texture ([#972](https://github.com/derekwinters/lucas-doggiehood/issues/972))
- [ ] Every invariant on this page has a test that enforces it
