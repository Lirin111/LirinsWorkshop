using System.Diagnostics;
using FlaUI.Core.AutomationElements;
using FlaUI.UIA3;
using Xunit;

namespace LirinsWorkshop.UITests;

/// <summary>
/// Runs only in .github/workflows/installer-test.yml (LW_E2E=1), after the older published setup was installed:
/// starts the real app, accepts the update dialog, and checks that the newer version replaced it and started again.
/// </summary>
public class SelfUpdateEndToEndTests
{
    public static bool Enabled => Environment.GetEnvironmentVariable("LW_E2E") == "1";

    private static string Exe => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "LirinsWorkshop", "LirinsWorkshop.exe");

    private static string Ver(string tag) => tag.TrimStart('v', 'V');

    private static string InstalledVersion()
    {
        var v = FileVersionInfo.GetVersionInfo(Exe);
        return $"{v.FileMajorPart}.{v.FileMinorPart}.{v.FileBuildPart}";
    }

    [Fact(SkipUnless = nameof(Enabled), Skip = "Runs only on the installer test runner")]
    public void UpdatesItselfFromOnePublishedVersionToTheNext()
    {
        var from = Ver(Environment.GetEnvironmentVariable("LW_E2E_FROM")!);
        var to = Ver(Environment.GetEnvironmentVariable("LW_E2E_TO")!);
        Assert.Equal(from, InstalledVersion());

        using var automation = new UIA3Automation();
        var cf = automation.ConditionFactory;
        var first = Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(Exe)! })!;

        Window? FindWindow(int pid, string id)
        {
            foreach (var top in automation.GetDesktop().FindAllChildren(cf.ByProcessId(pid)))
            {
                if (top.AutomationId == id) return top.AsWindow();
                var inner = top.FindFirstDescendant(cf.ByAutomationId(id).And(cf.ByControlType(FlaUI.Core.Definitions.ControlType.Window)));
                if (inner is not null) return inner.AsWindow();
            }
            return null;
        }

        // The app checks the online list in the background, then shows the update dialog.
        var dialog = AppSession.WaitFor(() => FindWindow(first.Id, "UpdateForm"), TimeSpan.FromMinutes(3))
                     ?? throw new TimeoutException("The update dialog did not appear");
        var text = dialog.FindFirstDescendant(cf.ByAutomationId("ChangesBox")).AsTextBox().Text;
        // Older versions showed "1.0" for "1.0.0", so compare the numbers, not the exact text.
        var m = System.Text.RegularExpressions.Regex.Match(text, @"Lirin's Workshop ([0-9][0-9.]*) is available\. You have ([0-9][0-9.]*)\.");
        Assert.True(m.Success, "Unexpected dialog text: " + text);
        Assert.Equal(Core.Versioning.ModVersion.Parse(to), Core.Versioning.ModVersion.Parse(m.Groups[1].Value));
        Assert.Equal(Core.Versioning.ModVersion.Parse(from), Core.Versioning.ModVersion.Parse(m.Groups[2].Value));
        dialog.FindFirstDescendant(cf.ByAutomationId("UpdateNowButton")).Patterns.Invoke.Pattern.Invoke();

        // The app downloads and checks the setup, starts it and closes; the setup replaces it and starts it again.
        Assert.True(first.WaitForExit(TimeSpan.FromMinutes(5)), "The old version did not close for the update");
        AppSession.WaitUntil(() => InstalledVersion() == to, TimeSpan.FromMinutes(5), $"version {to} installed");
        var second = AppSession.WaitFor(() => Process.GetProcessesByName("LirinsWorkshop").FirstOrDefault(), TimeSpan.FromMinutes(2))
                     ?? throw new TimeoutException("The new version was not started again");
        var main = AppSession.WaitFor(() => FindWindow(second.Id, "MainForm"), TimeSpan.FromMinutes(1))!;
        Assert.Contains(to, main.Title);
        var status = main.FindFirstDescendant(cf.ByAutomationId("StatusBox")).AsTextBox();
        AppSession.WaitUntil(() => status.Text.Contains("Updated to " + to) || File.ReadAllText(LatestLog()).Contains("Status: Updated to " + to),
            TimeSpan.FromMinutes(2), "the message Updated to " + to);
        second.Kill();
    }

    private static string LatestLog() =>
        Directory.EnumerateFiles(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LirinsWorkshop", "logs"), "*.log")
            .OrderByDescending(File.GetLastWriteTimeUtc).First();
}
