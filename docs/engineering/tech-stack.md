# Tech Stack

*Epic: [#70](https://github.com/derekwinters/lucas-doggiehood/issues/70)*

## Engine

**Unity 6 LTS**, using **Unity Personal** (free) — this is a non-commercial project well under the revenue/funding threshold that gates paid tiers. ([#71](https://github.com/derekwinters/lucas-doggiehood/issues/71))

CI builds use [`game-ci/unity-builder`](https://github.com/game-ci/unity-builder), activated with a Personal license file generated once and stored as a GitHub secret.

## Packages

**glTFast (`com.unity.cloud.gltfast`, pinned 6.7.1)** imports the Blender models (`.glb`, `.gltf`). It is Unity's official glTF package, runs offline and makes no network calls, so it fits [Product Scope](../specs/product-scope.md). The pin lives in `Packages/manifest.json`; see [Blender Pipeline](blender-pipeline.md#from-an-approved-model-to-unity-partly-open) for import settings and axis convention ([#776](https://github.com/derekwinters/lucas-doggiehood/issues/776)).

**Unity's Image Conversion module (`com.unity.modules.imageconversion`) must stay enabled** in `Packages/manifest.json` for glTFast's sake: glTFast decodes PNG and JPEG textures only when that module is present, and without it every model imports with no textures ([#809](https://github.com/derekwinters/lucas-doggiehood/issues/809)). A Core test (`ModelImportMetaTests`) fails if the module is missing from the manifest.

## Target platform

Android. Application ID: **`io.github.derekwinters.doggiehood`** ([#80](https://github.com/derekwinters/lucas-doggiehood/issues/80), [#1065](https://github.com/derekwinters/lucas-doggiehood/issues/1065)) — fixed from the first Google Play upload, debug builds apply an `applicationIdSuffix` (e.g. `.debug`) so they can install side-by-side with release builds on the same device.

**Invariant — the release application ID never changes after the first Play upload.** Debug and emulator builds may add their suffixes; the release ID is fixed. `SceneContractTests.AndroidApplicationId_IsThePermanentOne` (EditMode) and `PermanentApplicationIdTests` in `.github/scripts/tests/test_verify_debug_application_id.py` (which reads `ProjectSettings.asset` directly, and checks the debug gate's constant against it) both pin it.

> **How the spec is changing (#1065).** This page used to say the application ID is `com.derekwinters.doggiehood`, "permanent once published". It now says `io.github.derekwinters.doggiehood`, fixed from the first Play upload, with that rule stated as an invariant. The reason is that nothing had been published to Play yet, so this was the last point the ID could change, and the new one matches the owner's other app and the `derekwinters.github.io` docs domain. A build with the new ID installs as a separate app beside an old sideloaded one, starting with no save; carrying saves across is [#1069](https://github.com/derekwinters/lucas-doggiehood/issues/1069)'s job.

Since CI builds APKs directly with `game-ci/unity-builder` (no exported Gradle project to add a `buildTypes { debug { ... } }` block to), the suffix is applied at Unity build time instead: an editor build hook (`Assets/Scripts/Unity/Editor/DebugApplicationIdBuildProcessor.cs`) appends `.debug` to `PlayerSettings.Android.applicationIdentifier` before the build and restores the permanent id afterward. Two channels can ask for it — the `DOGGIEHOOD_DEBUG_BUILD` environment variable for local and editor builds, and the `-doggiehoodDebugBuild` switch on Unity's command line for CI, which is the only one that reaches the editor inside game-ci's build container ([#734](https://github.com/derekwinters/lucas-doggiehood/issues/734); see [ci-cd.md](ci-cd.md#pr-debug-builds)). `pr-build.yml` and `rc-build.yml` pass the switch and then verify the finished APK's applicationId before uploading it; the release build asks through neither channel, so it always ships the bare `io.github.derekwinters.doggiehood` id.

### Supported devices

What the Google Play listing declares ([#860](https://github.com/derekwinters/lucas-doggiehood/issues/860)):

- **Form factors:** tablets are the primary target, and phones are supported too. Store screenshots are needed for both, with the tablet set as the main one.
- **Minimum Android version:** **API 26 / Android 8.0** (`AndroidMinSdkVersion: 26` in `ProjectSettings.asset`). The target API level is a separate setting, pinned to **API 36**: see [Target API level](#target-api-level) below.
- **ABIs:** the Play bundle is **ARM64-only**. The x86_64 emulator APK stays a release attachment and is never uploaded to Play, so Chromebooks and emulators are not targeted. See [ABIs and build variants](#abis-and-build-variants) below.
- **Orientation:** landscape on every device, per [Camera, Navigation & Controls → Orientation](../specs/world/camera-controls.md#orientation) ([#22](https://github.com/derekwinters/lucas-doggiehood/issues/22)). Store screenshots are landscape.

**Invariant — the committed minimum SDK is API 26; a build never ships a lower floor.** Neither build hook (`DebugApplicationIdBuildProcessor`, `EmulatorBuildProcessor`) touches it, so every variant inherits it. `SceneContractTests.AndroidMinSdk_IsApi26` (EditMode) and `MinimumAndroidSdkTests` in `.github/scripts/tests/test_verify_debug_application_id.py` (which reads `ProjectSettings.asset` directly) both pin it.

> **How the spec is changing (#860).** This page used to say nothing about which devices or Android versions the game supports, so the project setting (API 23 / Android 6.0) was the only record of the minimum. It now states the Play listing's answers: tablets first with phones supported, a minimum of API 26 / Android 8.0 as an invariant, ARM64-only for Play, and landscape-only. The reason is the store listing: Play asks for these, and API 26 cuts the test burden of very old devices. Devices on Android 6.0 or 7.x can no longer install the game.

### Target API level

The release build targets **API 36 / Android 16** (`AndroidTargetSdkVersion: 36` in `ProjectSettings.asset`, Unity's `AndroidSdkVersions.AndroidApiLevel36`) ([#865](https://github.com/derekwinters/lucas-doggiehood/issues/865)). That is Google Play's floor for new apps and app updates submitted from 31 August 2026. Raise it when Play raises its floor.

It used to be `0`, Unity's "Automatic", which targets the highest SDK platform installed on the build machine. The level Play checks then depended on whichever CI image ran the build, not on a decision in this repository.

**Invariant — the release build's target API level is pinned in the repository and never falls below Play's current requirement; it is never left to whatever SDK the build machine has installed.** Three things enforce it:

- `REQUIRED_TARGET_SDK` in `.github/scripts/verify_target_sdk.py` is the repository's statement of Play's floor.
- `CommittedTargetSdkTests` in `.github/scripts/tests/test_verify_target_sdk.py` reads `ProjectSettings.asset` directly and fails if the committed target is `0` or below that floor.
- Both release workflows run `verify_target_sdk.py` on the built device and emulator APKs before anything is uploaded, so a lower target fails the release (see [CI/CD → Release builds](ci-cd.md#release-builds)).

CI builds against the committed level with nothing extra. game-ci's build container installs `platforms;android-<AndroidTargetSdkVersion>` with `sdkmanager` before Unity starts, and its image already carried API 36: the shipped v0.14.0 manifest, built under "Automatic", reports `compileSdkVersion` and `targetSdkVersion` 36. No Android build step passes unity-builder's `androidTargetSdkVersion` input, because that input re-sets the target at build time and a stale workflow value could undo a bump in `ProjectSettings.asset`. The same test file fails if any Android build workflow passes it.

Targeting API 36 brings Android 16's behaviour changes with it, mainly an enforced edge-to-edge display and the predictive back gesture. Those are checked on a real device, not in CI.

> **How the spec is changing (#865).** The *Supported devices* list used to say the target SDK was `AndroidTargetSdkVersion: 0` ("highest installed") and not covered on this page. It now says the target is pinned to API 36, with an invariant that it never falls below Play's floor, and a release gate that checks it. The reason is that Play requires API 36 for submissions from 31 August 2026, and "highest installed" let a CI image change decide the level silently.

### ABIs and build variants

The **device build is ARM64-only** — `ProjectSettings.asset` commits `AndroidTargetArchitectures: 2` and nothing in the normal build path changes it.

The one exception is the **emulator build variant** ([#648](https://github.com/derekwinters/lucas-doggiehood/issues/648)), attached to every release as `doggiehood-vX.Y.Z-emulator.apk` so the game can be run in an x86_64 Android emulator without a hand-produced build. It reuses the `.debug`-suffix mechanism above: a second editor build hook (`Assets/Scripts/Unity/Editor/EmulatorBuildProcessor.cs`) applies the whole profile at build time and restores every field afterward. Two channels can ask for it — the `DOGGIEHOOD_EMULATOR_BUILD` environment variable for local and editor builds, and the `-doggiehoodEmulatorBuild` switch on Unity's command line for CI, which is the only one that reaches the editor inside game-ci's build container ([#731](https://github.com/derekwinters/lucas-doggiehood/issues/731); see [ci-cd.md](ci-cd.md#release-builds)). Nothing about it is committed to `ProjectSettings.asset`, so a run that asks for neither can't inherit any of it:

| Setting | Emulator variant | Why |
|---|---|---|
| Android ABI | `X86_64` only | The variant exists to run on x86_64 emulators; carrying ARM64 too would only bloat it. |
| applicationId | `io.github.derekwinters.doggiehood.emulator` | Installs side-by-side with the device build, like `.debug`. |
| Graphics APIs | Vulkan → GLES3 (Auto Graphics API off) | Unity's runtime backend auto-pick was hanging the render worker on the reported emulator host. Vulkan stays first so emulators that support it still exercise that path, with GLES3 as the fallback. |
| Wide colour gamut | Off (sRGB only) | Emulator-safe rendering; the project's committed default is already sRGB. |
| Multithreaded rendering | Off | The render worker is what hangs. |
| Unity audio engine | Off ("Disable Unity Audio") | A per-thread profile taken during a Waydroid hang ([#707](https://github.com/derekwinters/lucas-doggiehood/issues/707)) showed `FMOD stream thr` and `AudioTrack` pinned at ~100% CPU with `UnityMain` blocked behind them, while the render thread slept. The project ships no audio assets, so the variant gives the subsystem up rather than let it spin against an emulated audio HAL. The profiled binary was **not** an emulator build — see the warning below. |
| Signing | Debug, same as every other build | No separate decision — nothing in the current scope uses a real keystore ([#75](https://github.com/derekwinters/lucas-doggiehood/issues/75)). |

One emulator APK is produced, not a matrix of graphics variants. The `.emulator` suffix composes with `.debug` if a run ever asks for both.

!!! warning "Every row above was motivated by a trace from the *device* APK, not an emulator build"
    Two limits apply to this table. The first was known when the rows were written; the second was discovered afterwards and is the more serious of the two.

    **No agent and no CI job can reproduce the reporting hosts** ([testing.md](testing.md): no on-device or emulator testing). CI-hosted Android emulators render through SwiftShader rather than a real GPU driver, and Waydroid is a container sharing the host's vCPUs and audio/graphics HALs. So no row here has been confirmed to actually clear the hang on the machine that reported it.

    **And the evidence behind them came from the wrong binary.** [#706](https://github.com/derekwinters/lucas-doggiehood/issues/706) established that every release up to and including `v0.14.0` published an `-emulator.apk` that was a byte-for-byte copy of the ARM64 device APK. Every ANR trace and thread profile gathered so far — including the `FMOD stream thr` / `AudioTrack` profile that motivated the audio row ([#707](https://github.com/derekwinters/lucas-doggiehood/issues/707)) — was therefore captured against a device build carrying *none* of these mitigations, running under an ARM-translation layer. The reporter's own control comparison in [#705](https://github.com/derekwinters/lucas-doggiehood/issues/705) ("a native x86_64 build behaves identically to the ARM64 one, which rules out `libhoudini`/`libndk_translation`") collapses with it, because both installs were the same file. Translation overhead is back on the table as a candidate cause of the CPU spin, and the audio reading is *confounded*, not confirmed.

    Every row is therefore an evidence-led best-effort setting, not a diagnosis, and each stays open until a tester confirms it against a genuinely distinct `-emulator.apk` — **and no such build has shipped yet**. The #706 fix made the two builds genuinely distinct but both were still device builds, because the flag requesting the profile never reached Unity ([#731](https://github.com/derekwinters/lucas-doggiehood/issues/731)); the gate refused to upload the pair, so `v0.15.0` published no assets at all. The first confirmable emulator APK is the one built after the #731 fix. What *is* guaranteed here is the blast radius: the profile is applied at build time and restored afterward, so a wrong guess can only affect `doggiehood-vX.Y.Z-emulator.apk`, never the device build.

    **Invariant — the emulator profile never changes what the device build ships.** Every setting it touches is captured before the build and restored after it, and none of them is committed to `ProjectSettings.asset`. `EmulatorBuildProcessorTests` asserts both halves (untouched when neither channel asks for the variant, restored after an emulator build) for every field in the table, so a new mitigation can't leak into the release APK.

    **Invariant — only a trace from a verified emulator build can confirm an emulator mitigation.** A trace from any other binary may motivate a best-effort row here, but it never confirms one and never closes the issue that proposed it. "Verified" has a mechanical meaning: `.github/scripts/verify_emulator_build_variant.py` fails the release before upload unless the two APKs are genuinely distinct builds with the right applicationId and ABIs (see [ci-cd.md](ci-cd.md)).

> **How the spec is changing (#734).** This page used to say the debug-suffix hook applies `.debug` "whenever the `DOGGIEHOOD_DEBUG_BUILD` environment variable is set to a truthy value", and that `pr-build.yml` and `rc-build.yml` set it. It now says the hook takes two channels — that environment variable locally, and a `-doggiehoodDebugBuild` command-line switch in CI — and that both workflows verify the built APK before uploading it. The reason is that #734 found the environment variable never crossed into game-ci's build container, exactly as [#731](https://github.com/derekwinters/lucas-doggiehood/issues/731) found for the emulator flag, so no PR or RC artifact had ever actually carried the suffix.

> **How the spec is changing (#731).** This page used to say the emulator hook is "toggled by the `DOGGIEHOOD_EMULATOR_BUILD` environment variable", and that a genuinely distinct emulator APK would first exist in the release built after the #706 fix. It now says the hook takes two channels — that environment variable locally, and a `-doggiehoodEmulatorBuild` command-line switch in CI — and that no confirmable emulator build has shipped yet. The reason is that #731 found the environment variable never crossed into game-ci's build container, so `v0.15.0`'s pair were both device builds and the release shipped with no assets; the mitigations in the table above remain untested against a real emulator binary.

> **How the spec is changing (#707).** This page used to justify the emulator audio row with "a per-thread profile of a hung *emulator* APK", and warned only that the mitigations were *unconfirmed* on the reporting host. It now says that profile was taken against the ARM64 **device** APK — [#706](https://github.com/derekwinters/lucas-doggiehood/issues/706) found that no genuine emulator build had ever shipped — so the audio finding is confounded rather than merely unconfirmed, and the row stands as a best-effort setting rather than a diagnosis. The change is here because #706's finding landed after the audio row was written, and a reader shouldn't have to reconcile the two pages themselves.

!!! note "Neither colour gamut nor Disable Unity Audio has a public `PlayerSettings` API"
    In Unity 6, `PlayerSettings.GetColorGamuts`/`SetColorGamuts` are `internal`, and there is no Android-specific wide-colour-gamut key at all (it's the project-wide `m_ColorGamuts` list). "Disable Unity Audio" has no public API either, and it lives on a *different* settings singleton — `AudioManager`, not `PlayerSettings`. `EmulatorBuildProcessor` therefore reads and writes both fields through serialized data, via the public `Unsupported.GetSerializedAssetInterfaceSingleton(...)`; every other field in the table uses a normal public API. Per [unity-serialization.md](unity-serialization.md), `m_ColorGamuts` and `m_DisableAudio` are verified against real `ProjectSettings.asset` / `ProjectSettings/AudioManager.asset` files (and, for `m_DisableAudio`, against Unity's own `AudioManagerInspector`, which reads it as a `boolValue`) rather than guessed. Both accessors degrade to a warning rather than a build failure if the property can't be resolved — which is precisely why `EmulatorBuildProcessorTests` asserts a **round trip** through each one: a silently-ignored setting would otherwise look fixed while shipping the old behaviour.

## Code architecture: Core / Unity split

*[#72](https://github.com/derekwinters/lucas-doggiehood/issues/72) — foundational, applies to every feature*

Game logic (quest system, economy, dog state, name-pool selection, house leveling, etc.) lives in **plain C# assemblies with no `UnityEngine` dependency**, so it runs under plain NUnit instantly, with no Unity runtime, editor, or device needed at all.

Unity Test Framework (EditMode tests, run headless via `-batchmode -nographics` in CI) only needs to cover the thin `MonoBehaviour`/scene-wiring layer that connects Core logic to the actual game. No PlayMode or on-device testing is required for CI to have thorough coverage.

**Default new logic to Core** unless it genuinely requires Unity APIs (rendering, input, physics, scene management). See [Testing Strategy](testing.md) for how this plays into TDD.

**Runtime UGUI needs a bootstrapped `EventSystem`.** The runtime-built UI stack (`UiCanvas` + `GraphicRaycaster`, the `SettingsPanel`) only receives pointer input when an active `EventSystem` with an input module also exists — Unity auto-creates one only from the Editor's UI menu, never for runtime-built UI. `WorldBootstrap` ensures exactly one persistent `EventSystem` + `StandaloneInputModule` (`UiEventSystem.Ensure()`) beside the canvas; the module is the **legacy** `StandaloneInputModule` because the project pins `activeInputHandler: 0` (legacy Input Manager). Without it, UGUI controls are silently inert even though their handlers are wired ([#327](https://github.com/derekwinters/lucas-doggiehood/issues/327)).

### Geometry, layout, and tuning values are named variables

*[#161](https://github.com/derekwinters/lucas-doggiehood/issues/161) — applies to every feature, graybox included*

Every geometry, layout, and tuning value — sizes, offsets, margins, positions, durations, speeds, payouts — is declared as a named constant, static field, or serialized field at the top of its type (or in a shared Core numbers class where one exists, e.g. `EconomyNumbers`). Inline numeric literals in method bodies are not acceptable for these values, in either Core or the Unity wiring layer. Graybox code is not exempt: interim UI gets restyled, and named values are what make that a one-line change.

For **UI layout** values specifically, the named constants don't originate in the code — they originate in the screen's approved wireframe. A UI screen's size/margin/anchor constants are defined and approved in its [UI wireframe spec](../specs/ui/index.md) first (see the [UI Design Process](ui-design-process.md)); implementation code declares exactly those constants, and EditMode tests assert the built UI against them.

#### Central balance tuning (`TuningConfig`)

*[#620](https://github.com/derekwinters/lucas-doggiehood/issues/620)*

Core **balance** values — quest payout, pacing window/cap, tile-unlock and house-build/upgrade pricing, cost-tier bands and gates, move-in chances/weights, onboarding reward — are not only named, they are read at runtime from a single, overridable Core config: `Doggiehood.Core.Tuning.TuningConfig`. Each value is a named field on `TuningConfig`, seeded to the shipping default; a fresh `TuningConfig` reproduces today's exact behavior. The domain "numbers" classes (`EconomyNumbers`, `TileUnlockNumbers`, `HouseBuildNumbers`, `MoveInNumbers`, `HouseUpgradeNumbers`, `QuestCostTiers`, `OnboardingRewardChainNumbers`) stay the documented, discoverable homes for each value but now read from `TuningConfig.Active`, so every seam and gameplay path that goes through them is live-tunable from one place.

`TuningConfig.Active` is the config all Core balance reads resolve against; `TuningConfig.ResetToDefaults()` restores it to a fresh, shipping-defaults instance. This is the seam the debug tuning menu (#622) mutates live, and where the pacing rebalances (#623–#626) set their new defaults. `TuningConfig` is plain C# with no `UnityEngine` dependency, so it stays in the engine-free Core assembly and NUnit-testable. The named-constant rule above is unchanged — `TuningConfig` is *where* the Core balance constants now live, not an exception to naming them.

#### Automated backstop

The rule above is the standard, and it's absolute — but a lightweight CI check (`.github/scripts/check_geometry_literals.py`, wired via `geometry-lint.yml`) catches the egregious case that motivated it (#159 shipped `140f`/`16f`/`32f` inside `OnGUI`). It's deliberately conservative and low-false-positive: it flags an f-suffixed float literal only when it sits in a method body (not a type-level `const`/field declaration) and its magnitude is at least `3` — so structural values (`0`/`1`/`2` for identity, both-sides, centering) and sub-unit fractions (anchors, colour channels, epsilons) are ignored. It is a backstop for the obvious pixel-size/offset/rotation/speed literal, **not** a replacement for the human standard, which still covers every geometry/tuning value regardless of magnitude.

Because the game tree predates the rule, the check **ratchets against a committed baseline** (`.github/scripts/geometry_literals_baseline.txt`): the pre-existing literals are recorded there and don't fail CI, while any newly introduced one does. The baseline is the burn-down list — as literals get named, regenerate it with `python3 .github/scripts/check_geometry_literals.py --update-baseline`. Its unit tests run in the same job. Adding a genuinely new named-constant-worthy literal, or one below the heuristic's threshold, is still governed by the absolute rule and by review — the check only automates the floor.

## Editor developer menus

Playtesting/authoring helpers live under the top-level **`Doggiehood`** editor
menu, in the Editor-only assembly (`Assets/Scripts/Unity/Editor/`) so they are
stripped from player builds:

- **`Doggiehood ▸ Reset Save Data`** — deletes the local save file (`doggiehood-save.txt` in `Application.persistentDataPath`) after a confirmation dialog, so the next launch starts a fresh game ([#187](https://github.com/derekwinters/lucas-doggiehood/issues/187)). The disk work is the testable `SaveStore.DeleteSave()` seam; the menu only adds the confirmation.

## On-device debug menu: toggles in the Debug tab

*[#219](https://github.com/derekwinters/lucas-doggiehood/issues/219) — the standard for all future debug affordances*

Editor menus above only help at an authoring machine. Debugging a **real build on a tablet** goes through the in-game **Settings ▸ Debug tab** instead (`SettingsPanel`, `docs/specs/ui/settings.md`), unlocked the Android developer-options way — tap the version label 10× within 10s. The unlock is engine-free Core logic (`Doggiehood.Core.Debugging.DebugUnlockGesture`) and **resets each session** (ships hidden, re-hidden every launch); the Debug menu is in the build but has no stray entry point.

**Standard:** a new debug affordance is a **toggle or action registered in the Debug tab**, never a temporary code edit (e.g. hand-setting a static seam and reverting it). Register it in `Doggiehood.Core.Debugging.DebugToggleRegistry` (name → bool, unknown names handled safely) and bind its effect in the thin Unity layer. The first toggle, **Show backyard fences**, drives the existing `WorldBuilder.ForceFencesVisible` seam and calls `WorldBuilder.RebuildFences` so the enclosures show/hide on a live build ([#152](https://github.com/derekwinters/lucas-doggiehood/issues/152)). The gesture and registry are unit-tested in the Core suite; the panel/toggle wiring is EditMode-tested against the wireframe constants.

## Third-party notices

*[#990](https://github.com/derekwinters/lucas-doggiehood/issues/990)*

Some third-party pieces the game ships come under licences that require their text to travel with every copy of the app. Today that is two: the **DejaVu Sans** UI font (Bitstream Vera and Arev licences, DejaVu's own changes in the public domain) and the **androidx.core** library behind the share-bug-report row (Apache 2.0, which also covers the AndroidX and kotlinx libraries it pulls in). Each is credited in [`THIRD_PARTY_NOTICES.md`](https://github.com/derekwinters/lucas-doggiehood/blob/main/THIRD_PARTY_NOTICES.md) with its files, version, author, source, licence and obligation.

The full licence texts are committed in `Assets/StreamingAssets/ThirdPartyNotices/` (`DejaVuSans-LICENSE.txt`, `androidx.core-LICENSE.txt`). Unity copies StreamingAssets untouched into the APK's `assets/` and the app bundle's `base/assets/`, so the shipped binary can be checked with a plain zip read. The Gradle build does not supply these texts on its own: Android's Gradle plugin strips dependency `META-INF/LICENSE*`/`NOTICE*` files, and the v0.18.0 release APK and bundle carry no licence or NOTICE file at all. The texts are not shown in the game; a licences screen would need its own wireframe first (CLAUDE.md rule #8).

**Invariant — a release never ships a third-party file without the notice its licence requires.** Two guards enforce it:

- **Source tree:** `ThirdPartyNoticesTests` (Core suite) fails unless both licence texts are committed in full with their `.meta` files, and `THIRD_PARTY_NOTICES.md` lists DejaVu Sans and androidx.core, with the androidx.core version equal to the `implementation 'androidx.core:core:X'` line in `doggiehood-share.androidlib/build.gradle`, so a version bump can't leave a stale entry.
- **Built output:** `.github/scripts/verify_third_party_notices.py` fails a release, RC or PR build whose APK or bundle is missing either text (see [CI/CD → Release builds](ci-cd.md#release-builds)).

A new third-party file that carries a notice obligation adds its licence text to that folder and its path to the gate's list, as well as its manifest entry (below).

## Adding a third-party asset or dependency

*[#991](https://github.com/derekwinters/lucas-doggiehood/issues/991)*

> **How the spec is changing (#991).** It used to say a new third-party file gets a hand-written entry in `THIRD_PARTY_NOTICES.md` → it now says the entry goes in the machine-readable manifest `third-party.toml`, and `THIRD_PARTY_NOTICES.md` is generated from it → because DejaVu Sans and androidx.core shipped without their notices and nothing noticed; a manifest a script can read is what lets CI notice.

**Invariant — nothing ships in the game unless the manifest says where it came from and under which licence.** Adding a third-party file or dependency and its manifest entry happen in the same pull request, and the obligations the entry names are met in that pull request too.

The manifest is [`third-party.toml`](https://github.com/derekwinters/lucas-doggiehood/blob/main/third-party.toml) at the repository root (TOML because the check is standard-library Python, which reads TOML but not YAML). It holds:

- **`[licences] allowed`** — the free, open licences compatible with how the game ships: `CC0-1.0`, `MIT`, `BSD-2-Clause`, `BSD-3-Clause`, `Apache-2.0`, `OFL-1.1`, `Bitstream-Vera`. A licence not on the list fails the check. **Only Derek adds one.**
- **`[[own_work]]`** — our own work, so every file is accounted for, each entry with a `name`, `description`, `licence`, `licence_file` (committed at the repository root) and path globs: **Code** under `Apache-2.0` (`LICENSE`), and **Art and content** — `Assets/Art/**` (the Blender exports built from `art-source/`, the UI chrome, the app icon and the splash) and `art-source/**` — all rights reserved (`LICENSE-ART`) ([#992](https://github.com/derekwinters/lucas-doggiehood/issues/992), see [Product Scope → Licence](../specs/product-scope.md#licence)). Own work is not credited in the notices file; its opening points at each entry's licence file.
- **`[[component]]`** — one entry per third-party asset or dependency: `name`, `author`, `copyright` (the notice lines), `source`, `version`, `licence` (SPDX ID), `licence_url`, `obligations` (any of `credit`, `licence-text`, `notice-file`, `none`), the `paths` (globs) or `packages` (UPM name or Gradle `group:artifact`) it covers, and optionally `used_by`, `bundled_notice` and `notes`. Today: Lilita One, Nunito and Baloo 2 (OFL-1.1), DejaVu Sans (Bitstream-Vera), androidx.core and glTFast (Apache-2.0). The androidx.core entry covers the Apache-2.0 AndroidX and kotlinx libraries it pulls in transitively; the check reads only the coordinates `build.gradle` declares.
- **`[[platform]]`** — the Unity engine and its `com.unity.*` packages, under Unity's own terms, listed apart from the components and never checked against the allow-list. A `com.unity.*` package under an open licence of its own (glTFast, Apache-2.0 per its `LICENSE.md`) gets its own `[[component]]` too.

To add a third-party asset or dependency, in one pull request:

1. Add the file under `Assets/`, or the dependency to `Packages/manifest.json` or an `Assets/Plugins/**/build.gradle`.
2. Add its `[[component]]` entry to `third-party.toml`. If its licence is not on the allow-list, stop and ask Derek.
3. Meet the obligations the entry names. `licence-text` or `notice-file` means committing the text in `Assets/StreamingAssets/ThirdPartyNotices/` (with a `.meta`), naming it as `bundled_notice`, and adding it to the release gate's list above.
4. Regenerate the notices file with `python3 .github/scripts/check_third_party.py` and commit `THIRD_PARTY_NOTICES.md`. Never edit that file by hand.

The `third-party-lint` workflow fails a pull request that skips any of these (see [CI/CD → Third-party licence check](ci-cd.md#third-party-licence-check)).

## Repo hygiene

- **Git LFS** tracks common binary asset types (`.png`, `.psd`, `.fbx`, `.wav`, `.mp3`, `.ttf`, etc.) from the first commit. ([#79](https://github.com/derekwinters/lucas-doggiehood/issues/79))
- Standard Unity `.gitignore` (ignores `Library/`, `Temp/`, `Obj/`, `Build/`, `Logs/`, `UserSettings/`, etc.). ([#83](https://github.com/derekwinters/lucas-doggiehood/issues/83))
