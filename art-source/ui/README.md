# art-source/ui — the UI chrome kit, as layered vector art

The shared building blocks every dialog and popup is made from — buttons, chip, panel
shell, content cards, name tag and scrim — drawn as layered SVG in both UI themes,
**Collar & Tag** (the default) and **Jelly Toybox** ([#842](https://github.com/derekwinters/lucas-doggiehood/issues/842),
part of the UI art epic). The screen-art issues reuse this kit instead of redrawing it.

Nothing here is used by the game yet, and nothing under `Assets/` changes: today the game
still paints this chrome in code (`ThemedElement` / `ThemedGui`). Swapping these exports
into the game is separate follow-up work, after Derek approves the kit.

**Source of truth.** Every colour comes from the shipped paint table,
`Assets/Scripts/Core/Ui/UiThemes.cs`, and every paint size (rim, shadow, gloss, collar
band, studs, bone proportions) from the UGUI painter, `Assets/Scripts/Unity/ThemedElement.cs`
and `Assets/Scripts/Core/Ui/BoneGeometry.cs`. The kit matches that look exactly, drawn as
clean vectors. Layout sizes come from `docs/specs/ui/shared-components.md` and the
screens' layout constants and are the same in both themes. `test_build_kit.py` holds the
kit to all of this (it reads `UiThemes.cs` directly).

## What is in the kit

Each piece is one SVG per theme under `kit/<theme>/`, with a transparent PNG at 1× (the
1920×1200 reference) and 2× under `kit/<theme>/png/` (`<piece>@1x.png`, `<piece>@2x.png`).

| Piece | Files | Collar & Tag | Jelly Toybox |
|---|---|---|---|
| Button, four roles (Positive, Primary/spend, Neutral, Disabled) | `button-<role>-96` (PillButton, 96 px), `-72` and `-56` (the small variants the screens use) | dog bone: bar 56/96 of the height, two round knobs at each end; flat role colour; 5 px shadow (none on Disabled) | gradient pill, 6 px white rim, gloss highlight, 8 px shadow; Disabled: grey gradient, 5 px shadow, no gloss |
| Pressed button | `button-<role>-<h>-pressed` (Positive, Primary, Neutral) | shadow collapsed, button dropped by its shadow offset (5 px) | the same, dropped 8 px |
| Leading-icon slot | an empty `icon-slot` group on every button, at `PaddingXPx` (48) from the left with `IconGapPx` (16) to the label | | |
| Chip | `chip-56` (breed chip / level badge) | brushed-steel pill, no shadow | neutral candy pill, white rim, gloss, no shadow |
| Name tag | `name-tag-56` | thin steel bone, 5 px shadow | pink pill, white rim, gloss, 5 px shadow, no tilt |
| Panel / dialogue-box shell | `panel` (640×360 sample, 40 px corners) | cream, red collar band with five steel studs, 8 px shadow, no outline | sky gradient, 6 px white rim, 8 px shadow, no gloss |
| Collar stud | `collar-stud` (Collar & Tag only, 8 px) | the steel stud on its own, so a stretched panel can place the five studs like the game does | — |
| Content cards | `pane` (28 px corners), `row` (24), `stat-tile` (24) | `PaneCream`, `RowCream`, `PaneCream`; flat, no shadow | white, white, light-blue tint; flat, no rim or shadow |
| Scrim | `kit/shared/scrim` | one flat swatch, **not themed**: `#2E2A26` at 0.46, the dim every centred modal uses (the onboarding reward panel uses 0.42 of the same colour) | same file |

**Layers.** Every SVG is built from named groups, so each part can be reused on its own:
`shadow`, `rim`, `fill`, `highlight`, `collar-band`, `studs` and `icon-slot`, in that
drawing order. A piece only has the groups its theme paints. There is no text in any SVG:
labels, names and numbers stay live text drawn by the game.

**Rim** (Jelly Toybox). A constant-width contour band ([#616](https://github.com/derekwinters/lucas-doggiehood/issues/616)):
the fill's own shape inflated by 6 px on every side with its corner radius grown by 6, so
the band is equally thick on straight edges and around every corner. Never an
offset-copy outline. The test ray-marches the rendered band to check it.

**Shadow.** Flat, never blurred: the piece's outer silhouette (rim included) moved
straight down by the shadow offset, in the theme's shadow colour.

**Same size in both themes.** Both themes' versions of a piece share one artboard and one
tap rect (the "a theme changes paint, never layout" invariant in
`docs/specs/world/art-style.md`). The artboard is the tap rect plus room for the widest
rim and deepest shadow either theme paints; the tap rect is always the full button rect,
bone notches included.

**Panel studs in the PNG.** The `studs` layer is in `panel.svg` but left out of
`panel@1x.png` / `@2x.png`: the studs sit at fixed sixths of the band, so baking them into
a 9-sliced image would smear them. Place five `collar-stud` exports on the band instead,
centred at 1/6, 2/6 … 5/6 of its width (`ThemedElement` does the same).

## Palette

Every colour the kit uses, by its `UiThemes.cs` name.

| Theme | `UiThemes` name | Hex | Used for |
|---|---|---|---|
| Collar & Tag | `LeafGreen` | #78AE34 | Positive button |
| Collar & Tag | `CollarRed` | #D64545 | Primary/spend button |
| Collar & Tag | `BoneCream` | #EFE0C2 | Neutral button |
| Collar & Tag | `DisabledGrey` | #DCD6CB | Disabled button |
| Collar & Tag | `PanelCream` | #FFF6E5 | Panel fill |
| Collar & Tag | `PaneCream` | #F6EAD0 | Pane and stat tile |
| Collar & Tag | `RowCream` | #FFFBF1 | Row |
| Collar & Tag | `SteelLight` → `SteelDark` | #F4F7F9 → #AEB9C4 | Name tag and chip (brushed steel) |
| Collar & Tag | `CollarBandHex` | #D64545 | Collar band |
| Collar & Tag | `CollarStudHex` | #F4F7F9 | Studs |
| Collar & Tag | `ShadowNavy` | #22313F | Shadow, at 0.28 opacity |
| Jelly Toybox | `LimeTop` → `LimeBottom` | #A2EE62 → #3FAD27 | Positive button |
| Jelly Toybox | `OrangeTop` → `OrangeBottom` | #FFC861 → #FF7A1A | Primary/spend button |
| Jelly Toybox | `CandyNeutralTop` → `CandyNeutralBottom` | #F6F8FC → #BCC8DB | Neutral button and chip |
| Jelly Toybox | `JellyDisabledTop` → `JellyDisabledBottom` | #E4E8EE → #BFC6D1 | Disabled button |
| Jelly Toybox | `PinkTop` → `PinkBottom` | #FF8CD9 → #D63AA8 | Name tag |
| Jelly Toybox | `SkyTop` → `SkyBottom` | #6CCBFF → #2F87E6 | Panel fill |
| Jelly Toybox | `JellyCardWhite` | #FFFFFF | Pane and row |
| Jelly Toybox | `JellyCardTint` | #EAF5FF | Stat tile |
| Jelly Toybox | `JellyRim` | #FFFFFF | Rim (6 px) |
| Jelly Toybox | `White` | #FFFFFF | Gloss highlight, at 0.38 opacity |
| Jelly Toybox | `JellyShadow` | #12306B | Shadow, at 0.45 opacity |
| Both (not themed) | `ScrimColor` | #2E2A26 | Scrim, at 0.46 opacity (`ConfirmationDialog.ScrimColor`; not in `UiThemes`) |

Gradients run top to bottom across the fill. Shadow offsets: 8 px on the panel and on
Jelly Toybox's Positive/Primary/Neutral buttons, 5 px on Collar & Tag's buttons, both
name tags and Jelly Toybox's Disabled button, none on chips, cards and Collar & Tag's
Disabled button (exactly as `UiThemes.cs` sets them). Gloss: white at 0.38 over the top
half of the fill, inset 8 px at the sides and 6 px at the top.

## 9-slice borders

Borders in px at 1× (double them for 2×), measured on the exported PNG: left, top, right,
bottom. Each border covers the artboard margin (rim and shadow) plus the corner, so a
later Unity swap can stretch the centre without distorting corners, rim or shadow.
Buttons, chips and name tags have a fixed height per export, so their top and bottom
borders add up to the full height and they stretch sideways only. The scrim stretches
everywhere (borders 0). `collar-stud` is not stretched.

| Export | Left | Top | Right | Bottom | Artboard | Tap rect |
|---|---|---|---|---|---|---|
| `collar-and-tag/button-positive-96` | 54 | 54 | 54 | 62 | 332×116 | 320×96 at (6, 6) |
| `collar-and-tag/button-positive-96-pressed` | 54 | 54 | 54 | 62 | 332×116 | 320×96 at (6, 6) |
| `collar-and-tag/button-primary-96` | 54 | 54 | 54 | 62 | 332×116 | 320×96 at (6, 6) |
| `collar-and-tag/button-primary-96-pressed` | 54 | 54 | 54 | 62 | 332×116 | 320×96 at (6, 6) |
| `collar-and-tag/button-neutral-96` | 54 | 54 | 54 | 62 | 332×116 | 320×96 at (6, 6) |
| `collar-and-tag/button-neutral-96-pressed` | 54 | 54 | 54 | 62 | 332×116 | 320×96 at (6, 6) |
| `collar-and-tag/button-disabled-96` | 54 | 54 | 54 | 59 | 332×113 | 320×96 at (6, 6) |
| `collar-and-tag/button-positive-72` | 42 | 42 | 42 | 50 | 252×92 | 240×72 at (6, 6) |
| `collar-and-tag/button-positive-72-pressed` | 42 | 42 | 42 | 50 | 252×92 | 240×72 at (6, 6) |
| `collar-and-tag/button-primary-72` | 42 | 42 | 42 | 50 | 252×92 | 240×72 at (6, 6) |
| `collar-and-tag/button-primary-72-pressed` | 42 | 42 | 42 | 50 | 252×92 | 240×72 at (6, 6) |
| `collar-and-tag/button-neutral-72` | 42 | 42 | 42 | 50 | 252×92 | 240×72 at (6, 6) |
| `collar-and-tag/button-neutral-72-pressed` | 42 | 42 | 42 | 50 | 252×92 | 240×72 at (6, 6) |
| `collar-and-tag/button-disabled-72` | 42 | 42 | 42 | 47 | 252×89 | 240×72 at (6, 6) |
| `collar-and-tag/button-positive-56` | 34 | 34 | 34 | 42 | 204×76 | 192×56 at (6, 6) |
| `collar-and-tag/button-positive-56-pressed` | 34 | 34 | 34 | 42 | 204×76 | 192×56 at (6, 6) |
| `collar-and-tag/button-primary-56` | 34 | 34 | 34 | 42 | 204×76 | 192×56 at (6, 6) |
| `collar-and-tag/button-primary-56-pressed` | 34 | 34 | 34 | 42 | 204×76 | 192×56 at (6, 6) |
| `collar-and-tag/button-neutral-56` | 34 | 34 | 34 | 42 | 204×76 | 192×56 at (6, 6) |
| `collar-and-tag/button-neutral-56-pressed` | 34 | 34 | 34 | 42 | 204×76 | 192×56 at (6, 6) |
| `collar-and-tag/button-disabled-56` | 34 | 34 | 34 | 39 | 204×73 | 192×56 at (6, 6) |
| `collar-and-tag/chip-56` | 34 | 34 | 34 | 34 | 172×68 | 160×56 at (6, 6) |
| `collar-and-tag/name-tag-56` | 34 | 34 | 34 | 39 | 212×73 | 200×56 at (6, 6) |
| `collar-and-tag/panel` | 46 | 46 | 46 | 54 | 652×380 | 640×360 at (6, 6) |
| `collar-and-tag/pane` | 28 | 28 | 28 | 28 | 320×200 | 320×200 at (0, 0) |
| `collar-and-tag/row` | 24 | 24 | 24 | 24 | 480×96 | 480×96 at (0, 0) |
| `collar-and-tag/stat-tile` | 24 | 24 | 24 | 24 | 200×120 | 200×120 at (0, 0) |
| `jelly-toybox/button-positive-96` | 54 | 54 | 54 | 62 | 332×116 | 320×96 at (6, 6) |
| `jelly-toybox/button-positive-96-pressed` | 54 | 54 | 54 | 62 | 332×116 | 320×96 at (6, 6) |
| `jelly-toybox/button-primary-96` | 54 | 54 | 54 | 62 | 332×116 | 320×96 at (6, 6) |
| `jelly-toybox/button-primary-96-pressed` | 54 | 54 | 54 | 62 | 332×116 | 320×96 at (6, 6) |
| `jelly-toybox/button-neutral-96` | 54 | 54 | 54 | 62 | 332×116 | 320×96 at (6, 6) |
| `jelly-toybox/button-neutral-96-pressed` | 54 | 54 | 54 | 62 | 332×116 | 320×96 at (6, 6) |
| `jelly-toybox/button-disabled-96` | 54 | 54 | 54 | 59 | 332×113 | 320×96 at (6, 6) |
| `jelly-toybox/button-positive-72` | 42 | 42 | 42 | 50 | 252×92 | 240×72 at (6, 6) |
| `jelly-toybox/button-positive-72-pressed` | 42 | 42 | 42 | 50 | 252×92 | 240×72 at (6, 6) |
| `jelly-toybox/button-primary-72` | 42 | 42 | 42 | 50 | 252×92 | 240×72 at (6, 6) |
| `jelly-toybox/button-primary-72-pressed` | 42 | 42 | 42 | 50 | 252×92 | 240×72 at (6, 6) |
| `jelly-toybox/button-neutral-72` | 42 | 42 | 42 | 50 | 252×92 | 240×72 at (6, 6) |
| `jelly-toybox/button-neutral-72-pressed` | 42 | 42 | 42 | 50 | 252×92 | 240×72 at (6, 6) |
| `jelly-toybox/button-disabled-72` | 42 | 42 | 42 | 47 | 252×89 | 240×72 at (6, 6) |
| `jelly-toybox/button-positive-56` | 34 | 34 | 34 | 42 | 204×76 | 192×56 at (6, 6) |
| `jelly-toybox/button-positive-56-pressed` | 34 | 34 | 34 | 42 | 204×76 | 192×56 at (6, 6) |
| `jelly-toybox/button-primary-56` | 34 | 34 | 34 | 42 | 204×76 | 192×56 at (6, 6) |
| `jelly-toybox/button-primary-56-pressed` | 34 | 34 | 34 | 42 | 204×76 | 192×56 at (6, 6) |
| `jelly-toybox/button-neutral-56` | 34 | 34 | 34 | 42 | 204×76 | 192×56 at (6, 6) |
| `jelly-toybox/button-neutral-56-pressed` | 34 | 34 | 34 | 42 | 204×76 | 192×56 at (6, 6) |
| `jelly-toybox/button-disabled-56` | 34 | 34 | 34 | 39 | 204×73 | 192×56 at (6, 6) |
| `jelly-toybox/chip-56` | 34 | 34 | 34 | 34 | 172×68 | 160×56 at (6, 6) |
| `jelly-toybox/name-tag-56` | 34 | 34 | 34 | 39 | 212×73 | 200×56 at (6, 6) |
| `jelly-toybox/panel` | 46 | 46 | 46 | 54 | 652×380 | 640×360 at (6, 6) |
| `jelly-toybox/pane` | 28 | 28 | 28 | 28 | 320×200 | 320×200 at (0, 0) |
| `jelly-toybox/row` | 24 | 24 | 24 | 24 | 480×96 | 480×96 at (0, 0) |
| `jelly-toybox/stat-tile` | 24 | 24 | 24 | 24 | 200×120 | 200×120 at (0, 0) |
| `shared/scrim` | 0 | 0 | 0 | 0 | 16×16 | — |

## Rebuilding

```sh
pip install cairosvg pillow numpy
python3 art-source/ui/build_kit.py            # write every SVG and PNG, then self-check
python3 art-source/ui/build_kit.py --check    # self-check only: exit 1 on drift
python3 -m unittest discover -s art-source/ui -p 'test_*.py'
```

The self-check renders the whole kit in memory and compares it byte for byte with the
files in `kit/`, reporting any export that is **missing**, **stale** or **unexpected**.
All sizes and paint values are named constants at the top of `build_kit.py`; change them
there and rebuild, never edit an export by hand. Byte-identical output holds for a given
toolchain: the committed files were built with Python 3.13, CairoSVG 2.9.1 (cairo 1.18.0),
Pillow 13 and NumPy 2.5; a different cairo version may anti-alias slightly differently.

Everything in `kit/` is committed (SVGs and PNGs, about 1 MB).
