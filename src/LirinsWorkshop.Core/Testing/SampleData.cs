using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Testing;

/// <summary>
/// Builds a complete invented environment in a folder: Steam with two libraries (one on an "E: drive" folder with
/// Polish and Chinese characters), GOG and Epic installs, game folders, mod packages, a fake MelonLoader, and the
/// index.json served by FakeWebHandler. Nothing outside the folder is touched. Used by the tests and --test-mode.
/// </summary>
public static class SampleData
{
    public const string Owner = "Lirin111";

    public sealed record Paths(string Root)
    {
        public string Web => System.IO.Path.Combine(Root, "web");
        public string IndexFile => System.IO.Path.Combine(Web, "raw.githubusercontent.com", "Lirin111", "LirinsWorkshop", "index", "index.json");
        public string Steam => System.IO.Path.Combine(Root, "Steam");
        public string LibraryE => System.IO.Path.Combine(Root, "Drive E", "Gry Łódź 遊戲", "SteamLibrary");
        public string ExampleGame => System.IO.Path.Combine(Steam, "steamapps", "common", "Example Game");
        public string MelonGame => System.IO.Path.Combine(LibraryE, "steamapps", "common", "Melon Gra Żółć");
        public string SetupGame => System.IO.Path.Combine(Root, "GOG Games", "Setup Game");
        public string EpicGame => System.IO.Path.Combine(Root, "Epic Games", "Epic Example");
        public string UpdatingGame => System.IO.Path.Combine(Steam, "steamapps", "common", "Updating Game");
    }

    /// <summary>Minimal PE file with the given machine type, enough for 32/64-bit detection.</summary>
    public static byte[] FakeExe(bool x64)
    {
        var b = new byte[512];
        b[0] = (byte)'M'; b[1] = (byte)'Z';
        BitConverter.GetBytes(0x80).CopyTo(b, 0x3C);
        b[0x80] = (byte)'P'; b[0x81] = (byte)'E';
        BitConverter.GetBytes((ushort)(x64 ? 0x8664 : 0x014C)).CopyTo(b, 0x84);
        return b;
    }

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, new UTF8Encoding(false));
    }

    private static void Write(string path, byte[] data)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, data);
    }

    public static string MakeZip(string path, IDictionary<string, byte[]> entries)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        if (File.Exists(path)) File.Delete(path);
        using (var z = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            foreach (var (name, data) in entries)
            {
                var e = z.CreateEntry(name, CompressionLevel.Fastest);
                e.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
                using var s = e.Open();
                s.Write(data);
            }
        }
        return path;
    }

    private static byte[] B(string s) => Encoding.UTF8.GetBytes(s);

    /// <summary>Creates everything and returns the paths. An existing folder is replaced.</summary>
    public static Paths Create(string root, string? catalogJson = null)
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
        var p = new Paths(System.IO.Path.GetFullPath(root));
        Directory.CreateDirectory(p.Root);

        // Registry: Steam, GOG; Epic uses ProgramData under the data folder.
        var reg = new JsonObject
        {
            [@"HKEY_CURRENT_USER\Software\Valve\Steam"] = new JsonObject { ["SteamPath"] = "{data}/Steam" },
            [@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam"] = new JsonObject { ["InstallPath"] = "{data}\\Steam" },
            [@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\GOG.com\Games\1300"] = new JsonObject { ["path"] = "{data}\\GOG Games\\Setup Game", ["gameID"] = "1300" },
        };
        Write(System.IO.Path.Combine(p.Root, "registry.json"), reg.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        Write(System.IO.Path.Combine(p.Root, "processes.json"), "[]");

        // Steam libraries: new-format libraryfolders.vdf with escaped backslashes and non-English characters.
        var libE = p.LibraryE.Replace("\\", "\\\\");
        var steamEsc = p.Steam.Replace("\\", "\\\\");
        Write(System.IO.Path.Combine(p.Steam, "steamapps", "libraryfolders.vdf"), $$"""
            "libraryfolders"
            {
            	"0"
            	{
            		"path"		"{{steamEsc}}"
            		"label"		""
            		"apps"
            		{
            			"100"		"1000"
            			"400"		"1000"
            			"500"		"1000"
            		}
            	}
            	"1"
            	{
            		"path"		"{{libE}}"
            		"label"		"Gry"
            		"apps"
            		{
            			"200"		"1000"
            		}
            	}
            }
            """);
        string Manifest(string id, string dir, int flags) => $$"""
            "AppState"
            {
            	"appid"		"{{id}}"
            	"name"		"Game {{id}}"
            	"StateFlags"		"{{flags}}"
            	"installdir"		"{{dir}}"
            }
            """;
        Write(System.IO.Path.Combine(p.Steam, "steamapps", "appmanifest_100.acf"), Manifest("100", "Example Game", 4));
        Write(System.IO.Path.Combine(p.Steam, "steamapps", "appmanifest_400.acf"), Manifest("400", "Updating Game", 1026));
        Write(System.IO.Path.Combine(p.Steam, "steamapps", "appmanifest_500.acf"), Manifest("500", "Leftover Game", 4));
        Write(System.IO.Path.Combine(p.LibraryE, "steamapps", "appmanifest_200.acf"), Manifest("200", "Melon Gra Żółć", 4));

        // Game folders
        Write(System.IO.Path.Combine(p.ExampleGame, "ExampleGame.exe"), FakeExe(true));
        Write(System.IO.Path.Combine(p.ExampleGame, "ExampleGame_Data", "level0"), B("original level"));
        Write(System.IO.Path.Combine(p.ExampleGame, "version.dll"), B("original proxy of the game"));
        Write(System.IO.Path.Combine(p.MelonGame, "MelonGame.exe"), FakeExe(false));
        Write(System.IO.Path.Combine(p.MelonGame, "MelonGame_Data", "Managed", "Assembly-CSharp.dll"), B("game code"));
        Write(System.IO.Path.Combine(p.SetupGame, "SetupGame.exe"), FakeExe(false));
        Write(System.IO.Path.Combine(p.SetupGame, "goggame-1300.info"), "{}");
        Write(System.IO.Path.Combine(p.UpdatingGame, "Updating.exe"), FakeExe(true));
        Directory.CreateDirectory(System.IO.Path.Combine(p.Steam, "steamapps", "common", "Leftover Game")); // manifest without files
        Write(System.IO.Path.Combine(p.EpicGame, "EpicExample.exe"), FakeExe(true));
        Write(System.IO.Path.Combine(p.Root, "ProgramData", "Epic", "EpicGamesLauncher", "Data", "Manifests", "ABC.item"),
            $$"""{ "AppName": "EpicApp", "CatalogNamespace": "ns1", "CatalogItemId": "item1", "DisplayName": "Epic Example", "InstallLocation": "{{p.EpicGame.Replace("\\", "\\\\")}}", "bIsIncompleteInstall": false }""");

        // Packages
        var web = p.Web;
        string Release(string repo, string tag, string asset) => System.IO.Path.Combine(web, "github.com", Owner, repo, "releases", "download", tag, asset);
        var ex10 = MakeZip(Release("ExampleAccess", "v1.0", "ExampleAccess-1.0.zip"), new Dictionary<string, byte[]>
        {
            ["version.dll"] = B("melonloader proxy 0.7.1"),
            ["MelonLoader/net35/MelonLoader.dll"] = B("melonloader 0.7.1"),
            ["MelonLoader/Latest.log"] = B("old log that must be skipped"),
            ["MelonLoader/Logs/old.log"] = B("old log"),
            ["Mods/ExampleAccess.dll"] = B("example access 1.0"),
            ["Mods/OldPart.dll"] = B("only in 1.0"),
            ["UserData/ExampleAccess.cfg"] = B("default settings 1.0"),
            ["readme.html"] = B("<p>Example manual</p>"),
        });
        var ex11 = MakeZip(Release("ExampleAccess", "v1.1", "ExampleAccess-1.1.zip"), new Dictionary<string, byte[]>
        {
            ["version.dll"] = B("melonloader proxy 0.7.1"),
            ["MelonLoader/net35/MelonLoader.dll"] = B("melonloader 0.7.1"),
            ["Mods/ExampleAccess.dll"] = B("example access 1.1"),
            ["Mods/NewPart.dll"] = B("only in 1.1"),
            ["UserData/ExampleAccess.cfg"] = B("default settings 1.1"),
            ["readme.html"] = B("<p>Example manual 1.1</p>"),
        });
        MakeZip(Release("ExampleAccess", "v1.1", "ExampleAccess-1.1-source.zip"), new Dictionary<string, byte[]> { ["src/a.cs"] = B("source") });
        var melon = MakeZip(Release("Melon-Mod", "2.0", "MelonMod-v2.0.zip"), new Dictionary<string, byte[]>
        {
            ["MelonMod-v2.0/MelonMod.dll"] = B("melon mod 2.0"),
            ["MelonMod-v2.0/Tolk.dll"] = B("tolk x86"),
            ["MelonMod-v2.0/nvdaControllerClient32.dll"] = B("nvda32"),
            ["MelonMod-v2.0/README.txt"] = B("Melon mod manual"),
        });
        var ml = MakeZip(System.IO.Path.Combine(web, "github.com", "LavaGang", "MelonLoader", "releases", "download", "v0.5.4", "MelonLoader.x86.zip"), new Dictionary<string, byte[]>
        {
            ["version.dll"] = B("melonloader 0.5.4 x86 proxy"),
            ["MelonLoader/MelonLoader.dll"] = B("melonloader 0.5.4"),
            ["MelonLoader/Dependencies/Bootstrap.dll"] = B("bootstrap"),
            ["NOTICE.txt"] = B("MelonLoader notice"),
        });
        var setupZip = MakeZip(Release("SetupMod", "v1.0", "SetupMod-1.0.zip"), new Dictionary<string, byte[]>
        {
            ["SetupModSetup.exe"] = FakeExe(false),
            ["readme.html"] = B("Setup mod manual"),
        });
        var manual = MakeZip(Release("Manual-Mod", "v0.3", "ManualMod.zip"), new Dictionary<string, byte[]> { ["x.dll"] = B("manual") });
        var epicZip = MakeZip(Release("EpicMod", "v1.0", "EpicMod.zip"), new Dictionary<string, byte[]> { ["Mods/EpicMod.dll"] = B("epic mod") });
        var updZip = MakeZip(Release("UpdatingMod", "v1.0", "UpdatingMod.zip"), new Dictionary<string, byte[]> { ["Mods/U.dll"] = B("u") });
        var nfZip = MakeZip(Release("NotFoundMod", "v1.0", "NotFoundMod.zip"), new Dictionary<string, byte[]> { ["Mods/N.dll"] = B("n") });

        // Setup simulation: the setup "installs" two files into the GOG game folder.
        Write(System.IO.Path.Combine(p.Root, "setup-sim", "setupmod", "SetupMod.dll"), B("setup mod 1.0"));
        Write(System.IO.Path.Combine(p.Root, "setup-sim", "setupmod", "A11y", "data.txt"), B("data"));
        Write(System.IO.Path.Combine(p.Root, "setup-sim.json"), Json.Serialize(new[]
        {
            new FakeProcessRunner.SetupSim { Exe = "SetupModSetup.exe", ExitCode = 0, CopyFrom = "setup-sim/setupmod", GameDir = "{data}/GOG Games/Setup Game" },
        }));

        // Recipes
        var recipes = new List<JsonObject>
        {
            Recipe("example-access", "Example Access", "Example Game", "ExampleAccess", """
                "stores": { "steam": ["100"], "gog": [], "epic": [] },
                "gameCheck": { "anyOf": [["ExampleGame.exe"]] }, "gameExe": "ExampleGame.exe",
                "asset": { "include": ["ExampleAccess-*.zip"], "exclude": [] },
                "install": { "type": "extract", "stripTopFolder": true, "skip": ["MelonLoader/Latest.log", "MelonLoader/Logs/**"] },
                "loader": { "name": "MelonLoader", "version": "0.7.1", "architecture": "x64", "included": true },
                "installedCheck": { "files": ["Mods/ExampleAccess.dll"] },
                "keepOnUpdate": ["UserData/**"], "processNames": ["ExampleGame"], "readme": "readme.html",
                "notes": { "en": "Turn on subtitles in the game.", "pl": "Włącz napisy w grze.", "fr": "Activez les sous-titres dans le jeu.", "zh-Hant": "請在遊戲中開啟字幕。" }
                """),
            Recipe("melon-mod", "Melon Mod", "Melon Gra Żółć", "Melon-Mod", """
                "stores": { "steam": ["200"], "gog": [], "epic": [] },
                "gameCheck": { "anyOf": [["MelonGame.exe"]] }, "gameExe": "MelonGame.exe",
                "asset": { "include": ["*.zip"], "exclude": [] },
                "install": { "type": "files", "stripTopFolder": true, "files": [
                    { "from": "MelonMod.dll", "to": "Mods/" }, { "from": "Tolk.dll", "to": "" }, { "from": "nvdaControllerClient32.dll", "to": "" } ] },
                "loader": { "name": "MelonLoader", "version": "0.5.4", "architecture": "auto", "included": false },
                "installedCheck": { "files": ["Mods/MelonMod.dll"] }, "processNames": ["MelonGame"], "readme": "README.txt"
                """),
            Recipe("setup-mod", "Setup Mod", "Setup Game", "SetupMod", """
                "stores": { "steam": [], "gog": ["1300"], "epic": [] },
                "gameCheck": { "anyOf": [["SetupGame.exe"]] }, "gameExe": "SetupGame.exe",
                "asset": { "include": ["SetupMod-*.zip"], "exclude": [] },
                "install": { "type": "setup", "setup": { "path": "SetupModSetup.exe", "silentArgs": "/S /D={gameDir}", "successExitCodes": [0],
                    "uninstall": { "method": "manual", "instructions": { "en": "Use the mod's own uninstaller." } } } },
                "installedCheck": { "files": ["SetupMod.dll"] }, "processNames": ["SetupGame"], "readme": "readme.html"
                """),
            Recipe("epic-mod", "Epic Mod", "Epic Example", "EpicMod", """
                "stores": { "steam": [], "gog": [], "epic": ["EpicApp"] },
                "gameCheck": { "anyOf": [["EpicExample.exe"]] }, "gameExe": "EpicExample.exe",
                "install": { "type": "extract" }, "installedCheck": { "files": ["Mods/EpicMod.dll"] }
                """),
            Recipe("updating-mod", "Updating Mod", "Updating Game", "UpdatingMod", """
                "stores": { "steam": ["400"], "gog": [], "epic": [] },
                "gameCheck": { "anyOf": [["Updating.exe"]] }, "install": { "type": "extract" }, "installedCheck": { "files": ["Mods/U.dll"] }
                """),
            Recipe("not-found-mod", "Not Found Mod", "Leftover Game", "NotFoundMod", """
                "stores": { "steam": ["500"], "gog": [], "epic": [] },
                "gameCheck": { "anyOf": [["Leftover.exe"]] }, "install": { "type": "extract" }, "installedCheck": { "files": ["Mods/N.dll"] }
                """),
        };
        var tooNew = Recipe("too-new-mod", "Too New Mod", "Future Game", "TooNewMod", """
            "stores": { "steam": ["999"] }, "gameCheck": { "anyOf": [["F.exe"]] }, "install": { "type": "quantum" }
            """);
        tooNew["schemaVersion"] = 99;

        // Index
        IndexAsset A(string file, string tag, string repo) => new()
        {
            Name = System.IO.Path.GetFileName(file), Size = new FileInfo(file).Length,
            Url = $"https://github.com/{Owner}/{repo}/releases/download/{tag}/{System.IO.Path.GetFileName(file)}",
            Sha256 = FileUtil.Sha256File(file),
        };
        IndexMod Mod(JsonObject r, params IndexRelease[] releases) => new()
        {
            Id = r["id"]!.GetValue<string>(), Repo = r["repo"]!.GetValue<string>(), Repos = [r["repo"]!.GetValue<string>()],
            Name = r["name"]!.GetValue<string>(), HtmlUrl = $"https://github.com/{Owner}/{r["repo"]!.GetValue<string>()}",
            RecipeSource = "catalog", Recipe = JsonDocument.Parse(r.ToJsonString()).RootElement.Clone(), Releases = releases.ToList(),
            RepoDescription = "Sample repository " + r["repo"]!.GetValue<string>(),
        };
        var now = DateTimeOffset.UtcNow;
        var srcAsset = A(Release("ExampleAccess", "v1.1", "ExampleAccess-1.1-source.zip"), "v1.1", "ExampleAccess");
        var index = new IndexFile
        {
            Generated = now,
            Origin = "index",
            Mods =
            [
                Mod(recipes[0],
                    new IndexRelease { Tag = "v1.1", Name = "1.1", Date = now.AddDays(-1), Notes = "New in 1.1: better menus.", Assets = [srcAsset, A(ex11, "v1.1", "ExampleAccess")] },
                    new IndexRelease { Tag = "v1.0", Name = "1.0", Date = now.AddDays(-30), Notes = "First release.", Assets = [A(ex10, "v1.0", "ExampleAccess")] }),
                Mod(recipes[1], new IndexRelease { Tag = "2.0", Date = now.AddDays(-5), Assets = [A(melon, "2.0", "Melon-Mod")] }),
                Mod(recipes[2], new IndexRelease { Tag = "v1.0", Date = now.AddDays(-5), Assets = [A(setupZip, "v1.0", "SetupMod")] }),
                Mod(recipes[3], new IndexRelease { Tag = "v1.0", Date = now.AddDays(-5), Assets = [A(epicZip, "v1.0", "EpicMod")] }),
                Mod(recipes[4], new IndexRelease { Tag = "v1.0", Date = now.AddDays(-5), Assets = [A(updZip, "v1.0", "UpdatingMod")] }),
                Mod(recipes[5], new IndexRelease { Tag = "v1.0", Date = now.AddDays(-5), Assets = [A(nfZip, "v1.0", "NotFoundMod")] }),
                Mod(tooNew),
                new IndexMod
                {
                    Id = "manual-mod", Repo = "Manual-Mod", Repos = ["Manual-Mod"], Name = "Manual-Mod", HtmlUrl = $"https://github.com/{Owner}/Manual-Mod",
                    RepoDescription = "A mod without a recipe.", RecipeSource = "none",
                    Releases = [new IndexRelease { Tag = "v0.3", Date = now.AddDays(-2), Assets = [A(manual, "v0.3", "Manual-Mod")] }],
                },
                new IndexMod { Id = "empty-repo", Repo = "Empty-Repo", Repos = ["Empty-Repo"], Name = "Empty-Repo", HtmlUrl = $"https://github.com/{Owner}/Empty-Repo", Hidden = true },
            ],
            Loaders = [new LoaderRelease { Name = "MelonLoader", Version = "0.5.4", Tag = "v0.5.4", Assets = [new IndexAsset
            {
                Name = "MelonLoader.x86.zip", Size = new FileInfo(ml).Length, Sha256 = FileUtil.Sha256File(ml),
                Url = "https://github.com/LavaGang/MelonLoader/releases/download/v0.5.4/MelonLoader.x86.zip",
            }] }],
        };
        Write(p.IndexFile, Json.Serialize(index));
        // A copy as the "built-in" index for first-start-offline tests.
        Write(System.IO.Path.Combine(p.Root, "builtin-index.json"), Json.Serialize(index));
        return p;
    }

    private static JsonObject Recipe(string id, string name, string game, string repo, string body)
    {
        var json = $$"""
            { "schemaVersion": 1, "id": "{{id}}", "name": "{{name}}", "gameName": "{{game}}", "repo": "{{repo}}",
              "description": { "en": "{{name}} makes {{game}} accessible.", "pl": "{{name}} udostępnia grę {{game}}.", "fr": "{{name}} rend {{game}} accessible.", "zh-Hant": "{{name}} 讓 {{game}} 無障礙。" },
              {{body}} }
            """;
        return JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { AllowTrailingCommas = true })!.AsObject();
    }
}
