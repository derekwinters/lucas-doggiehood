<!-- store: omit -->

# Store Listing

*Wireframe issue: [#861](https://github.com/derekwinters/lucas-doggiehood/issues/861) (epic [#857](https://github.com/derekwinters/lucas-doggiehood/issues/857)). Approved: Derek, 2026-12-06 — caption style B, the six shots and their captions, as proposed, on #861.*
*Mockup: [ui/mockups/store-screenshots.html](ui/mockups/store-screenshots.html). Captions: [Store screenshot captions](../store/captions.md).*

**Chosen style: Style B — caption above a tablet** (Derek, 2026-12-06). Only Style B's constants below are the contract. Styles A and C were proposed and not chosen; the [mockup](ui/mockups/store-screenshots.html) keeps all three for reference, with Style B marked as chosen.

## Purpose

The Google Play listing shows a set of screenshots of the game. This page is the contract for them: what format they are, which shots there are, what moment each one shows, and how its caption is laid out. The tooling that stages the scenes ([#868](https://github.com/derekwinters/lucas-doggiehood/issues/868)) and the tooling that composes and checks the finished images ([#869](https://github.com/derekwinters/lucas-doggiehood/issues/869)) build only what this page lists.

**Invariant — Every store screenshot traces to a shot ID on this page.** [#868](https://github.com/derekwinters/lucas-doggiehood/issues/868) stages and [#869](https://github.com/derekwinters/lucas-doggiehood/issues/869) composes only the `STORE-SHOT` IDs listed under [The shots](#the-shots). A screenshot with no ID here is not uploaded, and a new shot is added to this page before it is rendered.

## Format

These rules record Derek's decisions of 2026-12-04 on #861 and Google Play's screenshot limits as shown in Play Console.

- **STORE-SHOT-010** Each screenshot is one **2560×1440 PNG**, **16:9 landscape**, with **no alpha channel**, and **under 8 MB**. The game is landscape-only ([Camera → Orientation](world/camera-controls.md#orientation)), so there are no portrait shots. The game's UI is authored at 1920×1200 (16:10, see [UI Wireframes](ui/index.md#target-platform-reference-resolution)), which Play does not accept, so every shot is **composed at 16:9**, HUD included, never cropped from a 16:10 frame.
- **STORE-SHOT-011** There is **one set** of screenshots. It is rendered once into `fastlane/metadata/android/en-US/images/phoneScreenshots/`, and the same files are copied by name into `sevenInchScreenshots/` and `tenInchScreenshots/` (or uploaded to all three Play slots by the sync step). The tablet slots are never rendered separately. Tablets are the primary target and phones are included ([#860](https://github.com/derekwinters/lucas-doggiehood/issues/860)); 2560×1440 is inside every slot's size limits and is sharp on a 10-inch tablet.
- **STORE-SHOT-012** The set holds **at least 4** shots (Play's minimum for promotion eligibility) and **at most 8** (the most Play shows).
- **STORE-SHOT-013** Each shot's caption is a **headline** and a **supporting line**. Their wording lives only in [Store screenshot captions](../store/captions.md), one entry per shot ID, which the composing tool reads.
- **STORE-SHOT-014** Each shot is a **frozen, staged scene**: a posed moment set up on purpose, not a capture of live play, so the same commit always gives the same image ([#868](https://github.com/derekwinters/lucas-doggiehood/issues/868)). The moments below describe what is posed, not how it is staged.

## The shots

Six shots, in listing order, approved with their captions as proposed (Derek, 2026-12-06, on #861). The IDs are stable: a removed shot's ID is not reused.

| ID | The moment it shows | Source spec | Caption |
|---|---|---|---|
| **STORE-SHOT-001** | The neighborhood from the default camera: the starting intersection and a grown street beside it, several finished houses in different colour schemes, three or four dogs out walking the sidewalks, and one speech bubble over a dog. | [World & Neighborhood](world/world.md), [Dog Behavior → Movement](dogs/behavior.md#movement), [Camera](world/camera-controls.md) | [STORE-SHOT-001](../store/captions.md#store-shot-001) |
| **STORE-SHOT-002** | A conversation: the conversation panel open over the street, a dog asking for help in its own personality's words, with the accept and **Not now** buttons showing. | [Conversation System](quests/conversation-system.md), [Conversation Panel](ui/conversation-panel.md), [Dog Behavior → Breeds & personality](dogs/behavior.md#breeds-personality) | [STORE-SHOT-002](../store/captions.md#store-shot-002) |
| **STORE-SHOT-003** | A quest being delivered: the delivery truck stopped at a dog's front door with its rear door open and the package down, the dog waiting at its door, and the quest-complete toast with its coin payout in the top-left. | [Quest Content → Buy something](quests/quest-content.md#2-buy-something), [Toast notification](ui/toast.md) | [STORE-SHOT-003](../store/captions.md#store-shot-003) |
| **STORE-SHOT-004** | A decorated yard: the camera close on a level-4 house's patio, a dog lying on its newly delivered bed in the back yard. | [Decorations](decorations.md) | [STORE-SHOT-004](../store/captions.md#store-shot-004) |
| **STORE-SHOT-005** | A new dog moving in: the **Welcome to the neighborhood!** pop-up for a parent-and-puppy household, over the house that has just been finished. | [Welcome pop-up](ui/welcome-popup.md), [Neighborhood Expansion → Move-in system](expansion.md#move-in-system) | [STORE-SHOT-005](../store/captions.md#store-shot-005) |
| **STORE-SHOT-006** | Unlocking more of the map: zoomed out to the edge of the neighborhood, the gold expansion lock on an empty zone, and the **Unlock this area?** dialog with the coin cost on **Yes**. | [Neighborhood Expansion](expansion.md), [Confirmation dialog](ui/confirmation-dialog.md) | [STORE-SHOT-006](../store/captions.md#store-shot-006) |

IDs `STORE-SHOT-007` and `STORE-SHOT-008` are left for up to two more shots; the format rules start at `STORE-SHOT-010`.

## Recording and verifying the raw captures

*Issue: [#868](https://github.com/derekwinters/lucas-doggiehood/issues/868). Decisions: Derek, 2026-12-05 (renderer, frozen scene, tolerance) on #868.*

These rules cover the **raw captures**: the full-frame game images that [#869](https://github.com/derekwinters/lucas-doggiehood/issues/869) later scales into the tablet frame and captions. They follow [simple-stretch-android](https://github.com/derekwinters/simple-stretch-android)'s store screenshots in everything but the renderer.

- **STORE-SHOT-015** Each shot's raw capture is committed at **`store/screenshots/raw/<shot-id>.png`**, for example `store/screenshots/raw/STORE-SHOT-003.png`: a full-frame **2560×1440** 8-bit **RGB** PNG with **no alpha**, HUD included, composed at 16:9 (STORE-SHOT-010). It is rendered by a Unity Editor script, run headlessly in the game-ci editor container (`unityci/editor`, the project's Unity version, Android target) on its **software renderer**: OpenGL Core on Mesa's `llvmpipe`, under `xvfb` with a 2560×1440 screen, never with `-nographics`. Recording ([#987](https://github.com/derekwinters/lucas-doggiehood/issues/987)) and verifying use that same container image, so they draw the same pixels.
- **STORE-SHOT-016** Every capture is staged from **frozen inputs**. The showcase save is built in Core (`ShowcaseSave`) through the game's own rules, from one fixed seed and one fixed time, and reads no clock. Each shot's camera pose, posed dogs and overlay come from Core's staging table (`ShowcaseShots`). The scene is staged with the simulation paused: no AI ticks, no wandering, no quest timers. Each posed dog stands at a fixed spot and facing, on a fixed animation clip sampled at a fixed time. Anything still random is seeded, the lighting is the scene's fixed lighting, and there is no motion blur or temporal anti-aliasing.
- **STORE-SHOT-017** A fresh capture **matches** the committed one when each colour channel is within **2** (of 255) on every pixel, except on at most **0.1%** of the frame's pixels. A capture of a different size never matches. The renderer is not promised to be bit-for-bit repeatable, so this is not an exact match; re-tune these two numbers here, and only here, if real captures vary more.
- **STORE-SHOT-018** CI **verifies only**. On every pull request it renders each shot fresh and compares it with the committed capture under STORE-SHOT-017. It fails when a committed capture is missing, is the wrong size, or differs beyond the tolerance, and it uploads the fresh frames and a difference image for each failing shot as a workflow artifact. It never writes to the repository.

**Invariant — A store screenshot is never re-recorded by CI.** CI only renders and compares. A changed image reaches `main` only as an image diff in a pull request, recorded on purpose ([#987](https://github.com/derekwinters/lucas-doggiehood/issues/987)), where a person sees it.

**Invariant — A staged shot reads no clock and no unseeded randomness.** The same commit always stages the same scene. A Core test builds the showcase twice and requires identical save bytes, and fails if any store staging code names a clock or an unseeded random source.

Each capture is named by its shot ID, and the capture tool renders only the IDs in Core's staging table, which a Core test pins to [The shots](#the-shots) above, so every raw capture traces to a row of this page.

## Caption style — Style B, caption above a tablet

A headline and one supporting line, centred above the game, on a plain cream background, with the game shown inside a tablet. All sizes are pixels of the final 2560×1440 image. Colours and type come from the default UI theme, Collar & Tag ([Art & UI Style → Theme 1](world/art-style.md#theme-1-collar-tag-default)): cream `#FFF6E5`, collar red `#D64545` headings, navy `#22313F` text, Lilita One headlines and Nunito body. The game inside the tablet is the staged scene of STORE-SHOT-014, with the HUD composed at 16:9.

| Constant | Value | Applies to |
|---|---|---|
| `StoreShot.BackgroundHex` | `#FFF6E5` | Solid background, edge to edge |
| `StoreShot.CaptionTopPx` | `96` | Top of the headline |
| `StoreShot.HeadlineFontPx` | `112` | Headline, Lilita One, collar red, centred, at most 1 line |
| `StoreShot.SupportingGapPx` | `20` | Headline → supporting line |
| `StoreShot.SupportingFontPx` | `60` | Supporting line, Nunito Bold, navy, centred, at most 1 line |
| `StoreShot.DeviceTopPx` | `364` | Top of the tablet's outer edge |
| `StoreShot.DeviceScreenWidthPx` × `DeviceScreenHeightPx` | `1680` × `945` | The game, inside the bezel (16:9) |
| `StoreShot.DeviceBezelPx` | `28` | Bezel on every side, `#1B232C` |
| `StoreShot.DeviceCornerRadiusPx` | `64` | Tablet outer corners (screen corners 36) |

There is no status bar, navigation bar, camera dot or other device chrome, so the tablet is no particular make.

**Not chosen.** Style A (caption above a bare rounded game frame) and Style C (full-bleed game with a cream caption band across the bottom) were the other two proposals. Their constants are not part of this contract and #869 does not declare them; they are drawn only in the [mockup](ui/mockups/store-screenshots.html), for reference.

## Composing the finished screenshots

*Issue: [#869](https://github.com/derekwinters/lucas-doggiehood/issues/869).*

These rules cover the step that turns each raw capture (STORE-SHOT-015) into the finished Play screenshot, using Style B above and the caption from [Store screenshot captions](../store/captions.md). The composer is `art-source/store/compose_screenshots.py`: Python with Pillow pinned to one version in `art-source/store/requirements.txt`, reading the game's own fonts in place from `Assets/UI/Fonts/Resources/` (`LilitaOne-Regular.ttf` for the headline, `Nunito-Bold.ttf` for the supporting line; SIL OFL 1.1, credited in `THIRD_PARTY_NOTICES.md`). Its named constants mirror the Style B table one for one, and a test fails if they drift apart.

- **STORE-SHOT-019** For each shot ID in [The shots](#the-shots), in listing order, the composer draws the 2560×1440 cream canvas, the tablet centred horizontally at `DeviceTopPx` (outer size 1736×1001, `#1B232C` bezel, rounded corners), and the raw capture scaled into the 1680×945 screen with rounded screen corners. The headline's ascender line sits at `CaptionTopPx`; the supporting line's ascender line sits `SupportingGapPx` below the headline's descender line; both are centred. The tablet is drawn flat, with no drop shadow or inner edge line. It writes an 8-bit RGB PNG with no alpha to `fastlane/metadata/android/en-US/images/phoneScreenshots/<n>_<shot-id>.png`, where `<n>` is the shot's listing position (so Play shows them in this page's order), and byte-identical copies under the same names to `sevenInchScreenshots/` and `tenInchScreenshots/` (STORE-SHOT-011).
- **STORE-SHOT-020** A caption **fits** when its headline and its supporting line are each non-empty, a single line, and no wider than the 2560 px canvas as rendered in their fonts and sizes, and the supporting line ends above the tablet. A caption that does not fit stops the composer and fails the check, naming the shot.
- **STORE-SHOT-021** Composing is **byte-identical**: the same raw captures, captions and pinned Pillow always give the same PNG bytes. The committed screenshots are therefore checked byte for byte against a fresh composition, so a hand edit or a stale copy fails.
- **STORE-SHOT-022** CI **verifies only**. On every pull request the `Store screenshots composed (verify only)` job in `ci-tests.yml` runs the composer's tests (constants, layout, caption fit, traceability, Play's format rules) and recomposes every shot with `--check`, failing on any difference. It has read-only permissions and never writes to the repository. Screenshots are re-composed by running the script without `--check` and committing the result in a pull request.

Run locally: `python3 -m pip install -r art-source/store/requirements.txt`, then `python3 art-source/store/compose_screenshots.py` to write, or add `--check` to verify.

## Re-recording the store images

*Issue: [#987](https://github.com/derekwinters/lucas-doggiehood/issues/987). Follows [simple-stretch-android](https://github.com/derekwinters/simple-stretch-android)'s label-triggered flow (its STORE-SHOT-008, 009 and 015).*

CI verifies only (STORE-SHOT-018, STORE-SHOT-022). When the showcase save, a caption or the game's look changes, a person re-records the images on purpose. How it runs is in [CI/CD → Re-recording the store images](../engineering/ci-cd.md#re-recording-the-store-images-record-store-screenshots).

- **STORE-SHOT-023** Re-recording starts only when a person applies the **`record-store-screenshots`** label to a pull request from a branch of this repository, never from a fork. The label is removed at the end of every run, so applying it again records again, and only one recording runs at a time per pull request.
- **STORE-SHOT-024** The recording renders the raw captures with the capture's Record entry point in the **same** container image, Unity version, renderer and settings as the verify step (STORE-SHOT-015, STORE-SHOT-018), then recomposes the finished screenshots and the feature graphic. It fails with an error naming the `UNITY_LICENSE` secret when that secret is missing.
- **STORE-SHOT-025** The recording commits **only** the store images (`store/screenshots/raw/` and `fastlane/metadata/android/en-US/images/`) on top of the pull request's head and force-pushes that commit to the side branch **`store-screenshots/pr-<number>`**. A person brings the commit into the pull request with their own push. Anyone with a Unity licence and Docker can record the same way locally with `store/record-screenshots.sh`.
- **STORE-SHOT-026** The side branch is deleted when its pull request closes, merged or not.

**Invariant — The recording workflow never pushes to the pull request's branch.** Store images reach `main` only through a pull request diff that a person pushed, so the pull request's head is always verified by the normal checks and shows the new images as an image diff. `.github/scripts/tests/test_record_store_screenshots_workflow.py` fails if any push in the workflow names anything but the side branch.

## Notes

- **Placeholders.** The mockup's game frames are labelled placeholder blocks showing where each shot's subject and overlays sit. The real frames come from the staged scenes of #868.
- **Fonts in the mockup.** The mockup embeds Lilita One (SIL Open Font License, already bundled in the game) so the headlines render as they will. Nunito is not embedded, so the supporting lines fall back to a system font there.
- **Constants for #869.** Style B's constants above are the values #869 declares; its caption rules (one headline line and one supporting line) are checked as rendered, not by character count.

## Build checklist

- [x] [Mockup](ui/mockups/store-screenshots.html) shows three caption styles on 2560×1440 (16:9) canvases, each with a labelled placeholder game frame and an example caption ([#861](https://github.com/derekwinters/lucas-doggiehood/issues/861)).
- [x] The format rules are recorded: 2560×1440, 16:9 landscape, PNG, no alpha, under 8 MB, one set copied to all three slots, 4–8 shots (STORE-SHOT-010 to STORE-SHOT-012).
- [x] Six shots, each with a stable ID, its moment, its source spec page and its caption.
- [x] The traceability invariant is stated, linking #868 and #869.
- [x] Derek picks a style and approves the shot list and captions on #861; this page records the choice and the approval (Style B, Derek, 2026-12-06).
- [x] The scenes are staged and rendered ([#868](https://github.com/derekwinters/lucas-doggiehood/issues/868)): `store/screenshots/raw/STORE-SHOT-001.png` to `006.png`, verified by `store-screenshots.yml`.
- [x] The images are composed and checked against these rules ([#869](https://github.com/derekwinters/lucas-doggiehood/issues/869)): `fastlane/metadata/android/en-US/images/{phone,sevenInch,tenInch}Screenshots/`, composed by `art-source/store/compose_screenshots.py` and verified in `ci-tests.yml` (STORE-SHOT-019 to STORE-SHOT-022).
- [x] Re-recording is a label-triggered flow whose output reaches the pull request only through a person's push ([#987](https://github.com/derekwinters/lucas-doggiehood/issues/987)): `record-store-screenshots.yml`, `delete-store-screenshots-branch.yml` and `store/record-screenshots.sh` (STORE-SHOT-023 to STORE-SHOT-026).

## Feature graphic

*Wireframe issue: [#862](https://github.com/derekwinters/lucas-doggiehood/issues/862) (final art: [#871](https://github.com/derekwinters/lucas-doggiehood/issues/871)). Mockup: [ui/mockups/feature-graphic.html](ui/mockups/feature-graphic.html).*

**Chosen direction: STORE-GRAPHIC-C, Simple Stretch style** (Derek, 2026-12-06). #871 renders the graphic from [#868](https://github.com/derekwinters/lucas-doggiehood/issues/868)'s showcase captures, not from `art-source/`.

The feature graphic is the banner at the top of the Google Play listing, also used in some promotions. Three directions were proposed below, each drawn at full size and at thumbnail size, with the safe area overlaid, in the [mockup](ui/mockups/feature-graphic.html). Derek chose Direction C; A and B were not chosen and stay in the mockup for reference.

### Size and format

- **1024 × 500 px**, JPEG or 24-bit PNG with no alpha ([Google Play Console Help: Add preview assets to showcase your app](https://support.google.com/googleplay/android-developer/answer/9866151)).

### Safe area

Google's guidance, from the same page:

- Keep the main visuals and the focal point towards the **centre** of the graphic.
- Keep key elements (logo, app name, main slogan, main UI) **out of the cut-off zones**, because the graphic may be cut off depending on where Play shows it, and some places draw extra UI over it.
- Keep background elements to the **edges**.
- Avoid fine detail, which will not show on many phone screens.
- If the listing has a preview video, its **play button is drawn over the graphic**.

> **How the spec is changing (#1171).** It used to say the cut-off zone margins were unverified, and the mockup's 10% bands were illustrative placeholders → it now says the margins are about 15% of each dimension, a centred 720 × 350 px safe area, measured off Google's own picture → because the real zones are wider than the placeholders, so key elements have to sit further in from the edges.

**STORE-GRAPHIC-SAFE — Cut-off zones.** Key elements sit inside a **centred 720 × 350 px safe area**: the cut-off zones are **152 px at the left and right** and **75 px at the top and bottom** of the 1024 × 500 graphic, about 15% of each dimension.

- **How these were found.** Google gives no pixel or percentage figures; it shows the zones only in a picture. The numbers were measured pixel by pixel off that picture, the cut-off-zones example on [Play Console Help answer 9866151](https://support.google.com/googleplay/android-developer/answer/9866151), at its native 406 × 198 px, where the safe centre runs from x = 61 to 345 and y = 30 to 167. Scaled to 1024 × 500 that is about 154 px left, 151 px right and 76 px top and bottom; one source pixel is about 2.5 px at full size, so the figures are good to **±3 px**. The measurement is recorded on [#1171](https://github.com/derekwinters/lucas-doggiehood/issues/1171), and Derek chose to use these estimates (2026-12-06).
- **The play-button circle stays illustrative.** Google's example picture shows no play button, so the circle in the mockup marks only where a preview video's play button would sit; its size is not Google's.

### Directions

| ID | Direction | What it is |
|---|---|---|
| **STORE-GRAPHIC-A** | Splash crop | The launch splash art ([#841](https://github.com/derekwinters/lucas-doggiehood/issues/841)) **recomposed** for 1024 × 500 from its separate layers in `art-source/splash/`, not a stretched or plain crop. The background layers move up, the title is re-sized and kept inside the safe area, and the dog group is re-scaled and spread across the width. |
| **STORE-GRAPHIC-B** | Breed lineup | The nine game breeds in a row at their true relative sizes, in front of one of the game's Blender houses, with the title, on the Collar & Tag cream background. Built from the breeds' existing review renders and the house lineup render. |
| **STORE-GRAPHIC-C** | Simple Stretch style | Following [simple-stretch-android](https://github.com/derekwinters/simple-stretch-android)'s feature graphic (its `STORE-GRAPHIC-001` to `007`): a solid background in the screenshots' colour, a headline and supporting line, and two framed game screens, the front one overlapping the back one. No app icon or title. Because the game is landscape-only, the frames are landscape. |

Notes on the mockup:

- **No new art.** Every image in the mockup is a trim, downscale or background key of art already in the repository, embedded in the HTML so it opens offline.
- **Direction C uses stand-ins.** Its two screens are Blender review renders, labelled as stand-ins, because there are no showcase captures yet. Its headline and supporting line are marked as placeholder text (the wording proposed on #861); #871 uses the approved captions.
- **Background colour.** Direction C's background follows the screenshots' background. The chosen screenshot style, [Style B](#caption-style-style-b-caption-above-a-tablet) on [#861](https://github.com/derekwinters/lucas-doggiehood/issues/861), uses cream `#FFF6E5` (`StoreShot.BackgroundHex`), so the feature graphic's background is `#FFF6E5`, matching the chosen screenshot style.
- **Because C is chosen**, #871 renders the graphic from [#868](https://github.com/derekwinters/lucas-doggiehood/issues/868)'s showcase captures and the approved captions, not from `art-source/`.

### Composing the feature graphic

*Issue: [#871](https://github.com/derekwinters/lucas-doggiehood/issues/871). Decisions: Derek, 2026-12-06 on #871: the caption is STORE-SHOT-001's, STORE-SHOT-001 is the front screen and STORE-SHOT-002 the back one, and everything sits inside the safe area.*

The final graphic is Direction C, composed in code from the raw captures (STORE-SHOT-015) the same way as the screenshots. The composer is `art-source/store/compose_feature_graphic.py`, beside the screenshot composer: it uses the same pinned Pillow (`art-source/store/requirements.txt`), the same game fonts, the same tablet drawing and the same caption reader. Its named constants mirror the table below one for one, and a test fails if they drift apart.

**Invariant — Nothing on the feature graphic enters the cut-off zones.** Every screen corner and every line of text lies within the 720 × 350 safe area (STORE-GRAPHIC-SAFE), checked on the rendered geometry, not on the constants alone.

| Constant | Value | Applies to |
|---|---|---|
| `FeatureGraphic.SafeMarginXPx` | `152` | Cut-off zone at the left and right (STORE-GRAPHIC-SAFE) |
| `FeatureGraphic.SafeMarginYPx` | `75` | Cut-off zone at the top and bottom (STORE-GRAPHIC-SAFE) |
| `FeatureGraphic.TextWidthPx` | `360` | Text block, from the safe area's left edge |
| `FeatureGraphic.HeadlineFontPx` | `28` | Headline, Lilita One, collar red, left-aligned, exactly 1 line |
| `FeatureGraphic.SupportingGapPx` | `10` | Headline → supporting line |
| `FeatureGraphic.SupportingFontPx` | `14` | Supporting line, Nunito Bold, navy, left-aligned, exactly 1 line |
| `FeatureGraphic.BezelPx` | `7` | Bezel on every side of both screens, `#1B232C` |
| `FeatureGraphic.DeviceCornerRadiusPx` | `14` | Outer corners of both screens (screen corners 7) |
| `FeatureGraphic.BackLeftPx` × `BackTopPx` | `626` × `106` | Back screen's outer top-left corner, before rotating |
| `FeatureGraphic.BackScreenWidthPx` × `BackScreenHeightPx` | `224` × `126` | The game inside the back screen's bezel (16:9) |
| `FeatureGraphic.BackRotationDeg` | `6` | Back screen's tilt, clockwise |
| `FeatureGraphic.FrontLeftPx` × `FrontTopPx` | `542` × `224` | Front screen's outer top-left corner, before rotating |
| `FeatureGraphic.FrontScreenWidthPx` × `FrontScreenHeightPx` | `272` × `153` | The game inside the front screen's bezel (16:9) |
| `FeatureGraphic.FrontRotationDeg` | `-4` | Front screen's tilt, anticlockwise |

- **STORE-GRAPHIC-001** The feature graphic is **`fastlane/metadata/android/en-US/images/featureGraphic.png`**: exactly **1024 × 500 px**, an 8-bit **RGB** PNG with **no alpha** (24-bit, as Play asks).
- **STORE-GRAPHIC-002** The background is solid `StoreShot.BackgroundHex` (`#FFF6E5`), shared with the screenshots, edge to edge. On it, in drawing order: the text (STORE-GRAPHIC-003, 004), the back screen, then the front screen, so the front screen partly covers the back one (STORE-GRAPHIC-005). Nothing else is drawn: no app icon, app title, logo, drop shadow or device chrome.
- **STORE-GRAPHIC-003** The text is the headline and supporting line of **STORE-SHOT-001's entry** in [Store screenshot captions](../store/captions.md), read by that ID every time the graphic is composed, never copied. A change to that entry changes STORE-SHOT-001's screenshot and the feature graphic together, both re-composed in the pull request that makes it.
- **STORE-GRAPHIC-004** The text block starts at the safe area's left edge (x = `SafeMarginXPx`) and is `TextWidthPx` wide. The headline and the supporting line are each non-empty, **exactly one line**, and no wider than `TextWidthPx` as rendered in their fonts and sizes. The headline's ascender line is the block's top; the supporting line's ascender line sits `SupportingGapPx` below the headline's descender line. The block's height is the two lines' ascent plus descent plus the gap, and it is centred vertically in the safe area: its top is `SafeMarginYPx + (350 − height) / 2`, rounded down. A caption that does not fit stops the composer and fails the check, naming the line; nothing shrinks the text, widens the block or moves the screens to make it fit.
- **STORE-GRAPHIC-005** Two screens, each drawn like Style B's tablet at a smaller size: a flat `#1B232C` bezel `BezelPx` thick with rounded outer corners, and the raw capture (STORE-SHOT-015) scaled into the 16:9 screen with rounded screen corners. The **back** screen shows **STORE-SHOT-002** (the conversation) and the **front** screen shows **STORE-SHOT-001** (the neighborhood). Each is drawn upright at its left, top and size above, then turned by its rotation about its own centre (clockwise positive, as in the mockup's CSS) with bicubic resampling.
- **STORE-GRAPHIC-006** The safe-area check renders each element (the text, the back screen, the front screen) on its own and requires every pixel it draws to lie inside the safe area, `SafeMarginXPx` to `1024 − SafeMarginXPx` across and `SafeMarginYPx` to `500 − SafeMarginYPx` down; a failure names the element that crosses. The finished graphic is also checked whole: every pixel in the cut-off zones is the background colour.
- **STORE-GRAPHIC-007** Composing is **byte-identical**: the same raw captures, caption and pinned Pillow always give the same PNG bytes. The committed graphic is checked byte for byte against a fresh composition, so a hand edit or a stale copy fails. The caption and both screens must name shot IDs in [The shots](#the-shots) that have a caption and a raw capture.
- **STORE-GRAPHIC-008** CI **verifies only**: the `Store screenshots composed (verify only)` job in `ci-tests.yml` (STORE-SHOT-022) runs this composer's tests and `compose_feature_graphic.py --check`, with read-only permissions. A changed caption, raw capture or constant reaches `main` only as an image diff in the pull request that causes it ([#987](https://github.com/derekwinters/lucas-doggiehood/issues/987)).

Run locally: `python3 -m pip install -r art-source/store/requirements.txt`, then `python3 art-source/store/compose_feature_graphic.py` to write, or add `--check` to verify.

**Sizes.** The values start from the mockup's Direction C and are scaled down until everything fits the safe area. The text is smaller than the mockup's (28 and 14 px against 44 and 21 px) because each line must fit on one line in the space left of the screens, where the mockup wraps it; the tilts are the mockup's. Derek approves the final numbers from the rendered preview in #871's pull request.

### Build checklist

- [x] Three directions, `STORE-GRAPHIC-A/B/C`, each shown at 1024 × 500 and at thumbnail size with the safe area marked, in the [mockup](ui/mockups/feature-graphic.html) ([#862](https://github.com/derekwinters/lucas-doggiehood/issues/862)).
- [x] A is built from the separate #841 splash layers and B from existing breed art; no new art is drawn.
- [x] C labels its stand-in screens and marks its headline as placeholder.
- [x] Every image the mockup uses is embedded; it opens offline and makes no network calls.
- [x] The cut-off zone margins are read off Google's picture and replace the illustrative ones: `STORE-GRAPHIC-SAFE`, 152 px left and right, 75 px top and bottom ([#1171](https://github.com/derekwinters/lucas-doggiehood/issues/1171)).
- [x] Derek picks a direction, and it is written on the **Chosen direction** line before #871 starts (C, Derek, 2026-12-06).
- [x] The `FeatureGraphic.*` constants, the caption-source and screen-choice rules and the safe-area invariant are written here (STORE-GRAPHIC-001 to 008, [#871](https://github.com/derekwinters/lucas-doggiehood/issues/871)).
- [x] `fastlane/metadata/android/en-US/images/featureGraphic.png` is composed from the committed raw captures by `art-source/store/compose_feature_graphic.py` and verified in `ci-tests.yml`: format, safe area, caption fit, traceability and a byte-identical recomposition.
- [ ] Derek signs off the final constants from the rendered preview in #871's pull request.

## Store icon

*Issue: [#870](https://github.com/derekwinters/lucas-doggiehood/issues/870). Framing decided by Derek, 2026-12-05 on #870: the launcher's visible area, as in [simple-stretch-android](https://github.com/derekwinters/simple-stretch-android)'s STORE-ICON-003.*

Google Play shows its own **512 × 512** app icon on the listing, separate from the launcher icon inside the build. It is made from the same vector layers as the launcher icon ([#849](https://github.com/derekwinters/lucas-doggiehood/issues/849)), by the same script, so the two never drift.

**Invariant — The store icon is always rendered from the launcher icon's layers, never hand-edited.** It shows exactly the launcher's visible area (the central 72/108 of the adaptive canvas), full square and opaque. A store icon that is drawn, retouched or framed any other way fails the check below.

- **STORE-ICON-001** The store icon is a **512 × 512, 32-bit RGBA PNG**, a **full square** and fully **opaque**: no rounded mask, shadow or white corners are baked in, because Play applies its own rounded mask and shadow. Its corners are the icon's flat background blue `#84C1D2`.
- **STORE-ICON-002** The file is **at most 1 MB** (1,048,576 bytes).
- **STORE-ICON-003** It is the **launcher's visible area**: the background and foreground layers (`art-source/ui/icon/icon-background.svg` under `icon-foreground.svg`) rendered at 768 px, the size at which the central 72/108 of the adaptive canvas is exactly 512 px (so nothing is resampled), with that central 512 px square cropped out. The rounded picture runs just past this area on every side, so only small blue slivers show in the corners, and Play's own mask hides most of them.
- **STORE-ICON-004** `art-source/ui/icon/build_icon.py` writes it to `art-source/ui/icon/png/play-store-icon.png`, and `art-source/ui/icon/import_icon.py` copies it to **`fastlane/metadata/android/en-US/images/icon.png`**, the listing folder the screenshots use. The copy is never edited by hand.

`art-source/ui/icon/tests/test_build_icon.py` checks all four: the size, mode, opacity and blue corners; the 1 MB limit; the framing, against its own independent render of the two layers; and that the fastlane copy is byte-identical to the export. Its rebuild tests also cover the store icon, so a stale export fails them.

### Build checklist

- [x] The store icon is rendered from the launcher icon's layers by `build_icon.py`: 512 × 512 RGBA, full square, opaque, at most 1 MB, the launcher's visible area (STORE-ICON-001 to 003, [#870](https://github.com/derekwinters/lucas-doggiehood/issues/870)).
- [x] `import_icon.py` copies it to `fastlane/metadata/android/en-US/images/icon.png`, checked byte for byte (STORE-ICON-004).

## Listing text

*Issue: [#872](https://github.com/derekwinters/lucas-doggiehood/issues/872). Process decided by Derek, 2026-11-29 on #872: follow [simple-stretch-android](https://github.com/derekwinters/simple-stretch-android)'s store listing text, with sentences citing spec page sections instead of requirement IDs; per-page markers confirmed 2026-12-06.*

The listing's title, short description and full description are written in plain, family-friendly words, and say plainly that the game is free, has no ads or purchases, works offline and keeps progress on the device ([Product Scope & Constraints](product-scope.md)). The text itself is on [Store listing text](../store/listing.md); the category, tags and contact details Play asks for are on [Play Console listing details](../store/play-console.md).

**Invariant — The listing never claims a feature the shipped build does not have.** Every sentence of the full description names the spec sections it rests on, a check fails when one names a section the specs do not have, and a sentence is added only for something the game already does.

- **One place.** The text is hand-written only in `docs/store/listing.md`, under exactly three sections, in this order: `## Title`, `## Short description` and `## Full description`. Anything above `## Title` is the page's own explanation and never reaches Play.
- **One claim per line, each with its citation.** Every line of the full description is one sentence (one claim) and ends with an HTML comment naming the spec sections it rests on, for example `<!-- specs/quests/economy.md#core-loop, specs/expansion.md -->`: a page path under `docs/`, then an optional heading anchor, the one MkDocs gives that heading. The title and short description may carry a citation too. The comments never reach Play.
- **Lines join into paragraphs.** When compiled, the comments are stripped and the lines next to each other are joined with one space into one paragraph. A blank line starts a new paragraph, and repeated blank lines count as one. So each sentence keeps its own citation while Play shows ordinary paragraphs.
- **Compiled files.** `.github/scripts/store_listing.py` (Python, standard library only) compiles the page into `fastlane/metadata/android/en-US/title.txt`, `short_description.txt` and `full_description.txt`, the files the upload step sends to Play. They are committed, and never edited by hand.
- **Every spec page decides.** Every Markdown page under `docs/specs/` starts with `<!-- store: headline -->` or `<!-- store: omit -->`, followed by a blank line. A `headline` page is a main feature of the game, and at least one claim must cite it. So a new spec page forces a decision about whether the listing mentions it.
- **The title is the game's name.** The listing title is exactly Unity's product name (`productName` in `ProjectSettings/ProjectSettings.asset`), the name shown under the game's icon, so the two can never differ.
- **Play's limits.** The title is at most 30 characters, the short description at most 80 and the full description at most 4,000, counted in characters, not bytes.
- **The check.** `store_listing.py --check` writes nothing and fails when a citation names a page or heading anchor that does not exist; a spec page has no marker; a `headline` page has no claim citing it; a text is over Play's limits; the title differs from the product name; or a committed file is missing or differs from what the script would write. The `store-listing.yml` workflow runs the script's unit tests and the check on every pull request and push to `main` that touches the specs, the store pages, the listing files, Unity's project settings or the script. The same tests also run in `docs-test.yml`'s `gate-tests` job on every pull request, including one that runs the check on the repository itself.

Run locally: `python3 .github/scripts/store_listing.py` to compile after editing the listing, or add `--check` to verify.

### Build checklist

- [x] `docs/store/listing.md` holds the title, short description and full description, one cited sentence per line ([#872](https://github.com/derekwinters/lucas-doggiehood/issues/872)).
- [x] `store_listing.py` compiles it into the three committed `fastlane/metadata/android/en-US/*.txt` files, within Play's limits, and `--check` passes on the repository.
- [x] The title equals Unity's `productName`, and the check fails when they differ.
- [x] Every page under `docs/specs/` carries a store marker, and every `headline` page is cited.
- [x] `docs/store/play-console.md` records the proposed category, tags and website, and no email address.
- [x] `store-listing.yml` runs the unit tests and the check.
- [ ] Derek and Lucas review the wording before it goes to Play.

### Release packaging

*Issue: [#989](https://github.com/derekwinters/lucas-doggiehood/issues/989). Follows [simple-stretch-android](https://github.com/derekwinters/simple-stretch-android)'s STORE-LIST-007; approved by Derek, 2026-12-06.*

Every GitHub Release carries the store listing that matches its build, so whoever uploads the release to Play by hand ([Publishing to Google Play](../engineering/ci-cd.md#publishing-to-google-play)) gets the right text and images in one download, next to the app bundle.

**Invariant — the release never generates or edits listing content.** It packages exactly what is committed at the tag, or fails. A test enforces it: the packaged zip holds exactly the committed folder's files, byte for byte, and nothing else, and a release workflow only ever runs `store_listing.py` with `--check`.

- **STORE-LIST-001** Before anything is built, the release job runs `store_listing.py --check` on the tag's checkout (see [Listing text](#listing-text)), and the release fails if the check fails. A release tag with no `docs/store/listing.md` or no `.github/scripts/store_listing.py` fails too. Only the manual backfill (`release-build.yml`) may skip such a tag, because it predates the listing: it writes a notice and attaches no listing.
- **STORE-LIST-002** The release zips the tag's committed `fastlane/metadata/android/` folder as `store-listing-<tag>.zip` (for example `store-listing-v0.19.0.zip`), with paths relative to that folder (`en-US/title.txt`, `en-US/images/...`), using `.github/scripts/package_store_listing.py`. Entries are in sorted order with one fixed timestamp, so the same tag always gives the same bytes. The script refuses to package when git reports any changed or untracked file in the folder, and it writes the zip outside the checkout.
- **STORE-LIST-003** The zip is attached to the GitHub Release next to `doggiehood-<tag>.apk`, `doggiehood-<tag>-emulator.apk` and `doggiehood-<tag>.aab`. After the uploads, `.github/scripts/verify_release_assets.py` lists the release's assets and fails unless they are exactly those four names.
- **STORE-LIST-004** When the backfill skipped the listing (STORE-LIST-001), the completeness check expects the three build assets and no zip.

#### Build checklist

- [x] `package_store_listing.py` zips exactly the committed folder, byte for byte and repeatably, and refuses a folder that differs from the commit ([#989](https://github.com/derekwinters/lucas-doggiehood/issues/989)).
- [x] `release-please.yml` and the `release-build.yml` backfill run the listing check before any build, attach the zip, and run the completeness check after the uploads.
- [x] Both scripts' tests run in `ci-tests.yml` on every pull request, and again in the release job before they are trusted.

## Play Console: App content

*Issue: [#875](https://github.com/derekwinters/lucas-doggiehood/issues/875). Entered in Play Console by Derek ([#885](https://github.com/derekwinters/lucas-doggiehood/issues/885)).*

Play Console's **App content** page holds declarations that nothing in this repository can upload: they are typed or picked in Play Console by hand. The answers are written down here first, in the shape of [simple-stretch-android](https://github.com/derekwinters/simple-stretch-android)'s Play Console page (one row per hand-entered choice, with its answer and its reason), so they are reviewed in a pull request like the rest of the listing and change when the game changes. The other hand-entered listing choices (category, tags, contact details) are on [Play Console listing details](../store/play-console.md).

**Invariant — every App content answer cites the spec or decision that backs it.** An answer with no backing is a gap to raise with Derek and Lucas, never a guess. When a spec it cites changes (a new permission, a new way data leaves the device, ads, a login, a new kind of content), the answer here changes in the same pull request. `.github/scripts/tests/test_play_app_content.py` fails if a row is missing or cites nothing, or if the Permissions row restates the allow-list instead of pointing at it.

| Item | Answer | Why |
|---|---|---|
| **Privacy policy** | <https://derekwinters.github.io/lucas-doggiehood/latest/privacy/> | The player-facing policy lives at this fixed `latest` address ([Product Scope → Privacy policy](product-scope.md#privacy-policy), [#873](https://github.com/derekwinters/lucas-doggiehood/issues/873)). |
| **Ads** | No, the app does not contain ads. | No ads, no in-app purchases ([Product Scope → Monetization](product-scope.md#monetization), [#41](https://github.com/derekwinters/lucas-doggiehood/issues/41)). |
| **App access** | All functionality is available without special access (no sign-in details needed). | There is no account system, login, membership or code; everything works offline from the first launch ([Product Scope → Connectivity](product-scope.md#connectivity), [#42](https://github.com/derekwinters/lucas-doggiehood/issues/42)). |
| **Target audience and content** | All six age groups: 5 and under, 6-8, 9-12, 13-15, 16-17, 18 and over. A mixed-audience family app under the Families policy. | Derek's audience decision ([Product Scope → Audience](product-scope.md#audience), [#858](https://github.com/derekwinters/lucas-doggiehood/issues/858)). Because children are a target audience, the store listing is meant to appeal to them too. |
| **Data safety** | No user data collected and none shared. The per-question answers are in the [privacy policy's data safety section](../privacy.md#play-data-safety-form). | The game makes no network call and leaves the device only through a player-started share of the bug-report file ([Product Scope → Connectivity](product-scope.md#connectivity), [Bug reports](../engineering/bug-reports.md)). The reasoning against Google's guidance is [below](#data-safety-reasoning). |
| **Content rating** | IARC questionnaire, category **Game**: no to violence, fear, sexuality, gambling (real or simulated), language, controlled substances and crude humour; no to the interactive elements (users interact, shares location, digital purchases, unrestricted internet). Expected rating: **ESRB Everyone / PEGI 3** (IARC 3+). | Everything player-facing must suit the youngest declared age group and stay within Everyone / PEGI 3 ([Product Scope → Audience](product-scope.md#audience), [#858](https://github.com/derekwinters/lucas-doggiehood/issues/858)); no purchases ([Monetization](product-scope.md#monetization)); no network, chat or location ([Connectivity](product-scope.md#connectivity)). The questionnaire's contact email is entered by Derek and never written here. |
| **Permissions** | No permissions declaration form is needed: the release build requests no sensitive or high-risk permission. | The release build requests only what is on [`.github/release-permissions-allowlist.txt`](https://github.com/derekwinters/lucas-doggiehood/blob/main/.github/release-permissions-allowlist.txt), listed with reasons in [Product Scope → Connectivity](product-scope.md#connectivity), and never `INTERNET` ([#867](https://github.com/derekwinters/lucas-doggiehood/issues/867)). |
| **Advertising ID** | No, the app does not use an advertising ID. | No ads, analytics or third-party SDKs ([Monetization](product-scope.md#monetization), [Audience](product-scope.md#audience)), and the advertising ID permission is not on the allow-list ([Connectivity](product-scope.md#connectivity)). |
| **News app** | No, it is not a news app. | It is a casual game ([Play Console listing details → App category](../store/play-console.md#app-category)). |
| **Government app** | No, it is not developed by or for a government. | A free personal project by Derek and Lucas ([Monetization](product-scope.md#monetization)). |
| **Financial features** | The app does not provide any financial features. | Coins are an in-game currency earned by play, with no purchases and no real money ([Monetization](product-scope.md#monetization), [Quest & Economy](quests/economy.md)). |
| **Health features** | The app does not have any health features. | It is a game about a neighborhood of dogs ([Product Scope](product-scope.md)). |
| **COVID-19 contact tracing and status** | None of the statements apply (not a contact-tracing or status app). | It is a game with no network access ([Connectivity](product-scope.md#connectivity)). |

Play Console adds items to this page from time to time, or shows one only to some apps. A question that is not in the table above is a gap: answer it from the specs if they settle it and add its row here in a pull request, or raise it with Derek and Lucas if they do not.

### Data safety reasoning

*Checked on 2026-12-07 against Google's [Provide information for Google Play's Data safety section](https://support.google.com/googleplay/android-developer/answer/10787469).*

- **Not collection.** Google defines "collect" as "transmitting data from your app off a user's device". The game transmits nothing: it makes no network call and has no internet permission ([Connectivity](product-scope.md#connectivity)). The save file and any saved bug report stay on the device.
- **The bug-report share is not "sharing" to declare.** Handing the file to another app through Android's share sheet is an on-device transfer to another app, which Google normally counts as sharing. But Google exempts "transferring user data to a third party based on a specific user-initiated action, where the user reasonably expects the data to be shared". The share happens only when the player taps **Share bug report** and then picks the destination app themselves ([Bug reports](../engineering/bug-reports.md)), so it falls under that user-initiated exemption. What the chosen app does next is governed by that app, not the game.
- **Device backup.** Google's guidance does not mention Android's own backup. The closest case it covers, a user uploading to their own cloud storage under that provider's terms while the app never receives the data, needs no declaration, and the game never receives the backup either ([privacy policy → Device backup](../privacy.md#device-backup)). This part stays an assumption, recorded on the [privacy policy](../privacy.md#play-data-safety-form).

The guidance does not contradict "no data collected, none shared", so the answers stand. If a later check finds that it does, raise it with Derek and Lucas rather than changing an answer here.

**Data safety CSV: deferred.** Play Console can import the Data safety form as a CSV, but nothing in this repository uploads to Play yet: releases are uploaded by hand, and the upload tool is deferred to [#877](https://github.com/derekwinters/lucas-doggiehood/issues/877) ([#859](https://github.com/derekwinters/lucas-doggiehood/issues/859), [CI/CD → Publishing to Google Play](../engineering/ci-cd.md#publishing-to-google-play)). Until it can send the form, the answers are entered by hand from the table above.

### Build checklist

- [x] One row per App content item, each with its answer and a link to the spec or decision that backs it ([#875](https://github.com/derekwinters/lucas-doggiehood/issues/875)).
- [x] The invariant is stated and `test_play_app_content.py` enforces it.
- [x] The Data safety reasoning records the date checked and links Google's guidance.
- [x] The Permissions row points at the committed allow-list instead of restating it.
- [x] The Data safety CSV is recorded as deferred to #877.
- [ ] Derek enters the answers in Play Console and the content rating certificate shows the expected rating ([#885](https://github.com/derekwinters/lucas-doggiehood/issues/885)).

## Store images page

*Issue: [#988](https://github.com/derekwinters/lucas-doggiehood/issues/988). Follows [simple-stretch-android](https://github.com/derekwinters/simple-stretch-android)'s "Store images" page (its STORE-DOCS-001).*

Every store image can be reviewed in one place, without opening Play Console or digging through folders: the [Store images](../store/images.md) page on the docs site.

**Invariant — The store images page shows the committed files, never copies of them.** What the page shows is exactly what would be uploaded to Play. No image is copied into `docs/` or generated at build time; the docs site reaches the images through one committed symlink. `.github/scripts/tests/test_store_images_page.py` fails if any file under `docs/` is a regular-file copy of a store image.

- **STORE-DOCS-001** `docs/store/images.md` shows **every** image under `fastlane/metadata/android/en-US/images/`, and nothing else, in listing order: the phone screenshots, the 7-inch tablet screenshots and the 10-inch tablet screenshots, each in their listing position (STORE-SHOT-019), then the store icon (STORE-ICON-004) and the feature graphic (STORE-GRAPHIC-001).
- **STORE-DOCS-002** Each image is linked by its **real committed path**, relative to the page (`../../fastlane/metadata/android/en-US/images/…`), so the page renders on github.com. On the docs site, the MkDocs hook `hooks/store_images.py` rewrites those links onto `docs/store/images`, a committed relative symlink to the same folder, and changes nothing else: never the file name, never any other link. MkDocs follows the symlink, so both `mkdocs serve` and the `mike` build that `docs-publish.yml` publishes contain the real files.
- **STORE-DOCS-003** A change to the store images rebuilds the site: `fastlane/metadata/android/en-US/images/**` and `hooks/store_images.py` are in `docs-publish.yml`'s `paths:` and in `docs-test.yml`'s docs-changed pattern.

### Build checklist

- [x] The page shows every committed store image in listing order, linked by its real path (STORE-DOCS-001, STORE-DOCS-002, [#988](https://github.com/derekwinters/lucas-doggiehood/issues/988)).
- [x] The hook's rewrite is a pure function, unit-tested, and the invariant is enforced by `test_store_images_page.py`.
- [x] The docs workflows rebuild the site when the images or the hook change (STORE-DOCS-003).
