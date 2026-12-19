# Lirin's Workshop: to do

## Done
- Milestone 1, research: all 20 repositories read, latest release of every mod downloaded and listed, all 9 setup programs analysed from source, MelonLoader versions found, GOG and Epic ids added (docs/mod-packages.md, catalog/mods.json, CLAUDE.md corrected).
- Milestone 2, core: index model, index builder, index client with ETag and API fallback, versions, Steam/GOG/Epic detection, mod detection with hashes, version files, registry and active checks.
- Milestone 3, install engine: extract and files types, MelonLoader (exact version, x86/x64 from the game exe, existing loader handling, .NET 6 check), backups, receipts, journal with crash recovery, uninstall, elevated helper.
- Milestone 4: setup programs (silent and with their own window, stale-backup handling, safe uninstall), Hades II from Thunderstore.
- Milestone 5: interface (one window, standard controls, list updated cell by cell, Announcer with Tolk or UI Automation notifications), dialogs, settings, help.
- Milestone 6: start checks with one summary sentence, new mods, Update all, self-update logic.
- Milestone 7: English, Polish, French, Traditional Chinese (app, installer, readme).
- Milestone 8: Inno Setup script, per user, AppMutex, uninstall question; self-update with restart.
- Tests: 150 unit tests, 12 interface tests with Axe scans, keyboard tests for the runner, end-to-end self-update test for the runner.
- Workflows: build, release, index, installer test.

- Milestone 9: repository Lirin111/LirinsWorkshop, workflows green, prereleases v0.9.0 and v0.9.1, installer and self-update tested on Windows Server 2022 and 2025 runners (0.9.0 to 0.9.1, 0.9.1 to 1.0.0), NVDA speech checked on a runner.
- Milestone 10: v1.0.0 released as latest; downloaded through the public link, sha256 matches the notes and GitHub's digest; the app found the live index.

## Waiting for Lirin
- Which licence to use for the source code (no licence file until then).

## Next (not needed for users)
- Test the setups of the mods for real on a PC with the games, outside Lirin's own folders.

## Problems and limits
- Inno Setup 7.1.1 cannot be installed silently per user on this PC (it shows a dialog); the setup is built with it on GitHub Actions. Local test builds used Inno Setup 6.
- Windows Sandbox is not available on Windows 11 Home, so keyboard tests run on GitHub Actions runners.
- No game was installed or started for real; installs were tested in invented game folders.
- Screen readers cannot be told the language of a WinForms window; the app sets the .NET UI language only.
- The SmartScreen keys in the readme could not be tried on this PC without showing a dialog on Lirin's desktop.
