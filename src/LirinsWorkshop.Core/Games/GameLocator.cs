using System.Text.Json;
using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Platform;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Games;

public enum StoreKind { Steam, Gog, Epic, Folder }

public enum GameInstallState
{
    /// <summary>Folder exists and gameCheck passes.</summary>
    Ready,
    /// <summary>Steam reports a download or update in progress.</summary>
    Updating,
}

/// <summary>One place where a game was found.</summary>
public sealed record GameCandidate(StoreKind Store, string StoreId, string Path, GameInstallState State)
{
    public string Key => $"{Store}:{Path}".ToLowerInvariant();
}

/// <summary>Finds game folders in Steam, GOG and Epic, and checks user-chosen folders.</summary>
public sealed class GameLocator
{
    private readonly ISystemEnvironment _env;
    private List<SteamApp>? _steamApps;
    private List<(string id, string path)>? _gogGames;
    private List<EpicItem>? _epicItems;

    public GameLocator(ISystemEnvironment env) => _env = env;

    /// <summary>Forget cached store data so the next call reads Steam, GOG and Epic again.</summary>
    public void Refresh()
    {
        _steamApps = null; _gogGames = null; _epicItems = null;
    }

    public static bool PassesGameCheck(Recipe recipe, string folder, out string? missing)
    {
        missing = null;
        if (!Directory.Exists(folder)) { missing = folder; return false; }
        if (recipe.GameCheck.AnyOf.Count == 0) return true;
        string? firstMissing = null;
        foreach (var alt in recipe.GameCheck.AnyOf)
        {
            string? miss = null;
            foreach (var f in alt)
            {
                var full = FileUtil.CombineInside(folder, f);
                if (full is null || !(File.Exists(full) || Directory.Exists(full))) { miss = f; break; }
            }
            if (miss is null) return true;
            firstMissing ??= miss;
        }
        missing = firstMissing;
        return false;
    }

    /// <summary>All places where the game of this recipe is installed, user-chosen folder first.</summary>
    public List<GameCandidate> Locate(Recipe recipe, string? chosenFolder)
    {
        var result = new List<GameCandidate>();
        void Add(GameCandidate c)
        {
            // Store paths come with forward slashes (Steam) or trailing separators; use one clean form everywhere.
            c = c with { Path = Normalize(c.Path) };
            if (result.Any(r => string.Equals(r.Path, c.Path, StringComparison.OrdinalIgnoreCase))) return;
            result.Add(c);
        }

        if (!string.IsNullOrWhiteSpace(chosenFolder) && PassesGameCheck(recipe, chosenFolder, out _))
            Add(new GameCandidate(IdentifyStore(recipe, chosenFolder, out var sid), sid, chosenFolder, GameInstallState.Ready));

        foreach (var app in SteamApps())
        {
            if (!recipe.Stores.Steam.Contains(app.AppId)) continue;
            if (app.IsUpdating && Directory.Exists(app.Path))
            {
                Add(new GameCandidate(StoreKind.Steam, app.AppId, app.Path, GameInstallState.Updating));
                continue;
            }
            if (PassesGameCheck(recipe, app.Path, out _))
                Add(new GameCandidate(StoreKind.Steam, app.AppId, app.Path, GameInstallState.Ready));
        }

        foreach (var (id, path) in GogGames())
        {
            bool idMatch = recipe.Stores.Gog.Contains(id);
            // A GOG game with another id still counts when its folder passes gameCheck (editions and bundles have their own ids).
            if (!idMatch && recipe.GameCheck.AnyOf.Count == 0) continue;
            if (PassesGameCheck(recipe, path, out _))
                Add(new GameCandidate(StoreKind.Gog, id, path, GameInstallState.Ready));
        }

        foreach (var item in EpicItems())
        {
            bool idMatch = recipe.Stores.Epic.Any(e => e.Equals(item.AppName, StringComparison.OrdinalIgnoreCase)
                || e.Equals(item.CatalogNamespace, StringComparison.OrdinalIgnoreCase)
                || e.Equals(item.CatalogItemId, StringComparison.OrdinalIgnoreCase));
            // Epic ids are often unknown; an Epic install whose folder passes gameCheck counts too.
            if (!idMatch && recipe.GameCheck.AnyOf.Count == 0) continue;
            if (item.Incomplete) continue;
            if (PassesGameCheck(recipe, item.InstallLocation, out _))
                Add(new GameCandidate(StoreKind.Epic, item.AppName, item.InstallLocation, GameInstallState.Ready));
        }
        return result;
    }

    private static string Normalize(string p)
    {
        try { return Path.GetFullPath(p).TrimEnd('\\', '/'); } catch (Exception) { return p; }
    }

    /// <summary>Works out which store a folder belongs to, for Play and store page.</summary>
    public StoreKind IdentifyStore(Recipe recipe, string folder, out string storeId)
    {
        foreach (var id in recipe.Stores.Gog)
            if (File.Exists(Path.Combine(folder, $"goggame-{id}.info"))) { storeId = id; return StoreKind.Gog; }
        var nf = Normalize(folder);
        foreach (var app in SteamApps())
            if (recipe.Stores.Steam.Contains(app.AppId) && string.Equals(Normalize(app.Path), nf, StringComparison.OrdinalIgnoreCase)) { storeId = app.AppId; return StoreKind.Steam; }
        foreach (var (id, path) in GogGames())
            if (string.Equals(Normalize(path), nf, StringComparison.OrdinalIgnoreCase)) { storeId = id; return StoreKind.Gog; }
        foreach (var e in EpicItems())
            if (string.Equals(Normalize(e.InstallLocation), nf, StringComparison.OrdinalIgnoreCase)) { storeId = e.AppName; return StoreKind.Epic; }
        storeId = "";
        return StoreKind.Folder;
    }

    // ---------------- Steam ----------------

    public sealed record SteamApp(string AppId, string Path, long StateFlags)
    {
        // EAppState bits: 2 update required, 256 update running, 512 paused, 1024 started,
        // 131072 validating, 262144 adding files, 524288 preallocating, 1048576 downloading,
        // 2097152 staging, 4194304 committing.
        private const long ActiveUpdateBits = 256 | 512 | 1024 | 131072 | 262144 | 524288 | 1048576 | 2097152 | 4194304;
        public bool FullyInstalled => (StateFlags & 4) != 0;
        public bool IsUpdating => (StateFlags & ActiveUpdateBits) != 0 || !FullyInstalled;
    }

    public List<string> SteamLibraries()
    {
        var roots = new List<string>();
        void AddRoot(string? p)
        {
            if (string.IsNullOrWhiteSpace(p)) return;
            p = p.Replace('/', '\\').TrimEnd('\\');
            if (!roots.Contains(p, StringComparer.OrdinalIgnoreCase)) roots.Add(p);
        }
        // InstallPath keeps the real letter case (E:\Steam); SteamPath is often lower case with forward slashes (e:/steam).
        AddRoot(_env.GetRegistryString(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"));
        AddRoot(_env.GetRegistryString(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath"));
        AddRoot(_env.GetRegistryString(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"));

        var libs = new List<string>();
        void AddLib(string p)
        {
            p = p.Replace('/', '\\').TrimEnd('\\');
            if (!libs.Contains(p, StringComparer.OrdinalIgnoreCase)) libs.Add(p);
        }
        foreach (var root in roots)
        {
            if (Directory.Exists(Path.Combine(root, "steamapps"))) AddLib(root);
            foreach (var candidate in new[] { Path.Combine(root, "steamapps", "libraryfolders.vdf"), Path.Combine(root, "config", "libraryfolders.vdf") })
            {
                if (!File.Exists(candidate)) continue;
                try
                {
                    foreach (var lib in ParseLibraryFolders(File.ReadAllText(candidate))) AddLib(lib);
                }
                catch (FormatException) { }
                catch (IOException) { }
            }
        }
        return libs;
    }

    /// <summary>Reads library paths from libraryfolders.vdf, new format ("0" { "path" ... }) and old format ("1" "D:\\Lib").</summary>
    public static List<string> ParseLibraryFolders(string vdfText)
    {
        var root = VdfParser.Parse(vdfText);
        var top = root.Children.FirstOrDefault().Value;
        var list = new List<string>();
        if (top is null) return list;
        foreach (var (key, node) in top.Children)
        {
            if (!int.TryParse(key, out _)) continue;
            if (node.IsObject)
            {
                var p = node.GetString("path");
                if (!string.IsNullOrWhiteSpace(p)) list.Add(p);
            }
            else if (!string.IsNullOrWhiteSpace(node.Value)) list.Add(node.Value);
        }
        return list;
    }

    public List<SteamApp> SteamApps()
    {
        if (_steamApps is not null) return _steamApps;
        var apps = new List<SteamApp>();
        foreach (var lib in SteamLibraries())
        {
            var steamapps = Path.Combine(lib, "steamapps");
            if (!Directory.Exists(steamapps)) continue;
            IEnumerable<string> manifests;
            try { manifests = Directory.EnumerateFiles(steamapps, "appmanifest_*.acf").ToList(); }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }
            foreach (var mf in manifests)
            {
                try
                {
                    var app = ParseAppManifest(File.ReadAllText(mf), lib);
                    if (app is not null) apps.Add(app);
                }
                catch (FormatException) { }
                catch (IOException) { }
            }
        }
        return _steamApps = apps;
    }

    public static SteamApp? ParseAppManifest(string text, string library)
    {
        var root = VdfParser.Parse(text);
        var state = root["AppState"];
        if (state is null) return null;
        var appId = state.GetString("appid");
        var installDir = state.GetString("installdir");
        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(installDir)) return null;
        long.TryParse(state.GetString("StateFlags"), out var flags);
        return new SteamApp(appId, Path.Combine(library, "steamapps", "common", installDir), flags);
    }

    // ---------------- GOG ----------------

    public List<(string id, string path)> GogGames()
    {
        if (_gogGames is not null) return _gogGames;
        var list = new List<(string, string)>();
        foreach (var baseKey in new[] { @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\GOG.com\Games", @"HKEY_LOCAL_MACHINE\SOFTWARE\GOG.com\Games" })
        {
            foreach (var id in _env.GetRegistrySubKeyNames(baseKey))
            {
                var path = _env.GetRegistryString(baseKey + "\\" + id, "path") ?? _env.GetRegistryString(baseKey + "\\" + id, "PATH");
                if (!string.IsNullOrWhiteSpace(path) && !list.Any(x => x.Item1 == id))
                    list.Add((id, path.TrimEnd('\\')));
            }
        }
        return _gogGames = list;
    }

    // ---------------- Epic ----------------

    public sealed record EpicItem(string AppName, string CatalogNamespace, string CatalogItemId, string DisplayName, string InstallLocation, bool Incomplete);

    public string EpicManifestFolder()
    {
        var appData = _env.GetRegistryString(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Epic Games\EpicGamesLauncher", "AppDataPath");
        if (!string.IsNullOrWhiteSpace(appData)) return Path.Combine(appData, "Manifests");
        return Path.Combine(_env.ProgramDataFolder, "Epic", "EpicGamesLauncher", "Data", "Manifests");
    }

    public List<EpicItem> EpicItems()
    {
        if (_epicItems is not null) return _epicItems;
        var list = new List<EpicItem>();
        var dir = EpicManifestFolder();
        if (Directory.Exists(dir))
        {
            foreach (var f in SafeEnumerate(dir, "*.item"))
            {
                try
                {
                    var item = ParseEpicItem(File.ReadAllText(f));
                    if (item is not null) list.Add(item);
                }
                catch (JsonException) { }
                catch (IOException) { }
            }
        }
        return _epicItems = list;
    }

    public static EpicItem? ParseEpicItem(string json)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        var r = doc.RootElement;
        string S(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
        bool B(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.True;
        var loc = S("InstallLocation");
        if (string.IsNullOrWhiteSpace(loc)) return null;
        return new EpicItem(S("AppName"), S("CatalogNamespace"), S("CatalogItemId"), S("DisplayName"), loc, B("bIsIncompleteInstall"));
    }

    private static IEnumerable<string> SafeEnumerate(string dir, string pattern)
    {
        try { return Directory.EnumerateFiles(dir, pattern).ToList(); }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
    }
}
