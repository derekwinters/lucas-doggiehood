# Store listing text

The Google Play listing's title, short description and full description. This page is the only place they are written: `.github/scripts/store_listing.py` compiles it into `fastlane/metadata/android/en-US/title.txt`, `short_description.txt` and `full_description.txt`, which the upload step sends to Play. The rules are in the [store listing specification](../specs/store-listing.md#listing-text).

How to write here:

- Keep the wording plain and friendly, for families. Say only what the game does as its spec pages say, and only what the shipped game actually has.
- In the full description, write **one sentence per line**, ending with a comment naming the spec sections it rests on, for example `<!-- specs/quests/economy.md#core-loop -->` (a page under `docs/`, then an optional heading anchor). The comments never reach Play. Lines next to each other join into one paragraph; a blank line starts a new one.
- The title is the game's name on the phone (Unity's product name), and must stay the same.
- After editing, run `python3 .github/scripts/store_listing.py` and commit the three files it writes. CI runs it with `--check` and fails when a citation points at a page or heading that does not exist, a headline spec page has no sentence citing it, a text is over Play's limits (30, 80 and 4,000 characters), the title is not the product name, or the committed files are out of step with this page.

**Status: draft.** Derek and Lucas review the wording before it goes to Play.

## Title

Doggiehood

## Short description

Help a neighborhood of dogs with little favors, and watch your street grow.

## Full description

Doggiehood is a cozy neighborhood full of dogs, and you look after it from above, dragging and pinching to explore the streets. <!-- specs/world/camera-controls.md#no-player-character, specs/world/camera-controls.md#navigation -->
Every dog has its own name, breed and personality, and when one has something on its mind, a speech bubble pops up over its head. <!-- specs/dogs/behavior.md#breeds-personality, specs/quests/conversation-system.md#discovery -->
Tap it, and the dog asks for a little help: finding something it lost, getting it a gift, or chasing off some bugs. <!-- specs/quests/conversation-system.md#starting-a-conversation, specs/quests/quest-content.md#v10-quest-types -->
Each favor earns coins that pay for new streets and houses, so new dogs move in and the neighborhood keeps growing. <!-- specs/quests/economy.md#currency, specs/expansion.md#the-loop, specs/expansion.md#move-in-system -->
Nothing runs out and nothing can fail, so you can play at your own pace. <!-- specs/quests/economy.md#core-loop -->

Doggiehood is free, with no ads, no purchases and no account. <!-- specs/product-scope.md#monetization, specs/product-scope.md#connectivity -->
It works offline, and your neighborhood stays on your device. <!-- specs/product-scope.md#connectivity, specs/product-scope.md#saved-state -->
