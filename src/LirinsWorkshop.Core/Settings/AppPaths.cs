namespace LirinsWorkshop.Core.Settings;

/// <summary>Folders used by the app. Normally under %LOCALAPPDATA%\LirinsWorkshop; in test mode under the data folder.</summary>
public sealed class AppPaths
{
    public string Root { get; }
    public string Downloads => Path.Combine(Root, "downloads");
    public string Backups => Path.Combine(Root, "backups");
    public string Receipts => Path.Combine(Root, "receipts");
    public string LoaderReceipts => Path.Combine(Root, "receipts", "loaders");
    public string Cache => Path.Combine(Root, "cache");
    public string Logs => Path.Combine(Root, "logs");
    public string Jobs => Path.Combine(Root, "jobs");
    public string Temp => Path.Combine(Root, "temp");
    public string Journals => Path.Combine(Root, "journals");
    /// <summary>Setup programs kept for uninstalling mods of install type setup.</summary>
    public string Setups => Path.Combine(Root, "setups");
    public string SettingsFile => Path.Combine(Root, "settings.json");
    public string StateFile => Path.Combine(Root, "state.json");
    public string CachedIndex => Path.Combine(Cache, "index.json");
    public string CachedIndexMeta => Path.Combine(Cache, "index.meta.json");

    public AppPaths(string root)
    {
        Root = Path.GetFullPath(root);
    }

    public static AppPaths Default() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LirinsWorkshop"));

    public void EnsureCreated()
    {
        foreach (var d in new[] { Root, Downloads, Backups, Receipts, LoaderReceipts, Cache, Logs, Jobs, Temp, Journals, Setups })
            Directory.CreateDirectory(d);
    }
}
