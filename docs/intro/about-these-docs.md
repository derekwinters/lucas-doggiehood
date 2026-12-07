# About these docs

> **How the spec is changing (#874).** This text used to be the docs site's home page → it now lives here, as the first page under Introduction, and the home page is a short page for players (what the game is, screenshots, support and the privacy policy) → because the "website" link on the Google Play listing lands on the home page, and that page has to make sense to someone who just wants to play. Nothing below changed in substance.

Doggiehood is a cozy Android game about a neighborhood of dogs — built by [Derek Winters](https://github.com/derekwinters) and his son Lucas, with Claude doing the implementation work.

You wander the neighborhood from above, spot dogs with something to say, and help them out: find a lost toy, deliver a birthday gift, spray away a bug problem. There's no fail state, no monetization, and no rush — just a small, growing, good-natured place to visit.

## What this documentation is

This site is the **contract** for what Doggiehood is and how it gets built. It's split into two audiences:

- **[Introduction](vision.md)** — the pitch, the feel of the game, and how the project runs. Start here if you're new.
- **[Design & Architecture Specs](../specs/index.md)** — the detailed, decided rules a development agent implements against. If code and a spec ever disagree, the spec wins until someone deliberately changes it (in GitHub, then here).

There's also an **[Engineering](../engineering/tech-stack.md)** section covering the technical side: Unity setup, the TDD workflow, and how releases are versioned.

The site's [home page](../index.md), [Support](../support.md) and [Privacy policy](../privacy.md) are written for players, not contributors ([#874](https://github.com/derekwinters/lucas-doggiehood/issues/874)). They say only what the specs already say, and they link into the specs only where an answer rests on one.

## Where decisions live

Every rule in this site traces back to a GitHub issue in [derekwinters/lucas-doggiehood](https://github.com/derekwinters/lucas-doggiehood), organized into epics and version-numbered milestones (`v0.4`, `v1.0`, …) that carry each version's scope. The issues are the day-to-day scratchpad where new ideas get discussed and settled; this site is the clean, current summary of what's been decided. When you see `#NN` in these docs, that's the GitHub issue where the decision was made.
