# Suggestions for the mod repositories

Details and source references are in docs/mod-packages.md.

## Done on 19 December 2026, at Lirin's request

- workshop.json added to all 18 mod repositories; the online index now takes every recipe from the mod's own repository.
- README corrections: Silence (the DLLs in the package), Slots and Daggers (MelonLoader 0.7.2), Hand of Fate 2 (MelonLoader 0.6.5, version 1.4.0), The Drifter (title says 1.0.2), Jitsu Squad (do not restore the old data.win.backup after a Steam update).
- Hades2BlindAccessibility: manifest.json and thunderstore.toml now say version 1.0.7 and namespace Lirin, as on Thunderstore; 1.0.7 added to src/CHANGELOG.md.

Not done, because Lirin chose to leave the setup programs unchanged: everything below that needs code changes or new releases.

## For every mod: add a workshop.json

A ready workshop.json for each current mod is in docs/suggested-workshop-json, named after the repository. Copy it into the root of the repository as workshop.json. It then takes priority over catalog/mods.json, so changes to a mod's layout only need a change in its own repository. How the file works: docs/adding-a-mod.md.

## Setup programs without a silent mode

The Longest Journey Access, Jitsu Squad Accessibility, MARVEL Cosmic Invasion Accessibility and TMNT: Shredder's Revenge Accessibility open their own window, because their setup programs accept no command-line arguments. For each of them, please add exactly:

1. A silent switch, for example /S, that installs without any window or message box.
2. A game folder parameter, for example /D="GAMEFOLDER" (or /DIR= for Inno Setup).
3. A silent uninstall switch, for example /uninstall /S /D="GAMEFOLDER".
4. Exit code 0 only on success, and a different code for each failure (game not found, game running, folder not writable, unsupported game version).

Lirin's Workshop then installs them with one key press; only the recipe needs silentArgs and uninstall args.

## Per repository

- BrokenSwordReforgedAccess: silent uninstall does not check that the mod is installed; on a clean folder it deletes Tolk.dll and nvdaControllerClient64.dll and returns 0. Please check A11y\install.txt first. A version marker (A11y\version.txt, or a version resource in version.dll) would let tools read the version without hashes.
- GibbousAccess: add a version resource to A11y\GibbousAccess.dll. The silent uninstall deletes version.dll without checking that it is the mod's own. The setup finds the game only on Steam; GOG (id 1376056537) works only with --dir.
- MonkeyIslandAccess: the setup's version resource still says 1.0 in release 1.0.1. A version file or resource would help.
- OverclockedAccess: write DisplayVersion into the HKCU uninstall key; add a version resource to d3d9.dll; with /S, return a distinct exit code (for example 5) when the folder is not writable, and distinct codes for "game running" and "game not found".
- The-Longest-Journey-Access: no silent mode (see above); the exit code is always 0; uninstall.ps1 always shows two message boxes. Suggested switches: /S, /GAMEDIR="...", /INSTALLDIR="...", /LANG=xx, and a silent uninstall.
- WitcherAccess: the setup asks for administrator rights even in /VERYSILENT; consider PrivilegesRequired=lowest when the game folder is writable. The game version check shows a message box that is not guarded by WizardSilent; in silent mode it should only set an exit code. Possible bug: when the mod is updated over itself, its own dinput8.dll and two script files are backed up as if they were game originals, so uninstall would put the loader back. The in-game updater checks only the size of the downloaded setup; please also check the sha256 digest that GitHub publishes for every release file.
- jitsu-squad-accessibility: add the switches above. The installer always patches from data.win.backup and never refreshes that backup, so after a Steam update reinstalling writes an old data.win over the new one. Please check the sha256 of data.win before patching and refresh the backup when the game changed. The README.txt in the zip still describes apply_mod.bat and remove_mod.bat. The installer asks for administrator rights at every start; asInvoker with elevation only when needed would be friendlier.
- MarvelCosmicInvasion-Accessibility: add the switches above and an uninstall (restore Game.exe from Game.exe.orig when it matches the current game build, then remove the DLLs and the accessibility folder). Every build says version 1.0.0.0; a real assembly version would help.
- tmnt-shredders-revenge-accessibility: same as Marvel. Also port Marvel's stale-backup fix: when TMNT.exe.orig exists, the installer always copies it back before patching, which after a Steam update puts an old game exe in place. It also never checks whether TMNT.exe is already patched.
- the-drifter-accessibility-mod: the 1.0.2 zip still contains MelonLoader\Latest.log and MelonLoader\Logs from the author's PC; the README inside still says v1.0.0.
- HandOfFate2-AccessibilityMod and LocoMotive-Accessibility-Mod: the MelonInfo version in the DLL is not bumped (Hand of Fate 2 1.4.0 says 1.2.0, Loco Motive 1.4.1 says 1.3.0). Using the release version there makes the MelonLoader log and Lirin's Workshop agree. Hand of Fate 2 was built against MelonLoader 0.7.1 but runs on 0.6.5; stating the tested MelonLoader version in the README helps.
- A-Space-For-The-Unbound-accessibility: release v1.2.0 carries a file named v1.1.0, and it is older by date than v1.0.3. The DLL was built against a MelonLoader 0.7.2 CI build; Lirin's Workshop installs the 0.7.2 release, which should be tested once in the game.
- Slots-and-daggers-access: the README says MelonLoader 0.6 or newer, but the DLL was built against 0.7.2 (CI build). Lirin's Workshop installs 0.7.2.
- Silence---Access: the README mentions dolapi.dll and SAAPI32.dll, which are not in the zip.
- Hades2BlindAccessibility: the repository's manifest still says 1.0.6 and thunderstore.toml still says erumi321 0.4.2. If erumi321's original Blind_Accessibility or Hades_2_TOLk_Compatibility packages are also installed, both load and speak twice; a note in the README would help.
- Vampire-Crawlers-Accessibility-: the repository is empty and hidden in Lirin's Workshop; it could be archived or deleted.
