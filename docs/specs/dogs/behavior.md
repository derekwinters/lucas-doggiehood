<!-- store: headline -->

# Dog Behavior

*Epic: [#3](https://github.com/derekwinters/lucas-doggiehood/issues/3)*

## Movement

Dogs wander/patrol the streets and are visibly roaming the neighborhood; the player can approach and interact with them. ([#8](https://github.com/derekwinters/lucas-doggiehood/issues/8)) Wander spans the **whole unlocked map**, not just the starting intersection: it is a node-to-node random walk over the sidewalk/crosswalk [walk network](../world/sidewalks.md), which derives its roads from the live multi-tile `Map`, so once a zone is unlocked dogs explore its sidewalks too — already-spawned dogs pick up the new tiles without re-spawning ([#398](https://github.com/derekwinters/lucas-doggiehood/issues/398)). **Wander now depends on the dog's own house ([#430](https://github.com/derekwinters/lucas-doggiehood/issues/430)):** `WanderBehavior` carries the dog's `HouseId`, and a house's front walkway is a wander candidate *only* for that house's own resident dog — so a dog may step onto its own walkway, while every other dog keeps excluding all front walkways and never detours onto a neighbor's lot. Wander itself still never enters a house or a back yard; a dog gets into its own back yard only on a [back-yard trip](#going-into-the-back-yard) ([#937](https://github.com/derekwinters/lucas-doggiehood/issues/937)).

Some dogs are placed inside houses rather than out on the street, visible looking out through a window, rather than roaming. ([#9](https://github.com/derekwinters/lucas-doggiehood/issues/9))

### Movement conveys personality

Rather than giving every personality its own animation set, mood is conveyed through **how a dog walks** ([#89](https://github.com/derekwinters/lucas-doggiehood/issues/89)):

- **Excited**: fast walking speed, long straight stretches down a street before turning — covers real distance rather than pacing back and forth.
- **Grumpy/sad**: slow walking speed, turns almost every step — shuffles around a small area. *(Deferred past v1.0 — see below.)*

Other personalities (Brave, Shy, Adventurous, Athletic) can get their own speed/turn-pattern combinations later using the same system.

**v1.0 scope**: only the general speed/turn-pattern system needs to exist. **Excited** is the one pattern to actually implement for the first complete release. Grumpy's distinct movement pattern is deferred — Grumpy remains a valid personality for dialogue/flavor (Pepper is Grumpy, see [Dog Roster & Names](roster-names.md)), it just won't have distinct movement behavior yet.

### Quest-related movement

When a dog's "buy me X" request is accepted, the dog walks home at a medium speed — routing over the [walk network](../world/sidewalks.md) if it isn't already there ([#106](https://github.com/derekwinters/lucas-doggiehood/issues/106)) — then sits and waits (see [animation](#animations)) until the delivery truck arrives. See [Quest Content](../quests/quest-content.md).

During this scripted walk home the dog **turns to face the direction it is walking before each step** — the same turn-then-move feel as ordinary wander — rather than sliding home backwards. While the delivery is in flight (walking home *and* sitting waiting for the truck) the dog does **not** free-roam wander: the scripted walk owns its movement, so wander and the walk-home leg never fight over the dog's position ([#470](https://github.com/derekwinters/lucas-doggiehood/issues/470)).

**Invariant — a dog never reports "arrived home" anywhere but its own front door** ([#677](https://github.com/derekwinters/lucas-doggiehood/issues/677)). Sitting in the waiting pose *means* "I am at my door waiting for my delivery", so it is only ever entered at that door — the lot-side node of the dog's own house's front walkway. A dog is never sat down wherever its route happened to end, and a walk home that can't be planned is never resolved by pretending the dog arrived. The route is what carries the guarantee: it is planned over the **live** walk network and may end at that door or fail, never at a substitute destination (see [Sidewalks & Walk Network § Walking home](../world/sidewalks.md#walking-home-routes-over-the-network) for the routing rule and the "never leaves the walk network" invariant that governs the legs in between).

**A dog is never left waiting forever** ([#677](https://github.com/derekwinters/lucas-doggiehood/issues/677)). The waiting pose has exactly one exit — the delivery — so if that delivery cannot be carried out (no route home, no drivable road route to the door) it resolves *safely* instead of hanging: the item the player already paid for still arrives, and the dog is handed straight back to wander. See [Quest Content](../quests/quest-content.md).

> **How the spec is changing ([#677](https://github.com/derekwinters/lucas-doggiehood/issues/677)).** It used to say only that the dog "walks home at a medium speed, then sits and waits" — an outcome, with nothing said about *where* sitting is allowed → it now says the waiting pose belongs to the dog's own front door and nowhere else, and that a delivery which can't happen releases the dog rather than leaving it there → because a route planned on the wrong network ended on a sidewalk in the middle of the street, and the dog dutifully "arrived" and sat down there, waiting for a truck that could never be dispatched. Both halves of the old wording were satisfied by that bug.

### Yielding at road crossings

A vehicle and a dog never occupy the same point on a crosswalk — collisions are resolved by yielding, never by driving through ([#546](https://github.com/derekwinters/lucas-doggiehood/issues/546)). Right-of-way is **first-come**: the first occupant to arrive at a given crosswalk claims it exclusively, and whichever arrives **second waits** at its own boundary until the first has fully crossed and released it.

- A **dog** arrives when its wander step's next hop is that `Crosswalk` edge, stepping off the curb. If a vehicle already holds the crosswalk, the dog **holds at its curb node** and does not advance, re-checking each frame until the claim releases, then crosses.
- A **vehicle** arrives when its **front** reaches the near edge of that crosswalk's road span. If a dog already holds it, the vehicle **stops short of the near edge** rather than driving through — far enough back that its **whole body**, not just its centre, stays clear of the crosswalk band — resuming once the dog clears the far edge. Symmetrically, it **releases the band only once its whole body is off it**: the claim is held until the vehicle's **tail**, not its centre, has passed the far edge.

    At an **intersection** a vehicle does not arrive at one band at a time — it arrives at the whole crossing at once (see *Crossing a whole intersection* below).

    A vehicle is measured at its **leading edge, not its pivot** ([#639](https://github.com/derekwinters/lucas-doggiehood/issues/639)). A vehicle's position is the **centre** of its body, so stopping *that* at the near edge left the front half of a delivery truck overhanging the stripes and clipping the dogs crossing them. The stop boundary is therefore set back by the vehicle's own **pivot-to-front-bumper distance (half its body length) plus a small stop gap**, so it comes to rest with visible daylight between its bumper and the stripes. The setback is the **vehicle's** property, not the crossing's: `RoadCrossingTraversal` takes it as a parameter defaulting to **0**, so the rule stays generic over occupants — a point occupant (a dog) still stops exactly at the near edge, while `DeliveryTruckView` supplies a value derived from the truck's **measured body length** (its kit model's bounds at `ModelScale`, or the graybox footprint). This only changes where a vehicle stops when it is **blocked**; a vehicle facing a clear crosswalk still claims it and drives all the way through.

    A vehicle is likewise measured at its **trailing edge, not its pivot, on the way OUT** ([#658](https://github.com/derekwinters/lucas-doggiehood/issues/658)). The same pivot-is-the-centre problem mirrored on the release side: handing the claim back the moment the *centre* passed the far edge let a waiting dog step onto a band the vehicle's whole **back half** was still sitting on, and it got clipped from behind. The claim is therefore held until the vehicle's **pivot-to-tail distance (half its body length)** has cleared the far edge. Like the front setback this is the **vehicle's** property — `RoadCrossingTraversal` takes a `rearSetback` next to the `frontSetback`, also defaulting to **0**, so a point occupant (a dog) still releases at exactly the far edge and the rule stays generic over occupants. There is **no stop gap on this side**: the visible daylight is wanted where a vehicle *comes to rest*, not where it drives away, so `rs = bodyLength/2` while `fs = bodyLength/2 + stopGap`.

    **A vehicle must fit between an intersection's two crosswalk bands** ([#660](https://github.com/derekwinters/lucas-doggiehood/issues/660)). Because the setbacks above are measured from the vehicle's ends, they consume real road, and both have to fit in the clear roadway between the two bands an intersection straddles itself with:

    ```
    frontSetback + rearSetback  <  crosswalkSpacing − CrosswalkWidth  =  9.5 − 3  =  6.5 m
    ```

    Substituting `fs = bodyLength/2 + stopGap` and `rs = bodyLength/2` reduces this to a plain bound on the vehicle itself: **`bodyLength < 6.0 m`**. A vehicle longer than that necessarily holds **both** of an intersection's crosswalks at once, and once two claims can be held simultaneously, two **oncoming** vehicles acquire them in opposite order and wedge permanently — a lock-ordering cycle that also freezes any dog waiting to cross, unrecoverable without a restart. This was proven empirically on [#658](https://github.com/derekwinters/lucas-doggiehood/issues/658): at the delivery truck's original `ModelScale = 3` the body was 9.75 m and the setbacks summed to 10.25 m against the 6.5 m gap, so adding the rear setback deadlocked the game and had to be reverted.

    The truck's scale is therefore **bounded by this constraint, not chosen freely for looks**: `ModelScale` was lowered to **1.5** (body 4.875 m, setbacks 2.9375 + 2.4375 = 5.375 m, **1.125 m of margin**), which was preferred over changing the [#546](https://github.com/derekwinters/lucas-doggiehood/issues/546) right-of-way model because it needs no new rule — if the vehicle fits, the front and rear setbacks simply compose. Since [#930](https://github.com/derekwinters/lucas-doggiehood/issues/930) the truck is our own Blender model built at that same 4.875 × 2.25 m footprint, and since [#1027](https://github.com/derekwinters/lucas-doggiehood/issues/1027) Core states it as the truck's own `BodyLength` and `BodyWidth` rather than the retired Kenney model's import size × `ModelScale`. The rule lives in Core as `DeliveryTruckFootprint` (the body length, both setback derivations, and the budget, all derived from the locked `WorldDimensions` road constants) and is **pinned by Core tests**, so a later scale or road-layout change fails CI loudly instead of wedging the game at runtime — it is deliberately not left as a comment, which is how it was missed the first time.

    With that bound satisfied, the two setbacks **do** compose, and the rear setback shipped on [#658](https://github.com/derekwinters/lucas-doggiehood/issues/658). The deadlock condition is checked directly by a Core simulation of the case that failed before — **two oncoming vehicles** on one road, acquiring the intersection's two bands in opposite order. At the shipped geometry both complete their routes; sweeping the rear setback upward, the pair first wedges at **3.5626 → 3.5627 m**, against the algebraic threshold `clearGap − fs = 6.5 − 2.9375 = 3.5625 m` (the extra ten-thousandth is the traversal's float epsilon). The truck uses **2.4375 m**, so the shipped margin is **1.125 m** — the figure the `ModelScale` choice was sized for. Note that a *single* vehicle can never deadlock against itself (a blocked vehicle at its stop boundary has already released the band behind it), so the two-vehicle case is the one worth pinning; a one-truck test passes either way.

#### Crossing a whole intersection ([#673](https://github.com/derekwinters/lucas-doggiehood/issues/673))

A four-way puts **two** crosswalk bands across the road a vehicle is driving — one either side of the box — and a turning vehicle crosses one band on the way in and a *different road's* band on the way out. Treating each band as its own claim is what produced the "don't block the box" bug: the truck drove to the centre of the intersection, turned, and only then looked at the crosswalk ahead of it. A dog held it, so the truck stopped dead in the middle of the crossing — and, because reaching the turn point had released the leg it just finished, it sat there holding nothing at all.

Right-of-way is therefore scoped to the **manoeuvre**: every band between the vehicle and the far side of the intersection.

**Invariant — a vehicle does not enter an intersection until the entire manoeuvre through it is clear.** It takes every band of the crossing or none of them, before its bumper reaches the first. **A vehicle never comes to rest inside the intersection box** — it is either fully behind the first band or fully through. **Claims for one manoeuvre are all-or-nothing**: a denied vehicle holds nothing (so a dog may still take the band it was refused), and it holds what it has until its **tail** clears the manoeuvre's **final** band, then releases the set together.

*Derek's call (2026-08-07):* **"if the vehicle can't cross the intersection cleanly, it stops before entering"** — one rule for turns **and** straight runs. A straight pass through a four-way is the same two-band manoeuvre a turn is, so no code path anywhere asks "is this a turn?". The cost is accepted: vehicles wait behind intersections somewhat more often than they used to, including on straight runs that worked fine before.

Two consequences worth stating. **No deadlock:** all-or-nothing acquisition with release-on-failure removes hold-and-wait, so two vehicles can never each own half a crossing and wait on the other. **No livelock:** bands are attempted in one **global order** keyed on band identity, so two vehicles whose manoeuvres overlap always contend in the same sequence and one wins outright, rather than both rolling back and retrying in step. This is also what turns the [#660](https://github.com/derekwinters/lucas-doggiehood/issues/660) vehicle-length bound from the *only* thing preventing a permanent wedge into a belt-and-braces geometry rule.

This is a **generic** rule, not a truck-only hack: the claim is keyed per crosswalk segment and shared by every current and future vehicle. Since [#599](https://github.com/derekwinters/lucas-doggiehood/issues/599) the delivery truck routes over the **live multi-tile road network** — entering off-map, turning at intersections, and leaving by another road edge — so a vehicle that turns across an intersection is the real case, not an anticipated one. Because a route's waypoints are road junctions, crossing an intersection is **always two legs meeting at its centre**, which is precisely why a per-leg claim could never see a whole crossing. The mechanism lives in Core (`RoadCrossingGate` — a first-come claim/release gate on each crosswalk `WalkEdge`; `RoadManoeuvre` — one intersection crossing as a single all-or-nothing claim; `RouteManoeuvres` — the manoeuvres a route contains, resolved once and **shared by both legs** of each crossing; `RoadCrossingTraversal` — the vehicle side in along-road coordinates, per leg); the thin Unity views (`DogView`, `DeliveryTruckView`) only convert positions and move. The minimal pairwise vehicle↔dog check per crosswalk is the whole scope; dog-vs-dog queuing over a shared crosswalk is explicitly out of scope (dogs already don't block each other). See the delivery-truck note in [Quest Content](../quests/quest-content.md) and the [walk network](../world/sidewalks.md).

> **How the spec is changing ([#673](https://github.com/derekwinters/lucas-doggiehood/issues/673)).** It used to say each leg of a route carries its **own** `RoadCrossingTraversal` and each crosswalk a vehicle drives over is **one independent claim** → it now says every band of one intersection crossing is a single all-or-nothing **manoeuvre**, acquired before the vehicle enters and released only when its tail is out the far side → because a turn is two legs, so per-leg right-of-way never asked "can I get all the way through?" and let the truck strand itself in the middle of the box. A one-band crossing (a Tee's lone arm) is unchanged: it was already its own whole manoeuvre.

**Vehicle↔vehicle: car-following on shared roads** ([#600](https://github.com/derekwinters/lucas-doggiehood/issues/600)). Because off-map entry ([#599](https://github.com/derekwinters/lucas-doggiehood/issues/599)) lengthens each drive, two "buy me something" deliveries can be in flight at once, so the driving system owns **multiple** active trucks that must not collide with **each other** as well as with dogs. At a crosswalk this is already covered — the same first-come `RoadCrossingGate` is generic over occupants, so a second truck reaching a crosswalk a first truck holds simply **waits**, exactly as a dog would. The gate only arbitrates the *crosswalk claim*, though; it does nothing to stop a following truck driving up into a stopped leader's body on the **approach**. So along the open road a separate **1-D car-following** rule keeps trucks apart:

- **Gap** — a follower never advances closer than **one car length** behind the truck ahead of it on the same road span (Derek, 2026-08-05).
- **Start-up delay** — when a stopped leader begins to move, the follower waits **one second** before it starts moving too, modelling a driver's reaction time (Derek, 2026-08-05).
- **Single file** — one lane per road span in each direction; no passing or lane-changing (this is not a traffic sim). A truck is constrained only by the nearest truck ahead of it on its own segment driving the same way; trucks on other segments, or oncoming, don't constrain it. Since [#672](https://github.com/derekwinters/lucas-doggiehood/issues/672) those two lanes are **physically** separated — each direction drives its own half of the road (see [Sidewalks & Walk Network § Lanes](../world/sidewalks.md#lanes-672)) — so an oncoming truck is not just excluded by rule, it is beside the follower rather than in front of it.

The following rule **composes under** the crosswalk gate: it keeps the follower physically behind a stopped leader on the approach, and once the leader releases the crosswalk and pulls away, the follower closes the gap (after its one-second delay) and then claims the crosswalk itself. Like the crosswalk rule, the decision lives in Core (`CarFollowing` for the gap + start-up delay in along-road coordinates; `RoadTraffic` picks each follower's immediate leader), and the owning `QuestDirector` holds the **set** of active trucks and feeds each follower its leader's position every tick — the `DeliveryTruckView` only converts positions and drives.

### Going into the back yard

> **How the spec is changing ([#937](https://github.com/derekwinters/lucas-doggiehood/issues/937)).** It used to say dogs entering the house or reaching the back yard was out of scope → it now says a dog can go into its own back yard, through its own house, and back → because swimming in the pool ([#921](https://github.com/derekwinters/lucas-doggiehood/issues/921)), playing with delivered toys ([#929](https://github.com/derekwinters/lucas-doggiehood/issues/929)) and back-yard play ([#180](https://github.com/derekwinters/lucas-doggiehood/issues/180)) all need a dog in its back yard, and Derek described the route on #180: go back to the house, go through it, then enter the back yard.

A **back-yard trip** (`BackYardTrip`, in Core) takes a dog from wherever it is to a target in its own back yard and back again:

1. It walks the walk network to its own front door (the same route as the [walk home](#movement), `WalkHomeRoute`).
2. It fades out at the door and spends a short beat inside the house.
3. It fades in at its house's fixed back-door spot ([World: back door and yard path](../world/world.md#back-door-and-yard-path)).
4. It walks the yard path to its target, clear of the house, the fence and yard objects.
5. Leaving is the same in reverse: back along the yard path, fade out at the back door, a beat inside, fade in at the front door. The dog is then back on the street and wanders from its walkway as usual.

The trip either waits at the target until the feature that sent the dog says it is done, or comes back by itself after a dwell time the caller sets. While a dog is on a trip it does not wander and does not set off to rest; the trip alone moves it. Nothing about a trip is saved: a dog loaded mid-trip starts back on the sidewalks.

| Constant | Value | Meaning |
|---|---|---|
| `BackYardTrip.FadeSeconds` | `0.5` | How long a dog takes to fade out or in at a door |
| `BackYardTrip.InHouseSeconds` | `1.5` | The beat a dog spends inside the house between doors |
| `DogView.DebugYardDwellSeconds` | `5` | How long the debug hook leaves a dog in its yard |

[Swimming in the pool](#swimming-in-the-pool) ([#921](https://github.com/derekwinters/lucas-doggiehood/issues/921)) is the first feature that sends a dog on a trip; the others will follow. A debug-only hook (the dog's **Debug: send into back yard** context menu in the Unity Editor) sends a dog toward the middle of its back yard.

The fade is shown by the dog shrinking away where it stands, and its renderers switching off while it is inside. The breed models' glTF materials have no transparent mode set up in the built-in render pipeline, so a true see-through fade is left for when the render-pipeline choice is settled.

**Invariant — a dog only ever enters its own house and its own back yard** ([#937](https://github.com/derekwinters/lucas-doggiehood/issues/937)). It goes in at its own front door, comes out at its own back door, and its yard path never leaves its own back yard (see [World](../world/world.md#back-door-and-yard-path)).

**Invariant — a dog in the house or the back yard can always get back to the neighbourhood** ([#937](https://github.com/derekwinters/lucas-doggiehood/issues/937), the "a dog is never left waiting forever" rule from [#677](https://github.com/derekwinters/lucas-doggiehood/issues/677)). If no yard path to the target can be planned, the dog comes back out of its front door instead of into the yard, rather than getting stuck.

### Swimming in the pool

> **How the spec is changing ([#921](https://github.com/derekwinters/lucas-doggiehood/issues/921)).** It used to say nothing in the game sends a dog into its back yard yet, and that #921 would use the Run, TailWag and PlayBow clips → it now says a dog with a pool goes swimming on its own, through its back yard, and plays the kit's Swim and Shake clips (Run, TailWag and PlayBow still wait for [#929](https://github.com/derekwinters/lucas-doggiehood/issues/929)) → because Derek asked for dogs to swim in their pools and shake dry afterwards, and the plan he approved on #921 uses the two new clips.

A dog whose own house has a delivered [pool](../world/world.md#backyard-pool) goes for a swim in it now and then, on its own, with no player tap:

1. **When.** Swimming shares the autonomous scheduler with resting on a comfort item ([Decorations](../decorations.md)): every rest tick an eligible dog rolls once against `RestBehavior.RestChancePerTick`, and on a hit it goes to rest, to swim or, since [#929](https://github.com/derekwinters/lucas-doggiehood/issues/929), to [play with a toy](#playing-with-toys). A dog that could do more than one picks one of them at even odds, so it does only one at a time (`AutonomousActivities.Choose`).
2. **Who.** Only an adult dog of the house with the pool, in that pool (`SwimBehavior.CanSwim`). Puppies don't swim for now: a puppy's head would sit below the rim. A dog that is walking home for a delivery, sitting waiting for the truck, resting, or already away in its back yard does not leave to swim.
3. **Getting there.** It takes a [back-yard trip](#going-into-the-back-yard) to a **rim spot** on the lawn beside its pool (`PoolSwim.RimSpots`): the point just outside the rim nearest to where the dog approaches from (its back door), measured to the pool's outline, out far enough that the dog standing there, facing either way, clears the wall, and that the yard path can reach it. When the yard path cannot reach that spot, the next ones round the outline are tried, alternating either side of it. Dogs don't use the pool's steps. It never teleports into the water.
4. **Swim.** It hops in over the rim (a short tween, no clip of its own; it holds Idle), and paddles one slow loop in **Swim** for `PoolSwim.SwimSeconds`, with the kit's Swim water line on the water surface, so its body is partly under the water and its head above it. The loop follows the water's outline ([World → Backyard pool](../world/world.md#backyard-pool): a rounded rectangle, of which the round pool is the special case), inset by the round pool's rule, the same margin as before: the loop's ends are circles as wide as the water's short side allows, sized so that facing along the loop the dog's nose and tail tip stay `WallMargin` inside the water, joined by straight runs along the long sides. In the round pool that is the circle it always swam.
5. **Get out.** It hops back out over the rim onto the rim spot where it got in, now **wet**.
6. **Shake.** It plays the one-shot **Shake** clip on the spot, which dries it, then walks back along the yard path and home through its house as usual.

While a dog is wet its coat reads slightly darker and glossier (`WetCoat`: a change to its own fur material's colour and smoothness, not a new texture, so it works on every coat of every breed). A small splash goes up where it lands in the water and a burst of droplets flies off on the shake. There is no sound yet ([#16](https://github.com/derekwinters/lucas-doggiehood/issues/16)). The wet look and the effects are first-pass figures for Derek and Lucas to tune.

**Nothing is saved.** Swimming and wetness are transient (`PoolVisit`, `PoolSwim`): a dog loaded mid-swim starts back on the sidewalks, dry, and there is no `SaveCodec` change.

| Constant | Value | Meaning |
|---|---|---|
| `PoolSwim.HopSeconds` | `0.6` | How long a hop in or out takes |
| `PoolSwim.SwimSeconds` | `10` | How long the dog swims |
| `PoolSwim.SwimLaps` | `1` | Slow loops per swim; whole laps, so it gets out where it got in |
| `PoolSwim.ShakeSeconds` | `1` | The shake: the kit's Shake clip |
| `PoolSwim.WallMargin` | `0.05` | Room (m) the dog keeps from the shell wall |
| `PoolSwim.RimClearance` | `0.1` | How far (m) above the rim a hopping dog's paws pass |
| `WetCoat.Darkening` | `0.7` | A wet coat's colour, times the dry colour |
| `WetCoat.GlossGain` | `0.5` | How far a wet coat's smoothness moves toward fully glossy |

**Invariant — a dog is never wet unless it just left its pool, and a dog that leaves its pool always shakes before it does anything else** ([#921](https://github.com/derekwinters/lucas-doggiehood/issues/921)). It is wet exactly from the hop out until its shake ends, and the shake always follows the hop out, before the walk home.

**Invariant — a swimming dog stays inside its pool's water, and passes over the shell wall only above the rim** ([#921](https://github.com/derekwinters/lucas-doggiehood/issues/921)). The whole dog, from nose to tail tip (`DogSwimBodies`, measured from each breed's model), is checked: while it swims it loops so that, facing along the loop, both ends stay `WallMargin` inside the water, and on a hop it is lifted over the rim whenever any part of it is above the wall. The hop travels and turns first and drops into the water last (and the other way round coming out), because a big dog only fits a pool's water once it is facing along its loop. A breed too long for a pool's water (across its short side), or that would float below its floor, does not swim in it (`PoolSwim.Fits`); every breed fits both pool models. The water and the wall are the drawn model's own ([#926](https://github.com/derekwinters/lucas-doggiehood/issues/926)): the water is its rounded-rectangle outline and the wall is that outline pushed out by the model's wall and lip.

> **How the spec is changing ([#926](https://github.com/derekwinters/lucas-doggiehood/issues/926)).** It used to say the dog swims one slow circle in the graybox pool's round water, and gets in at the first of 16 spots round a circle, starting with the one facing the back door → it now says the water is the drawn model's (a rounded rectangle; the round pool is the special case), the dog paddles a loop that follows that outline with the round pool's margin, and gets in at the point just outside the rim nearest its back door, measured to the outline, trying the next spots round the outline when that one cannot be reached → because the real pools are 5 m round and 6 × 3 m oval, and the dogs have to swim in the pool that is drawn.

### Playing with toys

> **How the spec is changing (#929).** It used to say the autonomous scheduler picks between resting and swimming, and nothing a dog was given could be played with → it now says a dog whose house owns a delivered toy, ball or chew bone also goes into its back yard now and then to play with one, on the same roll → because Derek wants what you send the dogs to show up in the world along with what they do with it.

A dog whose own house owns a delivered toy, ball or chew bone ([World → Delivered toys](../world/world.md#delivered-toys)) goes and plays with one now and then, on its own:

1. **When.** On the shared autonomous roll ([Swimming in the pool](#swimming-in-the-pool), `AutonomousActivities.Choose`): play is one more activity the roll can pick, at even odds with the others the dog can do.
2. **Who.** Any dog of the house that is free to wander, **puppies included**: the same rule as resting on a comfort item (`PlayBehavior.CanPlay`). Never a dog with a quest (offered or accepted), one walking home for or waiting on a delivery, or one already resting or away in its back yard. Housemates share the house's toys: a dog may play with a toy another dog of its house asked for, and the toy still shows its owner's design and colour.
3. **Which toy.** One of the house's toys that is showing in the yard (not one still waiting out its parcel's beat), picked at random.
4. **Getting there.** A [back-yard trip](#going-into-the-back-yard) to a **play spot** beside the toy: on the lawn, facing the toy, its nose `ToyVisit.NoseGap` short of the toy's centre. The first spot tried is the one on the toy's back-door side; when the yard path cannot reach it, the next ones round the toy are tried, alternating either side (`ToyVisit.PlaySpotCandidates`). If none can be reached there is no visit.
5. **Play.** It faces the toy and plays for `ToyVisit.PlaySeconds`: a **PlayBow** then **TailWag** at the toy or the ball, sitting (**SitDown**, then **SitIdle**) beside the chew bone. Then it walks back and home through its house as usual.

**Toys stay put.** A dog never carries a toy away, so a toy's spot never changes. **Nothing is saved**: a dog loaded mid-play starts back on the sidewalks (`ToyVisit`).

| Constant | Value | Meaning |
|---|---|---|
| `ToyVisit.PlaySeconds` | `5` | How long the dog plays at the toy |
| `ToyVisit.NoseGap` | `0.15` | How far (m) the dog's nose stays short of the toy's centre |
| `ToyVisit.PlaySpotCandidates` | `8` | How many spots round the toy are tried |

**Invariant — a dog only plays with its own house's toys, in its own back yard** (the [#937](https://github.com/derekwinters/lucas-doggiehood/issues/937) rule). It never plays while it has a quest.

### Resting on the patio

A dog whose house has a comfort item rests on it now and then, on the same autonomous roll ([#967](https://github.com/derekwinters/lucas-doggiehood/issues/967)). The item is on the patio, so the dog takes a [back-yard trip](#going-into-the-back-yard) to the comfort approach just off the patio, steps onto the pavers to the item, lies down on its rest spot (**Rest**: LieDown, then LieIdle) for `RestVisit.RestSeconds`, then steps back off and goes home through its house. Who may go is the play rule: a dog free to wander with no quest (`RestBehavior.CanRest`). A dog on a rest visit is not handed a quest until it is back out front, so a quest walk never starts from the back yard. Nothing is saved: a dog loaded mid-rest starts back on the sidewalks. The details are in [Decorations](../decorations.md#v10-category-comfort-items).

> **How the spec is changing (#967).** Resting used to be a walk over the walk network to a spot beside the house, lying there until something else moved the dog → it is now a back-yard trip to the patio with a fixed rest time, then home → because comfort items moved to the patio and Derek decided rest ends on its own like swimming and play.

## Population

Across the 4 starting houses: most houses have a parent dog + puppy, some houses have just one dog, and some have 2-3 dogs. This variety sets up quests like "lost my puppy" naturally. ([#34](https://github.com/derekwinters/lucas-doggiehood/issues/34)) See [Dog Roster & Names](roster-names.md) for the actual starting cast.

New houses (v0.4 expansion) start empty and dogs move in gradually over time — see [Neighborhood Expansion](../expansion.md).

## Breeds & personality

Every breed renders with **its own Blender model** ([#922](https://github.com/derekwinters/lucas-doggiehood/issues/922)): the approved breeds built by the dog kit (`art-source/blender/dogs/`), which are the eight starting breeds and the Dalmatian ([#936](https://github.com/derekwinters/lucas-doggiehood/issues/936), art in [#1029](https://github.com/derekwinters/lucas-doggiehood/issues/1029)), each with its coats, its LOD1 and LOD2 models and the kit's motion clips. `DogView` builds the dog's breed model in its saved coat; the lost puppy ([Quest Content](../quests/quest-content.md)) and the [dog profile](../ui/dog-profile.md) portrait use the same model. The Core `DogModelCatalog` maps a `Breed` to its model folder and a saved `CoatColor` to the breed's own coats (the Labrador's Default is yellow and its Dark is chocolate; a coat a breed doesn't have shows as its Default). The kit's Kenney Cube Pets placeholder is retired.

- **Coats.** A dog that **moves in** rolls one of its own breed's coats, deterministically from the move-in seed, and keeps it in the saved `Dog.Coat` (no save-format change), so it never changes. A breed with one coat (the French Bulldog, and the Dalmatian with its one black-spotted coat, the same spot layout on every Dalmatian) always gets Default. [Easter-egg dogs](roster-names.md#easter-egg-dogs) keep their fixed coats, and the starting cast keeps Default.
- **Toy and ball.** Each dog has **one toy design** (of the five from [#332](https://github.com/derekwinters/lucas-doggiehood/issues/332)) and **one ball colour** (of the six from [#333](https://github.com/derekwinters/lucas-doggiehood/issues/333)), kept for good. They are derived from the dog's name (Core `PlayItemModels`), so they need no saved field and are the same after every relaunch; the lost toy or ball it asks you to find shows them ([Quest Content → How the item renders](../quests/quest-content.md), [#928](https://github.com/derekwinters/lucas-doggiehood/issues/928)).
- **Sizes.** The breeds are built at their real relative sizes; in the game the range is compressed so a small dog stays easy to see and tap (Derek, 2026-11-26: *"Tiny chihuahua won't be easy to play."*). Each breed's built back height is mapped linearly onto the range from 80% of the tallest breed's height up to the tallest's, so the tallest (the German Shepherd) stays as built, the Labrador and Golden stay about as built, and the Chihuahua grows about 1.8×. A puppy is **0.55** of its own breed's adult. The scale is the Core `DogSizes` table, and the 80% ratio is its one tunable (`DogSizes.MinHeightRatio`).
- **Detail.** A dog shows its full model, its LOD1 or its LOD2 by its **height on screen**, at the switch points in [Art Style → Level of detail](../world/art-style.md#level-of-detail-on-zoom-out) (below 35 px LOD1, below 12 px LOD2), so a small breed or a puppy simplifies sooner than a tall breed at the same zoom. A dog is never hidden by level of detail, and its one tap collider fits its full model at every level. Off screen its Animators stop updating (Unity's standard culling), but its clip time is kept by its rig, so nothing it does depends on being seen ([#975](https://github.com/derekwinters/lucas-doggiehood/issues/975)).

> **How the spec is changing ([#975](https://github.com/derekwinters/lucas-doggiehood/issues/975)).** It used to say a dog shows its low-detail model whenever the camera is zoomed out past the default view, and its full model otherwise → it now says a dog picks among three levels by its own on-screen height, like every other world model → because one zoom cut-off treated a Chihuahua puppy and a German Shepherd the same, and the switch points were already set by on-screen height for the whole world.

**Invariant — dog sizes keep their breed order, and the smallest adult breed is never less than 80% of the tallest's height.** A Core test (`DogSizesTests`) checks every pair of breeds keeps its built order and the shortest adult is at least 80% of the tallest.

Breed still gives each dog a clear identity through its name, coat, and personality. ([#35](https://github.com/derekwinters/lucas-doggiehood/issues/35), [#166](https://github.com/derekwinters/lucas-doggiehood/issues/166))

> **How the spec is changing ([#922](https://github.com/derekwinters/lucas-doggiehood/issues/922)).** It used to say breed was a data attribute only, not a distinct mesh: every dog rendered the same Kenney Cube Pets model, told apart by a coat tint, and only easter-egg dogs had a non-default coat → it now says every breed renders its own Blender model and motion clips, every dog that moves in rolls one of its breed's coats, and breed sizes are compressed so the smallest adult is at least 80% of the tallest → because all eight breeds now have approved models and clips, and Derek chose coat variety and a squeezed size range so small dogs stay easy to play.

Every dog has a defined personality trait that colors its dialogue tone and the kinds of quests it gives. ([#36](https://github.com/derekwinters/lucas-doggiehood/issues/36))

**Personality types**: Brave, Adventurous, Shy, Excited, Grumpy, Athletic.

## Scope

Dogs are the only interactable characters for v1.0 — no cats, mail carriers, squirrels, or other animals/people. Scope is limited to dogs and their houses; other characters can be revisited in future expansions. ([#37](https://github.com/derekwinters/lucas-doggiehood/issues/37))

## Animations

Full animation/pose list — see [#66](https://github.com/derekwinters/lucas-doggiehood/issues/66) for the source issue:

| Pose | When it's used | Clips ([#922](https://github.com/derekwinters/lucas-doggiehood/issues/922)) |
|---|---|---|
| Idle/wander | Base walking state; speed/turn-pattern varies by personality (see above) | **Walk** while moving, at a playback rate that matches the dog's own speed to its breed's stride at its rendered size, so every mood's gait keeps its feet planted; **Idle** when stopped |
| Rest | Lying down — used when a dog uses a comfort decoration ([Decorations](../decorations.md)) | **LieDown** once, then **LieIdle** ([#933](https://github.com/derekwinters/lucas-doggiehood/issues/933)) |
| Sit | Waiting — used when a dog has walked home after accepting a quest and is waiting for the delivery truck | **SitDown** once, then **SitIdle** |
| Window-watching | Dogs placed inside houses, looking out a window | **Idle** |
| Swim | Paddling a slow circle in its own pool ([Swimming in the pool](#swimming-in-the-pool)) | **Swim** (loops); **Idle** through the hops over the rim ([#921](https://github.com/derekwinters/lucas-doggiehood/issues/921)) |
| Shake | Shaking dry on the lawn just after leaving its pool | **Shake** once ([#921](https://github.com/derekwinters/lucas-doggiehood/issues/921)) |

| Play | Playing beside a delivered toy in its back yard ([Playing with toys](#playing-with-toys)) | **PlayBow** once, then **TailWag**, at the toy or ball; **SitDown** once, then **SitIdle**, beside the chew bone ([#929](https://github.com/derekwinters/lucas-doggiehood/issues/929)) |

The mapping is the Core `DogClips.Select`, `DogClips.ForPoolSwim` at the pool and `DogClips.ForToyPlay` at a toy; the clips pose the dog, so the body itself is never tipped. The kit's **Run** clip is imported and named in `DogClip`, but no state plays it yet.

> **How the spec is changing (#929).** It used to say Run, TailWag and PlayBow were imported but unplayed, waiting for #929 → it now says a dog playing with its ball or toy plays PlayBow then TailWag, and one beside its chew bone sits; Run is still unplayed → because Derek's plan for #929 uses only the existing clips, and a chase or a carry is left for a later kit issue.

No separate animation is needed for: conversation start (the speech bubble appearing is the only signal — see [Conversation System](../quests/conversation-system.md)), happiness reactions beyond rest/idle, or the delivery truck's arrival (the truck is the actor, not the dog).

## Build checklist

- [ ] Dogs wander streets at a base walking speed and can be tapped/interacted with
- [ ] Some dogs are placed inside houses in a static window-watching pose instead of wandering
- [ ] General speed/turn-pattern movement system exists, with the **Excited** pattern implemented (fast + long straight stretches)
- [ ] Grumpy personality exists for dialogue/flavor purposes but has no distinct movement pattern yet
- [ ] Each dog has a breed (a `Breed`-enum value) and a personality trait
- [x] Each dog renders its own breed's Blender model in its saved coat at its breed's game scale, plays the clip for its state, and shows the low-detail model when zoomed out; a moved-in dog rolls one of its breed's coats, and breed sizes keep their order with the smallest adult at least 80% of the tallest (#922)
- [x] The Dalmatian renders its own model, coat and clips through the same per-breed path, with its built height in `DogSizes` under the size invariant ([#936](https://github.com/derekwinters/lucas-doggiehood/issues/936))
- [ ] Only dogs are interactable in the world — no other animal/person NPCs
- [ ] Rest, sit, idle/wander, and window-watching poses are all implemented
- [x] A dog can go into its own back yard through its own house and back: in at its front door, out at its back-door spot, along a yard path, and the same way in reverse, with named fade and in-house durations; an unplannable yard path sends it back out of its front door, and nothing about the trip is saved ([#937](https://github.com/derekwinters/lucas-doggiehood/issues/937))
- [x] An adult dog whose own house has a pool, on the shared rest/swim roll, goes through its back yard to its own pool, hops in, swims a circle for `SwimSeconds`, hops out, shakes, and goes home; a dog without a pool, a puppy, or a dog walking home for or waiting on a delivery never swims, and never in another dog's pool ([#921](https://github.com/derekwinters/lucas-doggiehood/issues/921))
- [x] A swimming dog stays inside its pool's water every frame, nose to tail tip, passes over the wall only above the rim, and floats with the kit's Swim water line on the water surface ([#921](https://github.com/derekwinters/lucas-doggiehood/issues/921))
- [x] A dog whose house owns a delivered toy, ball or chew bone, on the shared autonomous roll and never while it has a quest, goes through its back yard to a play spot beside one of its house's showing toys, plays PlayBow then TailWag (or sits by the chew bone) for `PlaySeconds`, and goes home; puppies play too, and nothing about it is saved ([#929](https://github.com/derekwinters/lucas-doggiehood/issues/929))
- [ ] A dog is wet only from leaving its pool until its shake ends, always shakes before anything else, and its coat reads darker and glossier meanwhile; a splash and droplets mark getting in and shaking off; nothing about a swim is saved ([#921](https://github.com/derekwinters/lucas-doggiehood/issues/921))
- [ ] Dog walks home and sits after accepting a "buy me X" quest, until the delivery truck arrives
- [x] The dog enters the waiting pose **only at its own front door** — a walk home planned over the live network ends there or fails loudly, every leg of it stays on the walk network (no beeline across yards to reach the route), and a delivery that can't be carried out releases the dog instead of leaving it sitting forever (#677)
- [ ] A vehicle and a dog never occupy the same point on a crosswalk — first-come right-of-way: the second to arrive yields (a dog waits at its curb, a vehicle stops short of the crosswalk's near edge) until the first crosses and releases it (#546). A vehicle yields at its **front bumper**, not its centre: its stop is set back by half its measured body length plus a stop gap, so its whole footprint stays off the band (#639)
- [x] A vehicle **releases a crosswalk at its trailing edge, not its centre** — the claim is held until its pivot-to-tail distance (half its measured body length) has passed the far edge, so a waiting dog is never let onto a band the vehicle's back half is still covering; caller-supplied and defaulting to `0`, so a point occupant is unchanged, with the no-deadlock property pinned by a **two-oncoming-vehicles** Core simulation (#658)
- [x] A vehicle's **front + rear setbacks fit inside the clear gap between an intersection's two crosswalk bands** (`< crosswalkSpacing − CrosswalkWidth`, i.e. body length `< 6.0m`), so it never holds both bands at once and two oncoming vehicles cannot deadlock; the delivery truck's `ModelScale` is bounded by this, and the constraint is pinned by Core tests derived from `WorldDimensions` rather than left as a comment (#660)
- [x] A vehicle **acquires every crosswalk band of an intersection crossing before it enters the first one, all-or-nothing**, and never comes to rest inside the box — one rule for turns and straight runs alike; a denied vehicle holds nothing, and the set is released only once its tail clears the manoeuvre's final band. Bands are attempted in one global order so two contending vehicles cannot livelock (#673)
