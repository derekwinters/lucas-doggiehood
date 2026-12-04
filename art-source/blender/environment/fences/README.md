# Backyard fences (approved reference set, #830; style D #986)

Four backyard fence styles, each built from the same modular pieces so they can be laid along
the five runs `LotFence` traces today without changing that geometry. Derek reviewed the first
three concepts on 2026-11-23 (#806) and approved all three for style and size, and #830 locked them in
here as **source assets only**. Style D, black chain link, was added by
[#986](https://github.com/derekwinters/lucas-doggiehood/issues/986) at the height and top rail
Derek chose on 2026-11-28 (1.22 m, plain top rail). Since [#813](https://github.com/derekwinters/lucas-doggiehood/issues/813)
the game draws these pieces: the one-command export (`art-source/blender/export_all.py`) re-exports
this set and copies each style's panel, line post, corner post and end post (and the privacy and picket
panels' LOD1/LOD2) with the textures they use into `Assets/Art/World/fences/Resources/`
(`export_rules.fence_copy_list()`). The gate leaf is reference only and stays here.

**Which style a lot uses is decided** ([#831](https://github.com/derekwinters/lucas-doggiehood/issues/831)): each
fenced lot picks one of the four styles at random from its seed. The rule is in
[World Art → Fences](../../../../docs/specs/world/world-art.md#fences). Nothing here picks one; Core's
`FenceStyles` does, and Core's `FenceTiling.LayOut` lays the pieces along the runs (#813).

## Files

```
fences/
  dh_fence_tex.py     generates the six texture pairs in textures/ (seeded, numpy + PIL)
  dh_fences.py        the styles, the pieces, and lay_runs() (FenceTiling's compress-to-fit)
  dh_fence_fit.py     the starter corner lot + LotFence runs + the ray-cast clearance check
  fit_check.py        prints the fit check, writes out/fit_check.json
  export_fences.py    20 .gltf + .bin pairs in exports/ plus the panel levels, read-back checks, fences_stats.json
  fence_lods.py       which pieces ship levels of detail, and the level checks (plain Python, #1033)
  render_lods_fences.py  the level review renders (lod-fence-*.png in review/)
  tests/              test_fence_lods.py: the level checks, on plain data and the committed exports
  render_fences.py    review renders to out/, plus self-contained viewer .glb files in out/glb/
  textures/           fence_{cedar,paintwood,rail,wire,chainlink,metal}_{color,normal}.png, each stored once
  exports/            one .gltf per piece, all pointing at ../textures/
  review/             the approved review renders (see below)
```

`review/` holds `fence-compare.png` (the four styles side by side on the ranch lot at the game
camera) and, for each style (`privacy`, `picket`, `splitrail`, `chainlink`), `fence-<style>-lineup.png` (every
piece), `fence-<style>-lot.png` (the ranch at level 4, fenced, at the game camera),
`fence-<style>-connector.png` (the connector meeting the ranch's side wall) and
`fence-<style>-garage.png` (the connector meeting the garage). They are copied unchanged from
`render_fences.py`'s output, with no added metadata.

The script imports the committed street-prop builder and materials (`../street-props`), the
tree modules (`../trees`) and the house kit and `dh_scene.py` (`../..`) by relative path, the
same way the props do. It does not copy them.

## The four styles

| | A. Cedar privacy | B. White picket | C. Split rail + wire | D. Black chain link |
|---|---|---|---|---|
| Height | **1.83 m** board tops (6 ft); posts 1.80 m + cap, corner 1.86 m + cap | **1.07 m** picket points (3.5 ft); posts 1.12 m + pyramid cap | **1.35 m** post tops (today's height); top rail 1.20 m, wire 0.03–1.12 m | **1.22 m** top of the top rail (4 ft); line posts 1.24 m with loop cap, corner and end posts 1.22 m + dome cap (1.25 m); fabric 0.04 m to the rail |
| Look | Vertical dog-eared western red cedar boards, 14 cm, tight gaps, each board a different natural tone | Pointed 7 cm pickets, 6 cm gaps, white exterior paint over visible grain | Three rough split-cedar rails through weathered posts, black vinyl-coated welded wire (50 × 100 mm, 5 mm) on the yard side | Black vinyl-coated round steel: 48 mm line posts, 60 mm corner and end posts, a plain 42 mm top rail; 50 mm diamond chain-link fabric (4.5 mm coated wire) on the outside face |
| From the game camera | A solid wall. It hides the ground and dogs right behind the near runs | Reads as a light outline and keeps the yard fully visible | Reads as a rustic outline; the wire nearly disappears at game distance | Reads as a thin black outline (posts and top rail); the fabric disappears at game distance, like C's wire |
| Panel tris | 376 | 312 | 62 | 18 |
| Line / corner / end post | 24 / 24 / 72 | 28 / 28 / 76 | 10 / 10 / 58 | 56 / 56 / 104 |
| Gate (1.19 m leaf) | 244 | 228 | 98 | 126 |
| Fenced ranch lot (27 panels, 22 line, 4 corner, 2 end posts) | **10,920** | **9,304** | **2,050** | **2,150** |
| Materials | `DH_Fence_cedar`, `DH_Fence_hardware` | `DH_Fence_white_paint`, `DH_Fence_hardware` | `DH_Fence_split_rail`, `DH_Fence_wire`, `DH_Fence_hardware` | `DH_Fence_black_vinyl`, `DH_Fence_chainlink`, `DH_Fence_hardware` |

**Why C.** The game camera looks down into backyards where the dogs play. C is the option you
can see through (A is not). It is a natural, unpainted material (B is crisp white paint). And a
split rail lined with welded wire is what dog owners actually put up, because a bare split rail
doesn't hold a dog. It also keeps today's 1.35 m height.

**Heights.** Today's fence is 1.35 m (Kenney piece × 5). A is 1.83 m because privacy fences are
6 ft; at that height it blocks the view into the yard from the camera side. B is 1.07 m because
a picket fence is about 3.5 ft. D is 1.22 m, a standard 4 ft residential chain link (Derek,
2026-11-28). Derek approved each style at its own height. Every piece is modelled at real
size (1 unit = 1 m), so the game would place these models at scale 1, not × 5.

## Pieces

Every piece is one mesh. The run follows local +X, the finished ("good neighbour") face is −Y and
faces out of the yard, and the pivot is on the ground.

- **panel**: one bay, post centre to post centre, `NOMINAL_LEN` = 0.475 × 5 = **2.375 m**. That is
  FenceTiling's nominal piece today, so the whole-piece count per run doesn't change (a real 8 ft
  bay is 2.44 m). The panel contains **no posts**, so when FenceTiling scales a panel's length to
  `run / count`, only the boards, pickets, rails and wire narrow. Posts are never squashed. The
  line-up shows each panel at × 1.0, × 0.85 and × 0.588.
- **line_post**: at every joint inside a run. **corner_post**: a heavier post where two runs meet,
  including the side-run front end where a connector turns in.
- **end_post**: where a connector meets the house. Its pivot is on the face that touches the wall,
  its body runs along +X (down the connector), and two black wall brackets hold it.
- **gate**: a 1.19 m walk-gate leaf (half a bay) with strap hinges at −X and a latch at +X. No spec
  says where a gate goes, so it is placed nowhere.

Colour comes from generated textures, not geometry. The cedar texture holds eight boards of
different tones, and each board's UVs pick one of them (seeded per piece), so neighbouring boards
differ without extra materials. The wire is one alpha-masked, double-sided quad.

**How D's chain link is built.** The fabric is one alpha-masked, double-sided quad per panel
(`fence_chainlink`: a 50 mm diamond mesh with a normal map that rounds the wires and lifts them
at the knuckles), not a triangle per wire, so a panel is 18 triangles. The quad hangs 4 mm
outside the corner posts on the −Y face, from 0.04 m up to the top rail's centre line. The top
rail runs through the line posts' loop caps on the post centre line, and the corner and end posts
carry dome caps. Posts, rail and gate frame are `DH_Fence_black_vinyl` (the shared metal
texture under a black tint); caps, brackets, hinges and the latch are `DH_Fence_hardware`. As with
the boards and wire, compressing a panel narrows its diamonds; posts are never squashed.

## Fit check

`fit_check.py` builds the base at level 4 (garage, deck, patio) and places it with
`dh_scene.level4_placement()`, the rule behind the House Design clearance table. It then traces
the five runs the way `LotFence.BackyardRuns` does, in base-local metres (front −Y, y = 0 is the
house's depth midpoint):

- The side runs sit 7.75 m off the side road's centreline and 2 m inside the far quadrant edge.
- The rear run sits 2 m inside the rear edge.
- The connectors run at y = 0 to the side-wall midpoints, x = ±W/2, where W is the base's wall
  width.

Clearances come from horizontal rays cast from the fence centre line at 0.04–1.9 m. Eaves above
every fence option don't count, but a slab, porch floor or patio below fence height does. The
driveway and walkway are flat, so they are checked in plan. Clearances are to the fence centre
line; the fence's own half-depth (about 0.05–0.08 m) comes off them. With the garage on the road
side or on the neighbour side, every base-local number is identical, so each base appears once.

| | Ranch (base 2) | Farmhouse (base 7) |
|---|---|---|
| Fence rectangle (x, rear y) | −8.49 … 11.76, 14.90; yard 20.25 wide | −9.35 … 10.90, 12.00; yard 20.25 wide |
| Connector, no-garage side | 2.79 m → 2 pieces × 0.588 | 5.75 m → 3 pieces × 0.807 |
| Side run, no-garage side | 14.90 m → 7 × 0.896; house 2.64 (2.17 to the eave line, overhead) | 12.00 m → 6 × 0.842; house (wrap porch) 3.75 |
| Rear run | 20.25 m → 9 × 0.947; **patio 6.40**, deck 7.30, house 10.70, garage 11.55 | 20.25 m → 9 × 0.947; **patio 2.60**, deck 3.50, house 6.90, garage 7.75 |
| Side run, garage side | 14.90 m → 7 × 0.896; **garage 2.41**, patio 2.41, house and deck 5.91 | 12.00 m → 6 × 0.842; garage 3.65, patio 3.65, house and deck 7.15 |
| Connector, garage side | 6.06 m → 3 × 0.850 | 7.30 m → 4 × 0.769 |
| No-garage connector lands on | **the side wall** (x = −5.70; the slab lip at −5.85 is 0.15 m before it at ground level) | **the wrap porch**: it meets the porch edge (x = −5.60) at 0.04–0.45 m after 3.75 m, then crosses 2.0 m of porch over the floor to the wall (−3.60) |
| Garage connector lands on | **the garage end wall** (x = 9.35 slab, 9.20 wall) after 2.41 m; the spec-literal end (x = +5.70) is **inside the garage**, 3.65 m past it | **the garage end wall** (x = 7.25) after 3.65 m; literal end **inside the garage**, 3.65 m past it |
| Nearest driveway / walkway | 4.10 m (garage connector) / 6.93 m | 3.20 m (garage connector) / 7.74 m |
| Crosses driveway or walkway | no | no |

**Problems found:**

1. **On every base, the garage-side connector runs 3.65 m through the garage** if it is built as
   the spec says (to the base's side-wall midpoint). All ten bases were checked with
   `fit_check.py --bases 1,…,10`: the literal end lies inside the garage on all ten, and the first
   thing the connector meets is the garage's end wall.
2. **On the farmhouse, the other connector crosses the wrap porch** (2.0 m of it).
3. **On the colonial (3) and Dutch colonial (5), the no-garage connector hits the exterior
   chimney.** It sits 1.0 m out from the wall, centred on the side-wall midpoint, which is exactly
   where the connector lands.
4. **Short connectors compress hard.** The ranch's 2.79 m connector is 2 panels at × 0.588. If
   connectors stop at the garage, the ranch's garage connector is 2.41–2.52 m, which is 2 panels
   at about × 0.51–0.53. Boards and pickets then render at half width. It still reads as a fence
   (see the line-ups), but it is the most squashed place on the lot.
5. Nothing collides on the side or rear runs. The tightest spots are the ranch garage side at
   2.41 m to the garage slab, and the farmhouse rear at 2.60 m to the patio. Both match the House
   Design table once you account for eaves.

**Decided since the fit check (Derek, 2026-11-23):**

- A fence is only requested once the house has its garage
  ([#828](https://github.com/derekwinters/lucas-doggiehood/issues/828)).
- On the garage side, the connector ends at the garage's outside wall instead of the house's
  side-wall midpoint ([#829](https://github.com/derekwinters/lucas-doggiehood/issues/829)), which
  answers problem 1. The other connector (the porch and chimney cases, problems 2 and 3) is still
  open there and on [#783](https://github.com/derekwinters/lucas-doggiehood/issues/783).

**In the renders, connectors stop at the first thing they meet at 0.45 m** (the side wall, the
garage end wall or a porch). This is only to illustrate. It was drawn before #829 and isn't the
rule for the other connector; #829 and #783 are.

## Levels of detail (#1033)

The zoom-out rules are in [Art Style → Level of detail on zoom-out](../../../../docs/specs/world/art-style.md#level-of-detail-on-zoom-out).
Fences are always drawn, so a piece over 300 triangles gets LOD1 (at most 40% of LOD0) and LOD2
(at most 10%), and every other piece is exempt and is drawn as LOD0 at every zoom. Pieces are
placed one by one along a run, so the count is per exported piece. Only the privacy and picket
panels are over 300.

| Piece | LOD0 | LOD1 (ceiling) | LOD2 (ceiling) |
|---|---|---|---|
| Privacy panel | 376 | **110** (150) | **12** (37) |
| Picket panel | 312 | **124** (124) | **12** (31) |
| Every post, every gate, the split-rail and chain-link panels | 10–244 | exempt | exempt |

- **Privacy LOD1** keeps the three rails as LOD0 and every board in the same place with the same
  tone, as flat-topped front and back faces running on to the next board (so the 4 mm gaps don't
  show through at a grazing angle). The dog-ears and board edges go: at the 35 px switch a board is
  about 2.7 px wide and a dog-ear about half a pixel. **LOD2** is one slab through the boards and
  rails, with the cedar texture's board columns carrying the boards.
- **Picket LOD1** keeps every picket, pointed, in the same place, as its front and back faces,
  and both rails without their end caps. The pickets stay separate because their gaps are what
  make the fence read as a light outline at the default zoom. **LOD2** is one slab through the
  pickets and rails, up to the pickets' shoulders (1.01 m). It shows below 12 px, where a picket
  is under a pixel wide.
- Both use only LOD0's material and its `../textures/` images: no new texture.

**Tolerances.** Every level is checked against LOD0 with pivot **0.001 m** and
footprint **0.02 m** (the other #974 sets' figures) and, for the fences, end points **0.001 m**: a level's
length and both ends along the run (local X) stay on LOD0's, which are the post centres, so a panel
still meets its posts without a gap at every zoom and under FenceTiling's compression. Every level
here keeps LOD0's run ends and plan depth exactly. `export_fences.py` fails if any check fails, and
`fences_stats.json` records each piece's triangles per level under `lod_tris`.

**Review renders** (`render_lods_fences.py`, from the committed exports): `lod-fence-<style>-lineup.png`
shows LOD0, LOD1 and LOD2 of each panel between two line posts, close up, for checking the joints.
`lod-fence-<style>-zoom54.png` and `-zoom400.png` show the fenced ranch lot at the game camera at
the real pixel size of zoom 54 and the full-map zoom-out, with every panel at the level the game
would draw there (privacy LOD1 at zoom 54, 20 px tall; picket LOD2, 11.9 px; both LOD2 at 400),
each with a nearest-neighbour enlargement (`-x4`, `-x8`). No render shows a gap between panels
and posts. #813 copies the levels into `Assets/` beside LOD0; the game draws LOD0 until #975
wires the LODGroup.

## Regenerating

```
pip install bpy==5.3.0                    # plus Pillow, numpy; renders need libegl1 + libgl1-mesa-dri
python3 art-source/blender/environment/fences/dh_fence_tex.py      # textures/ (byte-identical each run)
python3 art-source/blender/environment/fences/export_fences.py     # exports/ (byte-identical each run, checks)
python3 art-source/blender/environment/fences/fit_check.py [OUT] [--bases 2,7]
python3 art-source/blender/environment/fences/render_fences.py [OUT] [--styles ...] [--views lineup,lot,connector,garage,compare,glb]
python3 art-source/blender/environment/fences/render_lods_fences.py OUT   # level review renders (about 2 minutes)
python3 -m unittest discover -s art-source/blender/environment/fences/tests   # level checks, no Blender
```

Two runs of the texture and export scripts were compared and are byte-identical (also after D
was added, #986; A–C's exports did not change). A full render of the first three styles took about
6 minutes on CPU EEVEE; D's four views take about 2 more. `fit_check.py` doesn't depend on the style; D sits within the ray heights
and its half-depth (0.034 m) is thinner than A–C's.

## Still open

- **Wire visibility (C and D)**: at game distance the alpha-masked meshes mostly mip away. Keeping it
  visible needs coverage-preserving mipmaps or a coarser texture, the same Unity import question
  the tree leaves have (#776). Not settled by #813: the game imports the textures with Unity's
  default texture settings, like the road kit's.

Settled since the fit check: the connector at a porch or a chimney (#979, #829); the bay stays
**2.375 m**, so FenceTiling's panel count per run is unchanged (#813); the gate is reference only,
since no spec places one and the front stays open (#813); and the game draws the models at scale 1
with a post at every joint, panels and posts placed separately (#813).
