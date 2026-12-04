# Dalmatian (round 1, #1029)

The ninth per-breed dog model, a **Dalmatian**, built with the shared dog kit and kept here as
**source assets only**, the same way as the other eight breeds. Nothing here is imported by Unity,
because the folder is outside `Assets/`; bringing the breed into the game is #936 (after #922).

It is meant to read as a Dalmatian at the game camera, after the splash Dalmatian (#841): a
**white dog with black spots and black ears**, the kit's standard **red collar**. It is the
**Labrador's and the Golden's height** and leaner: a little narrower, a deep chest with a clearly
**tucked-up loin**, a slimmer, flatter-topped head with the Golden's muzzle length, **thin
high-set hanging ears** and a **long, thin, tapering tail** carried out behind with a slight upward
curve. It keeps the family look approved for the others: the big head and eyes, the open mouth with
lips that wrap the corners, the one continuous skin, the 32-joint rig and a sit that really rests on
the ground.

It is built by the shared dog kit (`../kit/`, see `../README.md`) from this folder's `breed.py`,
which holds only data, and it passes every kit check (`model` and `motion` both print `ALL OK`).
It needed one small, **optional** kit addition: `FUR_SPOTS` (see Kit addition). Every other breed
here rebuilds byte for byte unchanged with it. It follows `docs/engineering/blender-pipeline.md`.

## Coat (decided, #1029)

**One coat: black-spotted** (Derek, 2026-12-01), keyed by the game's Default slot:
`dog_dalmatian_default.gltf`, material `DH_Dog_Fur_Default`. There is **no liver-spotted coat**
for now (it can be added later as one more `COATS` entry with no save change) and **no puppy
coat**: the puppy is the adult at 0.55 scale in the same coat, like every other breed.

| Coat | Main | Feathering | Dark (ears, spots) |
|---|---|---|---|
| Default (black-spotted) | `#F2F0E9` warm white | `#F2F0E9` the same white | `#25222B` near-black |

- **The spots are one fixed layout** (Derek, 2026-12-01), baked into the coat texture by the kit:
  every Dalmatian looks alike, and the LOD1's own 512 atlas carries the same spots (both bakes
  paint the same 3D spots). There are **124**: 62 on the body and neck (2.9–4.6 cm radius), 12
  on the thighs, 28 on the legs, 4 on the paws, 10 on the head (small, kept clear of the eyes and
  nose) and 8 on the tail. None is laid under the collar.
- **The ears are black to the tip** and there is **no darker crown**: `FUR_MARKINGS["ear_tip_z"]`
  and `["crown_y"]` are set far outside the dog, so the kit's ear-tip lightening and crown wash
  never start. The feathering colour is the main white, so the kit's paler underside cannot show.
- **The coat is short, smooth and glossy**: the Lab's `FUR_STRAND` and fur shading (roughness
  0.60, specular 0.42).
- **Collar, lips, tongue and iris:** the Golden's trim palette; the nose is a slightly blacker
  `#1E1B1F`.

The white is the splash's `#FCFAF1` toned down so the shading reads, and the dark is the splash's
cool charcoal `#353142` darkened.

## Spot layout (`make_spots.py`)

`FUR_SPOTS` in `breed.py` is plain data: 124 `(x, y, z, r)` spots in authored coordinates, plus
the edge (`soft` 6 mm) and the edge's noise wobble (6 mm, so the spots are not perfect circles).
`make_spots.py` proposed them and is kept so the layout can be re-made after a shape change (like
`solve-sit`): it builds the bind-pose body, scatters candidate points over the skin by area with a
fixed seed (1029), sorts each into its body region the way the kit's skin weights do, and accepts
them in turn while they keep clear of the spots already laid, the eyes, the nose and the collar,
until each region has its count. The same seed on the same body gives the same layout; to change
the spots, change `PLAN` or `SEED` there and paste the printed `FUR_SPOTS` into `breed.py`.

## Sizes

Measured by the kit (`exports/dog_stats.json`), the same way for every breed.

| Measure | Dalmatian | Labrador | Golden |
|---|---|---|---|
| Nose to rump | **1.49 m** | 1.46 m | 1.49 m |
| Nose to tail tip | **1.94 m** | 1.85 m | 1.94 m |
| Top of head | **1.57 m** | 1.58 m | 1.585 m |
| Top of back | **1.03 m** | 1.035 m | 1.034 m |
| Width incl. ears | **0.69 m** | 0.74 m | 0.74 m |
| Puppy | adult × 0.55 | adult × 0.55 | adult × 0.55 |

`review/dalmatian-vs-labrador-vs-golden.png` shows the three side by side at the same orthographic
scale and overlays the Lab's and the Golden's side outlines on the Dalmatian. It sits inside
today's in-game stand-in box (1.26 × 1.50 × 1.58 m) in height and width.

## Pieces and triangles

| Piece | Tris | LOD1 tris |
|---|---:|---:|
| body (one skin: torso, neck, head + jaw, legs, tail, mouth) | 3,096 | 984 |
| ear_L / ear_R | 96 each | 60 each |
| eye_L / eye_R | 136 each | 64 each |
| nose | 80 | 36 |
| collar (+ tag) | 176 | 110 |
| tongue | 96 | 48 |
| **Total** | **3,912** (budget 4,000) | **1,426** (budget 1,500) |

The skin has 1,569 vertices, at most 4 weights each summing to 1, and the same 32 bones and names as
the others. **`SKIN_FACES` is 1490**: QuadriFlow cuts the long thin tail short at some targets
(1475 drops most of it, 1500 and 1600 several centimetres, as 1500 did the Lab's), 1530 keeps it but is over the triangle
budget, and at 1480 the LOD1's hocks sat 1.7 cm off the ground in the sit. At 1490 the tail is
kept to within 2.4 cm of its tip (the Lab's loses 1.8 cm), the model is within budget and both
models sit on their hocks.

## Checks (all pass)

**`model` → `ALL OK`.** Both files (the default coat and the LOD, plus the git-ignored viewer
`.glb`) are read back: textures and materials, one skin with 32 joints, weights, the default pose
on the ground and matching Blender's within 2 mm, the budgets and the sit-contact check.

Sit contact (m; + = above the ground; `sit_contact_m` in `dog_stats.json`):

| Part | Full | LOD1 |
|---|---:|---:|
| rump / haunches | +0.0018 | +0.0054 |
| hocks | +0.0013 | −0.0007 |
| hind feet | +0.0005 | +0.0042 |
| front paws | −0.0003 | +0.0008 |
| tail | −0.0019 | +0.0038 |

`SIT` and `LIE` are exactly as `solve-sit` and `solve-lie` printed, with no hand edits. The tail
rests on the ground in the sit and lies back along the ground in the lie.

**`motion` → `ALL OK`.** Every frame of every clip is checked on the skinned mesh, with no IK
target out of reach. The legs are the Golden's, so the Dalmatian uses the Golden's gaits, `SIT_DOWN`
and `PLAY_BOW` unchanged.

| Clip | Frames | Ground speed | Lowest point | Worst planted-paw slide / height |
|---|---|---|---|---|
| Idle | 120, loop | 0 | 0.0 mm | 0.0 / 0.0 mm |
| Walk | 30, loop | 0.80 m/s | 0.0 mm | 0.4 / 0.1 mm |
| Run | 16, loop | 3.50 m/s | 0.0 mm | 0.4 / 0.2 mm |
| SitDown | 54, once, ends on `SIT` | 0 | −2.3 mm | — |
| SitIdle | 90, loop | 0 | −1.9 mm | 0.0 / 2.2 mm |
| TailWag | 30, loop | 0 | 0.0 mm | 0.0 / 0.0 mm |
| PlayBow | 84, once | 0 | −0.1 mm | 0.1 / 0.1 mm |
| Swim | 24, loop | 0 | water line 0.96 m; head 0.19 m clear | — |
| Shake | 30, once | 0 | 0.0 mm | 0.0 / 0.0 mm |
| LieDown | 66, once, ends on `LIE` | 0 | −1.1 mm | — |
| LieIdle | 120, loop | 0 | −3.1 mm | 0.0 / 2.2 mm |

The glTF read-back also passes. The full report is `motion/review/motion-contact.txt`.

**Determinism.** Building `model` + `motion` from this `breed.py` again in a separate folder, in a
fresh process, gives byte-identical textures, exports, motion exports and reports.

## Kit addition

- **`FUR_SPOTS`** (`kit/dh_dog_tex.py`, `_spots`): a fixed list of small round spots painted into
  the coat's dark channel after `FUR_PATCHES`. `FUR_PATCHES` could not lay them: each patch is a
  product of straight ramps over whole regions, mirrored left and right, so a spot would be a soft
  box and 124 of them a list of 124 patches. A spot is a ball `(x, y, z, r)` in authored
  coordinates (a centre on the surface paints a disc of radius `r`), with optional `regions`
  (default all), `soft`, `strength` and `wobble`. Both bakes (full and LOD1) paint the same 3D
  balls, so the LOD carries the same spots. Leave it out and the masks are exactly as before:
  every other breed rebuilds byte-identical. Tests are in `kit/tests/test_fur_spots.py`; it is
  documented in `kit/dh_breed.py` and `../README.md`, and is not in `REQUIRED`.

## Files

| Path | What it is |
|---|---|
| `breed.py` | The breed definition, data only; the Dalmatian's choices are commented `Dalmatian:` |
| `make_spots.py` | Dalmatian-only extra: proposes the `FUR_SPOTS` layout (see Spot layout) |
| `render_compare.py` | Dalmatian-only extra: renders `dalmatian-vs-labrador-vs-golden.png` (builds the Dalmatian, imports the Lab's Yellow and the Golden's Default glTFs) |
| `render_spots.py` | Dalmatian-only extra: renders `spots.png` (left, right, top and 3/4 rear on the full model, the left side on the LOD1) |
| `textures/` | `dog_fur_default_color.png`, `dog_fur_normal.png`, `dog_fur_mask.png` at 1024; the `dog_fur_lod1_*` set at 512; `dog_trim_color.png` |
| `exports/dog_dalmatian_default.gltf` (+ `.bin`) | The adult: armature + skinned body and ears + rigid pieces |
| `exports/dog_dalmatian_lod1.gltf` (+ `.bin`) | The LOD, with its own 512 fur atlas |
| `exports/dog_dalmatian_skeleton.json`, `exports/dog_stats.json` | Bones and attachments; triangles, sizes, weights, sit contact, check results |
| `motion/exports/dog_dalmatian_anim.gltf` (+ `.bin`, `_clips.json`) | The model with all 11 clips as named glTF animations, and per-clip data |
| `motion/review/<clip>.mp4`, `walk-contact-sheet.png`, `run-contact-sheet.png`, `motion-contact.txt` | The clip videos, the side-view contact sheets and the contact report |
| `review/turnaround.png`, `gamecam.png`, `face-closeup.png`, `coats-and-puppy.png`, `spots.png`, `sit.png`, `vs-splash.png`, `dalmatian-vs-labrador-vs-golden.png` | The main review sheets |
| `review/mouth.png`, `hips.png`, `joins.png`, `chest.png`, `rig.png`, `pivot-check.png`, `lod1.png` | The detail sheets |

`vs-splash.png` puts the 3D model beside the splash Dalmatian layer
(`art-source/splash/scene/dog-dalmatian.png`). No reference photos were used or saved.

## Regenerating

From the repository root, with headless Blender as a Python module (`pip install bpy==5.3.0`) plus
numpy and Pillow:

```
python3 art-source/blender/dogs/kit/build_breed.py dalmatian                   # model + motion: both print ALL OK
python3 art-source/blender/dogs/kit/build_breed.py dalmatian render <shot> art-source/blender/dogs/dalmatian/review
DH_SPLASH=art-source/splash/scene/dog-dalmatian.png python3 art-source/blender/dogs/kit/build_breed.py dalmatian render splash art-source/blender/dogs/dalmatian/review
python3 art-source/blender/dogs/kit/build_breed.py dalmatian video <Clip>      # into motion/review/
python3 art-source/blender/dogs/kit/build_breed.py dalmatian sheet <Walk|Run>  # into motion/review/
python3 art-source/blender/dogs/dalmatian/render_compare.py art-source/blender/dogs art-source/blender/dogs/dalmatian/review
python3 art-source/blender/dogs/dalmatian/render_spots.py art-source/blender/dogs/dalmatian/review
python3 art-source/blender/dogs/kit/build_breed.py dalmatian solve-sit         # after any shape change (and solve-lie, make_spots.py)
```

Renders are not byte-reproducible; the committed sheets and videos were rendered from this
folder's committed build, one shot or clip per command. No PNG, JPG or MP4 committed here may
carry C2PA metadata; regenerate here rather than copying files in.

## Known limits

- **Few spots on the face.** The head's 10 spots are small and kept clear of the eyes and nose,
  so from the front the face is mostly white (the splash has a couple on the muzzle).
- **The spots are round discs** with a slightly wobbled edge, not the varied ovals of a real coat;
  where a spot crosses a sharp bend (the back of a leg, the tail) it wraps around it.
- **The tail is a little short of its authored tip** (2.4 cm, the retopology; see Pieces) and is
  carried lower than the splash's.
- The shared kit's limits are unchanged: automatic retopology, region-based skinning.

## LOD2, the far level (#971)

The far level, shown when a dog is 12 px tall or less: the full retopology decimated to
`LOD2_SKIN_TRIS` = 100 body triangles, every part LOD1 has, the same 32 joints, the first coat
(`default`) and its own 256 fur atlas. Its mouth cut is the simpler one LOD2's coarse head allows
(Derek, 2026-12-03).

| Piece | LOD1 tris | LOD2 tris |
|---|---:|---:|
| body | 984 | 162 |
| ear_L / ear_R | 60 each | 40 each |
| eye_L / eye_R | 64 each | 22 each |
| nose | 36 | 16 |
| collar (+ tag) | 110 | 48 |
| tongue | 48 | 32 |

**LOD2: 382 triangles** (ceiling 400; LOD1 1426).

**Sit contact at LOD2** (lowest skinned vertex, m above the ground; contacts may hover up to 12 cm
at LOD2, nothing sinks more than 1 cm): haunches -0.0098, hocks +0.0214, hind_feet +0.0288, front_paws -0.0058, tail +0.0606; lowest
-0.0098. The highest is the tail at 6.1 cm.

| File | What |
|---|---|
| `exports/dog_dalmatian_lod2.gltf` (+ `.bin`) | LOD2, the `default` coat, with its own 256 fur atlas |
| `textures/dog_fur_lod2_*` | 256: the coat colour, normal and mask maps for LOD2's own unwrap |
| `review/lod.png` | The full model, LOD1 and LOD2 side by side (`render_dog.py lod`) |
| `review/lod2-far.png` | Each level at LOD2's on-screen size (12 px tall at the game camera), magnified |
