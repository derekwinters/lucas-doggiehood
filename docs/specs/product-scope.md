<!-- store: headline -->

# Product Scope & Constraints

*Epic: [#17](https://github.com/derekwinters/lucas-doggiehood/issues/17)*

These are standing product decisions, not tied to any single build milestone.

## Monetization

No ads, no in-app purchases, no store monetization plans. This is a free personal project. ([#41](https://github.com/derekwinters/lucas-doggiehood/issues/41))

## Connectivity

Fully offline. No account system, no backend. Progress is saved locally on the device only. ([#42](https://github.com/derekwinters/lucas-doggiehood/issues/42))

**Invariant — the game never makes a network call.** Nothing in this project opens a socket, contacts a server, or uploads anything, in any build. There is exactly one way data leaves the device, and the player starts it by hand: the Settings → Debug → Reports **Share bug report** row writes a [bug report](../engineering/bug-reports.md) to local storage and hands *that file* to the Android share sheet. What happens next is the operating system's and the chosen app's: the player picks the destination, and that app does whatever sending it does. The game has no recipient, no address and no upload of its own, and nothing is ever offered in the background or without a tap. ([#693](https://github.com/derekwinters/lucas-doggiehood/issues/693) / [#695](https://github.com/derekwinters/lucas-doggiehood/issues/695))

> **How the spec is changing (#695).** This page used to say only *"fully offline"* and leave it there, which read as "nothing ever leaves the device by any route" → it now keeps that rule exactly as strict for the **game** — still no network call, anywhere — and states the one narrow, player-initiated exception explicitly: a bug report can be handed to the **OS share sheet** as a file, with the player choosing the destination app → because a report Lucas cannot send without a USB cable is a report Derek never sees ([#693](https://github.com/derekwinters/lucas-doggiehood/issues/693) chose this over an in-app uploader for exactly that reason). The carve-out is deliberately narrow: handing a file to the OS is not the app going online, and it does not open the door to uploads, telemetry, accounts or crash reporting — those stay out of scope.

The game still never reports crashes itself. Crash and ANR visibility for store builds comes **only** from Play Console's Android vitals, which the operating system collects from players who opted in to sharing diagnostics with Google. No crash-reporting SDK is ever added. See [Bug reports → Crashes and ANRs from store builds](../engineering/bug-reports.md#crashes-and-anrs-from-store-builds-876). ([#876](https://github.com/derekwinters/lucas-doggiehood/issues/876))

> **How the spec is changing (#876).** This page used to say only that crash reporting stays out of scope, with no answer for how a crash in a store build is ever seen → it now says the game still never reports crashes, and that crash and ANR visibility comes only from Play's OS-level Android vitals, with no SDK, ever → because an "out of scope" with no alternative is exactly the gap someone later fills with an SDK.

**Invariant — the release manifest requests only permissions on the committed allow-list, and never `INTERNET`.** Google Play shows players every permission the app requests, and the data safety answers ([#875](https://github.com/derekwinters/lucas-doggiehood/issues/875)) have to agree with them. A game that never goes online has no use for `android.permission.INTERNET` or `android.permission.ACCESS_NETWORK_STATE`, so the release job refuses to publish an APK that requests either one, even if someone adds them to the allow-list. Any other permission must be on [`.github/release-permissions-allowlist.txt`](https://github.com/derekwinters/lucas-doggiehood/blob/main/.github/release-permissions-allowlist.txt) with a reason. The share sheet needs no permission: it hands a `content://` file to the OS through a FileProvider. The gate is described in [CI/CD → Release builds](../engineering/ci-cd.md#release-builds). ([#867](https://github.com/derekwinters/lucas-doggiehood/issues/867))

The release build requests exactly these permissions:

| Permission | Why the build requests it |
|---|---|
| `${applicationId}.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION` | Added by `androidx.core`, which the bug-report share plug-in uses ([#695](https://github.com/derekwinters/lucas-doggiehood/issues/695)). The app declares this permission itself, at signature level, so no other app can hold it. It protects the app's own internal broadcasts. It is not shown to the player as a request, and it gives no access to the network, the player's data or other apps. `${applicationId}` is the app's own ID. |

No other permission is requested: no network, location, camera, microphone, contacts or storage access. Keep this table and the allow-list file in step.

## Saved state

*Added by [#704](https://github.com/derekwinters/lucas-doggiehood/issues/704) so "is this persisted?" has one authoritative answer.*

"Progress is saved locally" means the whole neighborhood, not a subset of it. The save is a single local text file (`SaveStore`, serialized by `Doggiehood.Core.World.SaveCodec`) — no accounts, no backend, nothing else on the device.

**Invariant — the neighborhood is durable.** Anything the player earned, spent, or was given — every dog living in the neighborhood, every offered or accepted quest, every coin — survives closing the app. Only *presentation* is session-only: positions, animations, and in-flight view objects.

**Durable** (in the save):

- Coins, onboarding completion, and the one-time onboarding reward-chain step (plus its upgrade-target house)
- The map: every player-unlocked tile with its type, in unlock order (green-space tiles are re-derived, not stored)
- Every built house — level, occupancy, rolled art variant — and each unbuilt lot's pre-assigned variant
- Every dog that has moved in: name, breed, personality, house, puppy flag, coat. (The 8 starting dogs are recreated on load, exactly like the 4 starting houses.)
- Every uncompleted quest, in full: type, status, delivery phase, its dog, its subject, the dialogue that was rolled for it, the hidden item's position, the cost already fronted, the afflicted house, and a decoration request's options
- Pacing state: the refresh clock, the last rotation stamp, the fractional trickle accumulator
- The move-in pity counter and the unconsumed easter-egg-name / reserved-breed reserves
- Placed items (each with the dog that asked for it, [#929](https://github.com/derekwinters/lucas-doggiehood/issues/929)) and yard decorations

**Deliberately session-only** (rebuilt each launch, and *correct* not to persist):

- Where a dog is standing, which way it faces, its pose and its wander target — presentation, re-derived from the walk network on spawn
- In-flight view objects: the delivery truck on its route, and the delivered package on the doorstep, which is scene-only by design ([#703](https://github.com/derekwinters/lucas-doggiehood/issues/703)) and asserted so in Core tests
- The authored target map and everything derived from it (the unlock frontier, the walk network, camera reach) — fixed design data, re-supplied on every launch
- Dog happiness, which is flavor only and gates nothing ([#47](https://github.com/derekwinters/lucas-doggiehood/issues/47))

**Format compatibility.** The save is a line-per-record key/value format and the loader acts only on keys it knows, so adding a record type is backward- *and* forward-compatible: an older save simply lacks the newer lines and each takes a defined absent-value default, and a save written by a newer build still opens in an older one. New fields are therefore added without a schema version bump; anything that genuinely cannot be defaulted needs a documented migration instead (the one so far: a pre-#704 save's house recorded as occupied with no residents is re-vacated on load, so it re-enters the move-in pool rather than staying permanently unfillable).

## Audience

All-ages/family. The game aims to be cozy and simple enough for a family to play together, without being designed around any one specific age bracket. ([#43](https://github.com/derekwinters/lucas-doggiehood/issues/43))

**Google Play target audience: every age group.** Play does not accept "all-ages" as an answer, so the listing declares all six of its age groups: 5 and under, 6-8, 9-12, 13-15, 16-17, and 18 and over (Derek, 2026-12-04, [#858](https://github.com/derekwinters/lucas-doggiehood/issues/858)). Because that includes groups under 13, Doggiehood is a **mixed-audience family app under Google Play's Families policy**. In practice that means:

- The store graphics, the listing text and all in-game content must suit young children, including the 5 and under group.
- The expected content rating is **Everyone / PEGI 3** ([#875](https://github.com/derekwinters/lucas-doggiehood/issues/875)).
- No ads and no third-party SDKs, which [Monetization](#monetization) and [Connectivity](#connectivity) already require.
- A privacy policy is required: see [Privacy policy](#privacy-policy) ([#873](https://github.com/derekwinters/lucas-doggiehood/issues/873)).

**Teacher Approved** is an optional Play programme for family apps. Whether to apply is **not yet decided**; nothing here commits the project either way.

**Invariant — everything player-facing suits the youngest declared age group.** Because the Play listing declares 5 and under, every store graphic, every line of listing text and all in-game content must be appropriate for a young child, and must stay within an Everyone / PEGI 3 rating. A change that would need a higher rating, or an ad or a non-Families-certified SDK, is out of scope. ([#858](https://github.com/derekwinters/lucas-doggiehood/issues/858))

> **How the spec is changing (#858).** It used to say only "all-ages/family", not designed around any one age bracket → it now keeps that intent and adds the concrete Google Play declaration (all six age groups, 5 and under through 18 and over), the fact that this puts the game under Play's Families policy, and an invariant that everything player-facing suits the youngest group → because Play needs concrete age groups rather than "all-ages", and declaring children under 13 brings policy obligations that future store art, listing text and game content must respect.

## Privacy policy

*Added by [#873](https://github.com/derekwinters/lucas-doggiehood/issues/873).*

The player-facing [privacy policy](../privacy.md) lives on the docs site, outside these design specs, at a fixed address: <https://derekwinters.github.io/lucas-doggiehood/latest/privacy/>. Google Play links to that address, so it uses `mike`'s `latest` alias and never a version-numbered path ([CI/CD → Docs site build & publish](../engineering/ci-cd.md#docs-site-build-publish)). The page also records the answers given in Play's data safety form, so the form and the policy are reviewed together.

**Invariant — the policy states only what the game does.** The policy describes this page's [Connectivity](#connectivity), [Saved state](#saved-state) and [Audience](#audience) rules, and the [bug report](../engineering/bug-reports.md) contents, as they are, and promises nothing the code does not already do. A change that adds data leaving the device, a permission, or a network path updates `docs/privacy.md` and its data safety answers in the same pull request. `.github/scripts/tests/test_privacy_policy.py` fails if the page loses a required section (including the bug report section and the data safety answers), its effective date, its place in the site navigation, or its `latest` address.

## Licence

*Added by [#992](https://github.com/derekwinters/lucas-doggiehood/issues/992). Decided by Derek on 2026-12-02 (code) and 2026-12-05 (art and content).*

Everything in the repository is copyright 2026 The Doggiehood authors. No personal names appear in the licence files.

- **Code** — our own source code is licensed under the **Apache License 2.0**: the verbatim text in [`LICENSE`](https://github.com/derekwinters/lucas-doggiehood/blob/main/LICENSE), with the copyright line in [`NOTICE`](https://github.com/derekwinters/lucas-doggiehood/blob/main/NOTICE) (Apache 2.0 section 4(d)).
- **Art and content** — every model, texture, icon, image, animation, sound and piece of text that is not code and not a third-party asset is **all rights reserved** and not licensed for reuse: [`LICENSE-ART`](https://github.com/derekwinters/lucas-doggiehood/blob/main/LICENSE-ART). Since [#1027](https://github.com/derekwinters/lucas-doggiehood/issues/1027) all shipped art outside the licence manifest is our own, so this covers only original work.
- **Third-party assets** — stay under their own licences, credited in [`THIRD_PARTY_NOTICES.md`](https://github.com/derekwinters/lucas-doggiehood/blob/main/THIRD_PARTY_NOTICES.md). The licence manifest `third-party.toml` declares our own code and art as `[[own_work]]` entries, each naming its licence file, and the generated notices file points at those files ([Tech Stack → Adding a third-party asset or dependency](../engineering/tech-stack.md#adding-a-third-party-asset-or-dependency)).
- **Name and icon** — the Doggiehood name and app icon are a brand, not licensed by any of these files: a fork may reuse the code but may not publish a copy under the Doggiehood name or icon. Apache 2.0 section 6 already says so for the code; the README's Licence section says so in plain words.

**Invariant — Our own code is licensed only under Apache 2.0 and our own art and content is all rights reserved; no licence file in the repository grants rights to the Doggiehood name or icon.** `LicenceFilesTests` (Core suite) fails if `LICENSE` stops being the Apache 2.0 text (including its section 6 on trademarks), if `NOTICE` or `LICENSE-ART` loses the copyright line or the all-rights-reserved statement, or if the README's Licence section stops naming each licence and the name-and-icon line. The `third-party-lint` check fails if an `[[own_work]]` entry names no licence file or one that is not committed.

## Build checklist

- [ ] No ad SDK, IAP SDK, or monetization code paths exist anywhere in the project
- [ ] No network calls exist anywhere in the project — the app functions with no connectivity at all
- [x] The release manifest requests only allow-listed permissions and never `INTERNET` or `ACCESS_NETWORK_STATE`, enforced by a release-job gate before upload ([#867](https://github.com/derekwinters/lucas-doggiehood/issues/867))
- [ ] Save data is local-only (device storage), with no account/login flow
- [x] Everything the player earned, spent, or was given survives a relaunch; only presentation is session-only — see [Saved state](#saved-state) ([#704](https://github.com/derekwinters/lucas-doggiehood/issues/704))
- [x] The app saves on backgrounding and on quit, and on an interval while it runs, so a session is never rolled back ([#704](https://github.com/derekwinters/lucas-doggiehood/issues/704))
- [ ] Play Console target audience declares all six age groups (Families policy) — a Console setting, verified by hand when the App content declarations are filled in ([#858](https://github.com/derekwinters/lucas-doggiehood/issues/858) / [#875](https://github.com/derekwinters/lucas-doggiehood/issues/875))
- [x] A privacy policy page (`docs/privacy.md`) states only what the game does, sits in the site navigation at the `latest/privacy/` address, and is guarded by `test_privacy_policy.py` ([#873](https://github.com/derekwinters/lucas-doggiehood/issues/873))
- [x] `LICENSE` (Apache 2.0), `NOTICE` and `LICENSE-ART` (all rights reserved) sit at the repository root, the README has a Licence section with the name-and-icon line, and `third-party.toml` declares our own code and art under those files — guarded by `LicenceFilesTests` and `test_check_third_party.py` ([#992](https://github.com/derekwinters/lucas-doggiehood/issues/992))
