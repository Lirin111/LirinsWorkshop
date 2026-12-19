# Testing Lirin's Workshop

## Unit tests (tests/LirinsWorkshop.Core.Tests)

Run with: dotnet test --project tests/LirinsWorkshop.Core.Tests

They cover version tags and the date trap, release and file selection for every current mod (with the real data of 19 December 2026), VDF, Steam, GOG and Epic parsing (several libraries, an E: drive folder with Polish and Chinese characters, missing files, long paths), install, update, uninstall, cancel and failure at every copy step for the types extract, files, setup and thunderstore in invented game folders (after an uninstall the folder must be identical byte for byte), unsafe zip paths, wrong sha256, broken downloads, full disk, game running, folder not writable, the elevated helper's checks, crash recovery, no internet, broken and old index, API rate limit, empty and new repositories, unknown recipe versions, all recipes against the JSON schema, all texts in all four languages, plural forms and duplicate Alt letters.

## Test mode

LirinsWorkshop.exe --make-sample FOLDER creates an invented environment: Steam with two libraries, GOG and Epic installs, game folders, mod packages, a fake MelonLoader and a local index.

LirinsWorkshop.exe --test-mode FOLDER then runs the app against it. In test mode the app:

- uses the files in FOLDER\web instead of the network, FOLDER\registry.json instead of the registry, FOLDER\processes.json instead of the running processes, and FOLDER\setup-sim.json to simulate setup programs;
- does not load Tolk and speaks nothing: every message goes to FOLDER\speech.txt, every dialog text to FOLDER\dialogs.txt, opened links to FOLDER\opened.txt, and focus moves to FOLDER\focus.txt;
- opens its windows off screen and never activates them, so it cannot take focus from other programs.

## Interface tests (tests/LirinsWorkshop.UITests)

Run with: dotnet test --project tests/LirinsWorkshop.UITests

They start the app in test mode and use only UI Automation patterns (no key presses): names, types and values of controls, list columns, buttons per mod state, install and uninstall through the interface, speech once per step, search, the Polish interface, and Axe.Windows scans of the main window, Help and Settings. Tab order is checked inside the process.

The real keyboard tests in KeyboardTests.cs run only when the environment variable LW_KEYBOARD_TESTS is 1. The build workflow sets it on the GitHub Actions Windows runner, together with LW_TEST_INTERACTIVE, which lets test windows take focus there. Never set these on a PC that someone is using.

## On the build machine

.github/workflows/build.yml builds and runs all tests, including the keyboard tests, and checks that the app starts with DOTNET_STARTUP_HOOKS pointing to a missing file.
.github/workflows/installer-test.yml installs a published setup silently, starts the app, updates it from an older published version through its own self-update, and uninstalls it.
