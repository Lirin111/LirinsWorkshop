using System.Diagnostics;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Conditions;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;
using LirinsWorkshop.Core.Testing;
using Xunit;

namespace LirinsWorkshop.UITests;

/// <summary>
/// Starts Lirin's Workshop in --test-mode with fresh invented data. The app opens off screen, never takes focus,
/// writes speech to speech.txt instead of speaking, and uses no network, registry or Tolk.
/// The tests talk to it only through UI Automation patterns, never with real key presses.
/// </summary>
public sealed class AppSession : IDisposable
{
    public string DataDir { get; }
    public SampleData.Paths Sample { get; }
    public Process Process { get; }
    public UIA3Automation Automation { get; } = new();
    public Window Main { get; }
    public ConditionFactory Cf => Automation.ConditionFactory;

    public static string ExePath
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "LirinsWorkshop.slnx"))) dir = dir.Parent;
            var cfg = AppContext.BaseDirectory.Contains(@"\Release\") ? "Release" : "Debug";
            return Path.Combine(dir!.FullName, "src", "LirinsWorkshop", "bin", cfg, "net10.0-windows", "win-x64", "LirinsWorkshop.exe");
        }
    }

    public AppSession(string language = "en", Action<SampleData.Paths>? prepare = null, bool interactive = false)
    {
        DataDir = Path.Combine(Path.GetTempPath(), "lw-ui", Guid.NewGuid().ToString("N")[..10]);
        Sample = SampleData.Create(DataDir);
        Directory.CreateDirectory(Path.Combine(DataDir, "LirinsWorkshop"));
        File.WriteAllText(Path.Combine(DataDir, "LirinsWorkshop", "settings.json"), $$"""{ "language": "{{language}}" }""");
        prepare?.Invoke(Sample);
        var psi = new ProcessStartInfo(ExePath, $"--test-mode \"{DataDir}\"") { UseShellExecute = false };
        // Interactive test windows may take focus; only the keyboard tests on the build machine ask for that.
        psi.Environment["LW_TEST_INTERACTIVE"] = interactive ? "1" : "0";
        Process = Process.Start(psi)!;
        Main = WaitFor(() => FindWindow("MainForm"), TimeSpan.FromSeconds(30)) ?? throw new TimeoutException("Main window did not appear");
        WaitForStatusNot("Checking");
    }

    public Window? FindWindow(string automationId)
    {
        // Owned windows (dialogs) appear under their owner window in UI Automation, not under the desktop.
        var desktop = Automation.GetDesktop();
        var cond = Cf.ByProcessId(Process.Id).And(Cf.ByAutomationId(automationId));
        var el = desktop.FindFirstChild(cond);
        if (el is null)
        {
            foreach (var top in desktop.FindAllChildren(Cf.ByProcessId(Process.Id)))
            {
                el = top.FindFirstDescendant(cond.And(Cf.ByControlType(FlaUI.Core.Definitions.ControlType.Window)));
                if (el is not null) break;
            }
        }
        return el?.AsWindow();
    }

    public static T? WaitFor<T>(Func<T?> f, TimeSpan timeout) where T : class
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            try { var r = f(); if (r is not null) return r; } catch (Exception) { }
            Thread.Sleep(150);
        }
        return null;
    }

    public static void WaitUntil(Func<bool> f, TimeSpan timeout, string what)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            try { if (f()) return; } catch (Exception) { }
            Thread.Sleep(150);
        }
        Assert.Fail("Timed out waiting for " + what);
    }

    public AutomationElement El(string automationId, AutomationElement? root = null) =>
        WaitFor(() => (root ?? Main).FindFirstDescendant(Cf.ByAutomationId(automationId)), TimeSpan.FromSeconds(10))
        ?? throw new InvalidOperationException("Element not found: " + automationId);

    public AutomationElement? TryEl(string automationId, AutomationElement? root = null) =>
        (root ?? Main).FindFirstDescendant(Cf.ByAutomationId(automationId));

    public string Status => El("StatusBox").AsTextBox().Text;

    public void WaitForStatusNot(string part) =>
        WaitUntil(() => !Status.Contains(part, StringComparison.OrdinalIgnoreCase) && Status.Length > 0, TimeSpan.FromSeconds(30), "status without " + part);

    public string[] Speech => File.Exists(Path.Combine(DataDir, "speech.txt"))
        ? File.ReadAllLines(Path.Combine(DataDir, "speech.txt")).Select(l => l.Trim('﻿')).Where(l => l.Length > 0).ToArray()
        : [];

    public AutomationElement ModList => El("ModList");

    public AutomationElement[] Rows => ModList.FindAllChildren(Cf.ByControlType(ControlType.ListItem).Or(Cf.ByControlType(ControlType.DataItem)));

    public AutomationElement Row(string name) =>
        WaitFor(() => Rows.FirstOrDefault(r => r.Name == name), TimeSpan.FromSeconds(10)) ?? throw new InvalidOperationException("Row not found: " + name);

    public void Select(string modName)
    {
        Row(modName).Patterns.SelectionItem.Pattern.Select();
        WaitUntil(() => El("DetailsBox").AsTextBox().Text.StartsWith(modName), TimeSpan.FromSeconds(5), "details of " + modName);
    }

    /// <summary>Hidden WinForms controls are not in the UI Automation control view, so a control that is found is shown.</summary>
    public bool IsShown(string automationId) => TryEl(automationId) is not null;

    public void Invoke(string automationId, AutomationElement? root = null) => El(automationId, root).Patterns.Invoke.Pattern.Invoke();

    public void Dispose()
    {
        try { if (!Process.HasExited) { Process.Kill(); Process.WaitForExit(5000); } } catch (Exception) { }
        Automation.Dispose();
        if (Environment.GetEnvironmentVariable("LW_KEEP_UI_DATA") != "1") try { Directory.Delete(DataDir, true); } catch (Exception) { }
    }
}
