using System.Diagnostics;
using System.ComponentModel;

namespace LirinsWorkshop.Core.Install;

/// <summary>What the install engine needs from the interface: progress and questions.</summary>
public interface IInstallUi
{
    /// <summary>A new step. Shown in the progress dialog and spoken once.</summary>
    void Step(string text);
    /// <summary>Download progress 0..1.</summary>
    void Progress(double fraction);
    void SetCancelable(bool canCancel);
    /// <summary>Returns true for Try again, false for Cancel.</summary>
    Task<bool> AskRetryAsync(string message);
    Task<bool> AskYesNoAsync(string message, bool defaultYes);
    /// <summary>Shows buttons; returns the index chosen, or cancelIndex for Escape.</summary>
    Task<int> AskButtonsAsync(string message, IReadOnlyList<string> buttons, int defaultIndex, int cancelIndex);
    Task InformAsync(string message);
    /// <summary>Called after an external setup window closed: bring the app back to the front.</summary>
    void RestoreAfterExternalProgram();
    void OpenUrl(string url);
}

/// <summary>Starts setup programs and uninstallers.</summary>
public interface IProcessRunner
{
    /// <summary>Runs a program and waits for it. Returns the exit code, or null when the user refused the administrator prompt.</summary>
    Task<int?> RunAsync(string file, string arguments, string workingDirectory, bool elevate, CancellationToken ct);
}

/// <summary>Runs a file plan, either in this process or in the elevated helper.</summary>
public interface IPlanRunner
{
    Task<TransactionResult> RunAsync(FilePlan plan, string journalPath, bool elevated, IProgress<double>? progress, CancellationToken ct);
}

public sealed class LocalPlanRunner : IPlanRunner
{
    /// <summary>Optional: runs plans that need administrator rights (set by the interface).</summary>
    public Func<FilePlan, string, CancellationToken, Task<TransactionResult>>? Elevated { get; set; }

    public Task<TransactionResult> RunAsync(FilePlan plan, string journalPath, bool elevated, IProgress<double>? progress, CancellationToken ct)
    {
        if (elevated)
        {
            if (Elevated is null)
                return Task.FromResult(new TransactionResult { GameDir = plan.GameDir, Success = false, ErrorKind = "access", Error = "The game folder is not writable." });
            return Elevated(plan, journalPath, ct);
        }
        return Task.Run(() => PlanExecutor.Execute(plan, journalPath, progress, ct), CancellationToken.None);
    }
}

public sealed class RealProcessRunner : IProcessRunner
{
    public async Task<int?> RunAsync(string file, string arguments, string workingDirectory, bool elevate, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(file, arguments)
        {
            // Shell execute so that setups whose manifest asks for administrator rights show the Windows prompt.
            UseShellExecute = true,
            WorkingDirectory = workingDirectory,
        };
        if (elevate) psi.Verb = "runas";
        Process? p;
        try { p = Process.Start(psi); }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return null; } // user said no to the administrator prompt
        if (p is null) return -1;
        using (p)
        {
            await p.WaitForExitAsync(ct).ConfigureAwait(false);
            return p.ExitCode;
        }
    }
}
