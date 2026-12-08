# Store listing text

The Google Play listing's title, short description and full description. This page is the only place they are written: `.github/scripts/store_listing.py` compiles it into `fastlane/metadata/android/en-US/title.txt`, `short_description.txt` and `full_description.txt`, which the upload step sends to Play. The rules are in the [store listing specification](../specs/store-listing.md#listing-text).

How to write here:

- Keep the wording plain and friendly, for families. Say only what the game does as its spec pages say, and only what the shipped game actually has.
- In the full description, write **one sentence per line**, ending with a comment naming the spec sections it rests on, for example `<!-- specs/quests/economy.md#core-loop -->` (a page under `docs/`, then an optional heading anchor). The comments never reach Play. Lines next to each other join into one paragraph; a blank line starts a new one.
- The title is the game's name on the phone (Unity's product name), and must stay the same.
- After editing, run `python3 .github/scripts/store_listing.py` and commit the three files it writes. CI runs it with `--check` and fails when a citation points at a page or heading that does not exist, a headline spec page has no sentence citing it, a text is over Play's limits (30, 80 and 4,000 characters), the title is not the product name, or the committed files are out of step with this page.

**Status: approved.** Derek approved this wording on 2026-12-08 (#1201).

## Title

Doggiehood

## Short description

Help a neighborhood of dogs and watch it grow!

## Full description

Every dog in Doggiehood has a little something on its mind. <!-- specs/dogs/behavior.md#breeds-personality, specs/quests/conversation-system.md#discovery -->
Wander the neighborhood, lend a paw, and watch the street fill up with new friends. <!-- specs/world/camera-controls.md#navigation, specs/quests/quest-content.md#v10-quest-types, specs/expansion.md#move-in-system -->
It's a gentle, cozy place to unwind, one favor at a time. <!-- specs/quests/economy.md#core-loop -->

Free, no ads, no purchases, no account. <!-- specs/product-scope.md#monetization, specs/product-scope.md#connectivity -->
Plays offline. <!-- specs/product-scope.md#connectivity -->
