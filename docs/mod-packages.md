# Mod packages: research results

Checked on 19 December 2026 against github.com/Lirin111 and the source projects on Lirin's PC. Nothing was run against a real game. The recipes in catalog/mods.json are built from these facts.

The account has 20 public repositories: 17 with releases, 2 Hades II forks without releases (Hades2BlindAccessibility, Hades2TolkCompatability) and 1 empty repository (Vampire-Crawlers-Accessibility-, hidden).

## Group A: mods with their own setup program

### Broken Sword Reforged Access (BrokenSwordReforgedAccess, v1.1.0)

- File: BrokenSwordReforgedAccess-1.1.0.zip, sha256 7d68121ea0a0b0e5ad3d6332a0a40a927dfa13a7e2dae51616a025719faeb4d1. Contains BS1RAccessSetup.exe (native C++, x64) and readme.html.
- Silent install: "/install=GAMEFOLDER" "/log=FILE", optional /lang=CODE (en de fr it es pl ru pt cs tr zhs zht). The whole argument is quoted.
- Silent uninstall: "/uninstall=GAMEFOLDER". It does not check that the mod is installed, so the app only calls it when the mod is detected.
- Exit codes: 0 success, 1 any failure. No message boxes in silent mode. No administrator rights; a folder that is not writable gives 1.
- Game check: BS1R.exe. Writes version.dll, Tolk.dll, nvdaControllerClient64.dll and the A11y folder. A11y\install.txt lists its files.
- Version: sha256 of version.dll. 1.0 681ad7cf..., 1.0.1 5d6419b4..., 1.1.0 237efceb....
- Stores: Steam 2544110, GOG 1612971969.

### Gibbous Access (GibbousAccess, v1.0.2)

- File: GibbousAccess-1.0.2.zip, sha256 5d548f5e.... Contains GibbousAccessSetup.exe (.NET Framework 4.8 WinForms), readme and THIRD-PARTY-NOTICES.txt.
- Silent install: --silent --dir "GAMEFOLDER". Silent uninstall: --silent --action uninstall --dir "GAMEFOLDER". Also --lang and --find.
- Exit codes: 0 ok, 1 error, 2 not a game folder, 3 game running, 4 another mod's version.dll present. No windows with --silent.
- Game check: "Gibbous - A Cthulhu Adventure.exe". Writes version.dll and the A11y folder (3535 files). Keeps A11y\a11y.ini.
- Version: sha256 of A11y\GibbousAccess.dll (1.0.0 d203f1d5..., 1.0.1 1b5a9951..., 1.0.2 2c47a7ee...).
- Stores: Steam 914020, GOG 1376056537 (GOG was missing in the brief).

### Monkey Island Access (MonkeyIslandAccess, v1.0.1)

- File: MonkeyIslandAccess-1.0.1.zip. Contains MonkeyIslandAccessibilitySetup.exe (native C++, 32-bit) and a readme.
- Silent install: /install "GAMEFOLDER" /quiet (optional /lang en, pl, fr, de, it, es). Without /quiet it shows message boxes even with /install.
- Silent uninstall: /uninstall "GAMEFOLDER" /quiet. Exit codes: 0 success, 1 failure (also "not installed").
- Game check: MISE.exe. Writes d3d9.dll, Tolk.dll, nvdaControllerClient32.dll and A11y. Installed when d3d9.dll and A11y\lang\en.json exist.
- Version: sha256 of d3d9.dll (1.0 1b4fe0f2..., 1.0.1 1ee7c912...). The exe's version resource says 1.0 in both.
- Stores: Steam 32360, GOG 1207666253 (GOG was missing in the brief).

### Overclocked Access (OverclockedAccess, v1.0)

- File: OverclockedAccess-1.0.zip. Contains OverclockedAccess_Setup.exe (native C++, 32-bit) and README.html.
- Silent install: /S /noreadme /D="GAMEFOLDER" (the path must not end with a backslash). Silent uninstall: /uninstall /S /D="GAMEFOLDER".
- Exit codes in silent mode: 0 success, 1 failure. No windows with /S, never elevates.
- Game check: ocd.exe. Writes d3d9.dll, launcher.exe (backs up the original as launcher_original.exe), 32-bit Tolk set, ini files, lang and descriptions. Also an HKCU uninstall entry OverclockedAccess (no version) and HKCU\Software\House of Tales\Overclocked NoDVDCheck=1.
- Version: sha256 of d3d9.dll (1.0 a00dedc1...). Settings OverclockedAccess.ini are kept by the setup.
- Stores: Steam 339850, GOG 1438770870.

### The Longest Journey Access (The-Longest-Journey-Access, v1.2.2)

- File: TLJAccess-v1.2.2.zip (60 MB). The release also has TLJAccess-v1.2.2-source.zip (282 MB), which is never downloaded.
- TLJAccess-Setup.exe is an IExpress self-extractor running a PowerShell script with its own windows. It has no silent mode, no game folder parameter and always returns 0. The app opens it and checks the result afterwards.
- It installs a modified ScummVM into a folder the user chooses; the game folder (with x.xarc and chapters.ini) is not changed.
- Detection: HKCU uninstall key TLJAccess with DisplayVersion. Uninstall: its UninstallString (PowerShell script, shows two message boxes).
- Stores: Steam 6310, GOG 1207658794.

### Witcher Access (WitcherAccess, v1.0.3)

- Files: WitcherAccessSetup.exe and WitcherAccess_1.0.3.zip (setup, README, changelog). The app downloads the zip so that the manual is available.
- Inno Setup 6, 32-bit, requires administrator rights (Windows asks). AppId {6E2B1C4F-3A9D-4E57-9B0C-7A51D2E8F903}.
- Silent install: /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCANCEL /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS /LANG=xx "/DIR=GAMEFOLDER" "/LOG=FILE". Never /UPDATE (it restarts the game). /NOCLOSEAPPLICATIONS keeps a running game from being closed.
- Uninstall: UninstallString from HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{6E2B1C4F-3A9D-4E57-9B0C-7A51D2E8F903}_is1 with /VERYSILENT /SUPPRESSMSGBOXES /NORESTART.
- Detection: System\WitcherAccess.asi; version from the uninstall key's DisplayVersion. The mod updates itself from inside the game through the same setup, so the app re-reads the version every time.
- The source of this mod is in "The Witcher Enchanced Edition Directors cut", not in WitcherAccess_github (that is a Witcher 3 mod).
- Stores: Steam 20900, GOG 1207658924.

### Jitsu Squad Accessibility (jitsu-squad-accessibility, v1.0)

- File: JitsuSquad_Accessibility_Installer.zip. Contains JitsuSquad_Accessibility_Installer.exe (.NET Framework WinForms, asks for administrator rights) and an outdated README.txt that still describes apply_mod.bat.
- No command-line arguments at all; exit code always 0. The app opens it and checks data.win afterwards.
- Patches data.win with xdelta3 from data.win.backup and copies tolk_gm.dll, Tolk.dll, nvdaControllerClient64.dll, SAAPI64.dll.
- Tied to one game version: original data.win sha256 51416266..., patched 865ac440.... The app installs only when data.win has one of these, and runs the uninstaller only when data.win is the patched file and data.win.backup the original; otherwise it explains Steam's "Verify integrity of game files".
- Store: Steam 1522080.

### MARVEL Cosmic Invasion Accessibility (MarvelCosmicInvasion-Accessibility, v1.0.0)

- File: MCIAccessibilityInstaller.exe (.NET Framework 4.7.2 WinForms, x64). No arguments, exit code always 0, no uninstaller.
- Patches Game.exe with Mono.Cecil (backup Game.exe.orig) and copies AccessibilityMod.dll, 0Harmony.dll, Tolk.dll, nvdaControllerClient64.dll. A Steam update silently removes the patch; the app shows "inactive after a game update" when Game.exe no longer contains "AccessibilityMod".
- Version: sha256 of AccessibilityMod.dll (1.0.0 fac6a96d...).
- Uninstall: Steam's "Verify integrity of game files" (shown as instructions).
- Store: Steam 2753970.

### TMNT: Shredder's Revenge Accessibility (tmnt-shredders-revenge-accessibility, v1.0.0)

- File: TMNTAccessibilityInstaller.exe, same design as the Marvel installer, requires TMNT.exe.
- Trap: if TMNT.exe.orig exists, the installer always copies it back before patching. After a Steam update that would put an old game exe back. When the mod is inactive, the app first moves TMNT.exe.orig into its own backup folder.
- Version: sha256 of AccessibilityMod.dll (1.0.0 5a480ba6...).
- Store: Steam 1361510.

## Group B: extracted into the game folder, MelonLoader included

- The Drifter, 1.0.2: TheDrifterAccessibility-v1.0.2.zip. MelonLoader 0.7.1 x64 included (version.dll, MelonLoader folder), Mods\TheDrifterAccessibility.dll, Tolk.dll x64. Still contains MelonLoader\Latest.log and MelonLoader\Logs, which are skipped. Exe TheDrifter.exe. Steam 1170570, GOG 1629486561.
- Vampire Crawlers, 1.2: VC_Access.1.2.zip. MelonLoader 0.7.3 x64 included, Il2Cpp game (needs the .NET 6 runtime, which MelonLoader says it installs itself), Mods\VampireCrawlersAccessibility.dll, UserData with settings (kept on update). Exe "Vampire Crawlers.exe". Steam 3265700.

## Group C: MelonLoader installed by the app

The MelonLoader version of each mod was found from the MelonLoader reference inside the mod DLL and from MelonLoader\Latest.log in Lirin's game folders.

- Hand of Fate v1.0: MelonLoader 0.5.4, x86, game exe Hand of Fate.exe. DLL to Mods; Tolk.dll, nvdaControllerClient32.dll, SAAPI32.dll to the game folder. The package has no sounds folder (the brief said Mods/Sounds). Steam 266510.
- Hand of Fate 2 1.4.0: MelonLoader 0.6.5, x86, game exe Hand of Fate 2.exe. Lirin's game ran 0.6.5 and the mod loaded (the brief said 0.6.1). Root DLLs to the game folder. Steam 456670, GOG 1819469826.
- Silence 1.1: MelonLoader 0.5.4, x86, game exe Silence.exe. Extract; 32-bit DLLs. Steam 314790.
- A Space for the Unbound v1.2.0 (file named v1.1.0): MelonLoader 0.7.2, x64, game exe A Space for the Unbound.exe. Built against 0.7.2 CI build 2367, which Lirin's game ran; the 0.7.2 release is used. All four DLLs to Mods. Steam 1201270, GOG 1918442274.
- Loco Motive 1.4.1: MelonLoader 0.7.1, x64, game exe Loco Motive.exe. Older versions used Mods\LocoMotiveAccessibility.dll, which is removed when installing so that two versions never load. Steam 1709880, GOG 1690056578.
- Slots and Daggers v1.0.0: MelonLoader 0.7.2, x64, game exe Slots and Daggers.exe. Built against 0.7.2 CI build 2367. Steam 3631290.

## Group D: Hades II

- Thunderstore package Lirin/Blind_Accessibility (1.0.7) with its dependency tree, resolved to the latest version of each package as r2modman does: Hell2Modding 1.0.125, LuaENVY-ENVY, SGG_Modding ENVY, Chalk, ReLoad, SJSON, DemonDaemon, ModUtil, and Lirin-Hades_2_TOLk_Compatibility 2.0.0.
- Layout (folder G = Hades II\Ship): Hell2Modding's ReturnOfModdingPack/d3d12.dll to G\d3d12.dll; every other package to G\ReturnOfModding\plugins\Namespace-Name\. nvdaControllerClient64.dll and SAAPI64.dll from the app's own Tolk files when missing.
- G\ReturnOfModdingFirstEnabledReason.txt must contain 6. If it contains 2 or 4 (first start through r2modman), plain Steam starts silently disable all mods. The app writes 6 and shows "inactive" if it changes.
- No Thunderstore API gives a hash, so the index builder downloads each package and computes its sha256.
- Xbox Game Pass copies cannot be modded this way; they are not detected.
- Steam 1145350, Epic 07c634c7291a49b5b2455e14b9a83950.

## Files that are never downloaded

Release files whose name contains source, src, symbols or pdb are skipped (for example TLJAccess-v1.2.2-source.zip).

## Version traps found

- Tags: v1.0, 1.4.1, V1.3.2, 1.2. A leading v or V is ignored; missing parts count as zero.
- A Space for the Unbound: v1.2.0 (1 January 2026) is newer than v1.0.3 (7 January 2026). The newest version is the highest number, not the newest date.
- Hand of Fate 2: tag v1.2.0 (1 January 2026, file named v1.1) is older than tag 1.2.1 (file named v1.2.0).
- Loco Motive: releases v1.0.1 to v1.2.0 and v1.1.x have no files and are skipped.

## Read-only check on the development PC

On 19 December 2026 the detection code ran against the live index and the real Steam, GOG and Epic data of the development PC, without changing anything:

- Installed, with the right version: Broken Sword Reforged Access 1.1.0, Gibbous Access 1.0.2, Monkey Island Access 1.0.1, Overclocked Access 1.0, Witcher Access 1.0.3, Jitsu Squad Accessibility 1.0.
- MARVEL Cosmic Invasion Accessibility: "inactive after a game update, reinstall needed" (Steam replaced the patched Game.exe in November).
- The Longest Journey Access: installed 1.1 according to its registry entry, update to 1.2.2 offered.
- Vampire Crawlers Accessibility: "installed, version unknown" (the game folder holds a development build of the mod), update offered.
- The other nine games are not installed (only leftover folders), shown as "game not found".
