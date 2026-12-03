# Dog bed (#411)

A padded **bolster dog bed** to replace the purple graybox slab that a delivered `bed` shows as
today (`DecorationView`). It is a source asset only. Nothing here is imported by Unity, because the
folder is outside `Assets/`. Showing it in the game is #932, after Derek approves the renders on
#411. It follows `docs/engineering/blender-pipeline.md`.

> **In the game (#932).** `export_all.py` copies this item's exports into `Assets/Art/Items/bed/Resources/` (`export_rules.item_copy_list`). The game loads them by name (Core: `ComfortItemModels`), picks the colour on delivery and stores it in the save. See `docs/specs/decorations.md`.

The bed has a low padded base, a puffy bolster round the rim and a flat cream fleece cushion
tucked inside it. The bolster's top dips at the front, so it reads as the side a dog steps in from.

> **The bed is bigger than today's slab (Derek, #411 review).** The issue first asked for "about
> today's slab footprint (1.4 × 1.0 m), so placement doesn't change". After the first renders Derek
> asked for the bed to be a little bigger, so an adult dog fits it better. It is now
> **1.60 × 1.15 m**, about 15% bigger on each side. Placement no longer stays exactly as it is:
> #932 has to reserve the larger footprint. `YardPlacement` puts slots 2 m apart along the
> slab's 1.0 m side, so if the bed keeps the slab's orientation (Open on #776), two beds side by
> side are 0.85 m apart instead of 1.0 m.

## Size, pivot and triangles

All numbers come from `exports/bed_stats.json`, which `export_bed.py` writes.

| | |
|---|---|
| Footprint | **1.60 × 1.15 m** (X × Y), long side along X like today's graybox slab (`DecorationView` scale 1.4 × 0.35 × 1.0) |
| Height | 0.36 m to the bolster top at the back and sides, 0.25 m at the front dip (the slab is 0.35 m) |
| Cushion top (rest height) | **0.18 m**, flat over at least 0.95 × 0.50 m round the centre |
| Pivot | on the ground at the footprint centre |
| Front | the step-in edge faces −Y in Blender, which is +Z in the glTF |
| Triangles | **1,792** in one mesh. The bed's own target is 2,000 (Derek, #411 review), well under the provisional per-mesh backstop of 6,000 (#799) |
| Rest point | `ATTACH_REST` empty at (0, 0, 0.18) on the cushion top, a child of the mesh, exported as a glTF node (glTF position (0, 0.18, 0)) |

**Where the triangles go.** The bolster sweep has 56 × 10 sides (1,120 triangles). The base and
cushion each have 48 sides with a straight side, a 2-step rounded top edge and a flat top (336
each). Neither has a bottom: the base sits on the ground and the cushion inside the base, so a
bottom is never seen. The first round had 3,072 triangles at 64 × 12 and with bottoms.

**Invariant — the bed never leaves its declared footprint (1.60 × 1.15 m).** Whatever places it
can reserve that rectangle and know the bed stays inside it. `export_bed.py` fails if the bed is
bigger than the footprint or fills less than 96% of either side. It also fails if the bed is over
the 2,000-triangle target or the rest area is smaller than 0.95 × 0.50 m.

**For #932.** The footprint grew from the slab's 1.4 × 1.0 m to 1.60 × 1.15 m, so placement and
yard clearances need the new size. Today a resting dog stays at ground height inside the 0.35 m
slab. On the bed it should lie on the cushion at `ATTACH_REST`, 0.18 m up.

## Levels of detail (#1032)

**Result: may be hidden when far away, so LOD1 only.** It is on the hide list in [art-style.md](../../../../docs/specs/world/art-style.md), "Level of detail on zoom-out", so it is hidden exactly where a LOD2 would show and ships no LOD2: LOD0 -> LOD1 -> hidden. The LODGroup wiring and the hide flag are #975's.

| Model | Level | File | Triangles | Share of LOD0 | Ceiling |
|---|---|---|---:|---:|---:|
| `dog_bed` | LOD0 | `dog_bed.gltf` | 1,792 | 100% | - |
| `dog_bed` | LOD1 | `dog_bed_lod1.gltf` | 644 | 36% | 716 (40%) |

LOD1 is LOD0 built by the same builder and then collapsed (quadric decimation, `../dh_item_lod.py`, like the dogs' LOD bodies) to about 36% of its triangles. It keeps LOD0's materials, UVs and textures, so it adds no new texture, and two runs give the same bytes. `dog_bed_lod1.gltf` keeps the `ATTACH_REST` node, and tints the same way (`bed_colours.json`).

Every level keeps LOD0's pivot to within **0.001 m** and its plan footprint (min/max x and y) to within **0.02 m**, the same figures as the street props and the delivery truck. They are named in `../item_lods.py` (`PIVOT_TOLERANCE_M`, `FOOTPRINT_TOLERANCE_M`), which runs the shared level check (`art-source/blender/prop_lod_checks.py`) in the export and in `../tests/test_item_lods.py`.

Review renders: the furnished back yard at zoom 54 and the level line-up are in `../review/` (`lod-yard-zoom54-yaw*.png`, `lod-yard-closeup.png`, `lod-items-lineup.png`; `../render_lods_items.py`).

## Files

| Path | What it is |
|---|---|
| `dh_bed.py` | The generator: `DIMS`, `build()`. Base, bolster sweep and cushion in one mesh, plus `ATTACH_REST` |
| `dh_bed_tex.py` | The textures (numpy + Pillow, fixed seeds): a plain-weave canvas (light, tinted per material) and a sherpa fleece, each 512² colour + normal |
| `check_bed.py` | The checks as plain functions: footprint (and today's slab, for comparison), pivot, triangle backstop and target, flat rest area, glTF read-back (image URIs inside `textures/`, `DH_Item_Bed_` material names, `ATTACH_REST` node) |
| `export_bed.py` | Writes `textures/`, `exports/dog_bed.gltf` + `.bin` and `exports/bed_stats.json`, then reads the glTF back and runs every check. Prints `ALL OK`, or `FAILED` and exits 1 |
| `render_bed.py` | Review renders (see below) |
| `export_viewer.py` | A self-contained `viewer.html` (mesh and textures embedded, three.js r128 from cdnjs, drag to orbit) for review. Written to `out/`, not committed |
| `bed_colours.json` | The 10-colour palette (name, cover hex, base hex) and how to tint with it, written by `export_bed.py` from `PALETTE` in `dh_bed.py`. Generated; do not edit by hand |
| `tests/` | `test_bed_checks.py` (the checks, no Blender), `test_bed_palette.py` (the palette rules, and that the export and `bed_colours.json` agree), `test_bed_model.py` (builds the bed and measures it), `test_bed_rebuild.py` (re-exports in fresh processes and requires the committed bytes, the palette included) |
| `exports/` | `dog_bed.gltf`, `dog_bed.bin`, `bed_stats.json` |
| `review/` | The approved review renders (see "Committed review renders" below) |
| `textures/` | `bed_cover_color.png`, `bed_cover_normal.png`, `bed_fleece_color.png`, `bed_fleece_normal.png` |

**Materials.** `DH_Item_Bed_Cover` (the bolster) and `DH_Item_Bed_Base` (the base) share one
neutral grey canvas map. Each is multiplied by its colour, which is exported as `baseColorFactor`.
`DH_Item_Bed_Cushion` is the cream fleece map, used as it is. The `.gltf` references the images as
`../textures/<name>.png` and embeds none, like the street props.

## Colours (Derek, #411 review: "make the color dynamic")

The colour is not baked in. The canvas map is neutral grey, so a bed's colour is simply the base
colour of two materials. This is the same idea as the house roofs, where one greyscale mask takes
the scheme colour as Base Color. One export and one set of textures serve every colour.

**To tint a bed (#932):** take a colour from `bed_colours.json`. Set the base colour
(`baseColorFactor`) of `DH_Item_Bed_Cover` to its `cover`, and of `DH_Item_Bed_Base` to its `base`.
Leave `DH_Item_Bed_Cushion` alone. The JSON holds sRGB hex; the glTF stores linear values, as any
glTF importer expects. The exported `dog_bed.gltf` is in the default colour, Heather Plum.

| # | Name | Cover | Base |
|---|---|---|---|
| 1 | **Heather Plum** (default) | `#6E5B82` | `#4D405B` |
| 2 | Denim Blue | `#4A7AAD` | `#345579` |
| 3 | Dove Grey | `#A9ADB2` | `#76797D` |
| 4 | Charcoal | `#3F4248` | `#2C2E32` |
| 5 | Rust | `#B5603A` | `#7F4329` |
| 6 | Cranberry | `#8E2F45` | `#632130` |
| 7 | Mustard | `#C9A03E` | `#8D702B` |
| 8 | Dusty Rose | `#C48A8F` | `#896164` |
| 9 | Teal | `#2F7A7E` | `#215558` |
| 10 | Cocoa | `#6B4A35` | `#4B3425` |

The base is always the cover × 0.70 (`BASE_DARKEN`), like the houses' derived colours.
`check_bed.palette_errors()` enforces the rules, and `export_bed.py` fails if any break:
- exactly 10 colours, with unique names and valid hex;
- every two covers at least ΔE 15 apart (CIE76; the closest pair is about ΔE 22);
- every cover at least ΔE 20 from the lawn, so no bed disappears into the grass (green is
  deliberately absent);
- every base darker than its cover.

**In the game, each bed's colour is picked at random from the palette (decided by Derek).** Every
delivered bed gets one of the 10 colours. #932 implements this. `bed_colours.json` records the rule
under `selection`. Heather Plum is the default only because the export has to be tinted with
something.

## Regenerating

From the repository root, with `pip install bpy==5.3.0` (plus numpy and Pillow):

```
python3 art-source/blender/items/bed/export_bed.py                 # textures, exports, checks (a few seconds)
python3 -m unittest discover -s art-source/blender/items/bed/tests # 48 tests, a few seconds
python3 art-source/blender/items/bed/render_bed.py [out_dir] [--only gamecam,closeup,closeup_dog,turnaround,footprint,sheet,colours,review]
python3 art-source/blender/items/bed/export_viewer.py [out.html]
```

Two runs of `export_bed.py` give byte-identical files, and `tests/test_bed_rebuild.py` checks this
against the committed files. The renders take about 5 minutes on CPU (EEVEE on Mesa's lavapipe)
and go to `out/` by default, which is git-ignored.

## Review renders

`render_bed.py` imports the exported glTF, so the renders show exactly what was exported.

- **`gamecam`**: the bed on the lawn beside approved base 1 (level 1), at the game camera
  (orthographic, 45° pitch, yaw −40°), with the approved **Labrador** (adult, default yellow coat)
  lying on it. It renders the whole lot, then the same camera zoomed in.
- **`closeup`** / **`closeup_dog`**: a perspective 3/4 close-up of the bed alone, then with the Lab.
- **`turnaround`**: front, side, back and a 3/4 view from above.
- **`footprint`**: a top view with the bed's 1.60 × 1.15 m footprint outlined in black, today's
  1.4 × 1.0 m slab outlined in red for comparison, and `ATTACH_REST` marked. The viewer shows the
  same two outlines.
- **`sheet`**: all four on one page.
- **`colours`**: all 10 palette colours at the game camera on the lawn, labelled with name and hex,
  plus a row of close-ups.

**The lying pose is a render-only stand-in.** The dog kit has no lying clip yet (#933). The renders
pose the Lab's exported skeleton by hand (`LIE` in `render_bed.py`) in a prone lie: chest down,
front legs folded forward, hind legs folded under, tail curled to the side. That is the pose #933
describes. It is not exported and is not the #933 clip.

`export_viewer.py`'s viewer has a row of swatch buttons that retint the bed live, starting on
Heather Plum.

### Committed review renders (`review/`)

Derek approved these renders on #411, and they are committed as the pipeline says. They were made by
`render_bed.py` and copied with `render_bed.py --only review`, which reads them from `out/`. That step
stores the single views 1,000 px wide and the two sheets at full size, and writes every PNG fresh,
with no metadata chunks.

| File | What it shows |
|---|---|
| `review/bed-sheet.png` | The review sheet: game camera with the Lab lying on the bed, close-up, turnaround and footprint check |
| `review/bed-colours.png` | All 10 colours at the game camera on the lawn, labelled with name and hex, plus a row of close-ups |
| `review/bed-gamecam.png` | The bed beside base 1 at the game camera, then the same camera zoomed in |
| `review/bed-gamecam-close.png` | The zoomed game-camera view alone |
| `review/bed-closeup.png` | Perspective 3/4 close-up of the bed alone |
| `review/bed-closeup-dog.png` | The same close-up with the Labrador lying on it (render-only pose) |
| `review/bed-turnaround.png` | Front, side, back and 3/4 from above |
| `review/bed-footprint.png` | Top view: the bed's 1.60 × 1.15 m footprint in black, today's 1.4 × 1.0 m slab in red, `ATTACH_REST` |

## Open concerns

1. **An adult Lab still nearly fills the bed.** The Lab is 1.46 m from nose to rump, and the bed is
   1.60 × 1.15 m. Lying prone it now fits on the cushion, with its rump against the back bolster and
   its head over the front.
2. **Orientation in Unity** is still Open on #776, as it is for every Blender model. The slab's
   long side runs along Unity X, and the bed's long side runs along X too.
