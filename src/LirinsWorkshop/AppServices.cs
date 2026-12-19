using System.Reflection;
using System.Runtime.Versioning;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Install;
using LirinsWorkshop.Core.Mods;
using LirinsWorkshop.Core.Platform;
using LirinsWorkshop.Core.Settings;
using LirinsWorkshop.Core.Testing;
using LirinsWorkshop.Core.Updates;
using LirinsWorkshop.Speech;

namespace LirinsWorkshop;

/// <summary>Creates and holds the app's services. In test mode everything uses local sample data.</summary>
[SupportedOSPlatform("windows")]
public sealed class AppServices : IDisposable
{
    public bool TestMode { get; }
    public string? TestDataDir { get; }
    public AppPaths Paths { get; }
    public ISystemEnvironment Env { get; }
    public AppSettings Settings { get; set; }
    public AppState State { get; }
    public Announcer Announcer { get; }
    public Downloader Downloader { get; }
    public HttpClient Http { get; }
    public ReceiptStore Receipts { get; }
    public ModCatalog Catalog { get; }
    public InstallService Installer { get; }
    public IndexClient IndexClient { get; }
    public AppUpdater Updater { get; }
    public LocalPlanRunner PlanRunner { get; }
    public IProcessRunner Processes { get; }
    public string AppDir { get; } = AppContext.BaseDirectory;

    public static string Version
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
            return $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    public AppServices(string? testDataDir)
    {
        TestMode = testDataDir is not null;
        TestDataDir = testDataDir is null ? null : Path.GetFullPath(testDataDir);
        AppInfo.Version = Version;
        HttpMessageHandler? web = null;
        if (TestMode)
        {
            Paths = new AppPaths(Path.Combine(TestDataDir!, "LirinsWorkshop"));
            Env = new FakeEnvironment(TestDataDir!);
            web = new FakeWebHandler(Path.Combine(TestDataDir!, "web"));
            Announcer = Announcer.ForTests(Path.Combine(TestDataDir!, "speech.txt"));
            Processes = FakeProcessRunner.FromDataFolder(TestDataDir!);
        }
        else
        {
            Paths = AppPaths.Default();
            Env = new WindowsEnvironment();
            Announcer = Announcer.Create();
            Processes = new RealProcessRunner();
        }
        Paths.EnsureCreated();
        Core.Util.Log.Init(Paths.Logs);
        Settings = AppSettings.Load(Paths);
        State = AppState.Load(Paths);
        Announcer.Enabled = Settings.SpeakStatus;

        Downloader = new Downloader(web is null ? null : new NoDisposeHandler(web));
        Http = AllowListHandler.CreateClient(web is null ? null : new NoDisposeHandler(web));
        Receipts = new ReceiptStore(Paths);
        Catalog = new ModCatalog(Env, Receipts);
        PlanRunner = new LocalPlanRunner();
        Installer = new InstallService(Paths, Env, Downloader, Receipts, Processes, PlanRunner, AppDir, () => Settings);
        IndexClient = new IndexClient(Paths, Http, ReadBuiltInIndex);
        if (TestMode && File.Exists(Path.Combine(TestDataDir!, "builtin-index.json")))
            IndexClient = new IndexClient(Paths, Http, () => File.ReadAllText(Path.Combine(TestDataDir!, "builtin-index.json")));
        Updater = new AppUpdater(Paths, Downloader);
    }

    public static string? ReadBuiltInIndex()
    {
        using var s = typeof(AppServices).Assembly.GetManifestResourceStream("LirinsWorkshop.BuiltIn.index.json");
        if (s is null) return null;
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    public void SaveSettings() => Settings.Save(Paths);
    public void SaveState() => State.Save(Paths);

    public void Dispose()
    {
        Announcer.Dispose();
        Http.Dispose();
    }

    /// <summary>Lets several clients share one fake handler.</summary>
    private sealed class NoDisposeHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override void Dispose(bool disposing) { }
    }
}
