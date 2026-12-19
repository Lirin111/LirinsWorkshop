using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Games;
using LirinsWorkshop.Core.Platform;
using LirinsWorkshop.Core.Testing;
using Xunit;

namespace LirinsWorkshop.Core.Tests;

public class DetectionTests
{
    [Fact]
    public void VdfParsesNewFormatWithEscapesAndUnicode()
    {
        var text = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\t}\n\t// comment\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"E:\\\\Gry Łódź\\\\遊戲 \\\"Library\\\"\"\n\t\t\"apps\" { \"10\" \"1\" }\n\t}\n}";
        var libs = GameLocator.ParseLibraryFolders(text);
        Assert.Equal([@"C:\Program Files (x86)\Steam", "E:\\Gry Łódź\\遊戲 \"Library\""], libs);
    }

    [Fact]
    public void VdfParsesOldFormat()
    {
        var text = "\"LibraryFolders\"\n{\n\t\"TimeNextStatsReport\"\t\t\"1700000000\"\n\t\"ContentStatsID\"\t\t\"-123\"\n\t\"1\"\t\t\"D:\\\\SteamLibrary\"\n\t\"2\"\t\t\"F:\\\\Games\\\\Steam\"\n}";
        Assert.Equal([@"D:\SteamLibrary", @"F:\Games\Steam"], GameLocator.ParseLibraryFolders(text));
    }

    [Fact]
    public void VdfHandlesConditionalsAndUnquotedTokens()
    {
        var root = VdfParser.Parse("AppState { appid 42 [$WIN32] installdir \"Some Game\" StateFlags 4 }");
        Assert.Equal("42", root["AppState"]!.GetString("appid"));
        Assert.Equal("Some Game", root["AppState"]!.GetString("installdir"));
    }

    [Fact]
    public void BrokenVdfThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => VdfParser.Parse("\"a\" { \"b\" \"c\" "));
        Assert.Throws<FormatException>(() => VdfParser.Parse("\"a\" \"unclosed"));
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(6, false)]       // update required but not running: playable, not blocked
    [InlineData(1026, true)]     // update started
    [InlineData(1048580, true)]  // downloading
    [InlineData(2, true)]        // not fully installed
    public void SteamStateFlags(long flags, bool updating) =>
        Assert.Equal(updating, new GameLocator.SteamApp("1", "x", flags).IsUpdating);

    [Fact]
    public void FindsGamesInAllStoresAndLibraries()
    {
        using var env = new TestEnv();
        var loc = new GameLocator(env.Env);
        var libs = loc.SteamLibraries();
        Assert.Contains(libs, l => l.Contains("Gry Łódź 遊戲", StringComparison.Ordinal));
        Assert.Equal(2, libs.Count);

        var melon = env.Entry("melon-mod");
        Assert.Equal(StoreKind.Steam, melon.Game!.Store);
        Assert.Equal(Path.GetFullPath(env.Sample.MelonGame), melon.Game.Path);

        Assert.Equal(StoreKind.Gog, env.Entry("setup-mod").Game!.Store);
        Assert.Equal(StoreKind.Epic, env.Entry("epic-mod").Game!.Store);
        Assert.Equal(GameInstallState.Updating, env.Entry("updating-mod").Game!.State);
        Assert.Null(env.Entry("not-found-mod").Game); // manifest without files
        Assert.Equal(Mods.ModStatus.GameNotFound, env.Entry("not-found-mod").Status);
    }

    [Fact]
    public void ChosenFolderWorksAndWrongFolderNamesTheMissingFile()
    {
        using var env = new TestEnv();
        var recipe = env.Entry("not-found-mod").Recipe!;
        var folder = Path.Combine(env.Root, "Elsewhere", "Leftover");
        Directory.CreateDirectory(folder);
        Assert.False(GameLocator.PassesGameCheck(recipe, folder, out var missing));
        Assert.Equal("Leftover.exe", missing);
        File.WriteAllBytes(Path.Combine(folder, "Leftover.exe"), SampleData.FakeExe(true));
        env.Settings.ChosenFolders["not-found-mod"] = folder;
        var e = env.Entry("not-found-mod");
        Assert.Equal(StoreKind.Folder, e.Game!.Store);
        Assert.Equal(Mods.ModStatus.NotInstalledGameFound, e.Status);
    }

    [Fact]
    public void LongPathsWork()
    {
        using var env = new TestEnv();
        var deep = Path.Combine(env.Root, string.Join('\\', Enumerable.Repeat("a-very-long-folder-name-for-testing", 9)), "Game");
        Assert.True(deep.Length > 300);
        Directory.CreateDirectory(deep);
        File.WriteAllBytes(Path.Combine(deep, "Leftover.exe"), SampleData.FakeExe(false));
        var recipe = env.Entry("not-found-mod").Recipe!;
        Assert.True(GameLocator.PassesGameCheck(recipe, deep, out _));
        Assert.Equal("x86", PeInfo.GetArchitecture(Path.Combine(deep, "Leftover.exe")));
    }

    [Fact]
    public void GameFoundInTwoStoresAsksOnce()
    {
        using var env = new TestEnv();
        // The same game also in a chosen folder: two candidates, the user must choose once.
        var copy = Path.Combine(env.Root, "Copy", "Example Game");
        Directory.CreateDirectory(copy);
        File.WriteAllBytes(Path.Combine(copy, "ExampleGame.exe"), SampleData.FakeExe(true));
        env.Settings.ChosenFolders["example-access"] = copy;
        var e = env.Entry("example-access");
        Assert.Equal(2, e.Games.Count);
        Assert.True(Mods.ModCatalog.NeedsStoreChoice(e, env.Settings));
        env.Settings.PreferredInstall["example-access"] = env.Sample.ExampleGame;
        e = env.Entry("example-access");
        Assert.False(Mods.ModCatalog.NeedsStoreChoice(e, env.Settings));
        Assert.Equal(Path.GetFullPath(env.Sample.ExampleGame), e.Game!.Path);
    }

    [Fact]
    public void GogAndEpicParsing()
    {
        var item = GameLocator.ParseEpicItem("""{ "AppName": "A", "InstallLocation": "D:\\Epic\\Spiel Ü", "bIsIncompleteInstall": true }""")!;
        Assert.Equal(@"D:\Epic\Spiel Ü", item.InstallLocation);
        Assert.True(item.Incomplete);
        Assert.Null(GameLocator.ParseEpicItem("""{ "AppName": "B" }"""));

        var dir = Path.Combine(Path.GetTempPath(), "lw-gog-" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(dir);
        try
        {
            var env = new FakeEnvironment(dir);
            env.SetValue(@"HKLM\SOFTWARE\WOW6432Node\GOG.com\Games\111", "path", @"C:\GOG Games\Gra Źdźbło\");
            env.SetValue(@"HKLM\SOFTWARE\WOW6432Node\GOG.com\Games\222", "PATH", @"E:\遊戲");
            var games = new GameLocator(env).GogGames();
            Assert.Contains(("111", @"C:\GOG Games\Gra Źdźbło"), games);
            Assert.Contains(("222", @"E:\遊戲"), games);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void InactiveAndUnsupportedGameVersionStates()
    {
        using var env = new TestEnv();
        var recipe = new Recipe
        {
            InstalledCheck = new InstalledCheck { ActiveChecks = [new ActiveCheck { File = "Game.exe", Contains = "AccessibilityMod" }] },
            Install = new InstallSpec { CompatibleFiles = [new FileHashes { File = "data.win", Sha256 = [new string('0', 64)] }] },
        };
        var dir = Path.Combine(env.Root, "patched");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, "Game.exe"), [.. SampleData.FakeExe(true), .. "xxAccessibilityModxx"u8.ToArray()]);
        Assert.True(Mods.ModDetector.IsActive(recipe, dir));
        File.WriteAllBytes(Path.Combine(dir, "Game.exe"), SampleData.FakeExe(true));
        Assert.False(Mods.ModDetector.IsActive(recipe, dir));
        File.WriteAllText(Path.Combine(dir, "data.win"), "new game version");
        Assert.False(Mods.ModDetector.IsGameCompatible(recipe, dir, out var f));
        Assert.Equal("data.win", f);
    }
}
