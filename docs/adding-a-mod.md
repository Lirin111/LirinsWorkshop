# Adding a mod to Lirin's Workshop

A new public repository of Lirin111 appears in Lirin's Workshop by itself within about an hour, without a new version of the app. Without a recipe it is listed with the status "manual installation" and the buttons Download and Open mod page. With a recipe it installs with one key press.

## The short way

1. Copy one of the example files into the root of the mod's repository and name it workshop.json:
   - docs/examples/workshop.melonloader.json: a mod whose DLL goes into Mods, with MelonLoader installed by the app.
   - docs/examples/workshop.extract.json: a zip that is unpacked into the game folder as it is (MelonLoader included in the zip).
   - docs/examples/workshop.setup.json: a mod with its own setup program that has silent switches.
   For the existing mods, ready files are in docs/suggested-workshop-json, one per repository.
2. Change the values (see the list below), commit, and publish a release with the zip.
3. Wait up to an hour, or start the workflow "Index" by hand in the Actions tab of LirinsWorkshop. Then press F5 in Lirin's Workshop.

The file must be named workshop.json, be in the root of the default branch, and be valid JSON. The first line "$schema" lets editors such as VS Code check the file while you type. The index workflow also checks every workshop.json and writes problems into the warnings of index.json and into the workflow log.

## Where a recipe comes from

1. workshop.json in the mod's own repository (strongest).
2. catalog/mods.json in this repository.
3. No recipe: listed for manual installation. The app never guesses where files belong.

## Fields

Required:

- schemaVersion: 1. A recipe with a higher number is shown as "needs a newer Lirin's Workshop".
- id: lower-case letters, digits and dashes, never changed later (receipts use it).
- name: the mod's name as shown in the list.
- repo: the repository name.
- description: texts by language; "en" is required, "pl", "fr" and "zh-Hant" are shown when the app uses that language.
- stores: steam, gog and epic ids (numbers as text). At least one.
- gameCheck: anyOf, a list of alternatives; each alternative is a list of files that must all exist in the game folder, for example [["Game.exe"]].
- install: type and its details (below).

Optional:

- gameName, gameExe (relative path; needed for MelonLoader architecture "auto" and to start GOG games), extraRepos (other repositories that belong to the same mod), playable (false when the mod is started from its own shortcut).
- asset: include and exclude wildcards for the release file. Files with source, src, symbols or pdb in their name are never used.
- loader: name "MelonLoader", exact version, architecture auto, x86 or x64, and included true when the zip already contains MelonLoader.
- installedCheck: files that prove the mod is installed; knownHashes (file, sha256, version) to recognise versions installed by hand; versionFile (path and regex with a group named v); fileVersion (a DLL whose version resource is the mod version); registryKey (an uninstall key whose DisplayVersion is the version); exactFiles (every file the mod adds, which allows uninstalling a hand-made installation); activeChecks (file plus contains, equalsText or sha256, to notice that a game update switched the mod off).
- keepOnUpdate: wildcards of files that are never overwritten once they exist, for example user settings: "UserData/**".
- processNames: game processes that must be closed (without .exe).
- notes: texts by language, shown after installation.
- readme: a path inside the zip (it is kept for Open manual) or an https address.

## Install types

- extract: the whole zip goes into the game folder (or targetFolder). skip lists entries not to install, for example "MelonLoader/Logs/**". stripTopFolder removes one top folder that wraps everything.
- files: from and to pairs. from is a path or wildcard inside the zip; to is a path relative to the game folder, and when it ends with / it is a folder. Example: from "*.dll" to "" puts every DLL of the zip root into the game folder. obsoleteFiles lists files of older versions to remove.
- setup: the release contains a setup program. path is its place inside the zip (empty when the release file is the exe). silentArgs are the arguments for an unattended install; {gameDir} is replaced by the game folder (without quotes and without a trailing backslash), {logFile} by a log path, {lang} by languageMap. Leave silentArgs null when the setup has no silent mode: the app then tells the user that the setup window will open. successExitCodes, needsAdmin, uninstall (method setupArgs with args, registry with registryKey and args, command with path, or manual with instructions). The result is always checked with installedCheck, not only by the exit code.
- thunderstore: for Hades II style mods; see the Hades II recipe in catalog/mods.json.

## Checking a recipe before publishing

The test project checks catalog/mods.json and every file in docs against catalog/workshop.schema.json. To check a new workshop.json yourself, open it in VS Code: the $schema line makes the editor mark mistakes.

## What a mod author can do to make installation easier

See SUGGESTIONS.md: a silent switch, a game folder parameter, a silent uninstall switch, exit code 0 only on success, and a version marker (a version file or a version resource).
