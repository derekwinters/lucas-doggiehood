# art-source/ui — the UI chrome kit, HUD art, world markers, dialogue art, profile cards, popups, Settings menu and app icon, as layered vector art

The shared building blocks every dialog and popup is made from — buttons, chip, panel
shell, content cards, name tag and scrim — drawn as layered SVG in both UI themes,
**Collar & Tag** (the default) and **Jelly Toybox** ([#842](https://github.com/derekwinters/lucas-doggiehood/issues/842),
part of the UI art epic). The screen-art issues reuse this kit instead of redrawing it.

The kit pieces in `kit/` (except the pressed buttons) are in the game
([#957](https://github.com/derekwinters/lucas-doggiehood/issues/957)):
`python3 art-source/ui/import_chrome_kit.py` copies their 2x exports to
`Assets/Art/UI/Chrome/Resources/UiChrome/` and writes each `.meta` (Sprite, the 9-slice
border below at 2x, no mipmaps, clamped, pinned GUID); re-run it after a rebuild changes
an export, and Core's `UiChromeKitImportTests` fails until you do. The game's
`UiChromeKit` catalog copies the border table below, checked by a Core test. The HUD
pieces (`hud-chip`, `toast`, `gear-button`, `coin-60`) are in the game too
([#958](https://github.com/derekwinters/lucas-doggiehood/issues/958)): the same script copies
them to `.../UiChrome/hud/<theme>/`; the one `coin-60` sprite draws every coin in the game.
The world markers (`speech-bubble`, `lock-gold`, `lock-grey`) are in the game too
([#959](https://github.com/derekwinters/lucas-doggiehood/issues/959)): the same script copies
them to `.../UiChrome/markers/<theme>/`.
The onboarding coach pieces (`coach-bar`, `paw-badge`, and the shared `gesture-arrow`) are in
the game too ([#960](https://github.com/derekwinters/lucas-doggiehood/issues/960)): the same
script copies them to `.../UiChrome/onboarding/<theme>/` and `.../UiChrome/onboarding/shared/`.
The conversation panel needed no new piece; it draws the kit's panel, name tag and buttons.
The popups' own pieces (`close-button`, `portrait-ring-176`, `portrait-ring-72`) are in the game too
([#961](https://github.com/derekwinters/lucas-doggiehood/issues/961)): the same script copies them to
`.../UiChrome/shared/<theme>/`; the rest of each popup is kit, HUD and scrim art already in the game.
The profile cards' own pieces (`portrait-frame` and the `pip-filled` / `pip-empty` pips) are in the game too
([#962](https://github.com/derekwinters/lucas-doggiehood/issues/962)): the same script copies the frame to
`.../UiChrome/shared/<theme>/` and the pips to `.../UiChrome/profiles/<theme>/`; the rest of each card is kit art.
The Settings menu's own pieces (the four tabs, `toggle-track-on` / `toggle-track-off`, `toggle-knob`,
`theme-card` and `theme-card-selected`) are in the game too
([#963](https://github.com/derekwinters/lucas-doggiehood/issues/963)): the same script copies them to
`.../UiChrome/settings/<theme>/`; the rest of the menu is kit and close-button art, and the reference renders stay here.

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

## HUD pieces

The always-on-screen HUD art ([#843](https://github.com/derekwinters/lucas-doggiehood/issues/843)):
the currency chip, the Settings gear button, the toast card and the coin token, one SVG
per theme under `hud/<theme>/` with 1× and 2× PNGs under `hud/<theme>/png/`. The chip, gear
and toast are built by the kit's own layer builder (same `shadow`, `rim`, `fill` and
`highlight` drawing as the kit chip), so they follow every kit rule above. Sizes come from
`docs/specs/ui/hud.md`, `toast.md` and `shared-components.md` → CurrencyChip, and both
themes share one artboard and tap rect per piece.

| Piece | Files | `UiThemes` element | Collar & Tag | Jelly Toybox |
|---|---|---|---|---|
| Currency chip | `hud-chip` (88 px tall; 205 px sample, the hud.html "128" chip; stretches sideways) | `HudChip` | brushed-steel pill, 5 px shadow | neutral candy pill, white rim, gloss, 5 px shadow |
| Settings gear button | `gear-button` (88 px, not stretched) | `GearButton` | tennis-ball disc (plain, no seam lines), 5 px shadow | glossy blue disc, white rim, gloss, 5 px shadow |
| Gear glyph | the `gear-glyph` layer inside `gear-button` | `GearButton` text colour | navy `Navy` | white `White` |
| Toast card | `toast` (88 px tall; 640 px sample, the toast.html toast; stretches up to `ToastMaxWidthPx` 1080) | `Toast`, in the **panel's** colours ([#1025](https://github.com/derekwinters/lucas-doggiehood/issues/1025)) | cream `PanelCream` pill, 5 px shadow, no collar band | sky-gradient pill, white rim, no gloss, 5 px shadow |
| Coin token | `coin-60` (HUD chip and toast), `coin-56` (onboarding reward button), `coin-40` (Yes cost badge) | `Coin` | brass Bone Coin | glossy gold Bone Coin |

**Coin slot.** `hud-chip` and `toast` carry an empty `coin-slot` group where the game draws
the coin: `OutlineThicknessPx` + `PaddingLeftPx` = 20 px in from the tap rect's left edge,
vertically centred, 60 px across. Place a `coin-60` export there. The balance and the toast
message stay live text.

**Gear glyph.** HudOverlay's procedural gear as one vector shape: 8 teeth 14 px across on
a 26 px orbit, fused to a 46 px body, with an 18 px hub. The hub is a real hole, so the
disc's own fill shows through it (the game paints the hub in the fill colour).

**Coin token (Bone Coin).** Drawn to the approved spec in `docs/specs/world/art-style.md`
→ "Coin token: Bone Coin" ([#1023](https://github.com/derekwinters/lucas-doggiehood/issues/1023)),
in a 100×100 box exported at each in-game size: a round coin (radius 46), a raised inner
rim (radius 38) and one chunky bone (48×14 bar, four knobs of radius 8.5) rising 35° from
lower-left to upper-right, about 70% of the coin across. No numbers or words. Layers:
`face`, `sheen`, `edge`, `inner-rim`, `bone-shadow`, `bone-highlight`, `bone` (Collar & Tag);
`drop-edge`, `rim`, `face`, `gloss`, `inner-rim`, `bone-shadow`, `bone`, `glint` (Jelly
Toybox). A test renders the 40 px coin and checks the bone still reads as one rising,
elongated shape with a clearly darker edge.

| Theme | Part | Hex |
|---|---|---|
| Collar & Tag | Face (`BrassLight` → `BrassDark`) | #F8DE90 → #C69628 |
| Collar & Tag | Outer edge, 3 units wide | #8F6610 |
| Collar & Tag | Inner rim line, with its highlight just inside | #9C7212, #FFF6D2 |
| Collar & Tag | Bone (top → bottom) | #EDC965 → #B5841C |
| Collar & Tag | Bone emboss: highlight copy up-left, shadow copy down-right at 0.75 | #FFF6D2, #8F6610 |
| Collar & Tag | Pale sheen, top-left, at 0.35 | #FFF6D2 |
| Jelly Toybox | Face (`GoldTop` → `GoldBottom`) | #FFE27A → #F2A81A |
| Jelly Toybox | White rim (3.5% of the diameter) and navy drop edge 3 units below | #FFFFFF, #12306B |
| Jelly Toybox | Inner rim line, with its highlight just inside | #E0900E, #FFF3B0 |
| Jelly Toybox | Bone (top → bottom), with a soft shadow 3 units below at 0.55 | #F08A12 → #C85A06, #A84A00 |
| Jelly Toybox | Gloss band over the top (under the bone) at 0.35, and a glint upper-left at 0.85 | #FFFFFF |

**Delta label.** The floating `+N` / `−N` under the chip is live text, so it has no art.
Its colours are the theme's Positive and Primary button tops (`HudOverlay.DeltaColor`):
`LeafGreen` / `CollarRed` in Collar & Tag, `LimeTop` / `OrangeTop` in Jelly Toybox.

## World markers

The two little markers that float over the 3D world ([#844](https://github.com/derekwinters/lucas-doggiehood/issues/844)):
the speech bubble over a dog with something to say, and the lock on each unlockable map
tile. One SVG per theme under `markers/<theme>/`, with 1× and 2× PNGs under
`markers/<theme>/png/`. Neither is stretched, and both themes share one artboard per
marker, so a theme switch or a gold/grey swap never moves anything.

| Marker | Files | `UiThemes` element | Collar & Tag | Jelly Toybox |
|---|---|---|---|---|
| Speech bubble | `speech-bubble` (104×109: the 104 px bubble plus its 5 px shadow) | `SpeechBubble` | steel disc `SteelLight` → `SteelDark`, 5 px navy shadow; navy `Navy` tail and dots | candy disc `CandyNeutralTop` → `CandyNeutralBottom`, 6 px white rim, gloss, 5 px shadow; white tail, `JellyBlueDark` dots |
| Lock, gold (can afford) | `lock-gold` (100×100; exported at 100 and 200 px) | `Emblem` | brass tag `BrassLight` → `BrassDark` on a steel ring, 5 px shadow, padlock embossed in `PawHex` | glossy gold disc `GoldTop` → `GoldBottom`, white rim, gloss, 5 px shadow, no ring, padlock in `JellyBlueDark` |
| Lock, grey (can't afford) | `lock-grey` (100×100) | the theme's disabled paint (`ButtonDisabled`) | `DisabledGrey` tag on the same steel ring, 5 px shadow, padlock in `DisabledText` | `JellyDisabledTop` → `JellyDisabledBottom` disc, white rim, **no gloss**, 5 px shadow, padlock in `JellyDisabledText` |

**Speech bubble.** Drawn the way `HudOverlay.DrawSpeechBubbleIcon` draws it, at the
`SpeechBubbleIndicator` sizes in `docs/specs/ui/shared-components.md`: a 104 px disc (the
Jelly Toybox rim sits inside that edge), a 24 px tail disc tucked under the bubble's lower
left, and three 13 px dots two diameters apart across the centre. The tail takes the rim
colour when the theme has a rim, else the text colour. Layers, in drawing order: `tail`,
`shadow`, `rim`, `body`, `highlight`, `dots` (a theme only has the ones it paints). The
bob is motion, not art.

**Lock.** A round tag 76 px across, centred 6 px below the middle of the 100-unit box so
the Collar & Tag ring fits above it; the tag sits in the same place in both themes. The
Collar & Tag ring (`SteelLight` → `SteelDark`, rim `SteelRim`, 10 px outer and 5.5 px
inner radius) sits behind the tag's top edge so the tag hangs from it. The padlock stamp is
one shape: a 32×24 body, a U shackle and a keyhole cut through. Gold and grey share every
outline (ring, tag, shadow and stamp); only the paint changes. Layers, in drawing order:
`shadow`, `ring`, `rim`, `tag`, `highlight`, `padlock-stamp`.

**Replaces a Kenney source.** The lock replaced the Kenney CC0 padlock silhouette the game
used to recolour in code (`Assets/Art/UI/ExpansionIndicator/Resources/locked.png`, tinted by
`TintedIcon`). [#959](https://github.com/derekwinters/lucas-doggiehood/issues/959) swapped these
exports in and removed `locked.png`. Its world size stays `WorldBuilder.ExpansionIndicatorWorldSize`.

## Conversation panel and onboarding coach

The dialogue box that opens when you tap a dog's speech bubble, and the first-launch coach
prompt with its phase-title tab, paw badge and gesture arrow ([#845](https://github.com/derekwinters/lucas-doggiehood/issues/845)).
Pieces under `onboarding/<theme>/`, the theme-independent arrow under `onboarding/shared/`
and the conversation reference under `conversation/<theme>/`, each with 1× and 2× PNGs in
the folder's `png/`. Sizes come from `docs/specs/ui/onboarding-overlay.md` and
`conversation-panel.md` and their layout constants (`OnboardingOverlay`,
`ConversationPresenter`); the reference renders line up with `onboarding-overlay.html` and
`conversation-panel.html`.

| Piece | Files | `UiThemes` element | Collar & Tag | Jelly Toybox |
|---|---|---|---|---|
| Coach bar | `coach-bar` (900×88: `CoachWidthPx` × `CoachHeightPx`, 44 px corners; stretches both ways) | `CoachCard`, painted exactly like the panel | cream `PanelCream`, red collar band with five steel studs, 8 px shadow | sky gradient `SkyTop` → `SkyBottom`, 6 px white rim, 8 px shadow, no gloss |
| Paw badge | `paw-badge` (52 px disc plus its 5 px shadow, not stretched) | `Emblem`, with the paw in its text colour | brass disc `BrassLight` → `BrassDark`, 5 px shadow, no ring, paw in `BrassText` | glossy gold disc `GoldTop` → `GoldBottom`, white rim, gloss, 5 px shadow, paw in `JellyBlueDark` |
| Phase-title tab | no new file: the kit's `name-tag-56` | `NameTag` | steel bone | pink pill |
| Gesture arrow | `shared/gesture-arrow` (206×62, one file for both themes) | not themed | gold `#FFC23C` (`CandyChrome.GoldColor`) with a 6 px ink `#2E2A26` outline | same file |
| Coach reference | `coach-reference` (912×200) | — | the bar grown to 152 px (88 + 48 + 16, the tab shown), the tab and the badge | same layout |
| Conversation reference | `conversation-panel-reference` (1052×364) | — | the kit panel stretched to 1040×316, the name tag and two 96 px buttons (Neutral "Not now", Positive accept) | same layout |

**Coach bar.** The coach card is a rounded rect with 44 px corners, so at its 88 px minimum
it is a full pill. When the phase-title tab is shown the bar grows to 152 px or more; the
9-slice stretches the middle row, so the corners keep their 44 px radius and the collar band
stays inside them. Layers: `shadow`, `rim`, `fill`, `collar-band`, `studs` (the PNG leaves
the studs out, exactly like the kit `panel`; place `collar-stud` exports at sixths of the
band). The art carries the band because the paint table gives `CoachCard` the band; since
#960 the game draws it, with the studs placed on it the same way (the procedural fallback
still skips it).

**Paw badge.** The emblem disc (the Jelly Toybox rim sits inside the 52 px edge, as
`ThemedGui` draws it) and a separate `paw` layer: `OnboardingOverlay.DrawPawBadge`'s paw, a
15 px pad 6 px below centre and three 9 px toes, 12 px either side and 11 px up (the middle
one 5 px higher). Layers: `shadow`, `rim`, `disc`, `highlight`, `paw`.

**Gesture arrow.** Pointing right; the game rotates it to the four directions about its
centre. The outline is the wireframe mockup's arrow: a 200 px arrow (`ArrowLengthPx`), a
22 px shaft (`ArrowThicknessPx`) and a head 56 px wide and 56 px long (`ArrowHeadSizePx`),
with the 6 px ink stroke (`ArrowOutlineThicknessPx`) centred on its edge and rounded at the
corners, so the artboard is 3 px larger on every side. Layers: `fill`, `outline`. The 0.92
see-through (`ArrowFillOpacity`) is not baked in: the game applies it when drawing.

**Replaces a Kenney source.** The arrow replaced the Kenney CC0 `arrowRight` sprite the game
used to tint gold in code (`Assets/Art/UI/Onboarding/GestureArrow/Resources/arrowRight.png`).
No Kenney geometry is traced or reused. [#960](https://github.com/derekwinters/lucas-doggiehood/issues/960)
swapped the export in and removed `arrowRight.png` and its `TintedIcon` recolour.

**Reference renders.** `coach-reference` and `conversation-panel-reference` show how the
pieces fit, composed only from kit pieces and the paw badge: each piece is one top-level
group (`coach-bar`, `phase-title-tab`, `paw-badge`; `panel`, `name-tag`, `button-neutral`,
`button-positive`) holding that piece's own layers, their ids prefixed `<group>--`. The
name tag and buttons use the kit's sample widths; in the game their labels size them. The
conversation body is the mockup's two-line request (two 34 px lines at a 1.4 line height,
rounded up to 96 px). Message, names and labels stay live text, so there is none here.

## Profile cards and the shared close button and portrait frames

The dog profile and house profile cards ([#847](https://github.com/derekwinters/lucas-doggiehood/issues/847)).
Most of each card is kit pieces (panel, chip, stat tile, row, buttons); this adds the pieces
the kit lacks. The close button and the portrait frames are reused by the welcome pop-up
([#846](https://github.com/derekwinters/lucas-doggiehood/issues/846)) and Settings
([#848](https://github.com/derekwinters/lucas-doggiehood/issues/848)), so they live under
`shared/<theme>/`; the pips and the two reference renders live under `profiles/<theme>/`.
Each folder has 1× and 2× PNGs in its `png/`. Sizes come from `docs/specs/ui/dog-profile.md`,
`house-profile.md` and `welcome-popup.md` and their layout constants (`DogProfileOverlay`,
`HouseProfileOverlay`, `WelcomePopup`); the paint from `UiThemes` and `ThemedRim`.

| Piece | Files | `UiThemes` element | Collar & Tag | Jelly Toybox |
|---|---|---|---|---|
| Close button | `close-button` (72 px disc; 84×89 artboard, not stretched) | `CloseButton` | steel disc `SteelLight` → `SteelDark`, 5 px navy shadow | candy disc `CandyNeutralTop` → `CandyNeutralBottom`, 6 px white rim, gloss, 5 px shadow |
| Close glyph (mockup only) | the `x-glyph` layer inside `close-button`, **left out of the PNG** | `CloseButton` text colour | navy `Navy` | `JellyBlueDark` |
| Portrait frame, square | `portrait-frame` (220 px opening; 9-slices down to the 96 px resident avatar) | `PortraitRing` | two-step ring: 6 px `SteelRim` band, with a 12 px outer step in `PortraitFill` behind it | 6 px white `JellyRim` band |
| Portrait frame, round | `portrait-ring-176` (welcome medal, 8 px ring), `portrait-ring-72` (member chips, 5 px) | `PortraitRing` | the same two bands as annuli (8 + 16, 5 + 10 px) | white band (8, 5 px) |
| Level pips | `pip-filled`, `pip-empty` (28 px, not stretched) | `PipFilled`, `PipEmpty` | brass disc `BrassLight` → `BrassDark` (no paw); flat `DisabledGrey` | glossy gold `GoldTop` → `GoldBottom`; `JellyDisabledTop` → `JellyDisabledBottom`, no gloss |
| Level badge, breed chips | no new file: the kit's `chip-56` (the resident chip is the same paint at 52 px) | `Chip` | steel pill | candy pill |
| Stat tiles, resident rows | no new file: the kit's `stat-tile` and `row`, stretched | `StatTile`, `Row` | `PaneCream`, `RowCream` | `JellyCardTint`, white |
| Home, Upgrade, *Max level* | no new file: the kit's Positive, Primary and Disabled 96 px buttons | `ButtonPositive`, `ButtonPrimary`, `ButtonDisabled` | bones | pills |
| Dog profile reference | `dog-profile-reference` (924×630) | — | the panel stretched to 900×592, portrait frame, breed chip, two stat tiles, Home and the close | same layout |
| House profile reference | `house-profile-reference` (924×824) | — | the panel stretched to 900×786, thumbnail frame, `Lv` badge and four pips (level 2), two resident rows with avatar frames and breed chips, Upgrade and the close | same layout |

**Close button.** The disc is the 72 px fill; the Jelly Toybox rim sits outside it, as
`ThemedElement` paints a shaped element, so both themes share the 84×89 artboard with the
tap rect at (6, 6). The ✕ stays live text (a 38 px glyph in the button's text colour), so
the `x-glyph` layer is only a mockup in the SVG: two round-capped strokes, 22 px across.
Layers: `shadow`, `rim`, `fill`, `highlight`, `x-glyph`.

**Portrait frame.** The portraits, the house thumbnail and the avatars are live renders
(`PortraitCamera`), so the frame is hollow: the opening is transparent and the render shows
through it. Each band is a constant-width contour ([#616](https://github.com/derekwinters/lucas-doggiehood/issues/616)):
the opening inflated by the band's width with its corner radius grown by the same, exactly
as `ThemedRim` draws it. The square opening has square corners
(`CandyChromeUgui.FrameCornerRadiusPx` = 0), so the outer corners round to the band width.
Collar & Tag's two-step ring is `ThemedRim`'s second band: `RingWidthMultiplier` (2) times
the rim wide, behind the rim, in the style's fill colour (`PortraitFill`, #C9C1B2). Both
themes share the artboard sized for that outer step. Layers: `ring-step` (Collar & Tag
only), `rim`. No shadow. The round frames take the ring widths `WelcomePopup` sets
(`PortraitOutlineThicknessPx` 8, `MemberChipOutlineThicknessPx` 5).

**Reference renders.** `dog-profile-reference` and `house-profile-reference` line up with
`dog-profile.html` and `house-profile.html`: every piece sits where the overlay places it,
composed only from kit pieces and the pieces above, each as one top-level group holding its
own layers with ids prefixed `<group>--` (as the #845 references). The kit pieces are drawn
at their layout sizes, the way a 9-slice stretches them: the stat tiles 393×104, the rows
804×120, the level badge 150×56, the resident chips 300×52 and Home 240×96. The dog breed
chip uses the kit's 160 px sample width; in the game its label sizes it. The close button
follows the mockups' overhang (18 px above the card and 12 px past its right edge); the game
places it flush inside the corner today. The house is the mockups' sample: level 2, two
residents, Upgrade affordable. Names, labels, the ✕ and the portraits are live, so none are
drawn here.

## Popups: confirmation dialog and welcome pop-up

The Yes/No confirmation dialog and the welcome pop-up ([#846](https://github.com/derekwinters/lucas-doggiehood/issues/846)),
as reference renders under `popups/<theme>/` (1× and 2× PNGs in its `png/`). They need no
new piece: every part is already a kit, HUD or shared export, so this folder holds only the
compositions. Layout comes from `docs/specs/ui/confirmation-dialog.md` and `welcome-popup.md`,
their mockups and the overlays' constants (`ConfirmationDialog`, `WelcomePopup`). The retired
onboarding reward panel (`onboarding-reward.md`, replaced by the toast) is **not** drawn, and
neither is its star medal (Derek, 2026-12-01).

| Reference | Files (1920×1200) | Built from |
|---|---|---|
| Confirmation, no cost | `confirmation-reference` | `scrim`, the kit `panel` stretched to 760×358, Neutral **No** and Positive **Yes**, each 316×96 |
| Confirmation, with a cost | `confirmation-cost-reference` | the same, plus `coin-40` (`Coin`, #843) on **Yes** |
| Confirmation, Yes disabled | `confirmation-disabled-reference` | the same, with **Yes** in the Disabled paint; the coin stays (#690) |
| Welcome, one dog | `welcome-reference` | `scrim`, the kit `panel` stretched to 820×578, the kit `button-positive-96` (**Say hi!**), `portrait-ring-176` as the medal and `close-button` (#847) |
| Welcome, two-dog household | `welcome-household-reference` | the same at 820×716, plus a `portrait-ring-72` member chip per dog (`PortraitRing`) |

Each reference is the whole 1920×1200 screen: the kit scrim (`ScrimColor` at 0.46) over it
and the card centred, as `DialogAnchor` / `WelcomeAnchor` place it. Inside the card, pieces
sit where the mockups put them (content inset by the mockups' 6 px card outline): the medal
rises 88 px above the top edge, centred, and the close sits flush in the top-right corner, drawn
above the medal. Each part is one top-level group (`scrim`, `panel`, `button-no`, `button-yes`,
`cost-coin`, `member-chip-<n>`, `button-say-hi`, `portrait-medal`, `close-button`) holding its
own layers, ids prefixed `<group>--`. Titles, body, names, the cost amount, labels, the ✕ and
the portraits are live, so none are drawn; the references reserve the mockup samples' line
boxes, rounded up (title 49, body 45; heading 114 for two lines, name 44, meta 38, member name
30). The coin sits where `ConfirmationDialog` centres the Yes content for the mockup's "Yes" and
"100" (66 and 67 px wide). The household is the mockup's two-dog sample.

## Settings menu

The Settings menu ([#848](https://github.com/derekwinters/lucas-doggiehood/issues/848)): the
pieces the kit lacks and three pane reference renders, under `settings/<theme>/` (1× and 2× PNGs
in its `png/`). Sizes come from `docs/specs/ui/settings.md` and `SettingsPanel`'s constants, the
paint from `UiThemes` exactly as #1022 ships it. The **debug tuning menu is not drawn**: it stays
drawn in code as a plain developer tool (Derek, 2026-12-01), so there are no slider or reset
button exports. The tabs carry no icons (the spec gives them none) and no label: labels, the
"Selected" mark, theme names and the ✕ are live text.

| Piece | Files | `UiThemes` element | Collar & Tag | Jelly Toybox |
|---|---|---|---|---|
| Sidebar tab | `tab-active-96`, `tab-inactive-96` (360×96) | `TabActive`, `TabInactive` | collar-red `CollarRed` bone; steel bone `SteelLight` → `SteelDark`; 5 px navy shadow | orange pill `OrangeTop` → `OrangeBottom`; candy pill `CandyNeutralTop` → `CandyNeutralBottom`; 6 px white rim, gloss, 8 px shadow |
| Debug sub-tab | `tab-active-72`, `tab-inactive-72` (190×72) | `TabActive`, `TabInactive` | the same, at 72 px | the same, at 72 px |
| Toggle track | `toggle-track-on`, `toggle-track-off` (104×56) | `ToggleTrackOn`, `ToggleTrackOff` | flat leaf `LeafGreen`; flat `DisabledGrey`; no shadow | lime `LimeTop` → `LimeBottom`; `JellyDisabledTop` → `JellyDisabledBottom`; 6 px white rim, no gloss, no shadow |
| Toggle knob | `toggle-knob` (44 px, not stretched) | `ToggleKnob` | tennis ball `TennisBall` → `TennisBallDark` | candy disc `CandyNeutralTop` → `CandyNeutralBottom` with gloss, no rim |
| Theme card | `theme-card`, `theme-card-selected` (388×380) | `ThemeCard`, `ThemeCardSelected` | flat `RowCream`; selected adds an 8 px `CollarRed` rim | flat white `JellyCardWhite`; selected adds an 8 px `OrangeBottom` rim |
| Panel, pane, rows, action pills, close | no new file: the kit's `panel`, `pane`, `row` and `button-primary-72`, and #847's `close-button` | `Panel`, `Pane`, `Row`, `ButtonPrimary`, `CloseButton` | | |
| About pane reference | `settings-about-reference` (1920×1200) | — | the panel at 1400×820, About (active) and Theme tabs, the pane at 892×630 and the close | same layout |
| Theme pane reference | `settings-theme-reference` (1920×1200) | — | the Theme tab active; one 381×380 card per theme, the active theme's selected, each holding a 220×72 `button-primary` and a 190×48 name tag **in that card's own theme** | same layout |
| Debug pane reference | `settings-debug-reference` (1920×1200) | — | the Debug tab active; four 186.5×72 sub-tabs (General active), three 794×96 rows (radius 22) holding the fence switch (on) and two 200×72 action pills | same layout |

**Paired states share one artboard.** Active and inactive tabs, track on and off, and the plain
and selected card each share one artboard and tap rect, so the game can swap the state in place:
the card's artboard leaves room for the 8 px selected rim on every side, which (as `ThemedRim`
paints it) sits outside the card. Both themes share every artboard. The tabs take the shape
`ThemedElement.ApplyShaped` gives them at their height: Collar & Tag's bone, Jelly Toybox's full
pill (the wireframe's 24 px `TabRadiusPx` is the label inset, not a corner). Export widths are
the in-game shares, all 9-sliced: the sidebar's 360 px, a quarter of the game's 808 px pane
content less three 16 px gaps (190) and half of it less the 32 px gap (388). Layers: `shadow`,
`rim`, `fill`, `highlight` (where the paint has them).

**Reference renders.** Each is the whole 1920×1200 screen with the kit scrim, laid out to
`settings.html` (state 1 About, state 4 Theme, state 2 Debug on General): the panel at
(260, 190), content inset by its 6 px outline and 48 px padding, the 52 px title band plus 30 px,
then the 360 px tab rail and, 40 px on, the pane. The pane's contents are inset by the mockup's
5 px outline and 44 px padding. The close follows the mockup's overhang (24 px above, 18 px past
the panel's padding box). The toggle's knob sits `KnobInsetPx` (6) in from the track's end. Each
part is one top-level group (`scrim`, `panel`, `tab-<name>`, `pane`, `theme-card-<theme>`,
`preview-button-<theme>`, `preview-tag-<theme>`, `sub-tab-<n>`, `row-<n>`, `toggle-track`,
`toggle-knob`, `action-<n>`, `close-button`) holding its own layers, ids prefixed `<group>--`.

In Jelly Toybox the plain theme card is white on the white pane, exactly as `UiThemes` paints
both, so only the selected card's orange rim outlines a card there.

## App icon

The launcher icon, the golden retriever in a red bandana in front of a colourful street
([#849](https://github.com/derekwinters/lucas-doggiehood/issues/849)), rebuilt as layered
vector art under `icon/` by `icon/build_icon.py`. It is a **recreation, not a redesign**:
the script vector-traces the full-size legacy raster icon, `icon/original/app-icon.png` (the
splash dogs' method, `art-source/splash/trace_dogs.py`), so the look is the same.

**Google Play store icon ([#870](https://github.com/derekwinters/lucas-doggiehood/issues/870)).**
`icon/png/play-store-icon.png` is the 512 px listing icon: the launcher's visible area (the
central 72/108 of the adaptive canvas) of the background and foreground layers, rendered at
768 px and cropped, a full opaque square at most 1 MB (STORE-ICON-001 to 004 in
`docs/specs/store-listing.md`). `icon/import_icon.py` copies it to
`fastlane/metadata/android/en-US/images/icon.png`; never hand-edit either file. The tests
check its format, its framing against an independent render and the copy.

> **How this is changing (#964).** It used to say nothing under `Assets/` changes and the
> traced original was the game's own `Assets/Art/Icon/app-icon.png` → the game now ships
> the vector exports as its launcher icon, and the legacy raster PNGs it was traced from
> are kept in `icon/original/` → because once the game's files are replaced by the
> exports, a rebuild would otherwise trace its own output.

**Shipped as the launcher icon ([#964](https://github.com/derekwinters/lucas-doggiehood/issues/964)).**
The three PNGs in `Assets/Art/Icon/` are exports of `icon/png/`, copied one for one by
`icon/import_icon.py`; never hand-edit them. Only the PNGs are copied: each `.meta` keeps
its pinned GUID, so `ProjectSettings.asset`'s icon wiring is untouched. `AppIconTests` (and
`icon/tests/test_build_icon.py`) fail if a shipped PNG drifts from its export, and check that
the adaptive foreground keeps its transparency on import. `icon/original/` holds the legacy
raster icon (all three PNGs) the vectors are traced from and compared against.

**Adaptive split, as today.** `icon-background.svg` is the flat `#84C1D2` field (one
`background` layer). `icon-foreground.svg` is the whole rounded picture, placed exactly like
today's foreground (696 px at (164, 164) on the 1024 px canvas) and transparent around it.
Under a launcher mask the picture's edges may crop; that is what masks are for.

**Layers** of the picture, bottom to top, each an Inkscape layer inside the `picture` group:
`sky` (completed behind everything), `clouds`, `houses`, `trees` (and the bush), `street`
(road, sidewalk, mailbox, steps), `lawn`, `dog` with the sub-groups `dog-fur`,
`dog-face-details`, `dog-eyes`, `dog-nose`, `dog-mouth` and `dog-tongue`, and `bandana`.
Every layer is flat-coloured traced paths. Each one runs a few pixels under the layers above
it so no seams open, and the dog's fur is completed under its face parts and its bandana,
so each layer stands on its own. The street scene in the original is soft-focus; as flat
vector shapes it reads as posterised bands of colour rather than a blur. The original's
small sparkle in the lower right and its faint light bevel are not traced as their own
layers.

**Invariant — safe zone.** The dog's face (eyes, nose, mouth and tongue) always lies inside
the adaptive-icon safe zone, the central circle 66/108 of the canvas across (626 px of
1024), so no launcher mask can clip it. `icon/tests/test_build_icon.py` renders the face
layers alone and checks every painted pixel against that circle.

| File | What it is |
|---|---|
| `icon/icon-foreground.svg`, `icon/icon-background.svg` | the layered vector source |
| `icon/png/app-icon.png` | 1024 px legacy icon: the picture full size on white, opaque |
| `icon/png/app-icon-foreground.png` | 1024 px adaptive foreground, transparent around the picture |
| `icon/png/app-icon-background.png` | 1024 px adaptive background, the flat blue |
| `icon/png/icon-mask-preview.png` | the composite as a launcher shows it (the central 72/108 viewport) under circle, squircle and rounded-square masks, with the safe zone drawn as a white ring |

The three icon PNGs have today's names and size, so they can replace the files in
`Assets/Art/Icon/` one for one. 1024 px is also the print size; no larger export is
made. The 512 px Play store icon is its own export (above). Everything above is committed; `icon/review/` (the original and the rebuild side by
side, at the same scale) is regenerated by the build and kept out of git.

```sh
pip install cairosvg pillow numpy scipy opencv-python-headless "vtracer<1"
python3 art-source/ui/icon/build_icon.py      # build, rebuild-is-identical self-check, review images
python3 art-source/ui/icon/import_icon.py     # copy the three icon PNGs into Assets/Art/Icon/
                                              # and the store icon into fastlane/.../images/icon.png
python3 -m unittest discover -s art-source/ui/icon/tests
```

The trace settings, the rough dog silhouette and the few hand-placed scene zones (trees,
mailbox, flower) are named constants at the top of `build_icon.py`. The build is
deterministic for a given toolchain (built with Python 3.13, CairoSVG 2.9.1, Pillow 13,
NumPy 2.5, OpenCV 5.1, SciPy 1.18 and VTracer 0.6.15); the tests also check that the
committed files match a fresh build.

## Palette

Every colour the kit uses, by its `UiThemes.cs` name.

| Theme | `UiThemes` name | Hex | Used for |
|---|---|---|---|
| Collar & Tag | `LeafGreen` | #78AE34 | Positive button; toggle track on |
| Collar & Tag | `CollarRed` | #D64545 | Primary/spend button; active tab; selected theme card rim |
| Collar & Tag | `BoneCream` | #EFE0C2 | Neutral button |
| Collar & Tag | `DisabledGrey` | #DCD6CB | Disabled button, grey lock tag; toggle track off |
| Collar & Tag | `PanelCream` | #FFF6E5 | Panel fill, toast, coach bar |
| Collar & Tag | `PaneCream` | #F6EAD0 | Pane and stat tile |
| Collar & Tag | `RowCream` | #FFFBF1 | Row; theme card |
| Collar & Tag | `SteelLight` → `SteelDark` | #F4F7F9 → #AEB9C4 | Name tag, chip and HUD chip (brushed steel); inactive tab |
| Collar & Tag | `CollarBandHex` | #D64545 | Collar band |
| Collar & Tag | `CollarStudHex` | #F4F7F9 | Studs |
| Collar & Tag | `ShadowNavy` | #22313F | Shadow, at 0.28 opacity |
| Collar & Tag | `Navy` | #22313F | Gear glyph (the gear button's text colour); speech-bubble tail and dots |
| Collar & Tag | `TennisBall` → `TennisBallDark` | #CFE23E → #A9BF22 | Gear button; toggle knob |
| Collar & Tag | `BrassLight` → `BrassDark` | #F8DE90 → #C69628 | Coin face, gold lock tag, coach paw badge |
| Collar & Tag | `SteelRim` | #8896A3 | Lock ring rim, portrait frame rim |
| Collar & Tag | `PawHex` | #8A6410 | Gold lock padlock stamp (the paw colour) |
| Collar & Tag | `DisabledText` | #8E949B | Grey lock padlock stamp |
| Collar & Tag | `BrassText` | #6B4C0A | Coach paw badge paw (the emblem's text colour) |
| Collar & Tag | `PortraitFill` | #C9C1B2 | Outer step of the two-step portrait ring |
| Jelly Toybox | `LimeTop` → `LimeBottom` | #A2EE62 → #3FAD27 | Positive button; toggle track on |
| Jelly Toybox | `OrangeTop` → `OrangeBottom` | #FFC861 → #FF7A1A | Primary/spend button; active tab; selected theme card rim (`OrangeBottom`) |
| Jelly Toybox | `CandyNeutralTop` → `CandyNeutralBottom` | #F6F8FC → #BCC8DB | Neutral button, chip and HUD chip; inactive tab; toggle knob |
| Jelly Toybox | `JellyDisabledTop` → `JellyDisabledBottom` | #E4E8EE → #BFC6D1 | Disabled button, grey lock; toggle track off |
| Jelly Toybox | `PinkTop` → `PinkBottom` | #FF8CD9 → #D63AA8 | Name tag |
| Jelly Toybox | `SkyTop` → `SkyBottom` | #6CCBFF → #2F87E6 | Panel fill, toast, coach bar |
| Jelly Toybox | `DiscBlueTop` → `DiscBlueBottom` | #63C2FF → #1E6FD6 | Gear button |
| Jelly Toybox | `GoldTop` → `GoldBottom` | #FFE27A → #F2A81A | Coin face, gold lock, coach paw badge |
| Jelly Toybox | `JellyCardWhite` | #FFFFFF | Pane and row; theme card |
| Jelly Toybox | `JellyCardTint` | #EAF5FF | Stat tile |
| Jelly Toybox | `JellyRim` | #FFFFFF | Rim (6 px) |
| Jelly Toybox | `White` | #FFFFFF | Gloss highlight, at 0.38 opacity; gear glyph |
| Jelly Toybox | `JellyShadow` | #12306B | Shadow, at 0.45 opacity |
| Jelly Toybox | `JellyBlueDark` | #1A5DB5 | Speech-bubble dots, gold lock padlock stamp, coach paw badge paw |
| Jelly Toybox | `JellyDisabledText` | #8A93A1 | Grey lock padlock stamp |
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
everywhere (borders 0). `collar-stud`, `gear-button` and the coins are not stretched.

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
| `hud/collar-and-tag/hud-chip` | 50 | 50 | 50 | 55 | 217×105 | 205×88 at (6, 6) |
| `hud/collar-and-tag/toast` | 50 | 50 | 50 | 55 | 652×105 | 640×88 at (6, 6) |
| `hud/jelly-toybox/hud-chip` | 50 | 50 | 50 | 55 | 217×105 | 205×88 at (6, 6) |
| `hud/jelly-toybox/toast` | 50 | 50 | 50 | 55 | 652×105 | 640×88 at (6, 6) |
| `onboarding/collar-and-tag/coach-bar` | 50 | 50 | 50 | 58 | 912×108 | 900×88 at (6, 6) |
| `onboarding/jelly-toybox/coach-bar` | 50 | 50 | 50 | 58 | 912×108 | 900×88 at (6, 6) |
| `shared/collar-and-tag/portrait-frame` | 12 | 12 | 12 | 12 | 244×244 | 220×220 opening at (12, 12) |
| `shared/jelly-toybox/portrait-frame` | 12 | 12 | 12 | 12 | 244×244 | 220×220 opening at (12, 12) |
| `settings/collar-and-tag/tab-active-96` | 54 | 54 | 54 | 62 | 372×116 | 360×96 at (6, 6) |
| `settings/collar-and-tag/tab-inactive-96` | 54 | 54 | 54 | 62 | 372×116 | 360×96 at (6, 6) |
| `settings/collar-and-tag/tab-active-72` | 42 | 42 | 42 | 50 | 202×92 | 190×72 at (6, 6) |
| `settings/collar-and-tag/tab-inactive-72` | 42 | 42 | 42 | 50 | 202×92 | 190×72 at (6, 6) |
| `settings/collar-and-tag/toggle-track-on` | 34 | 34 | 34 | 34 | 116×68 | 104×56 at (6, 6) |
| `settings/collar-and-tag/toggle-track-off` | 34 | 34 | 34 | 34 | 116×68 | 104×56 at (6, 6) |
| `settings/collar-and-tag/theme-card` | 36 | 36 | 36 | 36 | 404×396 | 388×380 at (8, 8) |
| `settings/collar-and-tag/theme-card-selected` | 36 | 36 | 36 | 36 | 404×396 | 388×380 at (8, 8) |
| `settings/jelly-toybox/tab-active-96` | 54 | 54 | 54 | 62 | 372×116 | 360×96 at (6, 6) |
| `settings/jelly-toybox/tab-inactive-96` | 54 | 54 | 54 | 62 | 372×116 | 360×96 at (6, 6) |
| `settings/jelly-toybox/tab-active-72` | 42 | 42 | 42 | 50 | 202×92 | 190×72 at (6, 6) |
| `settings/jelly-toybox/tab-inactive-72` | 42 | 42 | 42 | 50 | 202×92 | 190×72 at (6, 6) |
| `settings/jelly-toybox/toggle-track-on` | 34 | 34 | 34 | 34 | 116×68 | 104×56 at (6, 6) |
| `settings/jelly-toybox/toggle-track-off` | 34 | 34 | 34 | 34 | 116×68 | 104×56 at (6, 6) |
| `settings/jelly-toybox/theme-card` | 36 | 36 | 36 | 36 | 404×396 | 388×380 at (8, 8) |
| `settings/jelly-toybox/theme-card-selected` | 36 | 36 | 36 | 36 | 404×396 | 388×380 at (8, 8) |

Not stretched: `gear-button` is a 100×105 artboard with its 88×88 tap rect at (6, 6);
`coin-60`, `coin-56` and `coin-40` are exactly their size, with no margin; `paw-badge` is
52×57 with its disc at (0, 0); `gesture-arrow` is 206×62 and only rotated; `close-button`
is 84×89 with its 72×72 tap rect at (6, 6); `portrait-ring-176` is 208×208 and
`portrait-ring-72` 92×92, each with its round opening centred; the pips are exactly 28×28; `toggle-knob`
is exactly 44×44. The reference
renders are pictures for review, not pieces to place.

## Rebuilding

```sh
pip install cairosvg pillow numpy
python3 art-source/ui/build_kit.py            # write every SVG and PNG, then self-check
python3 art-source/ui/build_kit.py --check    # self-check only: exit 1 on drift
python3 -m unittest discover -s art-source/ui -p 'test_*.py'
```

The self-check renders the whole kit, the HUD art, the markers, the dialogue art and the
profile, popup and Settings art in memory and compares it byte for byte with the files in `kit/`, `hud/`,
`markers/`, `onboarding/`, `conversation/`, `shared/`, `profiles/`, `popups/` and `settings/`, reporting any export that is **missing**, **stale** or
**unexpected**.
All sizes and paint values are named constants at the top of `build_kit.py`; change them
there and rebuild, never edit an export by hand. Byte-identical output holds for a given
toolchain: the committed files were built with Python 3.13, CairoSVG 2.9.1 (cairo 1.18.0),
Pillow 13 and NumPy 2.5; a different cairo version may anti-alias slightly differently.

Everything in `kit/`, `hud/`, `markers/`, `onboarding/`, `conversation/`, `shared/`, `profiles/`, `popups/` and `settings/` is committed
(SVGs and PNGs). `test_build_kit.py` covers the kit, `test_build_hud.py` the HUD pieces and
coin, `test_build_markers.py` the speech bubble and locks, and `test_build_coach.py` the
coach bar, paw badge, gesture arrow and the two reference renders, and `test_build_profiles.py`
the close button, portrait frames, pips and the two profile reference renders, and
`test_build_popups.py` the five popup reference renders, and `test_build_settings.py` the
Settings tabs, toggle switch, theme cards and three pane reference renders.
