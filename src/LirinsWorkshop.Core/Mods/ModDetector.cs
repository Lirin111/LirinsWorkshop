using System.Text.RegularExpressions;
using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Games;
using LirinsWorkshop.Core.Platform;
using LirinsWorkshop.Core.Util;
using LirinsWorkshop.Core.Versioning;

namespace LirinsWorkshop.Core.Mods;

public sealed record InstalledInfo(bool Installed, ModVersion? Version, bool HasReceipt)
{
    public static readonly InstalledInfo NotInstalled = new(false, null, false);
    public bool VersionUnknown => Installed && Version is null;
}

/// <summary>
/// Finds out whether a mod is in a game folder and which version. Reads the real files every time,
/// because some mods (Witcher Access) update themselves.
/// </summary>
public sealed class ModDetector
{
    private readonly ISystemEnvironment _env;
    public ModDetector(ISystemEnvironment env) => _env = env;

    public InstalledInfo Detect(Recipe recipe, string gameDir, Receipt? receipt)
    {
        bool receiptHere = receipt is not null &&
            string.Equals(Path.GetFullPath(receipt.GameDir).TrimEnd('\\'), Path.GetFullPath(gameDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        bool filesPresent = CheckFiles(recipe, gameDir);
        if (receiptHere && !filesPresent && recipe.InstalledCheck.Files.Count == 0 && recipe.InstalledCheck.RegistryKey is null)
        {
            // No installedCheck: trust the receipt when its files still exist.
            filesPresent = receipt!.Files.Count > 0 && receipt.Files.All(f => FileUtil.CombineInside(gameDir, f.Path) is { } p && File.Exists(p));
        }
        if (!filesPresent) return InstalledInfo.NotInstalled;

        var version = VersionFromFiles(recipe, gameDir);
        if (version is null && receiptHere) version = ModVersion.ParseOrNull(receipt!.Version);
        return new InstalledInfo(true, version, receiptHere);
    }

    private bool CheckFiles(Recipe recipe, string gameDir)
    {
        var ic = recipe.InstalledCheck;
        if (ic.Files.Count > 0)
        {
            foreach (var f in ic.Files)
            {
                var p = FileUtil.CombineInside(gameDir, f);
                if (p is null || !(File.Exists(p) || Directory.Exists(p))) return false;
            }
            return true;
        }
        if (ic.RegistryKey is not null) return UninstallEntryExists(ic.RegistryKey);
        return false;
    }

    public ModVersion? VersionFromFiles(Recipe recipe, string gameDir)
    {
        var ic = recipe.InstalledCheck;
        if (ic.KnownHashes.Count > 0)
        {
            var hashCache = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (var k in ic.KnownHashes)
            {
                if (!hashCache.TryGetValue(k.File, out var h))
                {
                    var p = FileUtil.CombineInside(gameDir, k.File);
                    h = p is not null ? FileUtil.Sha256Cached(p) : null;
                    hashCache[k.File] = h;
                }
                if (h is not null && string.Equals(h, FileUtil.NormalizeSha256(k.Sha256), StringComparison.OrdinalIgnoreCase))
                    return ModVersion.ParseOrNull(k.Version);
            }
        }
        if (ic.VersionFile is { } vf)
        {
            var p = FileUtil.CombineInside(gameDir, vf.Path);
            if (p is not null && File.Exists(p))
            {
                try
                {
                    var text = File.ReadAllText(p);
                    string? raw;
                    if (vf.Regex is { } rx)
                    {
                        var m = Regex.Match(text, rx, RegexOptions.Multiline, TimeSpan.FromSeconds(1));
                        raw = m.Success ? (m.Groups["v"].Success ? m.Groups["v"].Value : m.Value) : null;
                    }
                    else raw = text.Split('\n').FirstOrDefault()?.Trim();
                    var v = ModVersion.ParseOrNull(raw);
                    if (v is not null) return v;
                }
                catch (IOException) { }
                catch (RegexMatchTimeoutException) { }
            }
        }
        if (ic.FileVersion is { } fv && FileUtil.CombineInside(gameDir, fv) is { } fvp)
        {
            var v = ModVersion.ParseOrNull(PeInfo.GetFileVersion(fvp));
            if (v is not null) return v;
        }
        if (ic.RegistryKey is { } key)
        {
            var v = ModVersion.ParseOrNull(UninstallValue(key, "DisplayVersion"));
            if (v is not null) return v;
        }
        return null;
    }

    /// <summary>False when an active check fails, for example a game update replaced the patched exe.</summary>
    public static bool IsActive(Recipe recipe, string gameDir)
    {
        foreach (var c in recipe.InstalledCheck.ActiveChecks)
        {
            var p = FileUtil.CombineInside(gameDir, c.File);
            if (p is null || !File.Exists(p)) return false;
            if (c.Contains is { } text && !FileUtil.FileContains(p, System.Text.Encoding.UTF8.GetBytes(text))) return false;
            if (c.Sha256.Count > 0)
            {
                var h = FileUtil.Sha256Cached(p);
                if (h is null || !c.Sha256.Any(x => string.Equals(FileUtil.NormalizeSha256(x), h, StringComparison.OrdinalIgnoreCase))) return false;
            }
            if (c.EqualsText is { } eq)
            {
                try { if (!string.Equals(File.ReadAllText(p).Trim(), eq.Trim(), StringComparison.Ordinal)) return false; }
                catch (IOException) { return false; }
            }
        }
        return true;
    }

    /// <summary>True when every file in install.compatibleFiles has one of its allowed hashes.</summary>
    public static bool IsGameCompatible(Recipe recipe, string gameDir, out string? failedFile)
    {
        failedFile = null;
        foreach (var fh in recipe.Install.CompatibleFiles)
        {
            var p = FileUtil.CombineInside(gameDir, fh.File);
            var h = p is null ? null : FileUtil.Sha256Cached(p);
            if (h is null || !fh.Sha256.Any(s => string.Equals(FileUtil.NormalizeSha256(s), h, StringComparison.OrdinalIgnoreCase)))
            {
                failedFile = fh.File;
                return false;
            }
        }
        return true;
    }

    public static bool HashesMatch(List<FileHashes> list, string gameDir) => list.All(fh =>
    {
        var p = FileUtil.CombineInside(gameDir, fh.File);
        var h = p is null ? null : FileUtil.Sha256Cached(p);
        return h is not null && fh.Sha256.Any(s => string.Equals(FileUtil.NormalizeSha256(s), h, StringComparison.OrdinalIgnoreCase));
    });

    private static readonly string[] UninstallRoots =
    [
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall",
        @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
        @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
    ];

    public bool UninstallEntryExists(string keyName) =>
        UninstallRoots.Any(r => _env.GetRegistryString(r + "\\" + keyName, "DisplayName") is not null
                             || _env.GetRegistryString(r + "\\" + keyName, "UninstallString") is not null);

    public string? UninstallValue(string keyName, string value)
    {
        foreach (var r in UninstallRoots)
        {
            var v = _env.GetRegistryString(r + "\\" + keyName, value);
            if (v is not null) return v;
        }
        return null;
    }
}
