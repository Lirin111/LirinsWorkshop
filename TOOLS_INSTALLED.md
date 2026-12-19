# Tools installed for building Lirin's Workshop

- .NET SDK 10.0.405 (with runtimes 10.0.16), installed per user with Microsoft's dotnet-install.ps1 into %USERPROFILE%\.dotnet10. Not on PATH; run it as %USERPROFILE%\.dotnet10\dotnet.exe. Remove by deleting that folder.
- Inno Setup 7.1.1: not installed on the development PC. Its installer only offers the per-user choice in a dialog, so it was stopped. Local test builds used the Inno Setup 6 that was already installed (%LOCALAPPDATA%\Programs\Inno). The released setup is built with Inno Setup 7.1.1 on GitHub Actions.
- NuGet packages (restored into the NuGet cache, not installed system-wide): xunit.v3, FlaUI.UIA3, Axe.Windows, JsonSchema.Net.

Research downloads (mod releases, MelonLoader, Thunderstore packages) were kept in a folder outside the repository.
