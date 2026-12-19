using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Core.Testing;
using LirinsWorkshop.Ui;
using Xunit;

namespace LirinsWorkshop.UITests;

/// <summary>Tab order checked inside the process (no key presses): the order WinForms uses for Tab.</summary>
public class TabOrderTests
{
    private static List<string> FocusOrder(Control root)
    {
        var list = new List<string>();
        void Walk(Control c)
        {
            foreach (var child in c.Controls.Cast<Control>().OrderBy(x => x.TabIndex))
            {
                bool focusable = child.TabStop && child is not Label && child is not Panel && child is not TableLayoutPanel && child is not FlowLayoutPanel;
                if (focusable) list.Add(child.Name);
                if (child.HasChildren && child is not ListView && child is not ComboBox) Walk(child);
            }
        }
        Walk(root);
        return list;
    }

    private static void RunSta(Action a)
    {
        Exception? err = null;
        var t = new Thread(() => { try { a(); } catch (Exception e) { err = e; } });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (err is not null) throw new Exception("STA test failed", err);
    }

    [Fact]
    public void MainWindowTabOrderMatchesTheSpecification()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lw-tab", Guid.NewGuid().ToString("N")[..8]);
        var sample = SampleData.Create(dir);
        try
        {
            RunSta(() =>
            {
                BaseForm.TestMode = true;
                L.SetLanguage("en");
                using var services = new AppServices(dir);
                var index = IndexClient.TryParse(File.ReadAllText(sample.IndexFile))!;
                using var form = new MainForm(services, index, IndexOrigin.Published);
                Assert.Equal(
                    ["ShowCombo", "SearchBox", "ModList", "DetailsBox", "MainButton", "DownloadButton", "PlayButton", "ManualButton", "UninstallButton",
                     "ChooseFolderButton", "StorePageButton", "ModPageButton", "UpdateAllButton", "CheckButton", "SettingsButton", "HelpButton", "StatusBox"],
                    FocusOrder(form));
            });
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Fact]
    public void LabelsComeDirectlyBeforeTheirFields()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lw-tab", Guid.NewGuid().ToString("N")[..8]);
        var sample = SampleData.Create(dir);
        try
        {
            RunSta(() =>
            {
                BaseForm.TestMode = true;
                using var services = new AppServices(dir);
                using var form = new MainForm(services, IndexClient.TryParse(File.ReadAllText(sample.IndexFile))!, IndexOrigin.Published);
                var all = new List<Control>();
                void Walk(Control c) { foreach (var ch in c.Controls.Cast<Control>().OrderBy(x => x.TabIndex)) { all.Add(ch); if (ch is not ListView and not ComboBox) Walk(ch); } }
                Walk(form);
                foreach (var (label, field) in new[] { ("ShowLabel", "ShowCombo"), ("SearchLabel", "SearchBox"), ("ModsLabel", "ModList"), ("DetailsLabel", "DetailsBox"), ("StatusLabel", "StatusBox") })
                {
                    int li = all.FindIndex(c => c.Name == label), fi = all.FindIndex(c => c.Name == field);
                    Assert.True(li >= 0 && fi == li + 1, $"{label} must come right before {field}");
                }
            });
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Fact]
    public void FilterChoices()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lw-tab", Guid.NewGuid().ToString("N")[..8]);
        SampleData.Create(dir);
        try
        {
            var env = new Core.Platform.FakeEnvironment(dir);
            var paths = new Core.Settings.AppPaths(Path.Combine(dir, "LirinsWorkshop"));
            var cat = new Core.Mods.ModCatalog(env, new Core.Mods.ReceiptStore(paths));
            var index = IndexClient.TryParse(File.ReadAllText(Path.Combine(dir, "builtin-index.json")))!;
            var entries = cat.Build(index, new Core.Settings.AppSettings(), new Core.Settings.AppState { NewModIds = ["melon-mod"] });
            string[] Names(ModFilter f, string q = "") => entries.Where(e => MainForm.Matches(e, f, q)).Select(e => e.Id).OrderBy(x => x).ToArray();
            Assert.Equal(8, Names(ModFilter.All).Length);
            Assert.Equal(["epic-mod", "example-access", "melon-mod", "setup-mod", "updating-mod"], Names(ModFilter.InstalledGames));
            Assert.Equal(["manual-mod", "not-found-mod", "too-new-mod"], Names(ModFilter.GamesNotInstalled));
            Assert.Empty(Names(ModFilter.InstalledMods));
            Assert.Empty(Names(ModFilter.Updates));
            Assert.Equal(["melon-mod"], Names(ModFilter.New));
            Assert.Equal(["melon-mod"], Names(ModFilter.All, "ŻÓŁĆ"));
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }
}
