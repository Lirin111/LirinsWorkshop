using System.Runtime.Versioning;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Install;
using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Core.Util;
using LirinsWorkshop.Ui;

namespace LirinsWorkshop;

[SupportedOSPlatform("windows")]
public static class Program
{
    /// <summary>Also used by the installer (AppMutex) to see whether the app is running.</summary>
    public const string MutexName = "LirinsWorkshop_AppMutex_7D3B";
    private const string ActivateEventName = "LirinsWorkshop_Activate_7D3B";

    private static Mutex? _mutex;

    /// <summary>Before a self-update starts its setup: the setup waits for this mutex, so let it go first.</summary>
    public static void ReleaseSingleInstanceMutex()
    {
        try { _mutex?.ReleaseMutex(); } catch (ApplicationException) { }
        _mutex?.Dispose();
        _mutex = null;
    }

    [STAThread]
    private static int Main(string[] args)
    {
        // Elevated helper: copy files for a game folder that needs administrator rights, then exit.
        int ej = Array.IndexOf(args, ElevatedJob.Argument);
        if (ej >= 0 && ej + 1 < args.Length)
        {
            var jobsDir = Path.GetDirectoryName(Path.GetFullPath(args[ej + 1]));
            if (jobsDir is not null) Log.Init(Path.Combine(Path.GetDirectoryName(jobsDir)!, "logs"));
            return ElevatedJob.Run(args[ej + 1]);
        }

        // Developer tool: create the invented sample environment used by --test-mode and the interface tests.
        int ms = Array.IndexOf(args, "--make-sample");
        if (ms >= 0 && ms + 1 < args.Length)
        {
            Core.Testing.SampleData.Create(args[ms + 1]);
            return 0;
        }

        string? testDir = null;
        int tm = Array.IndexOf(args, "--test-mode");
        if (tm >= 0 && tm + 1 < args.Length) testDir = args[tm + 1];

        using var mutex = new Mutex(true, testDir is null ? MutexName : MutexName + "_test_" + Environment.ProcessId, out bool first);
        _mutex = mutex;
        if (!first)
        {
            // Another copy runs: ask it to come to the front (the user just started the app) and quit.
            try { using var ev = EventWaitHandle.OpenExisting(ActivateEventName); ev.Set(); } catch (WaitHandleCannotBeOpenedException) { }
            return 0;
        }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        BaseForm.TestMode = testDir is not null;
        BaseForm.Interactive = testDir is not null && Environment.GetEnvironmentVariable("LW_TEST_INTERACTIVE") == "1";

        using var services = new AppServices(testDir);
        L.SetLanguage(L.ResolveLanguage(services.Settings.Language));
        Log.Info($"Lirin's Workshop {AppServices.Version} starting{(services.TestMode ? " in test mode" : "")}, language {L.Culture.Name}, screen reader {services.Announcer.ScreenReaderName ?? "none"}");
        if (services.TestMode)
        {
            Dialogs.DialogLogFile = Path.Combine(services.TestDataDir!, "dialogs.txt");
            GameLauncher.TestLogFile = Path.Combine(services.TestDataDir!, "opened.txt");
            BaseForm.FocusLogFile = Path.Combine(services.TestDataDir!, "focus.txt");
        }
        else services.PlanRunner.Elevated = new ElevatedRunner(services).RunAsync;

        var hashCache = Path.Combine(services.Paths.Cache, "hashes.json");
        FileUtil.LoadHashCache(hashCache);

        // An installation interrupted by a crash or power loss is undone before anything else.
        int recovered = PlanExecutor.RecoverInterrupted(services.Paths.Journals);

        var index = services.IndexClient.LoadOffline(out var origin);
        if (index is null)
        {
            Log.Error("No index available at all");
            index = new IndexFile { Generated = DateTimeOffset.MinValue };
        }

        Application.ThreadException += (_, e) => Log.Error("Unhandled interface error", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Error("Unhandled error", e.ExceptionObject as Exception);

        var form = new MainForm(services, index, origin);
        if (recovered > 0) form.Shown += (_, _) => form.SetStatus(L.T("MsgRecoveredInstall"), speak: true);
        using var activate = testDir is null ? new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName) : null;
        if (activate is not null)
        {
            var t = new Thread(() =>
            {
                while (activate.WaitOne())
                {
                    try
                    {
                        form.BeginInvoke(() =>
                        {
                            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
                            form.Activate();
                        });
                    }
                    catch (InvalidOperationException) { return; }
                }
            }) { IsBackground = true, Name = "ActivateListener" };
            t.Start();
        }
        Application.Run(form);
        services.SaveState();
        FileUtil.SaveHashCache(hashCache);
        return 0;
    }
}
