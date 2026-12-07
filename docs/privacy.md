# Doggiehood privacy policy

**Effective date:** 2026-12-07

Doggiehood is a game about a neighborhood of dogs, made by a dad and his son. It does not collect any information about you. It keeps your game on your phone or tablet, and nothing about you is sent to us or to anyone else.

This page's permanent address is <https://derekwinters.github.io/lucas-doggiehood/latest/privacy/>. That is the address Google Play links to, and it always shows the current version of this policy.

*For maintainers: what this page may say is set by [Product Scope → Privacy policy](specs/product-scope.md#privacy-policy). It states only what the game does; a change that adds data leaving the device, a permission or a network path updates this page, and the data safety answers at the bottom, in the same pull request ([#873](https://github.com/derekwinters/lucas-doggiehood/issues/873)).*

## What the game stores, and where

The game keeps one save file in its own storage on your device. The save holds your neighborhood: its map, houses and dogs, your coins, your quests, and how far you are through the tutorial ([Saved state](specs/product-scope.md#saved-state)).

That is all it stores. If you save a bug report (see below), that report is kept as a file in the same place until you delete the game's data.

## What the game does not do

- It makes **no internet connections** of any kind ([Connectivity](specs/product-scope.md#connectivity)).
- It has **no accounts** and no sign-in.
- It has **no ads** and **no purchases** ([Monetization](specs/product-scope.md#monetization)).
- It has **no analytics, no crash reporting and no third-party tools** that collect data.
- It does not use your location, camera, microphone, contacts or photos.

Google Play itself may show us general statistics about crashes and freezes ("Android vitals"). Android collects these from people who have chosen to share usage and diagnostics data with Google, and Google sends them. The game sends nothing.

## Bug reports

The game's settings have a hidden debug section, used to help fix problems. Under **Settings → Debug → Reports**, a bug report can be copied to the clipboard, saved as a file on the device, or shared. Nothing happens unless you tap one of those buttons.

A bug report holds:

- your save (the neighborhood, as described above),
- the game's settings and debug switches,
- each dog's current state, such as where it is and what it is doing,
- the last log lines the game wrote,
- the app version, the device model, the Android version, and the screen size.

It holds nothing else about you: no name, no account, no location.

**Share bug report** opens Android's share menu with the report file, and you choose which app it goes to, such as email or a messaging app. The game never sends a report anywhere by itself. We only see a report if you send it to us. Full details are in [Bug reports & diagnostics](engineering/bug-reports.md).

## Permissions

The game asks Android for no permissions that you would ever see or have to approve. In particular it does **not** have the internet permission, so Android itself stops it from going online.

The release build carries one technical entry, added by a standard Android library the share button uses. It lets the game protect messages between its own parts, and gives it no access to the internet, your data or other apps. The full list, with reasons, is in [Connectivity](specs/product-scope.md#connectivity), and every release is checked against it before it is published ([#867](https://github.com/derekwinters/lucas-doggiehood/issues/867)).

## Device backup

The game does not turn off Android's own backup. If you have backup switched on, Android may copy the game's files (your save, and any bug reports you saved) to your Google account, or move them to a new phone when you set one up. That backup is run by Android and Google under your Google account, not by us, and we cannot see it.

## Deleting your data

To delete everything the game has stored, clear the game's storage in your device's app settings, or uninstall the game. A copy kept in a Google backup is managed from your Google account.

## Children

Doggiehood is made for families, and that includes children under 13. It is listed on Google Play for every age group and follows Google Play's Families policy ([Audience](specs/product-scope.md#audience)). It collects no personal information from anyone, children included, and it has no ads, chat, accounts or purchases.

## Changes to this policy

Any change to this policy is made in the game's public repository, so the full history of every change is kept there and anyone can read it. The effective date at the top changes with every edit.

## Contact

To ask a question about this policy, open an issue in the game's repository: <https://github.com/derekwinters/lucas-doggiehood/issues>.

## Play data safety form

*This section is for the people who publish the game. It records the answers given in Google Play's data safety form, so the form and this policy are reviewed together.*

| Question | Answer | Why |
|---|---|---|
| Does your app collect or share any of the required user data types? | **No** | The game makes no network connections, has no internet permission, and has no accounts, ads, analytics or crash-reporting tools ([Connectivity](specs/product-scope.md#connectivity)). Nothing leaves the device through the game. |
| Data collected | **None** | As above: the only data is the save file, and it stays on the device. |
| Data shared | **None** | The game gives nothing to any other company or app. A bug report reaches another app only when the player picks that app in Android's share menu. |
| Is all user data encrypted in transit? | **Not asked** | Play skips this question when no data is collected. |
| Can users request that data be deleted? | **Not asked** | Play skips this question when no data is collected. Players delete everything by clearing storage or uninstalling. |

**Assumption to confirm.** These answers assume that two things are not "collection" by the app: Android's own device backup, which Android and Google run under the player's account, and a bug report that the player chooses to send through Android's share menu, to an app the player picks. Neither one is sent by the game. The bug report part was checked against Google's data safety guidance on 2026-12-07 and holds: the share is a user-initiated action, which Google exempts. Google's guidance does not mention device backup, so that part stays an assumption. The reasoning is in [Store Listing → Data safety reasoning](specs/store-listing.md#data-safety-reasoning) ([#875](https://github.com/derekwinters/lucas-doggiehood/issues/875)); if the guidance changes, raise it with Derek and Lucas rather than changing an answer here on your own.
