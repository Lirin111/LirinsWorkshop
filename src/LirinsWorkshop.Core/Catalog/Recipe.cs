using System.Text.Json.Serialization;

namespace LirinsWorkshop.Core.Catalog;

/// <summary>
/// How Lirin's Workshop installs one mod. Comes from workshop.json in the mod's repository
/// or from catalog/mods.json. See docs/adding-a-mod.md and catalog/workshop.schema.json.
/// </summary>
public sealed class Recipe
{
    /// <summary>The highest recipe schema version this app understands.</summary>
    public const int SupportedSchemaVersion = 1;

    public int SchemaVersion { get; set; } = 1;
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? GameName { get; set; }
    public string Repo { get; set; } = "";
    public List<string> ExtraRepos { get; set; } = [];
    public Dictionary<string, string> Description { get; set; } = [];
    public StoreIds Stores { get; set; } = new();
    public GameCheck GameCheck { get; set; } = new();
    /// <summary>Game executable relative to the game folder; used for 32/64-bit detection and Play fallback.</summary>
    public string? GameExe { get; set; }
    /// <summary>"github" (default) or "thunderstore".</summary>
    public string Source { get; set; } = "github";
    public AssetRule Asset { get; set; } = new();
    public InstallSpec Install { get; set; } = new();
    public LoaderSpec? Loader { get; set; }
    public InstalledCheck InstalledCheck { get; set; } = new();
    public List<string> KeepOnUpdate { get; set; } = [];
    public List<string> ProcessNames { get; set; } = [];
    public Dictionary<string, string> Notes { get; set; } = [];
    /// <summary>Path of the manual inside the package, or an https address.</summary>
    public string? Readme { get; set; }
    public bool Hidden { get; set; }
    public string? MinAppVersion { get; set; }
    /// <summary>False when the mod is started some other way (for example its own shortcut), so Play is not offered.</summary>
    public bool Playable { get; set; } = true;

    [JsonIgnore]
    public IEnumerable<string> AllRepos => new[] { Repo }.Concat(ExtraRepos).Where(r => !string.IsNullOrWhiteSpace(r));
}

public sealed class StoreIds
{
    public List<string> Steam { get; set; } = [];
    public List<string> Gog { get; set; } = [];
    public List<string> Epic { get; set; } = [];
}

public sealed class GameCheck
{
    /// <summary>Alternatives; the game folder is valid when every file of at least one alternative exists.</summary>
    public List<List<string>> AnyOf { get; set; } = [];
}

public sealed class AssetRule
{
    /// <summary>Wildcard patterns (* and ?) for the release file to download. First match wins.</summary>
    public List<string> Include { get; set; } = ["*.zip"];
    public List<string> Exclude { get; set; } = [];
}

public static class InstallTypes
{
    public const string Extract = "extract";
    public const string Files = "files";
    public const string Setup = "setup";
    public const string Thunderstore = "thunderstore";
    public static readonly string[] All = [Extract, Files, Setup, Thunderstore];
}

public sealed class InstallSpec
{
    public string Type { get; set; } = InstallTypes.Extract;
    /// <summary>For extract: when true, a single top folder in the zip is removed.</summary>
    public bool StripTopFolder { get; set; }
    /// <summary>For extract: subfolder of the game folder to extract into (default: the game folder).</summary>
    public string? TargetFolder { get; set; }
    /// <summary>Package entries never to install (wildcards, ** for any depth).</summary>
    public List<string> Skip { get; set; } = [];
    /// <summary>For files: from (path or wildcard inside the package) and to (path relative to the game folder; ending with / means a folder).</summary>
    public List<FileMap> Files { get; set; } = [];
    public SetupSpec? Setup { get; set; }
    public ThunderstoreSpec? Thunderstore { get; set; }
    /// <summary>
    /// Game files that must have one of the listed sha256 values before installing (for mods that patch one exact game version).
    /// When none matches, the status is "game version not supported".
    /// </summary>
    public List<FileHashes> CompatibleFiles { get; set; } = [];
    /// <summary>Files of older versions (for example a renamed DLL) that are removed when installing, so that two versions never load.</summary>
    public List<string> ObsoleteFiles { get; set; } = [];
}

public sealed class FileHashes
{
    public string File { get; set; } = "";
    public List<string> Sha256 { get; set; } = [];
}

/// <summary>A test that the installed mod is really switched on, for example that a patched exe still contains the patch.</summary>
public sealed class ActiveCheck
{
    public string File { get; set; } = "";
    /// <summary>The file contains this text (searched as bytes, so it also works for exe files).</summary>
    public string? Contains { get; set; }
    /// <summary>The file's whole text, trimmed, equals this.</summary>
    public string? EqualsText { get; set; }
    /// <summary>The file's sha256 is one of these.</summary>
    public List<string> Sha256 { get; set; } = [];
}

public sealed class FileMap
{
    public string From { get; set; } = "";
    public string To { get; set; } = "";
}

public sealed class SetupSpec
{
    /// <summary>Path of the setup program inside the zip. Empty when the release file itself is the setup program.</summary>
    public string? Path { get; set; }
    /// <summary>Arguments for silent installation; {gameDir} is replaced by the quoted game folder. Null when the setup has no silent mode.</summary>
    public string? SilentArgs { get; set; }
    public List<int> SuccessExitCodes { get; set; } = [0];
    public UninstallSpec Uninstall { get; set; } = new();
    public bool NeedsAdmin { get; set; }
    public int TimeoutMinutes { get; set; } = 30;
    /// <summary>
    /// Backup files the setup would copy back over a newer game file. When the mod is inactive after a game update,
    /// the app moves them into its own backup folder first, so that the setup makes a fresh backup.
    /// </summary>
    public List<string> MoveAsideWhenInactive { get; set; } = [];
    /// <summary>Codes for {lang} in the arguments, by app language (en, pl, fr, zh-Hant). Missing languages use the en entry.</summary>
    public Dictionary<string, string> LanguageMap { get; set; } = [];
}

public static class UninstallMethods
{
    public const string Registry = "registry";
    public const string Command = "command";
    public const string SetupArgs = "setupArgs";
    public const string Receipt = "receipt";
    public const string Manual = "manual";
}

public sealed class UninstallSpec
{
    /// <summary>registry, command, setupArgs, receipt or manual.</summary>
    public string Method { get; set; } = UninstallMethods.Manual;
    /// <summary>For registry: uninstall key name under Software\Microsoft\Windows\CurrentVersion\Uninstall (HKCU then HKLM).</summary>
    public string? RegistryKey { get; set; }
    /// <summary>For command: program path; {gameDir} allowed.</summary>
    public string? Path { get; set; }
    /// <summary>Arguments; {gameDir} allowed.</summary>
    public string? Args { get; set; }
    public List<int> SuccessExitCodes { get; set; } = [0];
    /// <summary>Text shown when the method is manual, or when OnlyIfHashes does not match.</summary>
    public Dictionary<string, string> Instructions { get; set; } = [];
    /// <summary>For an uninstaller with its own window: what to choose in it.</summary>
    public Dictionary<string, string> Hint { get; set; } = [];
    /// <summary>The uninstaller is only run when these files have one of these hashes; otherwise Instructions are shown.</summary>
    public List<FileHashes> OnlyIfHashes { get; set; } = [];
}

public sealed class ThunderstoreSpec
{
    public string Community { get; set; } = "hades-ii";
    public string Namespace { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Folder for plugin packages, relative to install.targetFolder. Each package goes to a subfolder named Namespace-Name.</summary>
    public string PluginsFolder { get; set; } = "ReturnOfModding/plugins";
    /// <summary>Loader packages (like Hell2Modding) whose files are placed individually instead of into the plugins folder.</summary>
    public List<ThunderstoreLoaderPackage> LoaderPackages { get; set; } = [];
    /// <summary>Files shipped with Lirin's Workshop (the redist folder) to place, for example nvdaControllerClient64.dll. Not overwritten when present.</summary>
    public List<FileMap> AppFiles { get; set; } = [];
    /// <summary>Small text files to write, for example a loader setting.</summary>
    public List<TextFile> WriteFiles { get; set; } = [];
    /// <summary>Folders the loader creates at runtime; removed on uninstall when no other plugins remain.</summary>
    public List<string> GeneratedFolders { get; set; } = [];
}

public sealed class ThunderstoreLoaderPackage
{
    public string FullName { get; set; } = "";
    public List<FileMap> Files { get; set; } = [];
}

public sealed class TextFile
{
    public string Path { get; set; } = "";
    public string Content { get; set; } = "";
}

public sealed class LoaderSpec
{
    public string Name { get; set; } = "MelonLoader";
    public string Version { get; set; } = "";
    /// <summary>auto, x86 or x64. auto reads the game exe's PE header.</summary>
    public string Architecture { get; set; } = "auto";
    /// <summary>True when the mod package already contains the loader.</summary>
    public bool Included { get; set; }
}

public sealed class InstalledCheck
{
    /// <summary>All of these files must exist for the mod to count as installed.</summary>
    public List<string> Files { get; set; } = [];
    public List<KnownHash> KnownHashes { get; set; } = [];
    public VersionFileSpec? VersionFile { get; set; }
    /// <summary>A file whose Windows version resource (FileVersion or ProductVersion) holds the mod version.</summary>
    public string? FileVersion { get; set; }
    /// <summary>Uninstall registry key name whose DisplayVersion holds the version.</summary>
    public string? RegistryKey { get; set; }
    /// <summary>Exact list of files the mod adds, which allows uninstalling a mod that was installed by hand.</summary>
    public List<string> ExactFiles { get; set; } = [];
    /// <summary>All must pass for the installed mod to be active; otherwise the status is "inactive after a game update".</summary>
    public List<ActiveCheck> ActiveChecks { get; set; } = [];
}

public sealed class KnownHash
{
    public string File { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public string Version { get; set; } = "";
}

public sealed class VersionFileSpec
{
    public string Path { get; set; } = "";
    /// <summary>Regular expression with a group named v; if missing, the first line is used.</summary>
    public string? Regex { get; set; }
}
