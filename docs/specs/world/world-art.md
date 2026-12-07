<!-- store: omit -->

# World Art

*Epic: [#795](https://github.com/derekwinters/lucas-doggiehood/issues/795). Spec: [#800](https://github.com/derekwinters/lucas-doggiehood/issues/800). Decisions: [#796](https://github.com/derekwinters/lucas-doggiehood/issues/796), [#797](https://github.com/derekwinters/lucas-doggiehood/issues/797)*

The world around the houses is being upgraded along with them: textured lawns, roads and sidewalks, textured trees, a small set of street props, and fences. Everything follows the [art direction](art-style.md#art-direction): clean, stylized 3D with realistic colours and real textures, where textures carry the detail rather than polygon count. Houses have their own page, [House Design](house-design.md).

!!! warning "This is the contract, not yet the code"
    Roads render with the Blender road kit ([#809](https://github.com/derekwinters/lucas-doggiehood/issues/809)). Sidewalks, front walkways and driveways render with the approved concrete ([#810](https://github.com/derekwinters/lucas-doggiehood/issues/810)). The ground renders the approved textured lawn ([#808](https://github.com/derekwinters/lucas-doggiehood/issues/808)). The game still renders the yard trees described in [World & Neighborhood](world.md) and [Sidewalks & Walk Network](sidewalks.md) until the implementation issues land ([#808](https://github.com/derekwinters/lucas-doggiehood/issues/808)–[#813](https://github.com/derekwinters/lucas-doggiehood/issues/813)). No world implementation starts before Derek approves every world model on [#807](https://github.com/derekwinters/lucas-doggiehood/issues/807). Fences build from the Blender pieces since [#813](https://github.com/derekwinters/lucas-doggiehood/issues/813). The six in-use street props are placed since [#812](https://github.com/derekwinters/lucas-doggiehood/issues/812).

## How the models are made

Every world model is a Blender Python script under `art-source/blender/`, built by Claude and reviewed by Derek, using the same [Blender asset pipeline](../../engineering/blender-pipeline.md) as the houses (conventions **Open** on [#774](https://github.com/derekwinters/lucas-doggiehood/issues/774) and [#775](https://github.com/derekwinters/lucas-doggiehood/issues/775)). Every model stays within the [art budget](art-style.md#art-budget).

**Textures are shared, not copied.** Each textured set exports as `.gltf` + `.bin` with its images referenced from one shared `textures/` folder, so each texture is stored once. The approved trees ([#816](https://github.com/derekwinters/lucas-doggiehood/issues/816)) and street props ([#821](https://github.com/derekwinters/lucas-doggiehood/issues/821)) are built this way under `art-source/blender/environment/`.

**Reference-only assets.** Some approved models are kept as source and reference designs for a consistent style, but are not used in the game ([#797](https://github.com/derekwinters/lucas-doggiehood/issues/797)). They stay outside `Assets/`.

**Invariant — reference-only assets never ship in the build.** Only models this page lists as in use are imported under `Assets/`. A reference-only model is promoted by changing this page first, not by importing it.

**Invariant — a world model's footprint matches the tile or lot geometry it replaces exactly.** A new road, sidewalk, walkway or fence model keeps today's widths, offsets and positions, so placement code, walk paths and truck paths do not change.

## Ground: lawns

Every lot gets a **textured lawn**, a tileable grass texture rather than the old flat grass colour.

**Approved look ([#801](https://github.com/derekwinters/lucas-doggiehood/issues/801), Derek 2026-11-24).** Look C, "crisp tufts" (base colour `#5D983D`), with edge set 1. Source in `art-source/blender/environment/ground/` (see its `README.md`).

- **One lawn for everything.** The ground is one lawn plane per 60 m tile, lying under everything, so the lots, the 0.75 m grass verge and the [open-space](world.md#open-space-environment) fill are all the same lawn. The lawn covers the same ground the flat grass plane did: the map's tiles plus the constant margin, cut on the tile grid, so every placed tile, including one unlocked later, has exactly one whole lawn plane.
- **Edge set 1.** A flat curb band level with the lawn, the lawn flush with the sidewalk, walkway and driveway (every concrete surface stands 0.012 m above it, [above](#sidewalks-front-walkways-and-driveways)), and the lawn right up to the fence posts, with no mulch or mow strip.
- **Hiding the repeat.** Each 3 m world cell shows one of 8 shared-edge variants of a 1024 × 512 atlas (75 px/m), picked by a seeded hash of the cell's world coordinates, so neighbouring cells always meet on the shared edge band. A 211 m macro tint map, sampled in world space, adds large-scale variation.
- **Mow stripes are off.** The lawn shader draws mow stripes per lot (a strength from 0 to 1 and one of four directions: front to back, side to side, diagonal left, diagonal right), but every lot's strength is 0, exactly an unmowed lawn. Turning them on belongs to the mowing chore ([#820](https://github.com/derekwinters/lucas-doggiehood/issues/820)).

**Invariant — a lawn cell's look depends only on where it is in the world.** Its variant comes from its world cell and its UVs and macro tint from world position, never from the tile or lot it is drawn in, so nothing seams at a tile or lot border.

**In the game ([#808](https://github.com/derekwinters/lucas-doggiehood/issues/808)).** Core picks each cell's variant (`LawnCells`), builds each tile's lawn mesh (`LawnMeshData`, `LawnGround`) and gives each lot's stripe settings (`LawnStripes`). Unity draws one "Lawn - col,row" plane per tile under the ground with the project's lawn shader (`Doggiehood/Lawn`, built-in render pipeline), the lawn atlas and the macro tint, and rebuilds the lawns when a tile is unlocked. The one-command export copies the sample tile export, which carries the lawn atlas, and the macro tint into `Assets/Art/World/ground/Resources/`. The flat grass colour is now only the camera's backstop and the fallback when the lawn art cannot load.

> **How the spec is changing ([#808](https://github.com/derekwinters/lucas-doggiehood/issues/808)).** This section used to leave the lawn texture, whether the verge and open space share it, and how the lawn meets the sidewalks and fences **Open** → it now gives Derek's pick: look C with 8 shared-edge cell variants and a macro tint, one lawn under the lots, verge and open space, edge set 1, and mow stripes built in but off on every lot → because Derek approved the look on #801 (2026-11-24) and decided on 2026-11-26 that the lawn ships with stripe support but no stripes until the mowing chore.

**Later:** mowing lawns as a chore, with grass that looks lightly overgrown when due, is an idea for the future and not part of this page ([#820](https://github.com/derekwinters/lucas-doggiehood/issues/820)).

## Roads

The Kenney road tiles are replaced by a Blender road kit covering every road tile type in the [Tile Catalog](tile-catalog.md). It keeps today's road width (6 m), the sidewalk offsets and the crosswalk positions exactly.

**Approved look ([#802](https://github.com/derekwinters/lucas-doggiehood/issues/802)):** look A, "Fresh blacktop", for all 15 road tile types, source in `art-source/blender/environment/roads/`. The approved street-prop road decals (crosswalk, stop line, manhole cover, storm drain) are reference only.

**Road layout rules ([#837](https://github.com/derekwinters/lucas-doggiehood/issues/837)):**

- **Stops.** One Core rule decides which intersection approaches stop: at a **tee**, only the stem (the side street) stops; at a **four-way**, every approach stops (an all-way stop). Stop lines and [stop signs](#street-props) are both placed from that rule, so a stop line always has a sign and a sign always has a stop line.
- **Cul-de-sacs** keep today's rounded dead end. There is no wide paved turning circle, so the walk network is unchanged.
- **Intersection corners** stay square.
- **Paved landings:** crosswalk landings and box corners are paved across the 0.75 m grass verge, so a dog never crosses grass to reach a crosswalk.

**Invariant — a stop line is drawn only where a stop sign stands, and every stop sign has its stop line.**

**In the game ([#809](https://github.com/derekwinters/lucas-doggiehood/issues/809)).** Every placed road tile, the starting intersection and every tile unlocked later, draws its own type's kit model from `Assets/Art/World/roads/Resources/` (copied there by the one-command export), and the Kenney road tiles are gone from the build. The stopping approaches come from Core's `IntersectionStops`; the kit reads them from Core when it is exported, so a tee's through street carries no stop line. A plain-Python test checks each tile's stop lines against the rule. The kit draws no sidewalk; sidewalks come from the paving set ([#810](https://github.com/derekwinters/lucas-doggiehood/issues/810), [below](#sidewalks-front-walkways-and-driveways)).

> **How the spec is changing ([#837](https://github.com/derekwinters/lucas-doggiehood/issues/837)).** The road look was Open, stop signs went on "each side-street approach" with the streets undecided, and the road kit drew a stop line on every approach → the road look is approved, a tee stops only its stem and a four-way is an all-way stop, and stop lines follow the signs → because Derek agreed on 2026-11-26.

## Sidewalks, front walkways and driveways

Sidewalks and front walkways keep every width and position in [Sidewalks & Walk Network](sidewalks.md) (sidewalk 2 m, grass verge 0.75 m).

**Driveways.** A house with a [garage](house-design.md#garage-level-2) gets a **driveway**: ground decoration in front of the garage only ([#817](https://github.com/derekwinters/lucas-doggiehood/issues/817)). It adds **no walk-network edge**. Dogs still reach the front door by the front walkway, which stays the only way on or off a lot ([#128](https://github.com/derekwinters/lucas-doggiehood/issues/128)).

**Approved surfaces ([#803](https://github.com/derekwinters/lucas-doggiehood/issues/803), P1, Derek 2026-11-23).** Light broom-finished concrete with tooled joints about every 1.5 m, for the sidewalk, the front walkway, the driveway and its apron. Source in `art-source/blender/environment/paving/`; the other two options (P2, P3) are reference only.

- **Joints live in the texture, not in geometry.** Every slab maps onto one whole slot of an 8-variant slab atlas, whose border is the joint. Each slab's slot and its grey tone (0.95–1.0) come from a hash of the slab's world centre rounded to the centimetre, so neighbouring slabs differ and Core reproduces the art exactly. One concrete material covers every surface on a tile.
- **Sidewalk.** Keeps today's 2 m band at 3.75–5.75 m from the road centreline, the 0.75 m verge and the paved crosswalk landings ([Sidewalks & Walk Network](sidewalks.md)). Each tile's sidewalk is cut into slabs on its own: every run is cut at fixed joints first (the tile edges, a box corner, a crosswalk landing, the bend and cul-de-sac kinks, and each lot's walkway and driveway joints), then each stretch between two of them is split into equal slabs of about 1.5 m. On a tile with no lots no run slab is shorter than 0.75 m. Four-way and tee box corners, crosswalk landings and a bend's inner corner are slabs of their own.
- **Front walkway.** As wide as that house base's bottom front step (1.3–2.2 m), centred on the door, from the step's front edge (tucked 0.05 m under it) to the sidewalk's outer edge, in equal slabs of about 1.5 m. It is visual only: Core's 2 m walk path is unchanged and runs down its middle.
- **Driveway.** Only for a house with a garage. Straight, 3.0 m wide (two 1.5 m slabs), centred on the garage, from the garage apron to the sidewalk's outer edge, with an apron of the same width across the verge to the road edge, under the curb. The sidewalk runs straight across it. It adds no walk-network edge.
- **Height.** Every concrete surface is 0.012 m above the lawn, and dogs walk at that height on the sidewalk and front walkway ([#839](https://github.com/derekwinters/lucas-doggiehood/issues/839), [Sidewalks & Walk Network → Ground height](sidewalks.md#ground-height-sidewalks-sit-above-the-road)).

**Invariant — a walkway's edges and a driveway's edges and centre always fall on sidewalk joints, and a tile edge is always a joint.** So a fixed sidewalk model per tile can never stand in for the per-lot layout.

**In the game ([#810](https://github.com/derekwinters/lucas-doggiehood/issues/810)).** Core lays out every slab: each road tile's sidewalk from its tile type and the walkway and driveway joints of the built houses on it, each built house's walkway, and a garaged house's driveway, each slab with its atlas slot and tone. Unity builds one mesh per surface from those slabs with the P1 concrete material. The one-command export copies only the starter lot's P1 export, which carries that material, and its textures into `Assets/Art/World/paving/Resources/`; the per-tile sidewalk exports stay in `art-source/` as references. A tile's sidewalk is rebuilt when a house on it is built or gets its garage, so its joints follow the new walkway and driveway.

> **How the spec is changing ([#810](https://github.com/derekwinters/lucas-doggiehood/issues/810)).** This section used to leave the concrete surfaces, the joints and the driveway's shape and size **Open** on #803 → it now gives Derek's P1 pick: broom-finished concrete with joints in the texture, a walkway as wide as the house's bottom step, a straight 3.0 m driveway in front of the garage, and joints that line up, written as an invariant → because Derek approved P1 with aligned joints on #803 (2026-11-23), and a sidewalk whose joints must meet each lot's walkway and driveway cannot be one fixed model per tile.

## Trees

Trees use the approved **textured** technique ([#816](https://github.com/derekwinters/lucas-doggiehood/issues/816)): each crown is a few hundred alpha-cut leaf cards carrying painted leaf sprigs, on a light branch skeleton with textured, normal-mapped bark. Detail comes from textures, not polygon count.

The approved set is 10 trees: maple, cherry, spruce and columnar, each large and young, plus a street tree and a Japanese maple. Their sizes and triangle counts are in `art-source/blender/environment/trees/README.md`.

- **Yard trees** keep today's counts and per-lot seeding in [World & Neighborhood → Yard landscaping](world.md#yard-landscaping), but are now placed **last**, from the [lot layout](world.md#lot-layout): clear of the house, driveway, walkway, fence, each other and every reserved slot, filled or empty ([#978](https://github.com/derekwinters/lucas-doggiehood/issues/978)).

> **How the spec is changing ([#978](https://github.com/derekwinters/lucas-doggiehood/issues/978)).** This page used to say yard trees keep today's placement and only the models change → it now says the counts and seeding stay but trees are placed after every reserved slot, so their spots move once → because the lot layout reserves the pool, toy and comfort slots first.
- **No street trees** ([#797](https://github.com/derekwinters/lucas-doggiehood/issues/797)). The 0.75 m grass strip stays as it is.
- **What Unity needs** (from the trees README): leaves on a double-sided, alpha-clip material; mipmaps that preserve alpha coverage; imported (not recalculated) normals; and textures shared across trees. glTFast's import gives the first, third and fourth from each `.gltf`'s own `MASK`/`doubleSided` materials, glTF normals and shared `../textures/` URIs. The second comes from each leaf atlas's committed `.meta`: coverage-preserving mipmaps at the material's alpha cut-off, the same as the wire fences ([#1134](https://github.com/derekwinters/lucas-doggiehood/issues/1134); see [Blender pipeline → cut-out textures](../../engineering/blender-pipeline.md#from-an-approved-model-to-unity-partly-open)).

  > **How the spec is changing ([#1134](https://github.com/derekwinters/lucas-doggiehood/issues/1134)).** This used to say coverage-preserving mipmaps for the leaves were **Open** → it now says every cut-out atlas commits them at its material's cut-off → because the leaf canopies and wire fences faded out at game distance.

**Which trees the game uses** (Derek, 2026-11-30 and 2026-12-01, [#811](https://github.com/derekwinters/lucas-doggiehood/issues/811)):

- **8 models are in use:** maple, cherry, spruce and columnar, each large and young. They are copied, with the textures they reference, into `Assets/Art/World/trees/Resources/` by the one-command export (`export_rules.tree_copy_list()`), and drawn at **scale 1** (they are real-size in metres) × the tree's [#458](https://github.com/derekwinters/lucas-doggiehood/issues/458) size (1.0–1.25×).
- **The Japanese maple and the street tree are reference-only.** They stay in `art-source/`.
- **How a tree's model is picked.** Today's large/small pick sets the size (large → the "large" model, small → the "young" model). The species is rolled per tree from the same seed, so one yard can mix species. Yard trees and the open-space clusters use the same rule.
- **Each tree's crown is checked by its own model** (its widest horizontal size × its drawn scale), and a tree with no spot for its crown becomes a narrower tree: a columnar tree at the same size, then a young columnar tree. The rule and its invariants are in [World & Neighborhood → Yard landscaping](world.md#yard-landscaping).
- **No leaf-card fade shader.** The game camera's pitch is fixed at 45°, where edge-on cards are rare. A follow-up only if a playtest shows them.

> **How the spec is changing ([#811](https://github.com/derekwinters/lucas-doggiehood/issues/811)).** This section used to leave open which of the 10 trees appear in yards, how the large and small picks map onto them, whether the street tree is used, and whether edge-on leaf cards fade → it now says the 8 maple, cherry, spruce and columnar models are used, large/small picks the size and the species is rolled per tree, the street tree and the Japanese maple stay reference-only, there is no fade shader, and each tree is fitted by its own crown with a columnar fallback → because Derek decided these on #811 (2026-11-30 and 2026-12-01), after the concept render placed only 70 of 148 trees and showed crowns clipping pools.

## Landscaping is something dogs ask for

Flower beds, shrubs, hedges and similar yard planting are **not** world dressing placed automatically ([#797](https://github.com/derekwinters/lucas-doggiehood/issues/797)). Each one is a purchasable item a dog asks for through a quest, installed on its lot the way a [fence](world.md#backyard-fences) is ([#318](https://github.com/derekwinters/lucas-doggiehood/issues/318)).

**Open:** the landscaping items, their prices and tiers, and where each sits on a lot. Derek decides these later with the renders in front of him ([#797](https://github.com/derekwinters/lucas-doggiehood/issues/797)).

## Street props

Derek approved 26 street props as a reference set ([#821](https://github.com/derekwinters/lucas-doggiehood/issues/821)). Six are **in use** in the game ([#797](https://github.com/derekwinters/lucas-doggiehood/issues/797)):

| Prop | Model | Placement |
|---|---|---|
| Stop sign | `stop_sign` | One on each stopping approach (a tee's stem, every approach of a four-way; see [Roads](#roads)), in the right-hand grass strip, 1 m behind its stop line. It is the only sign in the game. |
| Lamp post (lantern) | `lamp_post_lantern` | One at every intersection corner, on the corner's side strip, plus one at each property line along the block |
| Mailbox | `mailbox` | One per house, in the grass strip beside its front walkway, on the side away from the driveway |
| Fire hydrant | `fire_hydrant` | One per road tile, in the grass strip of the first corner (clockwise from north-east) that has room |
| Park bench | `bench_park` | One per intersection, on the lawn behind the side-street sidewalk at a seeded corner |
| Newspaper box | `newspaper_box` | One per intersection, on the side strip of its first corner clockwise from north-east |

Sizes and triangle counts are in `art-source/blender/environment/street-props/README.md`.

**Reference only:** every other sign (pedestrian crossing signs don't fit a world with only dogs in it), the cobra-head street light, the bus-stop bench, the trash and recycling carts, the dog-waste station, the bike rack, the utility pole and wires, and the road decals.

**Lamps don't glow.** The lantern's glass shows no light until the game has a night ([#797](https://github.com/derekwinters/lucas-doggiehood/issues/797)); lighting stays static daytime ([Lighting & time](world.md#lighting-time)). The source model's glass is emissive, so the in-game material turns that off.

### Where each prop stands ([#812](https://github.com/derekwinters/lucas-doggiehood/issues/812))

Derek decided these on #812 (2026-11-30 to 2026-12-04). The verge is 0.75 m: a 0.15 m flat curb, then **0.6 m of grass**, 3.15–3.75 m from the road centreline. Every intersection corner is paved across the verge from 3.15 m to 5.75 m along both roads (the box corner and its landings, [Roads](#roads)), and a driveway's apron crosses the verge in front of its driveway. "Along" a road is measured from the tile's centreline crossing. Every prop in the grass strip stands **centred in the 0.6 m of grass** (3.45 m from the road centreline) and faces the road.

- **Intersection corners.** A four-way has four corners, a tee only its two stem-side corners. A corner's **side strip** is the grass strip along the road its corner lot's house does **not** face (its side street). A corner with no lot would use the bench's seeded side; no tile in the catalog has one today.
- **Corner lamps:** one per intersection corner, on its side strip, 0.5 m beyond the paved landing (**6.25 m** along).
- **Newspaper box:** one per intersection, at the first corner clockwise from north-east (north-east, south-east, south-west, north-west), on that corner's side strip, 1.5 m beyond the corner lamp (**7.75 m** along). A tee uses the same rule.
- **Bench:** one per intersection, at a corner picked from the tile's seed among the corners the newspaper box does not take. It stands on the lawn behind that corner's side-street sidewalk, its centre **7.75 m** along the side street, its front 0.3 m behind the sidewalk's outer edge, facing the road. It is a [lot layout](world.md#lot-layout) reservation, so trees are placed around it.
- **Stop signs:** one per stopping approach, from Core's stop rule (`IntersectionStops`, the same rule the road kit paints its stop lines from). Each stands in the grass strip on the right of the traffic coming in, 1 m beyond the stop line's outer edge (**8.25 m** along; the line ends 7.25 m along), facing that traffic. Its post stands in the grass; its sign plate overhangs above head height.
- **Mailboxes:** one per built house, in its faced road's grass strip, on the side of the front walkway away from the driveway, centred 0.6 m from the walkway's edge.
- **Lamps at property lines:** one where each property line crosses a grass strip. A property line is a boundary between two quarters of a tile, or a tile edge, with a lot on at least one side; a line between a lot and an open-space quarter counts. A lamp on a shared tile edge belongs to the tile that comes first in row-major order (lower row, then lower column), so it is never placed twice, and it appears when that tile is unlocked. On bends and cul-de-sacs, where the strip curves, a lamp stands only where its whole footprint lands on grass.
- **Fire hydrant:** one per road tile. A corner's strip is its side strip on an intersection tile, or the one strip in that quarter on a straight, bend or cul-de-sac tile. A corner qualifies if its strip has a straight grass run long enough for the hydrant plus 0.5 m clear at each end, not crossed by a driveway apron. The hydrant takes the first qualifying corner clockwise from north-east (none → no hydrant), at the first spot along the strip from its corner end (the paved landing on an intersection tile, the tile edge otherwise) that keeps it 0.5 m clear of landings, tile edges, driveway aprons and every other street prop. On a bend's cupped quarter the strip has two tile-edge ends; the search starts from the one whose edge comes first clockwise from north. Aprons and mailboxes count here for every lot, built or not, so a hydrant never moves when a house is built.
- **Every unlocked tile.** The props follow map expansion onto every unlocked tile and are rebuilt from the map and the houses on every launch; nothing about them is saved. A prop's footprint is its model's plan size.

**Invariant — a street prop never stands on the roadway and never blocks a sidewalk, walkway or front door** ([#797](https://github.com/derekwinters/lucas-doggiehood/issues/797)).

**Invariant — no street prop stands on a paved landing, a driveway apron or the sidewalk, or overlaps another street prop, and nothing is placed twice.**

**Invariant — no corner prop stands in front of a house.** Corner lamps, the newspaper box, the bench and an intersection's hydrant stand only on side strips.

**Invariant — a fire hydrant never stands in front of a driveway.**

**Invariant — a bench and a newspaper box never share a corner, and a bench's lawn spot is reserved before any tree is planted.**

**Invariant — a lamp post on a curve stands only on grass.**

**In the game ([#812](https://github.com/derekwinters/lucas-doggiehood/issues/812)).** Core lays out every prop (`StreetPropLayout`) from the tile map, the lots and the built houses. Unity draws each one from `Assets/Art/World/street-props/Resources/` (the six in-use models and their shared textures, copied there by the one-command export), and rebuilds them when a tile unlocks or a house is built. The lantern's glass is drawn with its emission off.

> **How the spec is changing (#812).** It used to say benches and newspaper boxes go at "a few corners", hydrants "one per block", and left the corners, the offsets in the grass strip and what happens on new tiles **Open** → it now gives exact spots: corner props on each corner's side strip (lamp 6.25 m, newspaper box 7.75 m along, the bench on the lawn behind the side-street sidewalk at a seeded corner), stop signs 1 m behind the stop line, mailboxes beside the walkway away from the driveway, lamps at property lines owned by the first tile in row-major order, one hydrant per road tile at the first corner with room, and every unlocked tile rebuilt on launch → because Derek answered the placement questions on #812 between 2026-11-30 and 2026-12-04.

## Fences

The backyard fence keeps the geometry `LotFence` traces today ([Backyard fences](world.md#backyard-fences)), built from modular Blender pieces.

There are **four fence styles** ([#806](https://github.com/derekwinters/lucas-doggiehood/issues/806), [#986](https://github.com/derekwinters/lucas-doggiehood/issues/986)), each at its own height:

| Style | Height |
|---|---|
| A. Cedar privacy | 1.83 m |
| B. White picket | 1.07 m |
| C. Split rail with wire | 1.35 m (today's height) |
| D. Black chain link, plain top rail | 1.22 m |

Pieces and full sizes are in `art-source/blender/environment/fences/README.md`.

**Each fenced lot picks one style at random from all four, from its seed** ([#831](https://github.com/derekwinters/lucas-doggiehood/issues/831), Derek 2026-11-28). This follows the pool precedent ([#926](https://github.com/derekwinters/lucas-doggiehood/issues/926), [#978](https://github.com/derekwinters/lucas-doggiehood/issues/978)): the pick is seeded per lot, not rolled at purchase or at load, so nothing new is saved. Building fences in Unity from these styles is [#813](https://github.com/derekwinters/lucas-doggiehood/issues/813).

**Invariant — a lot's fence style never changes: the same lot shows the same style in every session and at every house level.**

How a fence meets a house's upgrade pieces is settled in [House Design → Placement on the lot](house-design.md#placement-on-the-lot) ([#783](https://github.com/derekwinters/lucas-doggiehood/issues/783), [#907](https://github.com/derekwinters/lucas-doggiehood/issues/907), [#829](https://github.com/derekwinters/lucas-doggiehood/issues/829)). Fences keep today's offset: each stays 2 m inside its own lot line, so neighbours never share a fence line ([World & Neighborhood → Backyard fences](world.md#backyard-fences)).

**How a fence is built from the pieces ([#813](https://github.com/derekwinters/lucas-doggiehood/issues/813)).** Each style has four in-use pieces: a **panel**, a **line post**, a **corner post** and an **end post**. They are drawn at their real size, scale 1 (the models are in metres). Along each run, `FenceTiling` lays a whole number of panels, each compressed to exactly the run's length divided by the count, never stretched past one nominal bay. The nominal bay stays **2.375 m** (`FenceTiling.NominalPanelLength`, the Blender panel's length), the bay the fences have had since [#129](https://github.com/derekwinters/lucas-doggiehood/issues/129), so the number of panels per run is unchanged. Panels contain no posts, so compression narrows only the boards, pickets, rails and wire. A post stands at **every joint**: a line post between two panels of a run, a corner post where two runs meet (including where a side run turns into its connector), and an end post where a connector meets the house, with its body running along the connector away from the wall. Every panel and line post shows its finished face out of the yard. The models are copied into `Assets/Art/World/fences/Resources/` by the one-command export ([#775](https://github.com/derekwinters/lucas-doggiehood/issues/775)), with the privacy and picket panels' LOD1 and LOD2 beside them for [#975](https://github.com/derekwinters/lucas-doggiehood/issues/975). If a piece can't load, the fence falls back to one graybox rail per run at the style's height.

**Reference only:** the gate leaf of every style. No spec places a gate and the front yard stays open, so the gate stays in `art-source/blender/environment/fences/`.

**Invariant — a fence's panels always cover each run exactly, end to end, and a post stands on every joint; a panel is never stretched and a post is never scaled.**

> **How the spec is changing (#813).** It used to say only that the fence keeps today's geometry, built from modular Blender pieces, with the game still drawing the Kenney fence → it now says the game lays each lot's style along those runs at scale 1, with a post at every joint, keeps the 2.375 m bay, and leaves the gate reference only → because #813 builds the fences from the approved Blender pieces, and no spec places a gate.

> **How the spec is changing (#1027).** The paragraph above used to say the 2.375 m bay is the Kenney fence piece's length × 5 → it now says it is the Blender panel's own length, stated in `FenceTiling` as the approved bay, with the same value → because the Kenney fence piece is deleted from the project and nothing is measured from it any more.

> **How the spec is changing (#831).** The fence style used to be **Open** → it now says each fenced lot picks one of four styles (cedar privacy, white picket, split rail with wire, black chain link) at random from its seed, and fences stay 2 m inside the lot line → because Derek decided both on 2026-11-28 and 2026-11-29, following the pool's per-lot random shape.

## Backyard pool

The pool a delivered `pool` gift leaves in a back yard ([World & Neighborhood → Backyard pool](world.md#backyard-pool)) has **two approved Blender models** ([#741](https://github.com/derekwinters/lucas-doggiehood/issues/741)), and **the lot layout picks one per lot, from its seed** ([#978](https://github.com/derekwinters/lucas-doggiehood/issues/978), [#926](https://github.com/derekwinters/lucas-doggiehood/issues/926)). Both are open-topped, above-ground pools with one plain wall and three low steps up the outside, one adult dog tall (`PoolPlacement.PoolHeight`), with the water below the rim at `PoolPlacement`'s water height. They are sized by their **water**:

| Pool | Water | Footprint, steps included | Triangles |
|---|---|---|---:|
| Round | 5.0 m across | 5.21 × 5.992 m | 914 |
| Oval | 6.0 × 3.0 m, 0.45 m corners | 6.21 × 3.965 m | 600 |

Full sizes are in `art-source/blender/items/pool/README.md`. Swimming is [#921](https://github.com/derekwinters/lucas-doggiehood/issues/921).

> **How the spec is changing ([#926](https://github.com/derekwinters/lucas-doggiehood/issues/926)).** The footprints used to be given rounded to 5.99 m and 3.97 m deep → they are now the exports' own figures, 5.992 m and 3.965 m (`PoolModels`, checked against `exports/pool_<shape>_stats.json`) → because the game now draws the model inside its slot, and the rounded round-pool depth was 2 mm shorter than the model.

> **How the spec is changing (#741).** It used to say the pool is sized from the rendered adult dog: one dog tall and two dogs wide, the graybox's size ([World & Neighborhood → Backyard pool](world.md#backyard-pool)) → it now says the real pool comes in two approved shapes sized by their water, a 5 m round pool and a 6 × 3 m oval, picked at random per pool, still one dog tall → because Derek reviewed the renders on #741: a pool at the graybox's size, and then one three dogs wide, were both too skinny, and he set the water sizes himself and approved both shapes.

**The pool's shape and spot come from the lot layout** ([#978](https://github.com/derekwinters/lucas-doggiehood/issues/978), [#926](https://github.com/derekwinters/lucas-doggiehood/issues/926)). The layout picks round or oval from the lot's seed and reserves that model's real footprint, a **rectangle** with the pool's yaw (`PoolPlacement.SlotFor`), because the oval is 6.21 m long but only 3.97 m deep. The game does not roll a shape at delivery any more. Since [#926](https://github.com/derekwinters/lucas-doggiehood/issues/926) the world draws the model at its slot, footprint centred on the slot, from `Assets/Art/Items/pool/Resources/` (`pool_circle`, `pool_oval` and their LOD1 and LOD2 files, copied by the one-command export); how it sits in the slot is in [World & Neighborhood → Backyard pool](world.md#backyard-pool).

> **How the spec is changing ([#978](https://github.com/derekwinters/lucas-doggiehood/issues/978)).** This page used to say the game picks a pool model at random for each pool, and that `PoolPlacement` still kept the graybox's 2.54 m circle clear → the shape is now chosen per lot by the layout's seed and its slot reserves the model's own footprint → because the layout must know the shape before anything else is placed.

**Invariant — each pool model, steps included, stays within its recorded footprint and never stands taller than `PoolPlacement.PoolHeight`** ([#741](https://github.com/derekwinters/lucas-doggiehood/issues/741)), so the space placement keeps clear always holds the whole pool.

## Build checklist

- [x] Textured trees committed as source ([#816](https://github.com/derekwinters/lucas-doggiehood/issues/816))
- [x] Street-prop reference set committed as source, with the six in-use props marked ([#821](https://github.com/derekwinters/lucas-doggiehood/issues/821))
- [ ] Lawn texture and lot ground ([#801](https://github.com/derekwinters/lucas-doggiehood/issues/801))
- [ ] Road kit for every road tile type, matching today's widths, offsets and crosswalks ([#802](https://github.com/derekwinters/lucas-doggiehood/issues/802))
- [ ] Sidewalk, front walkway and driveway surfaces ([#803](https://github.com/derekwinters/lucas-doggiehood/issues/803))
- [ ] Trees for yards chosen from the approved set ([#804](https://github.com/derekwinters/lucas-doggiehood/issues/804))
- [ ] The six in-use street props exported for import ([#805](https://github.com/derekwinters/lucas-doggiehood/issues/805))
- [ ] Backyard fence pieces ([#806](https://github.com/derekwinters/lucas-doggiehood/issues/806))
- [ ] Derek approves every world model ([#807](https://github.com/derekwinters/lucas-doggiehood/issues/807))
- [ ] Lots render the textured lawn ([#808](https://github.com/derekwinters/lucas-doggiehood/issues/808)): one lawn plane per tile, later unlocks included, flush with the paving and up to the fence posts, stripes at strength 0 (built; ticked once the lawn is checked at the game camera on a device)
- [x] Roads render with the Blender road kit; widths, sidewalk offsets, crosswalks and truck paths unchanged ([#809](https://github.com/derekwinters/lucas-doggiehood/issues/809))
- [ ] Sidewalks, walkways and driveways render with the approved surfaces; a driveway adds no walk-network edge ([#810](https://github.com/derekwinters/lucas-doggiehood/issues/810))
- [ ] Yard trees render the textured models at the lot layout's tree spots; no street trees ([#811](https://github.com/derekwinters/lucas-doggiehood/issues/811))
- [ ] The six in-use props are placed by the rules above, lamps unlit ([#812](https://github.com/derekwinters/lucas-doggiehood/issues/812)) (built; ticked once a screenshot at the game camera is checked against the review renders)
- [x] Fences build from the Blender pieces ([#813](https://github.com/derekwinters/lucas-doggiehood/issues/813))
- [x] Backyard pool models (round and oval) committed as source, renders approved by Derek ([#741](https://github.com/derekwinters/lucas-doggiehood/issues/741))
- [x] Pools render the model the lot layout picked, with the layout clearing each model's footprint ([#926](https://github.com/derekwinters/lucas-doggiehood/issues/926))
- [ ] Every invariant on this page has a test that enforces it, including that no reference-only model is under `Assets/`
