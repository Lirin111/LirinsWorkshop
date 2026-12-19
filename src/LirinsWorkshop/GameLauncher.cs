using System.Diagnostics;
using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Games;
using LirinsWorkshop.Core.Mods;
using LirinsWorkshop.Core.Util;
using LirinsWorkshop.Ui;

namespace LirinsWorkshop;

public static class GameLauncher
{
    /// <summary>Test mode: links and programs are written here instead of being opened.</summary>
    public static string? TestLogFile { get; set; }

    private static bool Open(string target, string? args = null, string? workDir = null)
    {
        if (TestLogFile is not null)
        {
            File.AppendAllText(TestLogFile, target + (args is null ? "" : " " + args) + Environment.NewLine);
            return true;
        }
        try
        {
            var psi = new ProcessStartInfo(target) { UseShellExecute = true };
            if (args is not null) psi.Arguments = args;
            if (workDir is not null) psi.WorkingDirectory = workDir;
            Process.Start(psi)?.Dispose();
            return true;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            Log.Error("Could not open " + target, e);
            return false;
        }
    }

    public static bool OpenUrl(string url) =>
        (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || File.Exists(url) || Directory.Exists(url)) && Open(url);

    public static bool OpenFolder(string folder) => Directory.Exists(folder) && Open(folder);

    /// <summary>Starts the game through its store, or its exe for GOG and chosen folders.</summary>
    public static bool Play(ModEntry e)
    {
        var g = e.Game;
        var r = e.Recipe;
        if (g is null || r is null) return false;
        switch (g.Store)
        {
            case StoreKind.Steam when !string.IsNullOrEmpty(g.StoreId):
                return Open($"steam://rungameid/{g.StoreId}");
            case StoreKind.Epic when !string.IsNullOrEmpty(g.StoreId):
                return Open($"com.epicgames.launcher://apps/{Uri.EscapeDataString(g.StoreId)}?action=launch&silent=true");
        }
        if (r.GameExe is not null && FileUtil.CombineInside(g.Path, r.GameExe) is { } exe && File.Exists(exe))
            return Open(exe, null, Path.GetDirectoryName(exe));
        if (r.Stores.Steam.FirstOrDefault() is { } sid) return Open($"steam://rungameid/{sid}");
        return false;
    }

    public static string? StorePageUrl(Recipe r)
    {
        var name = Uri.EscapeDataString(r.GameName ?? r.Name);
        if (r.Stores.Steam.FirstOrDefault() is { } s) return $"https://store.steampowered.com/app/{s}/";
        if (r.Stores.Gog.Count > 0) return $"https://www.gog.com/en/games?query={name}";
        if (r.Stores.Epic.Count > 0) return $"https://store.epicgames.com/browse?q={name}";
        return null;
    }
}
