using System.Security.AccessControl;
using System.Security.Principal;
using LirinsWorkshop.Core.Install;
using LirinsWorkshop.Core.Mods;
using LirinsWorkshop.Core.Testing;
using LirinsWorkshop.Core.Util;
using Xunit;

namespace LirinsWorkshop.Core.Tests;

public class InstallTests
{
    private static ModEntry WithRelease(ModEntry e, string tag)
    {
        e.Newest = e.Index.Releases.First(r => r.Tag == tag);
        return e;
    }

    [Fact]
    public async Task ExtractInstallUpdateUninstall_LeavesFolderIdentical()
    {
        using var env = new TestEnv();
        var game = env.Sample.ExampleGame;
        var before = TestEnv.Snapshot(game);
        var svc = env.NewInstaller();

        // Install 1.0
        var e = WithRelease(env.Entry("example-access"), "v1.0");
        Assert.Equal(ModStatus.NotInstalledGameFound, e.Status);
        var r = await svc.InstallAsync(e, env.Index, new FakeUi(), default);
        Assert.True(r.Success, r.Message);
        Assert.Equal("example access 1.0", File.ReadAllText(Path.Combine(game, "Mods", "ExampleAccess.dll")));
        Assert.False(File.Exists(Path.Combine(game, "MelonLoader", "Latest.log")));
        Assert.False(Directory.Exists(Path.Combine(game, "MelonLoader", "Logs")));
        Assert.Equal("melonloader proxy 0.7.1", File.ReadAllText(Path.Combine(game, "version.dll")));
        Assert.Contains(r.Notes, n => n.Contains("first start", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(r.Notes, n => n.Contains("subtitles"));
        Assert.NotNull(r.Readme);
        var receipt = env.Receipts.Get("example-access")!;
        Assert.Equal("1.0", receipt.Version);
        var proxy = receipt.Files.Single(f => f.Path == "version.dll");
        Assert.True(proxy.Replaced);
        Assert.True(File.Exists(proxy.Backup));

        var installed = env.Entry("example-access");
        Assert.True(installed.Installed.Installed);
        Assert.Equal("1.0", installed.Installed.Version!.Display);
        Assert.Equal(ModStatus.UpdateAvailable, installed.Status);

        // The user changes a setting; it must survive the update and the uninstall.
        File.WriteAllText(Path.Combine(game, "UserData", "ExampleAccess.cfg"), "my settings");

        // Update to 1.1
        r = await svc.InstallAsync(installed, env.Index, new FakeUi(), default);
        Assert.True(r.Success, r.Message);
        Assert.Equal("example access 1.1", File.ReadAllText(Path.Combine(game, "Mods", "ExampleAccess.dll")));
        Assert.True(File.Exists(Path.Combine(game, "Mods", "NewPart.dll")));
        Assert.False(File.Exists(Path.Combine(game, "Mods", "OldPart.dll")));
        Assert.Equal("my settings", File.ReadAllText(Path.Combine(game, "UserData", "ExampleAccess.cfg")));
        receipt = env.Receipts.Get("example-access")!;
        Assert.Equal("1.1", receipt.Version);
        Assert.True(File.Exists(receipt.Files.Single(f => f.Path == "version.dll").Backup), "original backup kept through the update");
        Assert.Equal(ModStatus.Installed, env.Entry("example-access").Status);

        // Uninstall: everything back as before, except the file the user changed.
        File.WriteAllText(Path.Combine(game, "UserData", "ExampleAccess.cfg"), "default settings 1.0"); // user restores default
        var u = await svc.UninstallAsync(env.Entry("example-access"), new FakeUi(), default);
        Assert.True(u.Success, u.Message);
        Assert.Equal(before, TestEnv.Snapshot(game));
        Assert.Null(env.Receipts.Get("example-access"));
    }

    [Fact]
    public async Task Uninstall_KeepsFilesTheUserChanged()
    {
        using var env = new TestEnv();
        var svc = env.NewInstaller();
        var e = WithRelease(env.Entry("example-access"), "v1.1");
        Assert.True((await svc.InstallAsync(e, env.Index, new FakeUi(), default)).Success);
        var cfg = Path.Combine(env.Sample.ExampleGame, "UserData", "ExampleAccess.cfg");
        File.WriteAllText(cfg, "changed by user");
        var u = await svc.UninstallAsync(env.Entry("example-access"), new FakeUi(), default);
        Assert.True(u.Success);
        Assert.Equal("changed by user", File.ReadAllText(cfg));
        Assert.Single(u.Notes);
        Assert.Equal("original proxy of the game", File.ReadAllText(Path.Combine(env.Sample.ExampleGame, "version.dll")));
    }

    [Fact]
    public async Task FilesTypeWithMelonLoader_InstallsLoaderAndUninstallsCleanly()
    {
        using var env = new TestEnv();
        var game = env.Sample.MelonGame;
        var before = TestEnv.Snapshot(game);
        var svc = env.NewInstaller();
        var e = env.Entry("melon-mod");
        Assert.Equal(Games.StoreKind.Steam, e.Game!.Store);
        var r = await svc.InstallAsync(e, env.Index, new FakeUi(), default);
        Assert.True(r.Success, r.Message);
        Assert.Equal("melon mod 2.0", File.ReadAllText(Path.Combine(game, "Mods", "MelonMod.dll")));
        Assert.Equal("tolk x86", File.ReadAllText(Path.Combine(game, "Tolk.dll")));
        Assert.Equal("melonloader 0.5.4 x86 proxy", File.ReadAllText(Path.Combine(game, "version.dll")));
        Assert.True(Directory.Exists(Path.Combine(game, "Plugins")));
        var lr = env.Receipts.GetLoader(game)!;
        Assert.True(lr.InstalledByApp);
        Assert.Equal("x86", lr.Architecture);
        Assert.Contains("melon-mod", lr.UsedBy);
        Assert.Equal(Mods.ModStatus.Installed, env.Entry("melon-mod").Status);

        // MelonLoader writes files at its first start; they must not stop the clean removal.
        File.WriteAllText(Path.Combine(game, "MelonLoader", "Latest.log"), "runtime log");
        File.WriteAllText(Path.Combine(game, "UserData", "MelonPreferences.cfg"), "prefs");

        var u = await svc.UninstallAsync(env.Entry("melon-mod"), new FakeUi(), default);
        Assert.True(u.Success, u.Message);
        Assert.Equal(before, TestEnv.Snapshot(game));
        Assert.Null(env.Receipts.GetLoader(game));
    }

    [Fact]
    public async Task LoaderOfAnotherVersion_AsksBeforeReplacingWhenOtherModsUseIt()
    {
        using var env = new TestEnv();
        var game = env.Sample.MelonGame;
        Directory.CreateDirectory(Path.Combine(game, "MelonLoader"));
        File.WriteAllText(Path.Combine(game, "version.dll"), "another loader");
        Directory.CreateDirectory(Path.Combine(game, "Mods"));
        File.WriteAllText(Path.Combine(game, "Mods", "SomeoneElse.dll"), "other mod");
        var before = TestEnv.Snapshot(game);
        var ui = new FakeUi { YesNoAnswer = false };
        var r = await env.NewInstaller().InstallAsync(env.Entry("melon-mod"), env.Index, ui, default);
        Assert.True(r.Cancelled);
        Assert.Contains(ui.Questions, q => q.Contains("MelonLoader"));
        Assert.Equal(before, TestEnv.Snapshot(game));
    }

    [Fact]
    public async Task SilentSetup_InstallsAndIsCheckedByFiles()
    {
        using var env = new TestEnv();
        var svc = env.NewInstaller();
        var e = env.Entry("setup-mod");
        Assert.Equal(Games.StoreKind.Gog, e.Game!.Store);
        var r = await svc.InstallAsync(e, env.Index, new FakeUi(), default);
        Assert.True(r.Success, r.Message);
        Assert.Single(env.Processes.Runs);
        Assert.Contains("/S /D=" + env.Sample.SetupGame, env.Processes.Runs[0].args);
        Assert.Equal(ModStatus.Installed, env.Entry("setup-mod").Status);
        Assert.Equal("1.0", env.Receipts.Get("setup-mod")!.Version);
    }

    [Fact]
    public async Task SilentSetup_FailureCodeIsReported()
    {
        using var env = new TestEnv();
        var failing = new FakeProcessRunner((_, _) => 3);
        var r = await env.NewInstaller(failing).InstallAsync(env.Entry("setup-mod"), env.Index, new FakeUi(), default);
        Assert.False(r.Success);
        Assert.Contains("code 3", r.Message);
    }

    [Fact]
    public async Task SetupThatInstallsNothing_IsNotReportedAsSuccess()
    {
        using var env = new TestEnv();
        var nothing = new FakeProcessRunner((_, _) => 0);
        var r = await env.NewInstaller(nothing).InstallAsync(env.Entry("setup-mod"), env.Index, new FakeUi(), default);
        Assert.False(r.Success);
        Assert.Null(env.Receipts.Get("setup-mod"));
    }

    [Fact]
    public async Task ManualUninstallMethod_ShowsInstructions()
    {
        using var env = new TestEnv();
        var svc = env.NewInstaller();
        Assert.True((await svc.InstallAsync(env.Entry("setup-mod"), env.Index, new FakeUi(), default)).Success);
        var ui = new FakeUi();
        var u = await svc.UninstallAsync(env.Entry("setup-mod"), ui, default);
        Assert.False(u.Success);
        Assert.Contains(ui.Questions, q => q.Contains("own uninstaller"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(9)]
    public async Task FailureAtAnyCopyStep_UndoesEverything(int failAfter)
    {
        using var env = new TestEnv();
        var game = env.Sample.ExampleGame;
        var before = TestEnv.Snapshot(game);
        env.PlanRunner = new FailingPlanRunner(failAfter);
        var r = await env.NewInstaller().InstallAsync(env.Entry("example-access"), env.Index, new FakeUi(), default);
        Assert.False(r.Success);
        Assert.Equal(before, TestEnv.Snapshot(game));
        Assert.Null(env.Receipts.Get("example-access"));
        Assert.Empty(Directory.EnumerateFiles(env.AppPaths.Journals));
    }

    [Fact]
    public async Task FullDisk_IsReportedAndNothingChanges()
    {
        using var env = new TestEnv();
        var before = TestEnv.Snapshot(env.Sample.MelonGame);
        env.PlanRunner = new FailingPlanRunner(4, "diskfull");
        var r = await env.NewInstaller().InstallAsync(env.Entry("melon-mod"), env.Index, new FakeUi(), default);
        Assert.False(r.Success);
        Assert.Contains("disk is full", r.Message);
        Assert.Equal(before, TestEnv.Snapshot(env.Sample.MelonGame));
    }

    [Fact]
    public async Task CancelDuringDownload_ChangesNothing()
    {
        using var env = new TestEnv();
        var before = TestEnv.Snapshot(env.Sample.ExampleGame);
        using var cts = new CancellationTokenSource();
        var ui = new FakeUi();
        ui.OnStep = () => { if (ui.Steps.Last().StartsWith("Downloading")) cts.Cancel(); };
        var r = await env.NewInstaller().InstallAsync(env.Entry("example-access"), env.Index, ui, cts.Token);
        Assert.True(r.Cancelled);
        Assert.Equal(before, TestEnv.Snapshot(env.Sample.ExampleGame));
    }

    [Fact]
    public async Task CancelWhileUnpacking_ChangesNothing()
    {
        using var env = new TestEnv();
        var before = TestEnv.Snapshot(env.Sample.MelonGame);
        using var cts = new CancellationTokenSource();
        var ui = new FakeUi();
        ui.OnStep = () => { if (ui.Steps.Last().StartsWith("Unpacking")) cts.Cancel(); };
        var r = await env.NewInstaller().InstallAsync(env.Entry("melon-mod"), env.Index, ui, cts.Token);
        Assert.True(r.Cancelled);
        Assert.Equal(before, TestEnv.Snapshot(env.Sample.MelonGame));
    }

    [Fact]
    public async Task WrongSha256_DeletesDownloadAndStops()
    {
        using var env = new TestEnv();
        var e = env.Entry("example-access");
        e.Newest!.Assets.First(a => a.Name.EndsWith("1.1.zip")).Sha256 = new string('a', 64);
        var before = TestEnv.Snapshot(env.Sample.ExampleGame);
        var r = await env.NewInstaller().InstallAsync(e, env.Index, new FakeUi(), default);
        Assert.False(r.Success);
        Assert.Contains("damaged", r.Message);
        Assert.Empty(Directory.EnumerateFiles(env.AppPaths.Downloads, "*.zip", SearchOption.AllDirectories));
        Assert.Equal(before, TestEnv.Snapshot(env.Sample.ExampleGame));
    }

    [Fact]
    public async Task BrokenDownload_IsRejectedBySize()
    {
        using var env = new TestEnv();
        env.Web.Override = req => req.RequestUri!.AbsolutePath.EndsWith(".zip")
            ? new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[10]) }
            : null;
        var r = await env.NewInstaller().InstallAsync(env.Entry("example-access"), env.Index, new FakeUi(), default);
        Assert.False(r.Success);
        Assert.Contains("damaged", r.Message);
    }

    [Fact]
    public async Task NoInternet_DuringInstall_SaysSoAndChangesNothing()
    {
        using var env = new TestEnv();
        env.Web.Offline = true;
        var before = TestEnv.Snapshot(env.Sample.ExampleGame);
        var r = await env.NewInstaller().InstallAsync(env.Entry("example-access"), env.Index, new FakeUi(), default);
        Assert.False(r.Success);
        Assert.Contains("internet connection", r.Message);
        Assert.Equal(before, TestEnv.Snapshot(env.Sample.ExampleGame));
    }

    [Fact]
    public async Task UnsafeZip_IsRejected()
    {
        using var env = new TestEnv();
        var e = env.Entry("example-access");
        var asset = e.Newest!.Assets.First(a => a.Name == "ExampleAccess-1.1.zip");
        var file = Path.Combine(env.Sample.Web, "github.com", "Lirin111", "ExampleAccess", "releases", "download", "v1.1", "ExampleAccess-1.1.zip");
        File.Delete(file);
        using (var z = System.IO.Compression.ZipFile.Open(file, System.IO.Compression.ZipArchiveMode.Create))
        {
            using var s = z.CreateEntry("../../evil.dll").Open();
            s.Write("evil"u8);
        }
        asset.Size = new FileInfo(file).Length;
        asset.Sha256 = FileUtil.Sha256File(file);
        var r = await env.NewInstaller().InstallAsync(e, env.Index, new FakeUi(), default);
        Assert.False(r.Success);
        Assert.Contains("unsafe", r.Message);
        Assert.False(File.Exists(Path.Combine(env.Sample.Root, "Steam", "evil.dll")));
    }

    [Fact]
    public async Task GameRunning_AsksTryAgainOrCancel_NeverEndsTheProcess()
    {
        using var env = new TestEnv();
        env.Env.Processes.Add("ExampleGame");
        var ui = new FakeUi();
        ui.RetryAnswers.Enqueue(false);
        var r = await env.NewInstaller().InstallAsync(env.Entry("example-access"), env.Index, ui, default);
        Assert.True(r.Cancelled);
        Assert.Contains(ui.Questions, q => q.Contains("Example Game is running"));
        Assert.Contains("ExampleGame", env.Env.Processes);

        // The user closes the game and chooses Try again.
        var ui2 = new FakeUi();
        ui2.RetryAnswers.Enqueue(true);
        ui2.OnStep = () => env.Env.Processes.Clear();
        env.Env.Processes.Add("ExampleGame");
        var r2 = await env.NewInstaller().InstallAsync(env.Entry("example-access"), env.Index, ui2, default);
        Assert.True(r2.Success, r2.Message);
    }

    [Fact]
    public async Task FolderNotWritable_WithoutHelper_ChangesNothing()
    {
        using var env = new TestEnv();
        var game = env.Sample.ExampleGame;
        var before = TestEnv.Snapshot(game);
        var di = new DirectoryInfo(game);
        var sec = di.GetAccessControl();
        var me = WindowsIdentity.GetCurrent().User!;
        var rule = new FileSystemAccessRule(me, FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories | FileSystemRights.WriteData,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Deny);
        sec.AddAccessRule(rule);
        di.SetAccessControl(sec);
        try
        {
            Assert.False(FileUtil.CanWriteTo(game));
            var r = await env.NewInstaller().InstallAsync(env.Entry("example-access"), env.Index, new FakeUi(), default);
            Assert.False(r.Success);
            Assert.Contains("may not write", r.Message);
        }
        finally
        {
            sec.RemoveAccessRule(rule);
            di.SetAccessControl(sec);
        }
        Assert.Equal(before, TestEnv.Snapshot(game));
    }

    [Fact]
    public async Task ElevatedHelperPath_RunsTheSamePlan()
    {
        using var env = new TestEnv();
        string? jobRan = null;
        env.Plans.Elevated = (plan, journal, ct) =>
        {
            // Simulate the helper: write the job like the app does and run it like the elevated process does.
            var job = ElevatedJob.Write(env.AppPaths, plan, journal);
            jobRan = job;
            int code = ElevatedJob.Run(job);
            var result = Core.Util.Json.ReadFile<TransactionResult>(Path.ChangeExtension(job, ".result.json"))!;
            Assert.Equal(result.Success ? 0 : 1, code);
            return Task.FromResult(result);
        };
        var plan = new FilePlan
        {
            GameDir = env.Sample.ExampleGame, BackupDir = Path.Combine(env.AppPaths.Backups, "x"), AllowedSourceRoots = [env.AppPaths.Root],
        };
        var src = Path.Combine(env.AppPaths.Temp, "a.txt");
        File.WriteAllText(src, "hello");
        plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Write, Source = src, Target = "Mods/a.txt" });
        var res = await env.Plans.RunAsync(plan, Path.Combine(env.AppPaths.Journals, "j.json"), elevated: true, null, default);
        Assert.True(res.Success, res.Error);
        Assert.NotNull(jobRan);
        Assert.Equal("hello", File.ReadAllText(Path.Combine(env.Sample.ExampleGame, "Mods", "a.txt")));
    }

    [Fact]
    public void ElevatedJob_RejectsJobsOutsideTheJobsFolderAndForeignSources()
    {
        using var env = new TestEnv();
        var outside = Path.Combine(env.Root, Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(outside, "{}");
        Assert.Equal(2, ElevatedJob.Run(outside));

        var plan = new FilePlan { GameDir = env.Sample.ExampleGame, BackupDir = Path.Combine(env.AppPaths.Backups, "y"), AllowedSourceRoots = [@"C:\"] };
        plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Write, Source = @"C:\Windows\win.ini", Target = "win.ini" });
        var job = ElevatedJob.Write(env.AppPaths, plan, Path.Combine(env.AppPaths.Journals, "k.json"));
        Assert.Equal(2, ElevatedJob.Run(job));
        Assert.False(File.Exists(Path.Combine(env.Sample.ExampleGame, "win.ini")));
    }

    [Fact]
    public void InterruptedInstallation_IsUndoneAtNextStart()
    {
        using var env = new TestEnv();
        var game = env.Sample.ExampleGame;
        var before = TestEnv.Snapshot(game);
        // Simulate a crash: run part of a plan, keep its journal, then recover.
        var src = Path.Combine(env.AppPaths.Temp, "b.txt");
        File.WriteAllText(src, "new");
        var journal = new PlanExecutor.Journal { GameDir = game, BackupDir = Path.Combine(env.AppPaths.Backups, "crash") };
        Directory.CreateDirectory(journal.BackupDir);
        var backup = Path.Combine(journal.BackupDir, "version.dll");
        File.Copy(Path.Combine(game, "version.dll"), backup);
        journal.Entries.Add(new JournalEntry { Kind = JournalKind.ReplacedFile, Target = "version.dll", Backup = backup });
        File.WriteAllText(Path.Combine(game, "version.dll"), "half written");
        journal.Entries.Add(new JournalEntry { Kind = JournalKind.CreatedDir, Target = "Mods" });
        Directory.CreateDirectory(Path.Combine(game, "Mods"));
        journal.Entries.Add(new JournalEntry { Kind = JournalKind.AddedFile, Target = "Mods/x.dll" });
        File.WriteAllText(Path.Combine(game, "Mods", "x.dll"), "x");
        Core.Util.Json.WriteFileAtomic(Path.Combine(env.AppPaths.Journals, "crash.json"), journal);

        Assert.Equal(1, PlanExecutor.RecoverInterrupted(env.AppPaths.Journals));
        Assert.Equal(before, TestEnv.Snapshot(game));
        Assert.Empty(Directory.EnumerateFiles(env.AppPaths.Journals));
    }

    [Fact]
    public async Task GameBeingUpdated_IsNotInstalledTo()
    {
        using var env = new TestEnv();
        var e = env.Entry("updating-mod");
        Assert.Equal(ModStatus.GameUpdating, e.Status);
        var r = await env.NewInstaller().InstallAsync(e, env.Index, new FakeUi(), default);
        Assert.False(r.Success);
        Assert.Contains("Steam is downloading or updating", r.Message);
    }

    [Fact]
    public async Task EpicGame_IsFoundAndInstalled()
    {
        using var env = new TestEnv();
        var e = env.Entry("epic-mod");
        Assert.Equal(Games.StoreKind.Epic, e.Game!.Store);
        var r = await env.NewInstaller().InstallAsync(e, env.Index, new FakeUi(), default);
        Assert.True(r.Success, r.Message);
        Assert.True(File.Exists(Path.Combine(env.Sample.EpicGame, "Mods", "EpicMod.dll")));
    }

    [Fact]
    public async Task ModInstalledByHand_IsDetectedAsVersionUnknownAndOffersUpdate()
    {
        using var env = new TestEnv();
        var mods = Path.Combine(env.Sample.ExampleGame, "Mods");
        Directory.CreateDirectory(mods);
        File.WriteAllText(Path.Combine(mods, "ExampleAccess.dll"), "installed by hand");
        var e = env.Entry("example-access");
        Assert.Equal(ModStatus.InstalledVersionUnknown, e.Status);
        Assert.True(e.UpdateAvailable);
        Assert.False(env.NewInstaller().CanUninstall(e));
        await Task.CompletedTask;
    }
}
