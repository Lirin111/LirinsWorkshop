using System.Security.Cryptography;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Install;
using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Core.Mods;
using LirinsWorkshop.Core.Platform;
using LirinsWorkshop.Core.Settings;
using LirinsWorkshop.Core.Testing;
using LirinsWorkshop.Core.Util;
using Xunit;

[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]

namespace LirinsWorkshop.Core.Tests;

/// <summary>A complete invented environment in a temp folder, with the real install engine wired to fakes.</summary>
public sealed class TestEnv : IDisposable
{
    public string Root { get; }
    public SampleData.Paths Sample { get; }
    public FakeEnvironment Env { get; }
    public FakeWebHandler Web { get; }
    public AppPaths AppPaths { get; }
    public AppSettings Settings { get; } = new();
    public AppState State { get; } = new();
    public ReceiptStore Receipts { get; }
    public ModCatalog Catalog { get; }
    public Downloader Downloader { get; }
    public LocalPlanRunner Plans { get; } = new();
    public IPlanRunner PlanRunner { get; set; }
    public FakeProcessRunner Processes { get; }
    public string Redist { get; }
    public IndexFile Index { get; }

    public TestEnv()
    {
        L.SetLanguage("en");
        Root = Path.Combine(Path.GetTempPath(), "lw-tests", Guid.NewGuid().ToString("N")[..10]);
        Sample = SampleData.Create(Root);
        Env = new FakeEnvironment(Root);
        Web = new FakeWebHandler(Sample.Web);
        AppPaths = new AppPaths(Path.Combine(Root, "LirinsWorkshop"));
        AppPaths.EnsureCreated();
        Log.Init(AppPaths.Logs);
        Receipts = new ReceiptStore(AppPaths);
        Catalog = new ModCatalog(Env, Receipts);
        Downloader = new Downloader(Web);
        PlanRunner = Plans;
        Processes = FakeProcessRunner.FromDataFolder(Root);
        Redist = Path.Combine(Root, "redist");
        Directory.CreateDirectory(Redist);
        File.WriteAllText(Path.Combine(Redist, "nvdaControllerClient64.dll"), "nvda64 from app");
        Index = IndexClient.TryParse(File.ReadAllText(Sample.IndexFile))!;
    }

    public InstallService NewInstaller(IProcessRunner? processes = null) =>
        new(AppPaths, Env, Downloader, Receipts, processes ?? Processes, new RunnerProxy(this), Redist, () => Settings);

    private sealed class RunnerProxy(TestEnv env) : IPlanRunner
    {
        public Task<TransactionResult> RunAsync(FilePlan plan, string journalPath, bool elevated, IProgress<double>? progress, CancellationToken ct) =>
            env.PlanRunner.RunAsync(plan, journalPath, elevated, progress, ct);
    }

    public ModEntry Entry(string id) => Catalog.BuildOne(Index.FindMod(id)!, Settings, State);

    /// <summary>Path → sha256 of every file, plus every folder, for byte-for-byte comparison.</summary>
    public static SortedDictionary<string, string> Snapshot(string dir)
    {
        var d = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in Directory.EnumerateFileSystemEntries(dir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(dir, f);
            d[rel] = Directory.Exists(f) ? "<dir>" : Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)));
        }
        return d;
    }

    public void Dispose()
    {
        try { Directory.Delete(Root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

/// <summary>Answers the install engine's questions automatically and records what it was told.</summary>
public sealed class FakeUi : IInstallUi
{
    public List<string> Steps { get; } = [];
    public List<string> Questions { get; } = [];
    public Queue<bool> RetryAnswers { get; } = new();
    public bool YesNoAnswer { get; set; } = true;
    public int ButtonsAnswer { get; set; } = 1;
    public Action? OnStep { get; set; }

    public void Step(string text) { Steps.Add(text); OnStep?.Invoke(); }
    public void Progress(double fraction) { }
    public void SetCancelable(bool canCancel) { }
    public Task<bool> AskRetryAsync(string message) { Questions.Add(message); return Task.FromResult(RetryAnswers.Count > 0 && RetryAnswers.Dequeue()); }
    public Task<bool> AskYesNoAsync(string message, bool defaultYes) { Questions.Add(message); return Task.FromResult(YesNoAnswer); }
    public Task<int> AskButtonsAsync(string message, IReadOnlyList<string> buttons, int defaultIndex, int cancelIndex) { Questions.Add(message); return Task.FromResult(ButtonsAnswer); }
    public Task InformAsync(string message) { Questions.Add(message); return Task.CompletedTask; }
    public void RestoreAfterExternalProgram() { }
    public void OpenUrl(string url) { Questions.Add("open " + url); }
}

/// <summary>
/// Plan runner that really executes the first operations of a plan, then fails (a copy whose source is missing),
/// so that the executor must undo everything. errorKind can make the failure look like a full disk.
/// </summary>
public sealed class FailingPlanRunner(int failAfterOps, string? errorKind = null) : IPlanRunner
{
    public int TotalOps { get; private set; }

    public async Task<TransactionResult> RunAsync(FilePlan plan, string journalPath, bool elevated, IProgress<double>? progress, CancellationToken ct)
    {
        TotalOps = plan.Ops.Count;
        var partial = new FilePlan { GameDir = plan.GameDir, BackupDir = plan.BackupDir, AllowedSourceRoots = plan.AllowedSourceRoots, Ops = plan.Ops.Take(failAfterOps).ToList() };
        partial.Ops.Add(new PlanOp { Kind = PlanOpKind.Write, Target = "zz-fail/fail.bin", Source = Path.Combine(plan.AllowedSourceRoots[0], "missing-" + Guid.NewGuid().ToString("N")) });
        var r = await Task.Run(() => PlanExecutor.Execute(partial, journalPath, null, ct));
        if (errorKind is not null) r.ErrorKind = errorKind;
        return r;
    }
}
