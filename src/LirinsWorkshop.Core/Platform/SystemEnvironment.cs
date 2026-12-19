using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text.Json;
using Microsoft.Win32;

namespace LirinsWorkshop.Core.Platform;

/// <summary>Everything the app reads from Windows besides plain files: registry and running processes.</summary>
public interface ISystemEnvironment
{
    /// <summary>Reads a string value. fullKey starts with HKEY_CURRENT_USER or HKEY_LOCAL_MACHINE (short forms HKCU and HKLM work too).</summary>
    string? GetRegistryString(string fullKey, string valueName);
    IReadOnlyList<string> GetRegistrySubKeyNames(string fullKey);
    /// <summary>Names of running processes, without .exe.</summary>
    IReadOnlyList<string> GetRunningProcessNames();
    string ProgramDataFolder { get; }
}

[SupportedOSPlatform("windows")]
public sealed class WindowsEnvironment : ISystemEnvironment
{
    private static (RegistryHive hive, string path) Split(string fullKey)
    {
        var i = fullKey.IndexOf('\\');
        var root = i < 0 ? fullKey : fullKey[..i];
        var path = i < 0 ? "" : fullKey[(i + 1)..];
        var hive = root.ToUpperInvariant() switch
        {
            "HKEY_CURRENT_USER" or "HKCU" => RegistryHive.CurrentUser,
            "HKEY_LOCAL_MACHINE" or "HKLM" => RegistryHive.LocalMachine,
            _ => throw new ArgumentException("Unsupported registry root: " + root),
        };
        return (hive, path);
    }

    public string? GetRegistryString(string fullKey, string valueName)
    {
        try
        {
            var (hive, path) = Split(fullKey);
            using var b = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var k = b.OpenSubKey(path);
            return k?.GetValue(valueName)?.ToString();
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return null; }
    }

    public IReadOnlyList<string> GetRegistrySubKeyNames(string fullKey)
    {
        try
        {
            var (hive, path) = Split(fullKey);
            using var b = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var k = b.OpenSubKey(path);
            return k?.GetSubKeyNames() ?? [];
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return []; }
    }

    public IReadOnlyList<string> GetRunningProcessNames()
    {
        var list = new List<string>();
        foreach (var p in Process.GetProcesses())
        {
            try { list.Add(p.ProcessName); } catch (InvalidOperationException) { }
            finally { p.Dispose(); }
        }
        return list;
    }

    public string ProgramDataFolder => Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
}

/// <summary>
/// Test mode: registry values and processes come from JSON files in the data folder.
/// registry.json: { "HKEY_CURRENT_USER\\Software\\Valve\\Steam": { "SteamPath": "{data}/steam" } }.
/// processes.json: [ "Gibbous" ]. "{data}" is replaced by the data folder.
/// </summary>
public sealed class FakeEnvironment : ISystemEnvironment
{
    private readonly string _dataDir;
    private readonly Dictionary<string, Dictionary<string, string>> _registry = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Processes { get; } = [];

    public FakeEnvironment(string dataDir)
    {
        _dataDir = Path.GetFullPath(dataDir);
        Reload();
    }

    public void Reload()
    {
        _registry.Clear();
        Processes.Clear();
        var reg = Path.Combine(_dataDir, "registry.json");
        if (File.Exists(reg))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(reg), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            foreach (var key in doc.RootElement.EnumerateObject())
            {
                var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var v in key.Value.EnumerateObject()) values[v.Name] = Expand(v.Value.GetString() ?? "");
                _registry[Normalize(key.Name)] = values;
            }
        }
        var procs = Path.Combine(_dataDir, "processes.json");
        if (File.Exists(procs))
            Processes.AddRange(JsonSerializer.Deserialize<List<string>>(File.ReadAllText(procs)) ?? []);
    }

    public void SetValue(string fullKey, string name, string value)
    {
        var k = Normalize(fullKey);
        if (!_registry.TryGetValue(k, out var d)) _registry[k] = d = new(StringComparer.OrdinalIgnoreCase);
        d[name] = Expand(value);
    }

    private string Expand(string s) => s.Replace("{data}", _dataDir.Replace('\\', '/'));

    private static string Normalize(string key)
    {
        var k = key.Replace('/', '\\').TrimEnd('\\');
        if (k.StartsWith("HKCU\\", StringComparison.OrdinalIgnoreCase)) k = "HKEY_CURRENT_USER\\" + k[5..];
        if (k.StartsWith("HKLM\\", StringComparison.OrdinalIgnoreCase)) k = "HKEY_LOCAL_MACHINE\\" + k[5..];
        return k;
    }

    public string? GetRegistryString(string fullKey, string valueName) =>
        _registry.TryGetValue(Normalize(fullKey), out var d) && d.TryGetValue(valueName, out var v) ? v : null;

    public IReadOnlyList<string> GetRegistrySubKeyNames(string fullKey)
    {
        var prefix = Normalize(fullKey) + "\\";
        return _registry.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(k => k[prefix.Length..].Split('\\')[0]).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public IReadOnlyList<string> GetRunningProcessNames() => Processes.ToList();

    public string ProgramDataFolder => Path.Combine(_dataDir, "ProgramData");
}
