using System.Text.Json;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Mods;
using LirinsWorkshop.Core.Testing;
using LirinsWorkshop.Core.Util;
using Xunit;

namespace LirinsWorkshop.Core.Tests;

/// <summary>Install type thunderstore (Hades II style): loader DLL, plugin folders, app files, a settings file.</summary>
public class ThunderstoreTests
{
    private const string RecipeJson = """
        { "schemaVersion": 1, "id": "lua-mod", "name": "Lua Mod", "gameName": "Lua Game", "repo": "LuaMod",
          "description": { "en": "Lua." }, "stores": { "steam": ["600"] },
          "gameCheck": { "anyOf": [["Ship/LuaGame.exe"]] }, "gameExe": "Ship/LuaGame.exe", "source": "thunderstore",
          "install": { "type": "thunderstore", "targetFolder": "Ship", "thunderstore": {
              "community": "lua-game", "namespace": "Lirin", "name": "Sample_Lua", "pluginsFolder": "ReturnOfModding/plugins",
              "loaderPackages": [ { "fullName": "Hell2Modding-Hell2Modding", "files": [ { "from": "ReturnOfModdingPack/d3d12.dll", "to": "d3d12.dll" } ] } ],
              "appFiles": [ { "from": "nvdaControllerClient64.dll", "to": "nvdaControllerClient64.dll" } ],
              "writeFiles": [ { "path": "ReturnOfModdingFirstEnabledReason.txt", "content": "6" } ],
              "generatedFolders": ["ReturnOfModding"] } },
          "installedCheck": { "files": ["Ship/ReturnOfModding/plugins/Lirin-Sample_Lua/manifest.json", "Ship/d3d12.dll"],
              "versionFile": { "path": "Ship/ReturnOfModding/plugins/Lirin-Sample_Lua/manifest.json", "regex": "\"version_number\"\\s*:\\s*\"(?<v>[^\"]+)\"" },
              "activeChecks": [ { "file": "Ship/ReturnOfModdingFirstEnabledReason.txt", "equalsText": "6" } ] },
          "keepOnUpdate": ["Ship/ReturnOfModding/config/**"], "processNames": ["LuaGame"] }
        """;

    private static (IndexMod mod, string game) Prepare(TestEnv env, string luaVersion)
    {
        var steamapps = Path.Combine(env.Sample.Steam, "steamapps");
        File.WriteAllText(Path.Combine(steamapps, "appmanifest_600.acf"), "\"AppState\" { \"appid\" \"600\" \"StateFlags\" \"4\" \"installdir\" \"Lua Game\" }");
        var game = Path.Combine(steamapps, "common", "Lua Game");
        Directory.CreateDirectory(Path.Combine(game, "Ship"));
        File.WriteAllBytes(Path.Combine(game, "Ship", "LuaGame.exe"), SampleData.FakeExe(true));
        if (!File.Exists(Path.Combine(game, "Ship", "ReturnOfModdingFirstEnabledReason.txt")))
            File.WriteAllText(Path.Combine(game, "Ship", "ReturnOfModdingFirstEnabledReason.txt"), "4"); // left by r2modman

        ThunderstorePackage Pkg(string fullName, string version, Dictionary<string, byte[]> files)
        {
            var parts = fullName.Split('-');
            var url = $"https://thunderstore.io/package/download/{parts[0]}/{parts[1]}/{version}/";
            var file = Path.Combine(env.Sample.Web, "thunderstore.io", "package", "download", parts[0], parts[1], version);
            SampleData.MakeZip(file, files);
            return new ThunderstorePackage { FullName = fullName, Version = version, DownloadUrl = url, Size = new FileInfo(file).Length, Sha256 = FileUtil.Sha256File(file) };
        }
        var loader = Pkg("Hell2Modding-Hell2Modding", "1.0.125", new()
        {
            ["manifest.json"] = """{"name":"Hell2Modding","version_number":"1.0.125"}"""u8.ToArray(),
            ["ReturnOfModdingPack/d3d12.dll"] = "h2m loader"u8.ToArray(),
            ["README.md"] = "readme"u8.ToArray(),
        });
        var lua = Pkg("Lirin-Sample_Lua", luaVersion, new()
        {
            ["manifest.json"] = System.Text.Encoding.UTF8.GetBytes($$"""{"name":"Sample_Lua","version_number":"{{luaVersion}}"}"""),
            ["main.lua"] = System.Text.Encoding.UTF8.GetBytes("-- lua " + luaVersion),
            [luaVersion == "1.0.0" ? "old.lua" : "new.lua"] = "x"u8.ToArray(),
        });
        var mod = new IndexMod
        {
            Id = "lua-mod", Repo = "LuaMod", Repos = ["LuaMod"], Name = "Lua Mod", HtmlUrl = "https://github.com/Lirin111/LuaMod", RecipeSource = "catalog",
            Recipe = JsonDocument.Parse(RecipeJson).RootElement.Clone(),
            Releases = [new IndexRelease { Tag = luaVersion, Assets = [new IndexAsset { Name = "lua.zip", Url = lua.DownloadUrl, Size = lua.Size, Sha256 = lua.Sha256 }] }],
            ThunderstorePackages = [loader, lua],
        };
        env.Index.Mods.RemoveAll(m => m.Id == "lua-mod");
        env.Index.Mods.Add(mod);
        return (mod, game);
    }

    [Fact]
    public async Task InstallUpdateUninstall()
    {
        using var env = new TestEnv();
        var (_, game) = Prepare(env, "1.0.0");
        var before = TestEnv.Snapshot(game);
        var svc = env.NewInstaller();

        var e = env.Entry("lua-mod");
        Assert.Equal(ModStatus.NotInstalledGameFound, e.Status);
        var r = await svc.InstallAsync(e, env.Index, new FakeUi(), default);
        Assert.True(r.Success, r.Message);
        var ship = Path.Combine(game, "Ship");
        Assert.Equal("h2m loader", File.ReadAllText(Path.Combine(ship, "d3d12.dll")));
        Assert.Equal("-- lua 1.0.0", File.ReadAllText(Path.Combine(ship, "ReturnOfModding", "plugins", "Lirin-Sample_Lua", "main.lua")));
        Assert.False(Directory.Exists(Path.Combine(ship, "ReturnOfModding", "plugins", "Hell2Modding-Hell2Modding")));
        Assert.Equal("6", File.ReadAllText(Path.Combine(ship, "ReturnOfModdingFirstEnabledReason.txt")));
        Assert.Equal("nvda64 from app", File.ReadAllText(Path.Combine(ship, "nvdaControllerClient64.dll")));
        var installed = env.Entry("lua-mod");
        Assert.Equal(ModStatus.Installed, installed.Status);
        Assert.Equal("1.0.0", installed.Installed.Version!.Display);

        // r2modman launches the game once and rewrites the reason file: the mod is inactive.
        File.WriteAllText(Path.Combine(ship, "ReturnOfModdingFirstEnabledReason.txt"), "4");
        Assert.Equal(ModStatus.Inactive, env.Entry("lua-mod").Status);
        File.WriteAllText(Path.Combine(ship, "ReturnOfModdingFirstEnabledReason.txt"), "6");

        // Runtime files the loader makes, and a user setting that must survive the update.
        Directory.CreateDirectory(Path.Combine(ship, "ReturnOfModding", "config"));
        File.WriteAllText(Path.Combine(ship, "ReturnOfModding", "config", "Lirin-Sample_Lua.cfg"), "volume=3");
        Directory.CreateDirectory(Path.Combine(ship, "ReturnOfModding", "plugins", "Hell2Modding-GLOBAL"));

        // A new version of the Lua package
        Prepare(env, "1.1.0");
        var upd = env.Entry("lua-mod");
        Assert.True(upd.UpdateAvailable);
        r = await svc.InstallAsync(upd, env.Index, new FakeUi(), default);
        Assert.True(r.Success, r.Message);
        var plugin = Path.Combine(ship, "ReturnOfModding", "plugins", "Lirin-Sample_Lua");
        Assert.True(File.Exists(Path.Combine(plugin, "new.lua")));
        Assert.False(File.Exists(Path.Combine(plugin, "old.lua")));
        Assert.Equal("volume=3", File.ReadAllText(Path.Combine(ship, "ReturnOfModding", "config", "Lirin-Sample_Lua.cfg")));
        Assert.False(env.Entry("lua-mod").UpdateAvailable);

        var u = await svc.UninstallAsync(env.Entry("lua-mod"), new FakeUi(), default);
        Assert.True(u.Success, u.Message);
        Assert.Equal(before, TestEnv.Snapshot(game)); // reason file "4" restored, generated folder removed
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task FailureUndoesEverything(int failAfter)
    {
        using var env = new TestEnv();
        var (_, game) = Prepare(env, "1.0.0");
        var before = TestEnv.Snapshot(game);
        env.PlanRunner = new FailingPlanRunner(failAfter);
        var r = await env.NewInstaller().InstallAsync(env.Entry("lua-mod"), env.Index, new FakeUi(), default);
        Assert.False(r.Success);
        Assert.Equal(before, TestEnv.Snapshot(game));
    }

    [Fact]
    public async Task OtherPluginsKeepTheLoader()
    {
        using var env = new TestEnv();
        var (_, game) = Prepare(env, "1.0.0");
        var svc = env.NewInstaller();
        Assert.True((await svc.InstallAsync(env.Entry("lua-mod"), env.Index, new FakeUi(), default)).Success);
        var other = Path.Combine(game, "Ship", "ReturnOfModding", "plugins", "Someone-Other");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "main.lua"), "other");
        Assert.True((await svc.UninstallAsync(env.Entry("lua-mod"), new FakeUi(), default)).Success);
        Assert.True(File.Exists(Path.Combine(other, "main.lua")));
        Assert.True(File.Exists(Path.Combine(game, "Ship", "d3d12.dll")), "the loader stays for the other plugin");
        Assert.Equal("6", File.ReadAllText(Path.Combine(game, "Ship", "ReturnOfModdingFirstEnabledReason.txt")));
        Assert.False(Directory.Exists(Path.Combine(game, "Ship", "ReturnOfModding", "plugins", "Lirin-Sample_Lua")));
    }
}
