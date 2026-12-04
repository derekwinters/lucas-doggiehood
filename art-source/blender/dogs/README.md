# Dogs: one shared kit, one folder per breed

Every dog model is built by the same scripts in `kit/`. A breed is a folder here holding a
**`breed.py` of plain data** — its proportions, shapes, colours, sit, lie, gaits and names — plus the
outputs the kit writes for it. Nothing here is imported by Unity (the folder is outside `Assets/`): the one
command (`export_all.py`) copies each approved breed's in-use exports and textures into
`Assets/Art/Dogs/<breed>/Resources/<breed>/` (`export_rules.dog_copy_list()`, #922).
It follows `docs/engineering/blender-pipeline.md`.

| Folder | What it is |
|---|---|
| `kit/` | The shared pipeline: shape library, field meshing, skin, rig, textures, exports and checks, motion clips, review renders (see the table below) |
| `kit/tests/` | `test_breed_generality.py`: builds a deliberately different throwaway breed and checks it passes everything; `test_rebuild_determinism.py`: rebuilds the Golden in fresh processes and requires the committed bytes; `test_tail_wag.py`: the TailWag invariant below; `test_fur_strand.py`: the optional `FUR_STRAND` field; `test_fur_patches.py`: the optional `FUR_PATCHES` field; `test_fur_spots.py`: the optional `FUR_SPOTS` field; `test_erect_ears.py`: the optional `EARS["side"]` / `EARS["swing"]` keys; `test_sit_down_tail.py`: the optional `SIT_DOWN["tail_lift"]` / `SIT_DOWN["tail_lag"]` keys; `test_curled_tail.py`: the optional `TAIL_SWING` and `SIT_POSE["tail_on_ground"]`; `test_collar_ray.py`: the optional `COLLAR["ray"]`; `test_swim_shake.py`: the Swim and Shake clips, the Swim water-line check and the optional `SWIM`; `test_lie_clips.py`: the `LIE` pose, the LieDown and LieIdle clips and the lying-contact check; `test_lod2.py`: every breed's LOD2 (budget, 256 atlas, joints, sit contact; #971) |
| `golden-retriever/` | The approved Golden Retriever (#855): `breed.py`, its outputs, and its round-comparison extras |
| `labrador/` | The approved Labrador Retriever (#898): `breed.py`, its outputs (yellow, black and chocolate coats), and `render_compare.py` (the Lab beside the Golden) |
| `german-shepherd/` | The approved German Shepherd (#903): `breed.py`, its outputs (black-and-tan default and solid black coats), and `render_compare.py` (beside the Lab and the Golden) |
| `beagle/` | The approved Beagle (#905): `breed.py`, its outputs (tricolour default and lemon-and-white light coats), and `render_compare.py` (beside the Lab and the Shepherd) |
| `french-bulldog/` | The approved French Bulldog (#915): `breed.py`, its outputs (one coat: fawn with a black mask), and `render_compare.py` (beside the Lab and the Shepherd) |
| `puggle/` | The approved Puggle (#909): `breed.py`, its outputs (fawn default, black and apricot light coats), `render_compare.py` (beside the Beagle and the Lab) and `check_tail.py` (the curled tail stays clear of the back in every clip) |
| `chihuahua/` | The approved Chihuahua (#914): `breed.py`, its outputs (fawn default and black-and-tan coats), and `render_compare.py` (beside the Beagle and the Lab) |
| `frenchton/` | The approved Frenchton, French Bulldog x Boston Terrier (#918): `breed.py`, its outputs (black-and-white default, brindle-and-white dark and fawn-and-white light coats), and `render_compare.py` (beside the Beagle and the Puggle) |
| `dalmatian/` | The Dalmatian, round 1 (#1029): `breed.py`, its outputs (one coat: white with black spots and black ears, a fixed layout of 124 spots), `make_spots.py` (proposes the spot layout), `render_compare.py` (beside the Lab and the Golden) and `render_spots.py` (the spots close up). Copied into the game by #936 |

> **Invariants**
> - **A breed definition holds data only:** numbers, strings, booleans, `None`, and tuples, lists
>   and dicts of them. No imports, functions or Blender calls. `kit/dh_breed.py` refuses anything
>   else when it loads the file.
> - **Every breed gets the same checks with no per-breed code:** the triangle budgets (every level), the
>   sit-contact check, the per-frame motion contact and foot-slide check, the Swim water-line
>   check, the lying-contact check, and the glTF read-back.
> - **The kit holds no breed's numbers.** A value that differs between breeds goes in `breed.py`.

## Building a breed

From the repository root, with headless Blender as a Python module (`pip install bpy==5.3.0`) plus
numpy and Pillow:

```
python3 art-source/blender/dogs/kit/build_breed.py golden-retriever                  # model + motion, about 2 min
python3 art-source/blender/dogs/kit/build_breed.py golden-retriever model            # textures, exports, checks, stats
python3 art-source/blender/dogs/kit/build_breed.py golden-retriever motion           # clips, contact checks, read-back
python3 art-source/blender/dogs/kit/build_breed.py golden-retriever solve-sit        # print a new SIT for breed.py
python3 art-source/blender/dogs/kit/build_breed.py golden-retriever solve-lie        # print a new LIE for breed.py
python3 art-source/blender/dogs/kit/build_breed.py golden-retriever render <shot> [out_dir]
python3 art-source/blender/dogs/kit/build_breed.py golden-retriever video <Clip> [out_dir]
python3 art-source/blender/dogs/kit/build_breed.py golden-retriever sheet <Walk|Run> [out_dir]
```

The breed is a folder name here or a path to any folder holding a `breed.py`. Each step runs in its
own process and the command exits non-zero at the first failure. The `model` and `motion` steps each
print **`ALL OK`** when every check passes, and are deterministic: two runs give byte-identical
textures, exports and reports.

> **Invariant — building a breed twice from the same sources gives byte-identical exports,
> textures and reports, every run and in fresh processes** (#894).
>
> One setting holds this up. Blender's bundled QuadriFlow (the body's retopology) reads heap memory
> it never initialised, so now and then a build came out with the same mesh topology but vertices
> up to about 1.7 cm apart (1 in 36 fresh-process meshes; 1 of 12 motion rebuilds during #893). The
> bug is inside Blender, so `quadriflow()` in `kit/dh_dog_mesh.py` pins it: for that one call it
> sets glibc's `mallopt(M_PERTURB, 0x5A)`, which fills every fresh heap block with `0xA5` bytes
> (a float or double of effectively zero, the same result zero memory gives, so the committed files
> did not change), then turns it off. On a system without glibc's `mallopt` this does nothing and
> rebuilds may differ; `kit/tests/test_rebuild_determinism.py` shows whether they do. Render one sheet or clip per command — EEVEE on lavapipe can crash after
about 100 frames in one process. The scripts also run on their own, with the breed as the first
argument (`python3 kit/export_dog.py golden-retriever`).

## Adding a breed

1. **Copy** `golden-retriever/breed.py` into a new folder, `dogs/<breed>/breed.py`, and a
   `.gitignore` like the Golden's (it ignores `<name>-viewer.glb`, `viewer/` and `motion/viewer/`).
2. **Fill in the fields** (all of them are required, except the optional ones at the end of this
   list; the Golden's file documents each one):
   - **Names:** `NAME` (object and file stem, `dog_<breed>`), `DISPLAY_NAME`, `STATS_NAME`,
     `MOTION_STATUS`, `MATERIAL_NAMES` (keep the `DH_Dog_` prefix), `MATERIAL_SHADING`.
   - **Budgets:** `BUDGET` (triangles per file: `full` 4000, `lod1` 1500, `lod2` 400), `SKIN_FACES`
     (the body's QuadriFlow target), `LOD_SKIN_TRIS` (LOD1's body) and `LOD2_SKIN_TRIS` (LOD2's body,
     sized so the whole LOD2 fits 400).
   - **Body shape:** `TORSO`, `HEAD`, `TAIL` and the leg segments (`FRONT_UPPER`, `FRONT_FORE`,
     `FRONT_PASTERN`, `BACK_THIGH`, `BACK_GASKIN`, `BACK_META`), `FRONT_X` / `BACK_X` /
     `BACK_THIGH_DX`, the paws (`FRONT_PAW`, `BACK_PAW`, `PAW`), `LOFT_STYLE`, the smooth-union
     fillets (`FIELD`), and `FIELD_GRID` — its origin and extent must hold the whole standing dog.
     `HEAD_DY`, `OY` and `JAW_REST_OPEN_DEG` place the head group and the origin.
   - **Muzzle and mouth:** `HINGE`, `LIP_RUN`, `LIP_DROP`, `LIP_BAND`, `MOUTH_MAX_OPEN_DEG`,
     `MOUTH_ZONE`, `JAW_TIP`, `TONGUE`.
   - **Ears, eyes, nose, collar:** `EARS` (rings and the 2-bone chain), `EYES`, `NOSE`, `COLLAR`
     (which `TORSO` ring it hugs).
   - **Skeleton:** `SPINE`, `TAIL_BONES`, `JOINTS` (leg joints), `TORSO_CHAIN`.
   - **Sit:** `SIT_POSE` (the head and tail counter-rotations), then `SIT` from step 3.
   - **Lie (the Rest pose):** `LIE`, from step 3. It lies like a sphinx: the hips tilt by `"hips"`
     (+ = nose down) and the root drops by `"drop"` so the chest rests on the ground; each front
     leg runs back from the shoulder to the elbow at `"elbow_z"`, forward along the ground to the
     wrist at `"wrist_z"`, then the pastern lies forward, level, and the paw is flat; each hind
     leg folds as in the sit (`"stifle_z"`, `"hock_z"`, `"foot_pitch"`); the neck turns back by
     the hip tilt so the head keeps its standing angle; `"tail"`, `"tail_2"`, `"tail_3"` are the
     tail bones. `"hips"`, `"stifle_z"`, `"tail_2"` and `"tail_3"` are chosen: tilt the hips nose
     down, or raise the stifle, when the haunches would sink (the Frenchton).
   - **Checks and measurements:** `SANITY` (where head and tail weights may go), `MEASURE`.
   - **Coat:** `COATS` (any number; the first is the default, used by the LODs, the viewer and the
     motion export), `COAT_LABELS`, `FUR_FLOW`, `FUR_MARKINGS` (where feathering and ear colour
     start), `TRIM_COLOURS`.
   - **Motion:** `GAITS` (Walk and Run: frames, ground speed, footfalls, duty factors, lifts), and
     the size-dependent heights in `SIT_DOWN` and `PLAY_BOW`. LieDown uses `SIT_DOWN`'s paw step
     heights and its optional tail keys too (the tail clears the ground the same way).
   - **Review renders:** `RENDER` (framing boxes, captions, and optional "before" rows from scripts
     kept in the breed's own folder, as the Golden's `render_round2.py` / `render_round3.py`).
   - **Optional — `FUR_STRAND`** (the fur strand look). Leave it out and the breed gets the
     Golden's long coat. Set any of its keys to change it: per noise layer (`fine`, `mid`, `clump`,
     `low`) the blur across / along the strands in cm, `mix` (the fine / mid / clump weights),
     `normal` (normal-map strength) and `contrast` (strand light/dark). The Labrador's short,
     smooth coat is the example. `STRAND` in `kit/dh_dog_tex.py` holds the defaults.
   - **Optional — `FUR_PATCHES`** (a coat pattern). A list of patches laid over the coat's dark
     ("ears") channel: each covers some body regions where the surface is above a `(y, z)` line
     and/or inside `y` / `z` ramps, `|x| < x_max` and a normal ramp `n`; `"op": "dark"` (default)
     raises the channel, `"light"` lowers it, and `"pale"` lays a white marking: it raises the
     feathering (underside) channel and clears the dark one, so the marking shows over a saddle;
     `"plain"` clears the feathering channel (the kit's paler chest, belly, leg backs and tail
     underside become the main coat colour) and leaves the dark one alone, so a coat can carry
     only its own white markings. Leave it out and the masks are exactly as before. The German
     Shepherd's black-and-tan saddle and mask, the Beagle's tricolour (saddle, blaze, white
     muzzle, legs and tail tip) and the Frenchton's tuxedo and brindle are the examples
     (`kit/tests/test_fur_patches.py`).
   - **Optional — `FUR_SPOTS`** (small round spots, #1029). `{"spots": [(x, y, z, r), ...]}` plus
     optional `regions` (default all), `soft` (the edge's half width, default 6 mm), `strength`
     (default 1) and `wobble` (how far the coat's low-frequency noise moves the edge, default 0).
     Each spot is a ball in authored coordinates (a centre on the surface paints a disc of radius
     `r`) that raises the coat's dark channel, painted after `FUR_PATCHES`. The list is the breed's
     one fixed layout: every build, and the LOD's own atlas, paint the same spots. Leave it out and
     the masks are exactly as before. The Dalmatian is the example; its `make_spots.py` proposes a
     layout to paste (`kit/tests/test_fur_spots.py`).
   - **Optional keys for erect ears and low tails:** `EARS["side"]` turns the ear's width to run
     across the head (default: front-to-back, a hanging ear); `EARS["swing"]` scales the clips' ear
     rotations per world axis, so an erect ear lays back where a hanging ear swings back;
     `SIT_DOWN["tail_lift"]` (default 18°) and `SIT_DOWN["tail_lag"]` (default 6 frames) keep a
     low-carried tail clear of the ground during SitDown (and LieDown). Leave them out and the ears and SitDown
     are exactly as before. The German Shepherd is the example (`kit/tests/test_erect_ears.py`,
     `kit/tests/test_sit_down_tail.py`).
   - **Optional keys for a tail curled over the back:** `TAIL_SWING` (a top-level field) scales the
     clips' tail rotations per world axis in Idle, Walk, Run, TailWag, PlayBow, Swim, Shake and the
     "wag" test pose: their lifts are written for a tail carried out behind and would drive a curl
     into the back, so a curled tail keeps the side-to-side wag and drops most of the lift. The sit's tail is
     not scaled. `SIT_POSE["tail_on_ground"]: False` carries the tail in the sit instead of laying
     it on the ground: the tail leaves the sit's contact groups (the model's sit check, `solve-sit`
     and the SitDown / SitIdle touches) and the sit check instead requires it to stay at least 1 cm
     clear of the ground; `SIT["tail"]` is then the breed's choice. `COLLAR["ray"]` (default 0.6 m)
     starts the collar's skin-finding rays nearer, when a curled tail would be the first thing they
     meet. Leave them out and everything is exactly as before. The Puggle is the example
     (`kit/tests/test_curled_tail.py`, `kit/tests/test_collar_ray.py`).
   - **Optional — `SWIM`** (the Swim clip, #934): `{"water_z": m, "paddle": m}`, the water line's
     height in the clip (the same frame as the ground at z = 0; the game puts the water surface
     there) and the front paws' half stroke, fore and aft (the hind kick is 0.8 of it). Leave it
     out, or leave out either key, and the kit takes it from the breed's own skeleton: the water
     line at the rest height of the base of the neck (the `neck` bone's head, `SPINE["neck"]`) and
     the half stroke at 0.2 of the front leg's height (shoulder joint to paw joint). Set it when a
     breed should ride higher or lower in the water or paddle bigger or smaller; the Swim
     water-line check then holds the head and nose above the new line. None of the 8 approved
     breeds (nor the Dalmatian) sets it yet. Every other clip is the same with or without it
     (`kit/tests/test_swim_shake.py`).
3. **Solve the sit and the lie:** run `build_breed.py <breed> solve-sit` and paste the printed
   `SIT` into `breed.py`, then `build_breed.py <breed> solve-lie` and paste the printed `LIE`
   (it also prints the lying contacts and whether they pass). Re-run both whenever the shape or
   the rig changes.
4. **Build:** run `build_breed.py <breed>`. Both steps must print `ALL OK`. If a check fails,
   change the breed's data, not the kit.
5. **Render the review sheets** one shot per command into `review/` and `motion/review/`, for
   Derek's review. Strip any C2PA metadata from images copied in (see the Golden's README).

## The checks every breed must pass

`model` (`kit/export_dog.py`) reads every file back: relative texture URIs that resolve into the
breed's `textures/`; `DH_Dog_*` materials (at most 5, fur with colour + normal maps, nothing
double-sided); one skin with the 32 expected joints and parents; body and ears skinned with at most
4 weights summing to 1; leg, head and tail weights only where they belong (`SANITY`); accessories
parented to their bones; no animations; the file's own skinned default pose on the ground and
matching Blender's within 2 mm; **each level's triangles within its own `BUDGET`**; the **sit-contact**
invariant (rump, hocks, hind feet, front paws and tail within 1 cm of the ground — a tail carried in
the sit at least 1 cm above it instead — nothing more than 1 cm below) on the full model and LOD1, and
on LOD2 with its contacts allowed to hover up to 12 cm (the sink limit and the carried-tail clearance
stay 1 cm; `dh_breed.SIT_HOVER_M`, #971); the viewer `.glb` under 3 MB.

**Levels of detail.** `model` exports three levels per breed: the coats (LOD0, 1024 fur atlas),
`<NAME>_lod1` (about 1,500 triangles, its own 512 atlas) and `<NAME>_lod2` (the far level, at most 400
triangles, its own 256 atlas; #971). LOD1 and LOD2 are the full retopology decimated, use the first
coat, keep every part and share the 32-joint skeleton. LOD2's head is so coarse that its mouth cut
reaches further behind the hinge to find the mouth corners (`dh_dog.MOUTH_CUT`): a simpler mouth
with no extra triangles. `render_dog.py lod` draws all three side by side (`lod.png`) and each at
LOD2's on-screen size, 12 px tall, magnified (`lod2-far.png`). Unity wires the levels in #975.

`motion` (`kit/export_anim.py`) checks **every frame of every clip on the skinned mesh**: nothing
more than 1 cm below the ground, planted paws within 1 cm of it and sliding less than 1 cm against
it; loops ending on their first frame; SitDown ending on the breed's `SIT`, LieDown on its `LIE`, and PlayBow and
Shake starting and ending standing; the **lying contact** (the `LIE` pose and LieDown's last
frame and LieIdle: chest, elbows, front paws, hocks and hind feet within 1 cm of the ground, nothing
of any part more than 1 cm below it); no IK target out of reach; and the **glTF read-back** (one skin, 32
joints, every clip with every frame sampled, the file's skinned mesh matching Blender's within
2 mm). **Swim is checked against the water line instead of the ground** (the
**water-line check**): the head and nose (the skin weighted to `head` and `jaw`, the nose, the
eyes and the tongue; the ears and collar may get wet) stay above the breed's water line in every
frame, and nothing is checked against z = 0 because no paw is planted. The report prints each
breed's water line and the head's lowest clearance above it, and the clips JSON carries the
water line as Swim's `water_line_m`.

> **Invariant — lying down, the dog rests on the ground and nothing goes into it (#933).** In the
> `LIE` pose, at the end of LieDown and all through LieIdle, the chest, elbows, front paws, hocks
> and hind feet rest on the ground (lowest vertex within 1 cm of it), and no part of the dog is
> more than 1 cm below it on any frame. The tail is not a lying contact (a short or curled tail
> cannot reach the ground lying down); it only must not sink.

## The kit

| Script | What it does |
|---|---|
| `build_breed.py` | The one command per breed (above) |
| `dh_breed.py` | Loads a breed's `breed.py`, checks it is plain data, and makes it the active breed |
| `dh_dog_shape.py` | The shape library: lofted volumes from the breed's profiles, and the blend recipe |
| `dh_dog_mesh.py` | Signed distance fields, smooth minimum, surface nets, voxel clean-up, QuadriFlow |
| `dh_dog_skin.py` | Field → retopology → mouth cut → unwrap; the LOD1 / LOD2 decimation |
| `dh_dog_rig.py` | Armature, skin weights, test poses, the sit pose and the ground-contact measure |
| `dh_dog.py` | The builder: skin, accessories, materials, rig binding, fur bake hook |
| `dh_dog_tex.py` | Textures: 3D fur bake (mask, normal, coat colours) and the trim palette |
| `export_dog.py` | Bakes the textures, writes the exports, reads every file back, writes the stats and skeleton |
| `export_viewer.py` | glTF reader used by the checks; on its own, writes web-viewer data (git-ignored) |
| `solve_sit.py` | Re-derives a breed's `SIT` from the skinned mesh's ground contact |
| `solve_lie.py` | Re-derives a breed's `LIE` (the lying pose) the same way, and prints its lying contacts |
| `render_dog.py`, `dh_dog_render.py` | The review sheets (EEVEE) and their shared helpers |
| `dh_dog_anim.py` | Pose helpers, planar leg IK and the action baker |
| `dh_dog_gait.py` | The in-place walk / run generator |
| `dh_dog_clips.py` | The clips, one `make_<clip>` each (gait data from the breed): Idle, Walk, Run, SitDown, SitIdle, TailWag, PlayBow, Swim, Shake, LieDown and LieIdle |
| `dh_dog_check.py` | The per-frame ground-contact check on the skinned mesh, Swim's water-line check and the lying-contact check |
| `export_anim.py` | Bakes every clip, checks it, exports and reads the glTF back |
| `render_motion.py` | The motion review videos and contact sheets (EEVEE); Swim's have no floor, a see-through water surface at the water line, and its sheet's red line is the water line |

`kit/tests/test_breed_generality.py` (about 5 minutes) proves the kit is general: it writes a
throwaway breed into a temporary folder — the Golden's data with legs 0.8× as long, ears 1.3× as
big, two different coats and strides in proportion to the shorter legs — solves its sit and its lie, builds it
and requires `ALL OK` from both steps. (With the Golden's own stride on the shorter legs the
`motion` step fails its IK-reach check: gaits are breed data and must suit the proportions.)
Nothing it writes stays in the repository.

```
python3 art-source/blender/dogs/kit/tests/test_breed_generality.py
```

`kit/tests/test_rebuild_determinism.py` (about 6 minutes) guards the determinism invariant. It runs
QuadriFlow 12 times on the same body mesh in one process and requires one result, then copies the
Golden's `breed.py` into a temporary folder, builds `model` + `motion` there `DH_REBUILDS` times
(default 2), each in fresh processes, and requires every export, texture and report to match the
Golden's committed bytes. `DH_REBUILDS=20` is the long proof.

```
python3 art-source/blender/dogs/kit/tests/test_rebuild_determinism.py
DH_REBUILDS=20 python3 -m unittest art-source/blender/dogs/kit/tests/test_rebuild_determinism.py -k Golden
```

`kit/tests/test_fur_strand.py` (a few seconds, no Blender) checks the optional `FUR_STRAND` field:
a breed without it gets the old strand constants (so the Golden's textures cannot change), a breed
with it gets its own values in the strand noise and the strand light/dark, and a partial
`FUR_STRAND` keeps the other defaults.

```
python3 art-source/blender/dogs/kit/tests/test_fur_strand.py
```

`kit/tests/test_fur_patches.py` (a few seconds, no Blender) checks the optional `FUR_PATCHES`
field the same way: a breed without it gets the old masks (passing the coat noise changes
nothing), a dark patch raises only the dark channel and only where it lies, a light patch
lowers it, a pale patch raises the feathering channel to its strength and clears the dark
channel, only where it lies, and a plain patch scales the feathering channel down by its
strength, leaves the dark channel alone and can be whitened again by a later pale patch.

`kit/tests/test_erect_ears.py` and `kit/tests/test_sit_down_tail.py` (a few seconds each, need
`bpy` but build no dog: they loft the ears and pose a bare armature) check the optional erect-ear
and low-tail keys. Without `EARS["side"]` the ears are the old hanging loft; with it the ear's width
runs across the head and the right ear is the left's mirror image with each texel on the same face
(front or back) of both ears. `EARS["swing"]` scales the ear rotations of `Rig.set` and
`apply_pose` per axis and leaves every other bone alone. Without `SIT_DOWN["tail_lift"]` /
`["tail_lag"]` SitDown's tail lifts 18° and trails the hips by 6 frames as before; with them it
lifts and trails by the breed's values and still finishes sat on the same frame.

`kit/tests/test_curled_tail.py` (a few seconds, needs `bpy`, builds no dog: it drives the clips'
pose functions on a bare armature and records every bone rotation) checks the curled-tail keys.
Without `TAIL_SWING` every clip sets exactly the rotations it did; with it the tail bones' rotations
in Idle, Walk, Run, TailWag, PlayBow and the "wag" test pose are scaled per axis and nothing else
changes, and SitDown, SitIdle and the sit pose are untouched. Without `SIT_POSE["tail_on_ground"]`
the sit's contact groups, `solve-sit`'s fits, the SitDown / SitIdle touches and the sit check's
messages are as before; with it `False` the tail leaves all of them and a tail within 1 cm of the
ground fails the sit check. `kit/tests/test_collar_ray.py` (a few seconds, needs `bpy`) lofts the
collar around a stand-in neck with a ball in the way of the old rays: without `COLLAR["ray"]` the
strap reaches out to the ball as before; with it set nearer, the strap stays on the neck.

`kit/tests/test_fur_spots.py` (a few seconds, no Blender) checks the optional `FUR_SPOTS` field:
a breed without it, or with an empty list, gets the old masks; a spot raises the dark channel to
its strength inside its radius and changes nothing outside it nor the feathering channel; it keeps
to its regions; `wobble` moves the edge but not the middle; and the same spots paint the same masks
in fresh processes.

```
python3 art-source/blender/dogs/kit/tests/test_fur_patches.py
python3 art-source/blender/dogs/kit/tests/test_fur_spots.py
python3 art-source/blender/dogs/kit/tests/test_erect_ears.py
python3 art-source/blender/dogs/kit/tests/test_sit_down_tail.py
python3 art-source/blender/dogs/kit/tests/test_curled_tail.py
python3 art-source/blender/dogs/kit/tests/test_collar_ray.py
```

`kit/tests/test_lie_clips.py` (a few seconds; the data tests need no Blender, the rest need `bpy`
but build no dog: they pose a bare armature) checks the lie: every breed defines `LIE` and it is a
required field; the `LIE` pose puts the elbows, wrists, stifles and hocks at the breed's heights,
lays the pastern level and the paw flat, and keeps the head at its standing angle; LieDown starts
standing and its last frame is the `LIE` exactly; LieIdle closes on its first frame, breathes no
faster than once per 2 s and moves the tail or an ear now and then (still for at least half the
loop); and the lying-contact check reports a group off the ground or anything sinking.

```
python3 art-source/blender/dogs/kit/tests/test_lie_clips.py
```

### Clip invariants

> **Invariant — the wag lives in the tail (#895).** During TailWag the torso stays essentially
> still: only the tail chain swings side to side. The hips and spine may follow with at most a
> small fraction of the tail's motion (each torso bone under 2° peak to peak, and under 5% of
> `tail_1`'s swing), and the body does not bounce (the root's height varies by under 1 mm).
>
> **Invariant — a wag is not a pant (#895).** During TailWag the face and breathing are as
> gentle as standing Idle's: the jaw opens no wider and swings no more than in Idle (within 0.5°),
> and no breathing or face bone (jaw, neck, head, chest, ears) moves faster per frame than in Idle
> (within 0.1° per frame).

`kit/tests/test_tail_wag.py` (about 40 s, needs `bpy`) bakes TailWag and Idle on the Golden's rig
and enforces both invariants. It also checks that the tail still swings at least as hard as
before (`tail_1` over 35° peak to peak, the tip sweeping over 0.5 m):

```
python3 art-source/blender/dogs/kit/tests/test_tail_wag.py
```

The kit's clips (`kit/dh_dog_clips.py`), all at 30 fps and in place:

| Clip | Kind | What it is |
|---|---|---|
| Idle | loop, 4 s | breathing, a head look, ear twitches, a tail sway; paws planted |
| Walk | loop | four-beat walk from the breed's `GAITS["Walk"]` |
| Run | loop | transverse gallop from the breed's `GAITS["Run"]` |
| SitDown | one-shot | standing to the breed's `SIT` |
| SitIdle | loop | breathing and a lazy tail sweep in the sit |
| TailWag | loop, 1 s | the happy wag (the invariants above) |
| PlayBow | one-shot | bow down, bounce, back up |
| Swim | loop, 0.8 s | dog-paddle in place (#934): the front legs paddle alternately under the chest (a loop: back and down on the stroke, forward and up with the paw curled on the recovery), the hind legs kick (each diagonal pair together), the front of the body rides a little high, the head is held up with the chin clear of the water, the ears float back and the tail streams out behind as a rudder. No paw is planted; the game moves the dog |
| Shake | one-shot, 1 s | shake dry (#934): a 5 Hz wave of roll runs from the head through the neck, shoulders, ribs and hips to the tail (each link a little later than the one before), the body twists hard (the shoulders, ribs and hips each swing 14-22 degrees side to side), the ears flap and the stance braces (drops 9% of the front leg's height); starts and ends standing, all four paws planted throughout. Its ear and tail rotations go through `EARS["swing"]` and `TAIL_SWING`, so erect ears and a curled tail need no code of their own |

> **Invariant — Swim is checked against the water line, not the ground (#934).** The head and
> nose stay above the breed's water line (`SWIM["water_z"]`, or the base of the neck) in every
> frame, and the clip loops on its first frame. Shake keeps the normal ground, contact and
> foot-slide checks.

`kit/tests/test_swim_shake.py` (about 30 s, needs `bpy`) drives both clips on a bare armature (the
registry, Shake's length, planted paws, still first and last frames, the head-to-tail order of the
wave, the ear flap and the `EARS["swing"]` / `TAIL_SWING` scaling; Swim's loop, its alternating
paddle and kick and the `SWIM` key with and without it, and that no other clip changes), checks the
water-line check on made-up frames (a clear head passes with the paws below the ground; a chin or
nose below the line fails; Shake keeps the ground check), and bakes both clips on the Golden and
requires them to pass with no IK clamps:

```
python3 art-source/blender/dogs/kit/tests/test_swim_shake.py
```
