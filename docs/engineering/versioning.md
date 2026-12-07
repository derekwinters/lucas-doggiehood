# Versioning & Releases

*Issues: [#73](https://github.com/derekwinters/lucas-doggiehood/issues/73), [#74](https://github.com/derekwinters/lucas-doggiehood/issues/74), [#81](https://github.com/derekwinters/lucas-doggiehood/issues/81), [#114](https://github.com/derekwinters/lucas-doggiehood/issues/114), [#864](https://github.com/derekwinters/lucas-doggiehood/issues/864)*

## Version source of truth

The app version lives in a plain **`VERSION`** file at the repo root, which release-please updates directly. The build script reads this file and injects the value into Unity's PlayerSettings (bundle version) at build time. ([#73](https://github.com/derekwinters/lucas-doggiehood/issues/73))

This was chosen over having release-please patch Unity's `ProjectSettings/ProjectSettings.asset` directly, since that file is large and riskier for automated text patching.

`VERSION`'s content is the bare semver followed by a marker comment:

```
0.2.0 # x-release-please-version
```

The marker is required — release-please's generic `extra-files` updater (used for any file without a recognized JSON/YAML/TOML/XML extension) only rewrites a line that contains `x-release-please-version`; it does not blindly overwrite a file's entire contents. Without the marker, the updater has nothing to match and silently leaves the file untouched. This is exactly what happened in [#114](https://github.com/derekwinters/lucas-doggiehood/issues/114): `VERSION` stayed on `0.1.0` across a real `0.2.0` release because it was a bare version string with no marker, even though release-please's own `manifest.json` bookkeeping had correctly advanced. Anything that reads `VERSION` (build workflows, docs publishing) strips everything from `#` onward before parsing, so the trailing comment never leaks into a `versionName`/`versionCode`.

## Milestone versions vs. the shipped version

GitHub **milestones are version-*named*** (`v0.4`, `v1.0`, …) as planning targets — see [Conventions](../intro/conventions.md#milestones-are-version-numbered-scopes). Those labels are **decoupled** from the version release-please computes here: `VERSION` advances from Conventional-Commit history, so a milestone titled `v0.4` describes a *scope*, and the version that actually ships when its work lands need not be exactly `0.4.0`. Milestones plan; release-please versions. We deliberately don't add tooling to force the two to line up.

## release-please configuration

Config lives at non-default paths:

- `.github/release-please/config.json`
- `.github/release-please/manifest.json`

Settings:

- `release-type`: `simple`, with an `extra-files` entry declaring `VERSION` explicitly as `{"type": "generic", "path": "VERSION"}` (release-please would infer the generic updater for an extensionless file either way, but spelling it out documents which updater applies and that `VERSION` therefore needs the `x-release-please-version` marker described above)
- `bump-minor-pre-major`: `false`
- `bump-patch-for-minor-pre-major`: `false` — standard semver: a `feat:` commit bumps minor even pre-1.0.0

Requires [Conventional Commits](https://www.conventionalcommits.org/) (`feat:`, `fix:`, etc.) to be followed consistently, since release-please's version computation depends on them. A CI check lints PR titles against this ([#82](https://github.com/derekwinters/lucas-doggiehood/issues/82)) so it doesn't rely on manual discipline alone.

A Core guard test (`CoreTests/Doggiehood.Core.Tests/Versioning/VersionFileGuardTests.cs`) asserts `VERSION` contains a valid bare semver and matches `manifest.json`'s tracked version, so the two can't silently drift apart again the way they did in #114.

## One issue → one PR → one squash commit → one changelog entry

The [issue pipeline](issue-pipeline.md)'s nightly dev run builds each selected
issue on **its own branch** and opens **one PR per issue** — never a combined
PR batching several issues together. This keeps release-please's changelog
granular through the repository's squash-merge setting without any fragile
PR-body trickery:

- **PR title** = that issue's single Conventional-Commit line (e.g.
  `feat: give approach-to-rest real walk-to-decoration movement`). This is what
  `pr-title-lint` checks, and — because the PR resolves exactly one issue — it
  is also the natural subject of the squash commit that lands on `main`.
- **Squash commit** = one Conventional Commit. release-please parses that single
  header and emits exactly one clean changelog entry for the issue. No extra
  Conventional lines are smuggled through the PR body, so nothing can be
  silently dropped by the squash the way a combined multi-issue PR did
  ([#213](https://github.com/derekwinters/lucas-doggiehood/issues/213)).
- **PR body** carries the required `## Deviations and Decisions` section plus a
  `Closes #N` line so merging auto-closes the issue (see
  [Development Agent & Workflow](agent-workflow.md#how-an-issue-gets-worked)).
  The body is documentation for the reviewer, not a changelog-assembly
  mechanism.

Because each issue now lands as its own squash commit, `main` gains one commit
per merged issue rather than one per multi-issue batch. The debug PR and RC
builds' `versionCode` (the commit count, see [below](#android-version-code))
therefore rises one-per-issue — a smaller, steadier increment that is still
strictly monotonic and deterministic. Release builds don't use the commit count
at all; their `versionCode` comes from `VERSION`.

## Changelog is not release notes

`CHANGELOG.md` is developer-facing: release-please builds it from Conventional Commit titles such as `fix: …`, which are not written for players. It is never the source of player-facing release notes, and Google Play's "What's new" text is never generated or trimmed from it ([#859](https://github.com/derekwinters/lucas-doggiehood/issues/859)). In v0.19 that text is written by hand in Play Console at upload time. From v0.20 it comes from the committed, human-edited release post `docs/releases/v<version>.md` ([#1167](https://github.com/derekwinters/lucas-doggiehood/issues/1167)). See [Publishing to Google Play](ci-cd.md#publishing-to-google-play).

## Android version code

Android's `versionCode` is a plain integer, separate from the human-readable `versionName`. Google Play refuses any upload whose `versionCode` is not higher than every earlier upload. There is one scheme per application ID ([#864](https://github.com/derekwinters/lucas-doggiehood/issues/864)):

- **Release builds** (the device APK, the emulator APK and the app bundle that `release-please.yml` and `release-build.yml` attach to a release) use **`major * 10000 + minor * 100 + patch`** of `VERSION` — `0.18.0` → `1800`, `1.2.3` → `10203`. This is the formula Simple Stretch uses. Core's `AndroidVersionCode` computes it; `ReleaseVersionCodeBuildProcessor` (an Editor pre-build hook) applies it to `PlayerSettings.Android.bundleVersionCode` on every build that doesn't ask for the debug variant, logs `[Doggiehood] Release versionCode applied:`, and restores the committed value afterwards, so `ProjectSettings.asset` is never edited. The emulator variant is release-signed and attached to the release, so it counts as a release. The release workflows pass the same number to game-ci (`verify_release_version_code.py --print-expected VERSION`), and before anything is uploaded `.github/scripts/verify_release_version_code.py` reads the `versionCode` out of all three built assets and fails the release unless each equals the formula applied to `VERSION`.
- **Debug PR and RC builds** (`pr-build.yml`, `rc-build.yml`) keep `git rev-list --count HEAD` — deterministic and always increasing, independent of CI run-number state ([#81](https://github.com/derekwinters/lucas-doggiehood/issues/81)). They are debug-signed, never uploaded, and installed under the separate `.debug` application ID, so their codes never compete with a release's. Giving them the formula would make every PR build of one version share a code, and mixing the two schemes inside the `.debug` ID would let an RC (≈1900) block later PR builds (≈450) from installing over it.

**Invariant — every release's versionCode is strictly greater than the one before it.** `AndroidVersionCodeTests` pins that the formula rises strictly across patch, minor and major bumps.

**Invariant — a release build's versionCode is exactly the formula applied to `/VERSION`; a version whose minor or patch is 100 or more is rejected, never encoded.** `0.1.100` would encode to `200`, the same as `0.2.0`, so `AndroidVersionCode` throws for it (and for a prerelease suffix or a result above Play's ceiling of 2,100,000,000), the release build fails, and `verify_release_version_code.py` refuses any asset whose code doesn't match.

Switching was upgrade-safe: v0.18.0 shipped with the commit count (≈444), and the formula gives at least 1900 for the next minor, so every release after the switch lands above every release before it and sideloaded installs still upgrade in place.

> **How the spec is changing (#864).** It used to say every build's `versionCode` is `git rev-list --count main` → it now says release builds use `major * 10000 + minor * 100 + patch` of `VERSION`, checked against each built asset before upload, while debug PR/RC builds keep the commit count under the `.debug` ID → because Play needs every upload's code to beat the last, and a commit count has no link to the release number and nothing checked what a built asset actually carried.

A rising `versionCode` is only half of what makes an upgrade work. Android also refuses to install a new APK over an installed one whose **signing certificate** differs, so every release artifact is signed with the one stable release key and verified against a pinned certificate before it is published ([#630](https://github.com/derekwinters/lucas-doggiehood/issues/630); see [Release signing](ci-cd.md#release-signing-and-in-place-upgrades)). That is what carries the save-compatibility guarantee ([#628](https://github.com/derekwinters/lucas-doggiehood/issues/628)) onto a real device: a save format that survives an upgrade is only useful if the upgrade itself installs in place.

## Docs versioning

This documentation site is deployed with [mike](https://github.com/jimporter/mike), tagged to the same version as the app (from the `VERSION` file / release tags) so historical doc versions stay browsable alongside the current one. See [CI/CD](ci-cd.md) for the publish workflow.
