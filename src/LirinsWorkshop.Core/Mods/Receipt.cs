using System.Security.Cryptography;
using System.Text;
using LirinsWorkshop.Core.Settings;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Mods;

/// <summary>Record of one mod installation: every file added or replaced, hashes and backups. Needed to undo it.</summary>
public sealed class Receipt
{
    public int Format { get; set; } = 1;
    public string ModId { get; set; } = "";
    public string ModName { get; set; } = "";
    public string Version { get; set; } = "";
    public string Tag { get; set; } = "";
    public string GameDir { get; set; } = "";
    public string Store { get; set; } = "";
    public string InstallType { get; set; } = "";
    public DateTimeOffset InstalledAt { get; set; }
    public List<ReceiptFile> Files { get; set; } = [];
    /// <summary>Folders the installation created, relative to the game folder, deepest last.</summary>
    public List<string> CreatedDirs { get; set; } = [];
    public string? LoaderName { get; set; }
    public string? LoaderVersion { get; set; }
    public SetupReceipt? Setup { get; set; }
    public List<string> ThunderstorePackages { get; set; } = [];
}

public sealed class ReceiptFile
{
    /// <summary>Relative to the game folder, forward slashes.</summary>
    public string Path { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Size { get; set; }
    /// <summary>True when a game file existed before and was replaced.</summary>
    public bool Replaced { get; set; }
    /// <summary>Full path of the backup of the original file, when Replaced.</summary>
    public string? Backup { get; set; }
    public string? OriginalSha256 { get; set; }
}

public sealed class SetupReceipt
{
    /// <summary>Copy of the setup program kept for uninstalling.</summary>
    public string? SetupPath { get; set; }
    public bool Silent { get; set; }
}

/// <summary>Record of a mod loader installed by this app into one game folder.</summary>
public sealed class LoaderReceipt
{
    public int Format { get; set; } = 1;
    public string GameDir { get; set; } = "";
    public string Name { get; set; } = "MelonLoader";
    public string Version { get; set; } = "";
    public string Architecture { get; set; } = "";
    public bool InstalledByApp { get; set; }
    /// <summary>Mods (ids) that use this loader.</summary>
    public List<string> UsedBy { get; set; } = [];
    public List<ReceiptFile> Files { get; set; } = [];
    public List<string> CreatedDirs { get; set; } = [];
    /// <summary>Backup of a different MelonLoader folder that was there before; put back on uninstall.</summary>
    public string? ReplacedTreeBackup { get; set; }
    public DateTimeOffset InstalledAt { get; set; }
}

public sealed class ReceiptStore
{
    private readonly AppPaths _paths;
    public ReceiptStore(AppPaths paths) => _paths = paths;

    private string ModPath(string modId) => Path.Combine(_paths.Receipts, Sanitize(modId) + ".json");
    private string LoaderPath(string gameDir) => Path.Combine(_paths.LoaderReceipts, GameKey(gameDir) + ".json");

    public static string GameKey(string gameDir)
    {
        var norm = Path.GetFullPath(gameDir).TrimEnd('\\', '/').ToLowerInvariant();
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(norm)))[..16];
    }

    private static string Sanitize(string id) => string.Concat(id.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));

    public Receipt? Get(string modId)
    {
        try { return Json.ReadFile<Receipt>(ModPath(modId)); }
        catch (Exception e) when (e is System.Text.Json.JsonException or IOException)
        {
            Log.Warn($"Receipt of {modId} cannot be read: {e.Message}");
            return null;
        }
    }

    public void Save(Receipt r) => Json.WriteFileAtomic(ModPath(r.ModId), r);
    public void Delete(string modId) => FileUtil.TryDeleteFile(ModPath(modId));

    public IEnumerable<Receipt> All()
    {
        if (!Directory.Exists(_paths.Receipts)) yield break;
        foreach (var f in Directory.EnumerateFiles(_paths.Receipts, "*.json"))
        {
            Receipt? r = null;
            try { r = Json.ReadFile<Receipt>(f); } catch (Exception e) when (e is System.Text.Json.JsonException or IOException) { }
            if (r is not null) yield return r;
        }
    }

    public LoaderReceipt? GetLoader(string gameDir)
    {
        try { return Json.ReadFile<LoaderReceipt>(LoaderPath(gameDir)); }
        catch (Exception e) when (e is System.Text.Json.JsonException or IOException) { return null; }
    }

    public void SaveLoader(LoaderReceipt r) => Json.WriteFileAtomic(LoaderPath(r.GameDir), r);
    public void DeleteLoader(string gameDir) => FileUtil.TryDeleteFile(LoaderPath(gameDir));
}
