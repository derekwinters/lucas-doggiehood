<!-- store: omit -->

# Decorations

*Epic: [#45](https://github.com/derekwinters/lucas-doggiehood/issues/45)*

## Scope

Decorations apply to a specific dog's own yard/house only. No decorating shared public spaces (streets, the intersection) for v1.0. ([#46](https://github.com/derekwinters/lucas-doggiehood/issues/46))

## Effect

Decorations are cosmetic but also raise a dog's happiness. Happiness affects animations (more wagging), idle behavior, and dialogue tone/mood **only** — it never gates or unlocks quests, dialogue, or rewards. This keeps the no-fail, low-pressure design intact. ([#47](https://github.com/derekwinters/lucas-doggiehood/issues/47))

## Placement

Decorations are placed automatically — no drag-and-drop or arranging UI for v1.0. ([#48](https://github.com/derekwinters/lucas-doggiehood/issues/48))

**Comfort items go on the patio ([#967](https://github.com/derekwinters/lucas-doggiehood/issues/967)).** A delivered bed, cushion or blanket goes in the patio corner next to the house, the corner the [lot layout](world/world.md#lot-layout) reserves for it. The item is **turned with its house**: it takes the house's yaw, so its long side runs across the patio (lot X), whichever way the lot faces. Its spot is **sized per item**: the item's own footprint sits flush in that corner, wholly on the pavers. In Core, `LotLayout.ComfortSpotFor(itemName)` gives the lot-space footprint, and `HouseSite.ComfortSpotFor(itemName)` and `HouseSite.YawDegrees` give the world position and yaw the view draws it at. It stands on the paver top, `HousePieces.PatioHeight` (0.08 m) above the grass, so it neither floats nor sinks.

**Invariant — a comfort item is only ever placed on its own house's patio.**

**Invariant — a comfort item never overlaps the house, its pieces, or the deck-stair landing.** The landing is the band the deck's stairs come down in: the stair width (`HousePieces.DeckStairWidth`, 1.6 m) at the base's solved stair position, across the whole patio (`HousePieces.StairLanding`). A Core test checks the bed, the cushion and the blanket on every base, mirror state and lot seed. If a base ever has no such spot, the layout stops and flags it to Derek; nothing is shrunk or moved.

> **How the spec is changing (#967).** Placement used to say a decoration goes "in a sensible spot in the yard", which in practice was a fixed slot 4.5 m out beside the house, drawn square to the world; on starter houses 3 and 4 that slot fell inside the drawn house → it now says a comfort item goes in the patio corner next to the house, sized to its own footprint and turned with the house, never over the house, its pieces or the stair landing → because Derek decided comfort items belong on the patio, and turned square to the world the blanket reached 2 cm into the stair landing on every lot facing east or west.

A decoration is never placed in its lot's reserved pool slot, whether or not a pool has been delivered; a spot that would reach into it moves to the nearest spot clear of it, and an older save's decoration already inside it is moved out the same way on load ([#1115](https://github.com/derekwinters/lucas-doggiehood/issues/1115), see [World → Lot layout](world/world.md#lot-layout)).

## Capacity (one comfort item per house)

A house holds **one comfort item** (a bed, a cushion or a blanket), shared by everyone who lives there, at every [house level](expansion.md#house-leveling) ([#968](https://github.com/derekwinters/lucas-doggiehood/issues/968)). Upgrading a house adds no decoration slots. In Core, `GameState.TryAddDecoration` rejects a placement when the house already holds its comfort item.

**Invariant — a house never holds more than one comfort item.** Housemates share one yard, so the limit is per house, not per dog.

**Older saves.** A save that already holds more than one comfort item for a house keeps the **first one delivered** (the earliest in the saved decoration list). Each extra is removed and its catalog cost is added back to the player's coins, silently, with no message. A house with one is unchanged, and loading again refunds nothing more. In Core this is `GameState.TrimExtraComfortItems`, run by `SaveCodec.Load`.

**Invariant — removing an extra comfort item from an older save always refunds its cost.**

**Older saves on the patio ([#967](https://github.com/derekwinters/lucas-doggiehood/issues/967)).** On load, a house that holds a comfort item and is below level 4 is raised to level 4 for free, so it has its patio (its pieces follow from the level), the same way a fenced house gets its garage ([#907](https://github.com/derekwinters/lucas-doggiehood/issues/907)). Every comfort item, including one already at a level-4 house, then moves to its house's patio spot, keeping its item and colour. A request accepted before this rule that delivers to a house below level 4 raises that house the same way. In Core this is `GameState.MoveComfortItemsOntoPatios`, run by `SaveCodec.Load`.

**Invariant — a house with a comfort item is always at least level 4.**

A house's comfort item is permanent here. Wearing out and replacing it is a separate issue ([#977](https://github.com/derekwinters/lucas-doggiehood/issues/977)).

> **How the spec is changing (#968).** This section used to say a yard holds as many decorations as its house level (1 to 4), and that yards already over the cap keep everything → it now says a house holds one comfort item at any level, and an older save keeps its first and silently refunds the rest → because comfort items move to the patio ([#967](https://github.com/derekwinters/lucas-doggiehood/issues/967)), which has one spot, and Derek decided to retire the level-based cap.

## Acquisition

There is **no standalone decoration shop**. Decorations are requested by dogs the same way other gifts are, as part of the normal quest rotation, fulfilled via the delivery truck (see [Quest Content](quests/quest-content.md)). ([#49](https://github.com/derekwinters/lucas-doggiehood/issues/49))

A decoration request is **generic** (e.g. "my yard could use something comfy") rather than naming one specific item — the player picks which item to send from a small set of options. This differs from the toy/pool quest, which asks for one specific named thing. ([#50](https://github.com/derekwinters/lucas-doggiehood/issues/50))

A house that already has a comfort item, or has a decoration request on the way (offered or accepted, not yet delivered, on any of its dogs), is **not offered another** ([#968](https://github.com/derekwinters/lucas-doggiehood/issues/968)). Nothing takes the request's place: the dog's quest type is not swapped and the other quest types are not made more likely, so a full house is not pushed toward bug removal. If a request accepted before this rule would deliver a second item, it is not placed and its cost is refunded.

> **How the spec is changing (#968).** Acquisition used to say nothing about what a house that already has a comfort item is offered → it now says such a house is not offered another and nothing replaces the request → because a house holds one comfort item.

**Only a house with a patio is asked ([#967](https://github.com/derekwinters/lucas-doggiehood/issues/967)).** A decoration request is offered only to a dog whose house is at **level 4**, the level that installs the patio ([House Design → Patio](world/house-design.md#patio-level-4)). This applies on top of the population gate ([#317](https://github.com/derekwinters/lucas-doggiehood/issues/317)) and the one-per-house rule above. A house below level 4 is declined the same way as a house that already has its comfort item: nothing takes the request's place, and no other quest type is made more likely. So until the first house reaches level 4, nobody asks for a comfort item. Nothing in the UI says that a patio unlocks them.

> **How the spec is changing (#967).** Acquisition used to let any dog, at any house level, get a decoration request → it now offers one only to a dog whose house is at level 4 → because comfort items go on the patio, which arrives at level 4. The approved plan said a house that can't be offered one "gets a different quest type, as #742 already does"; that was out of date, and the request is declined with nothing substituted, as #968 and #949 already do.

## v1.0 category: comfort items

Starting scope is **comfort items** — dog beds, cushions, blankets. ([#51](https://github.com/derekwinters/lucas-doggiehood/issues/51)) Other categories considered for later: play items (pool, sprinkler), yard dressing (flowers, fence), food/bowls.

Once delivered, the dog periodically decides — on its own, no player tap/trigger, consistent with dogs already behaving autonomously — to go to the comfort item and settle onto it. ([#52](https://github.com/derekwinters/lucas-doggiehood/issues/52), [#112](https://github.com/derekwinters/lucas-doggiehood/issues/112)) Since the item is on the patio ([#967](https://github.com/derekwinters/lucas-doggiehood/issues/967)), the dog gets there the way it reaches its pool or its toys: a [back-yard trip](dogs/behavior.md#going-into-the-back-yard) through its own house to the comfort approach just off the patio (`LotLayout.ComfortApproaches`), then a short step onto the pavers to the item. It enters the "Rest" pose **on arrival** — it never teleports into the pose — and lies on the item's rest spot (see [Comfort item models in the game](#comfort-item-models-in-the-game-932)), on top of the paver height. After `RestVisit.RestSeconds` it gets up, steps back off the patio and goes home through its house, as a swim or play visit does. In Core this is `RestVisit`. See the "Rest" pose in [Dog Behavior](dogs/behavior.md#animations).

A dog on a rest visit is **not handed a quest** until it is back out front, and a dog with a quest (offered or accepted) does not set off to rest, so a quest walk or a delivery never starts from the back yard. Only a dog free to wander may set off: the same rule as play (`RestBehavior.CanRest`).

| Constant | Value | Meaning |
|---|---|---|
| `RestVisit.RestSeconds` | `20` | How long a dog lies on its comfort item before it goes home (first-pass value) |

> **How the spec is changing (#967).** Resting used to mean walking the walk network to the item's slot beside the house and lying there until something else moved the dog → it now goes through the house into the back yard, lies on the item on the patio for a fixed time, then goes home through the house, and a resting dog is not handed a quest until it is back out front → because the item moved to the patio, and Derek decided (2026-12-04) that rest ends on its own like swimming and play, so a quest walk never starts from the back yard (#937).

The same autonomous roll also sends a dog with a delivered pool for a swim ([#921](https://github.com/derekwinters/lucas-doggiehood/issues/921)): a dog whose house has both a comfort item and a pool picks one of the two on a hit, so it rests or swims, never both at once. See [Dog Behavior → Swimming in the pool](dogs/behavior.md#swimming-in-the-pool).

**The blanket model** ([#413](https://github.com/derekwinters/lucas-doggiehood/issues/413)). The blanket is a soft wool plaid throw built as a Blender source asset in `art-source/blender/items/blanket/`, outside `Assets/`. It lies gently rumpled on the grass, with a short fringe on its short ends and a cream fleece underside. The cloth is **2.0 × 1.4 m**, big enough for an adult Golden Retriever lying flat. With the fringe it covers a **2.12 × 1.40 m** footprint and stands at most 4 cm tall. It has 2,080 triangles, and its **pivot is on the ground** at the centre of its footprint. That footprint is larger than the old 1.4 × 1.0 m graybox slab, so the game reserves the larger footprint ([#932](https://github.com/derekwinters/lucas-doggiehood/issues/932); see [Comfort item models in the game](#comfort-item-models-in-the-game-932)).

**Blanket colourways** ([#413](https://github.com/derekwinters/lucas-doggiehood/issues/413)). The blanket comes in four colourways: navy & blue, red & green tartan, green & cream, and grey & purple. They share one mesh, and only the plaid differs. **A gifted blanket picks one colourway at random when it is delivered** (Derek, 2026-11-27). The pick is game code ([#932](https://github.com/derekwinters/lucas-doggiehood/issues/932)), not part of the asset, and the colourway is stored in the save so the blanket stays the same colour after a relaunch (see [Comfort item models in the game](#comfort-item-models-in-the-game-932)).

> **How the spec is changing (#413).** It used to say the blanket stays inside today's 1.4 × 1.0 m graybox slab, so placement would not change → it now says the cloth is about 2.0 × 1.4 m (a 2.12 × 1.40 m footprint with the fringe), and that the game must reserve that larger footprint → because Derek asked for a bigger blanket that an adult dog can lie flat on.

**Invariant — the blanket never leaves its placement footprint** ([#413](https://github.com/derekwinters/lucas-doggiehood/issues/413)). Every vertex of every colourway's export lies inside the 2.12 × 1.40 m footprint, centred on the item's position and on or above the ground. That rectangle is the footprint the game places the blanket by. The export's read-back check and `tests/test_blanket.py` enforce this, and the size lives in one constant (`blanket_spec.py`).

**The bed model** ([#411](https://github.com/derekwinters/lucas-doggiehood/issues/411)). The dog bed is a padded bolster bed built as a Blender source asset in `art-source/blender/items/bed/`, outside `Assets/`. It has a low padded base, a soft bolster round the rim that dips at the front where a dog steps in, and a flat cream fleece cushion. Its footprint is **1.60 × 1.15 m**, with the long side along X like today's slab. It stands 0.36 m tall at the back and has 1,792 triangles. Its **pivot is on the ground** at the centre of its footprint. A dog lies on the cushion top, **0.18 m** up, at the `ATTACH_REST` point the export carries, over a flat area of at least 0.95 × 0.50 m. The footprint is larger than the old 1.4 × 1.0 m graybox slab, so the game reserves the larger footprint, including the pool's clearance around a decoration ([#932](https://github.com/derekwinters/lucas-doggiehood/issues/932)). A house holds one comfort item ([#968](https://github.com/derekwinters/lucas-doggiehood/issues/968)), so no second bed ever stands in a neighbouring slot.

**Bed colours** ([#411](https://github.com/derekwinters/lucas-doggiehood/issues/411)). The bed comes in ten cover colours: Heather Plum, Denim Blue, Dove Grey, Charcoal, Rust, Cranberry, Mustard, Dusty Rose, Teal and Cocoa. They share one mesh and one set of textures. A colour is just the base colour of the cover and base materials, and the cream cushion never changes. `art-source/blender/items/bed/bed_colours.json` lists the colours and how to apply them. **A gifted bed picks one colour at random when it is delivered** (Derek, 2026-11-27). The pick is game code ([#932](https://github.com/derekwinters/lucas-doggiehood/issues/932)), not part of the asset, and the colour is stored in the save, as for the blanket.

> **How the spec is changing (#411).** It used to say the bed stays inside today's 1.4 × 1.0 m graybox slab, so placement would not change → it now says the bed's footprint is 1.60 × 1.15 m, and that the game must reserve that larger footprint → because Derek asked for a slightly bigger bed so an adult dog fits it better.

**The cushion model** ([#412](https://github.com/derekwinters/lucas-doggiehood/issues/412)). The cushion is a puffy, tufted floor cushion built as a Blender source asset in `art-source/blender/items/cushion/`, outside `Assets/`. Two soft fabric panels are sewn together at a seam 0.11 m off the ground, with cream piping round the seam, six cream tufting buttons and no raised rim. Its footprint is **1.60 × 1.15 m**, the same as the bed's, with the long side along X like today's slab (Derek asked for it "bigger like the blanket or dog bed"). It stands 0.32 m tall and has 4,732 triangles. Its **pivot is on the ground** at the centre of its footprint. A dog lies on the top, **0.32 m** up, a near-level plateau over at least the middle 0.8 × 0.5 m. The export carries no rest point. Like the bed, the footprint is larger than the old 1.4 × 1.0 m graybox slab, so the game reserves the larger footprint ([#932](https://github.com/derekwinters/lucas-doggiehood/issues/932)).

**Cushion colours** ([#412](https://github.com/derekwinters/lucas-doggiehood/issues/412)). The cushion comes in the bed's ten cover colours: Heather Plum, Denim Blue, Dove Grey, Charcoal, Rust, Cranberry, Mustard, Dusty Rose, Teal and Cocoa (Derek: "10 random colors matching the bed"). They share one mesh and one export. A colour is just the base colour of the fabric material, and the cream piping and buttons never change. The colours are read from the bed's palette, so the two cannot drift apart. `art-source/blender/items/cushion/cushion_colours.json` lists the colours and how to apply them. **A gifted cushion picks one colour at random when it is delivered**, as the bed does. The pick is game code ([#932](https://github.com/derekwinters/lucas-doggiehood/issues/932)), not part of the asset.

**Invariant — the bed never leaves its placement footprint** ([#411](https://github.com/derekwinters/lucas-doggiehood/issues/411)). Every vertex of the bed's export lies inside the 1.60 × 1.15 m footprint, centred on the item's position and on the ground. That rectangle is the footprint the game places the bed by. The export's checks and `tests/test_bed_model.py` enforce this, and the size lives in one place (`check_bed.py`).

### Comfort item models in the game (#932)

A delivered bed, cushion or blanket shows its Blender model in the yard, in place of the graybox slab ([#932](https://github.com/derekwinters/lucas-doggiehood/issues/932)). The one-command export copies the approved models into `Assets/Art/Items/<item>/Resources/`, keeping the art kit's `exports/` and `textures/` folders side by side so the bed's textures resolve. Each model's pivot is on the ground at the item's position, with the long side along X, as the slab's was. Placement, the one-item-per-house limit and the walk over to rest are unchanged. If a model can't load, the old slab is drawn instead.

- **Model lookup.** In Core, `ComfortItemModels` maps each `ItemCatalog` comfort name to its model, its footprint, its rest height and its colours. Every figure is checked against the committed exports and the kit's colour lists by a Core test.
- **Colour, stored in the save.** On delivery, Core picks one of the item's colours at random with the `QuestManager`'s injectable `Random`: one of the bed's or cushion's ten colours, or one of the blanket's four colourways. The pick is saved as a stable id, a slug of the colour's name (`heather-plum`, `red-green-tartan`), as the 5th field of the decoration's save line: `deco=houseId|itemName|x|z|colourId`. A line with no colour (an older save), or with an id no colour has any more, gets a colour derived from the house id, the same on every load, and is written with it on the next save. Whichever of #932 and [#977](https://github.com/derekwinters/lucas-doggiehood/issues/977) lands second appends its field after the other's.
- **Footprints.** The bed and cushion reserve 1.60 × 1.15 m and the blanket 2.12 × 1.40 m. The pool keeps clear of a comfort item by half the diagonal of that item's own footprint (`PoolPlacement.DecorationFootprintRadiusFor`): about 0.985 m for the bed and cushion and 1.270 m for the blanket. A decoration with no model reserves the largest of these. The patio's comfort spot is sized to these footprints ([#967](https://github.com/derekwinters/lucas-doggiehood/issues/967), see [Placement](#placement)).
- **Rest spot.** A dog that walks over to its comfort item lies at the item's position, at the model's rest height above the ground: 0.18 m on the bed (its `ATTACH_REST` point, on the cushion inside the bolster), 0.32 m on the cushion's top, and 0.036 m on the blanket. It never floats above the model or sinks into it.

**Invariant — a delivered comfort item keeps the colour it was delivered with for as long as it exists** ([#932](https://github.com/derekwinters/lucas-doggiehood/issues/932)). The colour is picked once, on delivery, and only ever read back after that. A save-and-load round trip keeps every bed, cushion and blanket colour, and a decoration line with no colour loads with the same derived colour every time. `ComfortItemColourTests` enforces this.

> **How the spec is changing (#932).** It used to say each comfort item picks a colour at random on delivery, and left to #932 how that pick survives a relaunch, and that the game still showed the graybox slab → it now says the colour is stored in the save as a 5th field of the decoration line (derived from the house id for an older save), the real models are shown, and the pool clears each item's real footprint → because Derek chose storing over deriving (2026-12-02): a derived colour would bring a worn-out bed's replacement ([#977](https://github.com/derekwinters/lucas-doggiehood/issues/977)) back in the same colour every time.

## Build checklist

- [ ] Decoration requests are scoped to a single dog's own yard; no shared-space decorating exists
- [ ] Delivering a decoration raises the dog's happiness value; happiness only affects animation/dialogue tone, never gameplay gating
- [ ] Decorations auto-place in the yard on delivery — no placement UI
- [ ] Decoration requests come from the same quest rotation as other requests, not a separate shop screen
- [ ] A decoration request presents a small set of item choices (not one named item) for the player to pick from
- [ ] At least the 3 comfort items (bed, cushion, blanket) exist as deliverable decorations
- [ ] A gifted blanket gets one of its colourways at random on delivery (#932)
- [ ] A gifted bed gets one of its ten colours at random on delivery (#932)
- [ ] A gifted cushion gets one of its ten colours at random on delivery ([#932](https://github.com/derekwinters/lucas-doggiehood/issues/932))
- [ ] A delivered comfort item keeps its colour across save and load; an older save with no colour gets the same derived colour every time ([#932](https://github.com/derekwinters/lucas-doggiehood/issues/932))
- [ ] Bed, cushion and blanket each render their Blender model at their placed position, with the slab as the fallback when the model can't load ([#932](https://github.com/derekwinters/lucas-doggiehood/issues/932))
- [ ] The pool keeps clear of each comfort item's real footprint ([#932](https://github.com/derekwinters/lucas-doggiehood/issues/932))
- [ ] A resting dog lies on the comfort item model's rest spot, not floating above it or sunk into it ([#932](https://github.com/derekwinters/lucas-doggiehood/issues/932))
- [ ] A house with a comfort item, or one on the way, is never offered a decoration request, and no other quest type is substituted or boosted ([#968](https://github.com/derekwinters/lucas-doggiehood/issues/968))
- [ ] A house never holds more than one comfort item, at any house level ([#968](https://github.com/derekwinters/lucas-doggiehood/issues/968))
- [ ] Loading an older save with several comfort items in one house keeps the first and silently refunds the others' catalog cost ([#968](https://github.com/derekwinters/lucas-doggiehood/issues/968))
- [ ] A dog with a comfort decoration periodically and automatically goes to it through its house and back yard, uses the "Rest" pose on it on arrival (no teleport into the pose), and goes home after `RestVisit.RestSeconds` ([#967](https://github.com/derekwinters/lucas-doggiehood/issues/967))
- [ ] A house below level 4 is never offered a decoration request, past the population gate too; upgrading it to level 4 makes it eligible on the next offer ([#967](https://github.com/derekwinters/lucas-doggiehood/issues/967))
- [ ] A delivered comfort item is placed at its house's patio spot, turned with the house, and never overlaps the house, its pieces or the stair landing, on every base, mirror state and seed ([#967](https://github.com/derekwinters/lucas-doggiehood/issues/967))
- [ ] An older save with a comfort item at a level 1–3 house loads that house at level 4 for free, and every comfort item moves to its patio spot ([#967](https://github.com/derekwinters/lucas-doggiehood/issues/967))
- [ ] A dog on a rest visit is not handed a quest, and a dog with a quest does not set off to rest ([#967](https://github.com/derekwinters/lucas-doggiehood/issues/967))
- [ ] A comfort item draws at its patio spot on the paver surface, neither floating nor sunk ([#967](https://github.com/derekwinters/lucas-doggiehood/issues/967))
