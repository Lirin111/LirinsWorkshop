using LirinsWorkshop.Core.Games;
using LirinsWorkshop.Core.Util;
using LirinsWorkshop.Core.Versioning;

namespace LirinsWorkshop.Core.Install;

public sealed record MelonLoaderInfo(bool Present, string? Version, string? Architecture);

public static class MelonLoaderService
{
    public const string RepoOwnerAndName = "LavaGang/MelonLoader";

    /// <summary>Finds an installed MelonLoader by its proxy DLL and MelonLoader.dll, and reads its version.</summary>
    public static MelonLoaderInfo Inspect(string gameDir)
    {
        var mlDir = Path.Combine(gameDir, "MelonLoader");
        bool proxy = File.Exists(Path.Combine(gameDir, "version.dll")) || File.Exists(Path.Combine(gameDir, "winmm.dll"));
        if (!Directory.Exists(mlDir)) return new MelonLoaderInfo(false, null, null);
        string? dll = new[]
        {
            Path.Combine(mlDir, "net35", "MelonLoader.dll"),
            Path.Combine(mlDir, "net6", "MelonLoader.dll"),
            Path.Combine(mlDir, "MelonLoader.dll"),
        }.FirstOrDefault(File.Exists);
        string? version = dll is null ? null : PeInfo.GetFileVersion(dll);
        var proxyPath = Path.Combine(gameDir, "version.dll");
        var arch = File.Exists(proxyPath) ? PeInfo.GetArchitecture(proxyPath) : null;
        return new MelonLoaderInfo(proxy || dll is not null, version, arch);
    }

    /// <summary>Reads the MelonLoader version contained in an unpacked package or loader zip.</summary>
    public static string? VersionInFolder(string folder) => Inspect(folder).Version;

    public static bool SameVersion(string? a, string? b)
    {
        var va = ModVersion.ParseOrNull(a);
        var vb = ModVersion.ParseOrNull(b);
        if (va is null || vb is null) return false;
        // MelonLoader.dll carries a 4-part version (0.7.2.2367 for build 2367); releases are compared on 3 parts.
        int P(ModVersion v, int i) => i < v.Parts.Count ? v.Parts[i] : 0;
        return P(va, 0) == P(vb, 0) && P(va, 1) == P(vb, 1) && P(va, 2) == P(vb, 2);
    }

    /// <summary>x86 or x64 for the loader: from the recipe, or from the game exe's PE header.</summary>
    public static string? ResolveArchitecture(string recipeArch, string gameDir, string? gameExe)
    {
        if (recipeArch is "x86" or "x64") return recipeArch;
        if (gameExe is null) return null;
        var exe = FileUtil.CombineInside(gameDir, gameExe);
        return exe is null ? null : PeInfo.GetArchitecture(exe) switch { "x86" => "x86", "x64" => "x64", _ => null };
    }

    public static string AssetName(string arch) => arch == "x86" ? "MelonLoader.x86.zip" : "MelonLoader.x64.zip";

    /// <summary>Il2Cpp Unity games have GameAssembly.dll; MelonLoader 0.6 and newer run them on .NET 6.</summary>
    public static bool NeedsDotNet6(string gameDir, string loaderVersion)
    {
        if (!File.Exists(Path.Combine(gameDir, "GameAssembly.dll"))) return false;
        var v = ModVersion.ParseOrNull(loaderVersion);
        return v is not null && v >= ModVersion.Parse("0.6");
    }

    public static bool IsDotNet6Installed()
    {
        foreach (var pf in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetEnvironmentVariable("ProgramW6432") })
        {
            if (string.IsNullOrEmpty(pf)) continue;
            var dir = Path.Combine(pf, "dotnet", "shared", "Microsoft.NETCore.App");
            try
            {
                if (Directory.Exists(dir) && Directory.EnumerateDirectories(dir, "6.*").Any()) return true;
            }
            catch (IOException) { }
        }
        return false;
    }

    public const string DotNet6DownloadPage = "https://dotnet.microsoft.com/download/dotnet/6.0";

    /// <summary>Files in Mods (and Plugins) that do not belong to the given set, meaning other mods use the loader.</summary>
    public static List<string> ForeignModFiles(string gameDir, IEnumerable<string> ownRelativePaths)
    {
        var own = new HashSet<string>(ownRelativePaths.Select(p => p.Replace('\\', '/')), StringComparer.OrdinalIgnoreCase);
        var list = new List<string>();
        foreach (var folder in new[] { "Mods", "Plugins" })
        {
            var d = Path.Combine(gameDir, folder);
            if (!Directory.Exists(d)) continue;
            foreach (var f in Directory.EnumerateFiles(d, "*.dll", SearchOption.AllDirectories))
            {
                var rel = FileUtil.RelativeTo(gameDir, f);
                if (!own.Contains(rel)) list.Add(rel);
            }
        }
        return list;
    }
}
