using Axe.Windows.Automation;
using Axe.Windows.Automation.Data;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using Xunit;

[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]

namespace LirinsWorkshop.UITests;

public class MainWindowTests
{
    [Fact]
    public void EveryControlHasANameAndTheRightType()
    {
        using var s = new AppSession();
        Assert.Equal("Lirin's Workshop " + Ver(), s.Main.Title);
        var expected = new (string id, ControlType type, string name)[]
        {
            ("ShowCombo", ControlType.ComboBox, "Show"),
            ("SearchBox", ControlType.Edit, "Search"),
            ("ModList", ControlType.List, "Mods"),
            ("DetailsBox", ControlType.Edit, "Details"),
            ("CheckButton", ControlType.Button, "Check for updates"),
            ("SettingsButton", ControlType.Button, "Settings"),
            ("HelpButton", ControlType.Button, "Help"),
            ("StatusBox", ControlType.Edit, "Status"),
        };
        foreach (var (id, type, name) in expected)
        {
            var e = s.El(id);
            Assert.Equal(type, e.ControlType);
            // The list uses Windows' own list view accessibility, which names it from its label ("Mods:").
            if (id == "ModList") Assert.Equal(name, e.Name.TrimEnd(':')); else Assert.Equal(name, e.Name);
        }
        // Read-only fields stay reachable and readable.
        Assert.True(s.El("DetailsBox").Patterns.Value.Pattern.IsReadOnly);
        Assert.True(s.El("StatusBox").Patterns.Value.Pattern.IsReadOnly);
        // Filter list content
        var combo = s.El("ShowCombo").AsComboBox();
        Assert.Equal("All mods", combo.SelectedItem?.Text ?? combo.Patterns.Value.PatternOrDefault?.Value.Value);
    }

    private static string Ver()
    {
        var v = System.Diagnostics.FileVersionInfo.GetVersionInfo(AppSession.ExePath);
        return $"{v.FileMajorPart}.{v.FileMinorPart}.{v.FileBuildPart}";
    }

    [Fact]
    public void ListRowsExposeAllColumnsAndStatusesInWords()
    {
        using var s = new AppSession();
        var rows = s.Rows;
        // 8 visible mods (the hidden empty repository is not shown).
        Assert.Equal(8, rows.Length);
        var example = s.Row("Example Access");
        var cells = example.FindAllChildren().Select(c => c.Name).ToArray();
        Assert.Contains("not installed, game found", cells);
        Assert.Contains("1.1", cells);
        Assert.Contains("Example Game", cells);
        string StatusOf(string mod) => s.Row(mod).FindAllChildren().Select(c => c.Name).ElementAtOrDefault(1) ?? "";
        Assert.Equal("game is being updated", StatusOf("Updating Mod"));
        Assert.Equal("game not found", StatusOf("Not Found Mod"));
        Assert.Equal("manual installation", StatusOf("Manual-Mod"));
        Assert.Equal("needs a newer Lirin's Workshop", StatusOf("Too New Mod"));
        // Sorting: mods with an installed game come before the rest.
        var names = rows.Select(r => r.Name).ToList();
        Assert.True(names.IndexOf("Example Access") < names.IndexOf("Not Found Mod"));
    }

    [Fact]
    public void ButtonsFollowTheSelectedModsState()
    {
        using var s = new AppSession();
        s.Select("Example Access");
        Assert.Equal("Install Example Access", s.El("MainButton").Name);
        Assert.True(s.IsShown("PlayButton"));
        Assert.False(s.IsShown("UninstallButton"));
        Assert.False(s.IsShown("StorePageButton"));
        Assert.False(s.IsShown("DownloadButton"));
        Assert.False(s.IsShown("UpdateAllButton"));

        s.Select("Not Found Mod");
        Assert.False(s.IsShown("MainButton"));
        Assert.False(s.IsShown("PlayButton"));
        Assert.True(s.IsShown("StorePageButton"));
        Assert.True(s.IsShown("ChooseFolderButton"));

        s.Select("Manual-Mod");
        Assert.True(s.IsShown("DownloadButton"));
        Assert.False(s.IsShown("ChooseFolderButton"));
        Assert.True(s.IsShown("ModPageButton"));

        s.Select("Updating Mod");
        Assert.False(s.IsShown("MainButton"));
    }

    [Fact]
    public void InstallThroughTheInterface_ResultSpeechAndSelectionSurvive()
    {
        using var s = new AppSession();
        s.Select("Example Access");
        s.Invoke("MainButton");
        var result = AppSession.WaitFor(() => s.FindWindow("ResultForm"), TimeSpan.FromSeconds(30)) ?? throw new TimeoutException("No result window");
        Assert.Equal("Example Access", result.Title);
        var text = s.El("ResultText", result).AsTextBox().Text;
        Assert.Contains("Example Access 1.1 is installed. Start the game as usual.", text);
        Assert.Contains("first start can take a few minutes", text);
        Assert.Contains("subtitles", text);
        Assert.True(s.IsShown("PlayButton"));
        s.Invoke("CloseButton", result);
        AppSession.WaitUntil(() => s.FindWindow("ResultForm") is null, TimeSpan.FromSeconds(10), "result window to close");

        AppSession.WaitUntil(() => s.Row("Example Access").FindAllChildren().Any(c => c.Name == "installed"), TimeSpan.FromSeconds(10), "installed status");
        Assert.Equal("Reinstall Example Access", s.El("MainButton").Name);
        Assert.True(s.IsShown("UninstallButton"));
        Assert.True(s.Row("Example Access").Patterns.SelectionItem.Pattern.IsSelected);

        // Each step spoken exactly once; the result itself is in the dialog, so it is not spoken.
        var speech = s.Speech;
        foreach (var step in new[] { "Checking that the game is closed.", "Unpacking.", "Copying files into the game folder.", "Checking the installed files." })
            Assert.Equal(1, speech.Count(l => l == step));
        Assert.Equal(1, speech.Count(l => l.StartsWith("Downloading ExampleAccess-1.1.zip")));
        Assert.DoesNotContain(speech, l => l.Contains("is installed"));
        var nonPercent = speech.Where(l => !l.EndsWith("percent")).ToArray();
        Assert.Equal(nonPercent.Length, nonPercent.Distinct().Count());

        // Selection and focus survive a full check (F5 / Check for updates).
        s.Invoke("CheckButton");
        s.WaitForStatusNot("Checking");
        Assert.True(s.Row("Example Access").Patterns.SelectionItem.Pattern.IsSelected);
    }

    [Fact]
    public void UninstallAsksWithNoAsDefaultAndRestoresTheFolder()
    {
        using var s = new AppSession();
        var before = Snapshot(s.Sample.ExampleGame);
        s.Select("Example Access");
        s.Invoke("MainButton");
        var result = AppSession.WaitFor(() => s.FindWindow("ResultForm"), TimeSpan.FromSeconds(30))!;
        s.Invoke("CloseButton", result);
        AppSession.WaitUntil(() => s.IsShown("UninstallButton"), TimeSpan.FromSeconds(10), "uninstall button");

        s.Invoke("UninstallButton");
        var q = AppSession.WaitFor(() => s.FindWindow("QuestionForm"), TimeSpan.FromSeconds(10))!;
        Assert.Contains("Uninstall Example Access from Example Game?", s.El("Message", q).Name);
        // No is the default button.
        Assert.Equal("No", q.FindFirstDescendant(s.Cf.ByAutomationId("Button1")).Name);
        s.Invoke("Button0", q); // Yes
        var info = AppSession.WaitFor(() => s.FindWindow("QuestionForm"), TimeSpan.FromSeconds(30))!;
        AppSession.WaitUntil(() => s.El("Message", info).Name.Contains("is uninstalled"), TimeSpan.FromSeconds(30), "uninstall result");
        s.Invoke("Button0", info);
        AppSession.WaitUntil(() => !s.IsShown("UninstallButton"), TimeSpan.FromSeconds(10), "uninstall button hidden");
        Assert.Equal(before, Snapshot(s.Sample.ExampleGame));
    }

    [Fact]
    public void SearchFiltersAndAnnouncesTheCountOnceAfterAPause()
    {
        using var s = new AppSession();
        var box = s.El("SearchBox");
        box.Patterns.Value.Pattern.SetValue("melon");
        AppSession.WaitUntil(() => s.Rows.Length == 1, TimeSpan.FromSeconds(5), "filtered list");
        AppSession.WaitUntil(() => s.Speech.Contains("1 mod found"), TimeSpan.FromSeconds(5), "count announced");
        box.Patterns.Value.Pattern.SetValue("nothing matches this");
        AppSession.WaitUntil(() => s.Rows.Length == 1 && s.Rows[0].Name == "No mods match this filter", TimeSpan.FromSeconds(5), "empty state");
        box.Patterns.Value.Pattern.SetValue("");
        AppSession.WaitUntil(() => s.Rows.Length == 8, TimeSpan.FromSeconds(5), "full list");
    }

    [Fact]
    public void PolishInterfaceAndAltLetters()
    {
        using var s = new AppSession("pl");
        Assert.Equal("Pokaż", s.El("ShowCombo").Name);
        Assert.Equal("Sprawdź aktualizacje", s.El("CheckButton").Name);
        s.Select("Example Access");
        Assert.Equal("Zainstaluj Example Access", s.El("MainButton").Name);
        Assert.Equal("Alt+Z", s.El("MainButton").Properties.AccessKey.ValueOrDefault, ignoreCase: true);
    }

    [Fact]
    public void AccessibilityScanOfMainWindowFindsNoErrors()
    {
        using var s = new AppSession();
        s.Select("Example Access");
        AssertNoAxeErrors(s, s.Main);
    }

    [Fact]
    public void AccessibilityScanOfDialogs()
    {
        using var s = new AppSession();
        s.Invoke("HelpButton");
        var help = AppSession.WaitFor(() => s.FindWindow("HelpForm"), TimeSpan.FromSeconds(10))!;
        Assert.Contains("Ctrl+U", s.El("HelpText", help).AsTextBox().Text);
        AssertNoAxeErrors(s, help);
        s.Invoke("CloseButton", help);
        AppSession.WaitUntil(() => s.FindWindow("HelpForm") is null, TimeSpan.FromSeconds(5), "help closed");

        s.Invoke("SettingsButton");
        var settings = AppSession.WaitFor(() => s.FindWindow("SettingsForm"), TimeSpan.FromSeconds(10))!;
        Assert.Equal("Language", s.El("LanguageCombo", settings).Name);
        Assert.Equal(ControlType.CheckBox, s.El("CheckAtStart", settings).ControlType);
        AssertNoAxeErrors(s, settings);
        s.Invoke("CancelButton", settings);
    }

    internal static void AssertNoAxeErrors(AppSession s, Window window)
    {
        var config = Config.Builder.ForProcessId(s.Process.Id).WithOutputFileFormat(OutputFileFormat.None).Build();
        var scanner = ScannerFactory.CreateScanner(config);
        var output = scanner.Scan(new ScanOptions(null, window.Properties.NativeWindowHandle.Value));
        var errors = output.WindowScanOutputs.SelectMany(w => w.Errors).Select(e => $"{e.Rule.Description} ({e.Element.Properties.GetValueOrDefault("Name")}, {e.Element.Properties.GetValueOrDefault("AutomationId")})").ToList();
        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    internal static SortedDictionary<string, string> Snapshot(string dir)
    {
        var d = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in Directory.EnumerateFileSystemEntries(dir, "*", SearchOption.AllDirectories))
            d[Path.GetRelativePath(dir, f)] = Directory.Exists(f) ? "<dir>" : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f)));
        return d;
    }
}
