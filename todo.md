# Lirin's Workshop: to do

## Done
- Milestone 1, research: all 20 repositories read, latest release of every mod downloaded and listed, setup programs analysed from source (docs/mod-packages.md), MelonLoader versions found, GOG and Epic ids added, catalog/mods.json written.
- Core library: versions, recipes, index model, index builder, index client, Steam/GOG/Epic detection, mod detection, install engine (extract, files, setup, Thunderstore), MelonLoader, backups, receipts, uninstall, elevated job, self-update logic.
- tools/IndexBuilder produces a real index from the live account.

## In progress
- Tests for the core.

## Next
- WinForms interface, Announcer with Tolk, languages, help, settings.
- Installer, workflows, repository, prerelease, release.

## Problems
- Inno Setup 7.1.1 cannot be installed silently per user on this PC (dialog). Built on GitHub Actions instead.
- Windows Sandbox is not available on Windows 11 Home, so keyboard tests run on GitHub Actions runners.
