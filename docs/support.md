# Support

<!-- For maintainers: this page is for players (#874). Every answer restates a spec page and links it; change the answer when the spec changes. No email address is published until #881 supplies one. .github/scripts/tests/test_player_pages.py checks this page. -->

Something not working, or a question about the game? This page says how to reach us and answers the common questions.

## Contact

Open an issue in the game's public repository: <https://github.com/derekwinters/lucas-doggiehood/issues>. Say what happened and, if you can, attach a bug report (below).

## Sending a bug report

A bug report is a text file that describes the game's state at the moment you make it, so we can see what went wrong. To send one ([Settings menu](specs/ui/settings.md)):

1. Open **Settings** with the gear button.
2. On the **About** tab, tap the **version** label 10 times within 10 seconds. A **Debug** tab appears.
3. Open **Debug**, then **Reports**, and tap **Share** on the **Share bug report** row.
4. Pick the app to send it with, such as email or a messaging app.

A report holds your save, the game's settings, each dog's current state, the game's last log lines, and the app version, device model, Android version and screen size. Nothing else about you. The game never sends a report anywhere by itself: it only goes to the app you pick. The details are in the [privacy policy](privacy.md#bug-reports) and in [Bug reports & diagnostics](engineering/bug-reports.md).

## FAQ

### Does it need the internet?

No. The game never makes a network connection, so it plays anywhere ([Connectivity](specs/product-scope.md#connectivity)).

### Where is my save?

In one file, in the game's own storage on this device. There is no account and no cloud copy kept by the game ([Saved state](specs/product-scope.md#saved-state)).

### What happens if I uninstall or reinstall?

Uninstalling removes the save along with the game, and a reinstall starts a new neighborhood. The game does not turn off Android's own device backup, so if you have backup switched on, Android may keep a copy; that is run by Android and Google, not by the game ([privacy policy](privacy.md#device-backup)).

### Does it cost anything?

No. There are no ads and no purchases ([Monetization](specs/product-scope.md#monetization)).
