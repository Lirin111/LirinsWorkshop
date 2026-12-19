# Lirin's Workshop

Other languages: [Polski](README.pl.md), [Français](README.fr.md), [繁體中文](README.zh-Hant.md)

Lirin's Workshop is a small Windows program for blind players. It shows every accessibility mod published by Lirin111 on GitHub, finds your games, and installs, updates and removes the mods with one key press. It works completely from the keyboard and with NVDA, JAWS and Narrator.

Lirin's Workshop is not connected with the makers of the games.

## Download

Download the setup here: https://github.com/Lirin111/LirinsWorkshop/releases/latest/download/LirinsWorkshopSetup.exe

This link always gives the newest version. The release page lists the sha256 checksum of every setup: https://github.com/Lirin111/LirinsWorkshop/releases

## Installing Lirin's Workshop

1. Run LirinsWorkshopSetup.exe. Administrator rights are not needed.
2. Choose the language of the setup, then press Enter.
3. The setup suggests a folder in your user profile. Press Enter to accept it.
4. Check "Create a desktop shortcut" with the Space bar if you want one, then press Enter to install.
5. On the last page, "Start Lirin's Workshop" is checked. Press Enter to finish.

Lirin's Workshop appears in the Start menu and in Windows Settings, Apps. It keeps itself up to date: when a new version exists, it asks you, downloads it, checks it, installs it and starts again.

### When Windows warns about the setup

The setup is not signed with a paid certificate, so Windows SmartScreen may show "Windows protected your PC" the first time. To continue:

1. Press Tab until you reach the link "More info", then press Enter.
2. A button "Run anyway" appears. Press Tab until you reach it, then press Enter.

If your browser says the file "isn't commonly downloaded", open the browser's downloads list, choose the file's menu (in Edge: the "More actions" button next to the file), choose Keep, and confirm with "Keep anyway".

Do not switch off SmartScreen or your antivirus for this. You can check that the file is genuine by comparing its sha256 checksum with the one in the release notes; in PowerShell: Get-FileHash LirinsWorkshopSetup.exe

## Using Lirin's Workshop

The window has, in this order: Show (a filter), Search, the list of mods, Details, the buttons for the selected mod, Update all, Check for updates, Settings, Help, and the Status line.

The list has the columns Mod, Status, Installed version, Newest version and Game. The status is always in words, for example "update available", "installed", "not installed, game found", "game not found", "new" or "manual installation".

To install a mod, select it and press Enter. Lirin's Workshop downloads the mod, checks the download, backs up every game file it replaces, installs a mod loader such as MelonLoader when the mod needs one, and checks the result. If anything fails, every change is undone. Uninstall puts the game folder back as it was; files you changed after installing are kept.

At every start Lirin's Workshop checks for a new version of itself, updates to your mods and mods that are new. You hear one short summary, for example "2 mod updates, 1 new mod: Example Access."

## Keys

- Tab and Shift+Tab: move between controls.
- Up, Down, Home, End, Page Up, Page Down, or the first letters of a name: move in the list.
- Enter in the list: install or update the selected mod.
- Delete in the list: uninstall the selected mod, after a question.
- Applications key or Shift+F10: menu with all actions for the selected mod.
- F5: check games, mods and updates again.
- Ctrl+F: go to Search.
- Ctrl+U: update all mods that have an update.
- Ctrl+L: go to the list.
- Ctrl+comma: Settings.
- F1: Help.
- Escape: clear the search, or close a dialog.
- Alt+F4: close Lirin's Workshop.
- Every button and label also has its own Alt letter, shown underlined and read by screen readers.

## Supported games and mods

- Broken Sword - Shadow of the Templars: Reforged: Broken Sword Reforged Access (Steam, GOG)
- Gibbous - A Cthulhu Adventure: Gibbous Access (Steam, GOG)
- The Secret of Monkey Island: Special Edition: Monkey Island Access (Steam, GOG)
- Overclocked: A History of Violence: Overclocked Access (Steam, GOG)
- The Longest Journey: The Longest Journey Access (Steam, GOG). Its own setup window opens.
- The Witcher: Enhanced Edition: Witcher Access (Steam, GOG). Windows asks for administrator rights.
- Jitsu Squad: Jitsu Squad Accessibility (Steam). Its own setup window opens.
- MARVEL Cosmic Invasion: MARVEL Cosmic Invasion Accessibility (Steam). Its own setup window opens.
- Teenage Mutant Ninja Turtles: Shredder's Revenge: TMNT: Shredder's Revenge Accessibility (Steam). Its own setup window opens.
- The Drifter: The Drifter Accessibility Mod (Steam, GOG)
- Vampire Crawlers: Vampire Crawlers Accessibility (Steam)
- Hand of Fate: Hand of Fate Accessibility (Steam)
- Hand of Fate 2: Hand of Fate 2 Accessibility (Steam, GOG)
- Silence: Silence Access (Steam)
- A Space for the Unbound: A Space for the Unbound Accessibility (Steam, GOG)
- Loco Motive: Loco Motive Accessibility (Steam, GOG)
- Slots and Daggers: Slots and Daggers Access (Steam)
- Hades II: Hades II Blind Accessibility (Steam, Epic), installed from Thunderstore with Hell2Modding

New mods published by Lirin111 appear in the list automatically, without a new version of Lirin's Workshop.

## Problems and solutions

- The game is not found: select the mod and use Choose game folder. Choose the folder that contains the game.
- "game is being updated": Steam is downloading the game. Wait until it has finished, then press F5.
- "inactive after a game update": the game was updated and switched the mod off. Install the mod again.
- "game version not supported": the mod works only with one version of the game. Wait for a mod update.
- Windows asks for permission: the game folder is protected, or the mod's own setup needs administrator rights. Lirin's Workshop itself never runs as administrator.
- No speech in the game: start your screen reader before the game.
- The first start of a game with MelonLoader is slow and silent. This is normal.
- No internet: the list from the last check is shown.
- Something else: open Settings, choose "Open log folder", and attach the newest log file to a report at https://github.com/Lirin111/LirinsWorkshop/issues

## Privacy

Lirin's Workshop only downloads from GitHub (Lirin111's repositories and MelonLoader) and Thunderstore. It sends no personal data and has no telemetry.

## Credits and licences

Lirin's Workshop and the mods are made by Lirin111. Speech uses Tolk by Davy Kager, the NVDA Controller Client by NV Access, and System Access API. The setup is made with Inno Setup by Jordan Russell and Martijn Laan. Mods may use MelonLoader by LavaGang, and Hades II mods use Hell2Modding and SGG_Modding packages. The full list and licence texts are in THIRD-PARTY-NOTICES.txt.

For developers: see docs/adding-a-mod.md (how a new mod appears in Lirin's Workshop), docs/index.md (the online list) and docs/testing.md.
