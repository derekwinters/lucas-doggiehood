# Cushion (design build for #412, pending approval)

The cushion that replaces today's coral graybox slab when a dog's yard gets a cushion
(`DecorationView`, #48). It is a **puffy, tufted floor cushion**: two soft fabric panels sewn
together at a seam 11 cm off the ground, a top that domes up to a broad, near-level plateau a dog
lies on, six cream tufting buttons, cream piping round the seam, and little pinched "ears" at the
corners. It keeps today's coral colour family. Showing it in the game is #932.

Nothing here is imported by Unity (the folder is outside `Assets/`). It follows
`docs/engineering/blender-pipeline.md`. **Status: awaiting Derek's approval of the renders on
#412.**

> **The cushion is bigger than today's slab (Derek, #412 review).** The issue first asked for a
> cushion that "fits inside today's slab footprint (1.4 × 1.0 m), so placement doesn't change". After
> the first renders (1.38 × 0.98 m) Derek asked to "make the cushion bigger like the blanket or dog
> bed". It now fills the dog bed's footprint, **1.60 × 1.15 m** (#411), about 15% bigger on each side,
> and is a little taller (0.32 m, was 0.295 m) so it keeps its puffy proportions. Placement no longer
> stays exactly as it is: #932 has to reserve the larger footprint.

## Files

```
items/cushion/
  dh_cushion.py            the model, from the named numbers at its top
  export_cushion.py        export + read-back checks; prints ALL OK
  render_cushion.py        review renders: gamecam | closeup | compare | sheet | posecheck
  make_viewer.py           out/viewer.html: a self-contained three.js viewer (not committed)
  exports/item_cushion.gltf + item_cushion.bin   the cushion (glTF 2.0, flat colours, no images)
  exports/cushion_stats.json   triangles, size, rest-top height, materials
  review/gamecam.png       in a yard beside the base-1 house, the adult Golden lying on it, game camera
  review/closeup.png       3/4, side (10 cm bar), top, end, with the Golden lying on it, today's slab
  review/compare.png       the bed (#411), the cushion and the blanket (#413) side by side, game camera, same scale
  review/render-sheet.png  the game-camera shots, the comparison and the close-ups on one page
  tests/test_cushion_export.py   the checks below, on two fresh builds
```

## Size, pivot and axes

| | |
|---|---|
| Size | **1.596 m long × 1.144 m deep × 0.320 m high**, piping included |
| Footprint | **1.60 × 1.15 m** (X × Y), the dog bed's (#411); the cushion fills at least 96% of each side. Long side along X like today's graybox slab (`DecorationView` scale 1.4 × 0.35 × 1.0) |
| Rest top | **0.32 m** at the centre; the top is a near-level plateau over the middle 0.8 × 0.5 m (within 5 cm, the tufting dimples included) |
| Seam / piping | 0.11 m off the ground |
| Pivot | The centre of the footprint, on the ground |
| Axes | Blender: long side along X, front −Y, up +Z, metres. glTF: long side along X, up +Y (`export_yup`) |

**For #932.** The footprint grew from the slab's 1.4 × 1.0 m to 1.60 × 1.15 m, the same as the bed,
so placement and yard clearances need the new size. Its half-diagonal is about 0.98 m, where
`PoolPlacement.DecorationFootprintRadius` (0.8602 m) is half the slab's. `YardPlacement` puts slots
2 m apart along the slab's 1.0 m side, so if the cushion keeps the slab's orientation (Open on
#776), two cushions side by side are 0.85 m apart instead of 1.0 m. The slab is 0.35 m tall; on the
cushion a resting dog lies on the top at about 0.32 m. There is no rest-point empty (the bed has
`ATTACH_REST`); where exactly a resting dog goes is #932's to decide.

## Nodes, triangles and materials

One node, `item_cushion`, holding one mesh with three primitives:

| Material | What | Triangles |
|---|---|---|
| `DH_Item_cushion_fabric` (coral `#E9765F`) | Top panel (40 × 28 grid) and bottom panel (20 × 14) | 2,800 |
| `DH_Item_cushion_piping` (cream `#F3E4CB`) | The cord round the seam, 2 cm radius, 6 sides | 1,632 |
| `DH_Item_cushion_button` (cream `#F3E4CB`) | Six flattened-dome buttons, 3 × 2 | 300 |
| **Total** | | **4,732** |

The provisional per-mesh backstop is **6,000 triangles** (#799), so the cushion is at 79% of it.
It is **over** the 2,000 cap that `ArtBudget.MaxTrianglesPerMesh` still enforces until #799 lands,
as most approved Blender models are (the bed's own target is 2,000; the blanket is 2,080).
Enlarging it did not change the count: the grids keep their resolution.
No textures; flat material colours only. Every material is single-sided and uses no glTF
extension. No collider, camera, light, skin or animation.

## How it differs from the bed and the blanket

`review/compare.png` shows the three side by side at the game camera, from the committed bed and
blanket exports:

- **Not a bed:** the same footprint, but no raised rim or bolster. The cushion is one domed pillow, highest in the middle,
  with nothing round its edge but the thin piping.
- **Not a blanket:** it is thick (0.32 m) and puffy, where the 2.12 × 1.40 m blanket lies flat,
  12 mm thick, in plaid. `test_top_is_restable` holds the top at least 0.15 m off the ground.
- **Colour:** it keeps coral, the colour today's graybox already gives the cushion. The bed is
  plum by default (10 colours) and the blanket plaid in four colourways.

## Checks (all pass)

`export_cushion.py` reads the written file back and exits non-zero unless: there is exactly one
node and one mesh and nothing else; the node has no transform; the size is inside the 1.60 × 1.15 m
footprint, fills at least 96% of each side and is centred on the pivot; the lowest point is on the ground; the triangles are within the backstop
and match Blender's count; nothing is double-sided.

`tests/test_cushion_export.py` builds the cushion twice into a temporary folder (fresh processes)
and checks independently, with plain Python reading the `.gltf` + `.bin`:

> **Invariants**
> - **The cushion never leaves its declared footprint (1.60 × 1.15 m):** at most 1.60 m (X) by
>   1.15 m (Z), centred on the pivot, and filling at least 96% of each side, like the bed. Whatever
>   places it can reserve that rectangle.
> - **The export is reproducible:** a second build, in another fresh process, is byte-identical to
>   the first and to the committed `exports/`.

It also checks the cushion sits on the ground, the top is a near-level plateau at least 0.15 m
high over the central 0.8 × 0.5 m rest area, the triangles are within the backstop and match
`cushion_stats.json`, and the file holds only the cushion.

## Regenerating

From the repository root, with `pip install bpy==5.3.0` (plus Pillow for the renders):

```
python3 art-source/blender/items/cushion/export_cushion.py                    # exports/, about 1 s, ALL OK
python3 art-source/blender/items/cushion/render_cushion.py gamecam [outdir]   # also closeup | compare | sheet
python3 art-source/blender/items/cushion/make_viewer.py [out.html]
python3 -m unittest discover -s art-source/blender/items/cushion/tests        # about 2 s
```

The export rewrites `exports/` byte for byte. The renders go to `out/` (git-ignored) and are not
byte-reproducible; the committed ones in `review/` were rendered from this folder's committed
build. The render scripts reuse the dogs' render helpers (`dogs/kit/dh_dog_render.py`) and read the
approved `exports/base-01-level1.glb` house, the picket fence exports, the bed and blanket
exports and the Golden's `motion/exports/dog_golden_anim.gltf`; nothing shared was changed. The PNGs are saved by Pillow (IHDR / IDAT /
IEND only, no metadata chunks).

**The lying dog** is the Golden in the first frame of its approved `LieIdle` clip (#933), lowered
onto the cushion top and settled 3 cm into it.

## Open

- Where a resting dog's body goes on the model (the rest spot) and the import into Unity: #932.
- The real per-scene art budget: #799 and its follow-ups.
