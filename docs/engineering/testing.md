# Testing Strategy: TDD, No Test Environment Required

*Issues: [#72](https://github.com/derekwinters/lucas-doggiehood/issues/72) (architecture), [#77](https://github.com/derekwinters/lucas-doggiehood/issues/77) (agent enforcement)*

The goal is thorough test coverage **without needing an emulator, device, or even the Unity Editor** for most of it. This is possible because of the [Core/Unity split](tech-stack.md#code-architecture-core-unity-split): almost all real game logic lives in plain C# with no engine dependency.

## Red-green-refactor, strictly enforced

The development agent enforces strict TDD on every change:

1. Write a failing test first.
2. Run it and show the failure (red).
3. Implement the minimum code to make it pass.
4. Run it and show the pass (green).
5. Refactor if needed, re-run to confirm still green.

No implementation code is written before its failing test exists and has been shown to fail. This isn't a style preference — it's a hard requirement for how the agent works in this repo.

## Where tests live

- **Core logic** (quests, economy, dog state, name pool, house leveling, etc.): plain NUnit tests, no Unity dependency. These run anywhere, instantly — the primary source of coverage.
- **Unity integration layer** (`MonoBehaviour` wiring, scene setup): Unity Test Framework EditMode tests, run headless in CI via `-batchmode -nographics`. No PlayMode tests and no on-device/emulator testing are required for v1.0 — the thin Unity layer should have as little untested logic in it as possible by design (push everything possible into Core).

### The one rendering job: store screenshots

*Issue: [#868](https://github.com/derekwinters/lucas-doggiehood/issues/868). Decided: Derek, 2026-12-05.*

Exactly one CI job runs Unity **with** graphics: **`store-screenshots.yml`**, which verifies the committed raw store screenshots ([Store Listing → Recording and verifying the raw captures](../specs/store-listing.md#recording-and-verifying-the-raw-captures), STORE-SHOT-015 to 018). It runs an Editor script (`StoreScreenshotCapture.Verify`, through `-executeMethod`), not a PlayMode test, in the game-ci editor container on its **software renderer**: OpenGL Core on Mesa's `llvmpipe`, under `xvfb` with a 2560×1440 screen. Each shot is staged in edit mode as a frozen scene from Core's showcase save, rendered fresh, and compared with the committed image within the spec's tolerance; the job never writes to the repository. Everything else about the Unity layer stays as above: the EditMode suite runs with `-nographics`, and there are still no PlayMode tests.

The logic behind the job is covered like any other: the showcase save, the staging table and the image comparison are Core NUnit tests, the stager and the PNG encoding are EditMode tests, and the workflow's verify-only shape is pinned by `.github/scripts/tests/test_store_screenshots_workflow.py`. The renderer was proven first: two editor processes in the same container drew the same frames bit for bit.

> **How the spec is changing (#868).** This page used to say the Unity layer is tested only headless with `-batchmode -nographics`, with no exceptions → it now allows one job, the store screenshot verify job, to render on the container's software renderer → because store screenshots have to be real frames of the game, and a renderer-less editor cannot draw one. The EditMode suite and the "no PlayMode tests" rule are unchanged.

## What this means for new features

When implementing anything from the [specs](../specs/index.md), default to:

1. Model the behavior as plain C# in a Core assembly.
2. Write NUnit tests against that Core class describing the spec's build-checklist items directly.
3. Only once the logic is proven, wire a thin Unity-side adapter to it, with an EditMode test if the wiring itself has meaningful logic (event subscriptions, etc.) — not just a pass-through.

If a feature seems to *require* Unity APIs to even express the logic (e.g. actual physics-based movement), isolate the engine-dependent part as narrowly as possible and keep decision logic (what to do) separate from execution (how Unity does it).

## Known limitation: EditMode tests run in CI, not in agent environments

Agent execution environments do not have the Unity Editor installed, so EditMode tests cannot be run locally during an agent session. The sanctioned flow is:

1. Write the EditMode test first, before the implementation exists — the red phase is the test referencing a type or member that doesn't exist yet (a compile error).
2. Implement the minimum to satisfy it.
3. CI runs the EditMode suite headlessly (`-batchmode -nographics`) on the PR and is the authoritative green. The green is derived from the NUnit results XML (suite ran + every test passed), not the runner's raw exit code, so a `game-ci` teardown-only flake doesn't mask a passing suite — see [CI/CD](ci-cd.md#test-suites-tests).

This is the expected, documented workflow — **not** a deviation. Agent PRs should not list "EditMode tests were not executed locally" in their `## Deviations and Decisions` section; it's only reportable if CI itself fails or the test-first ordering wasn't followed.
