using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using LirinsWorkshop.Core.Install;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop;

/// <summary>
/// Runs a file plan with administrator rights, only for game folders that the user cannot write to.
/// Starts this same exe with --elevated-job and a job file; Windows asks for permission.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ElevatedRunner
{
    private readonly AppServices _s;
    public ElevatedRunner(AppServices s) => _s = s;

    public async Task<TransactionResult> RunAsync(FilePlan plan, string journalPath, CancellationToken ct)
    {
        var job = ElevatedJob.Write(_s.Paths, plan, journalPath);
        var resultFile = Path.ChangeExtension(job, ".result.json");
        try
        {
            var psi = new ProcessStartInfo(Environment.ProcessPath!, $"{ElevatedJob.Argument} \"{job}\"")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            using var p = Process.Start(psi);
            if (p is null) return Fail(plan, "The helper did not start.");
            await p.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            var result = Json.ReadFile<TransactionResult>(resultFile);
            if (result is null) return Fail(plan, $"The helper ended with code {p.ExitCode} and no result.");
            return result;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223)
        {
            return new TransactionResult { GameDir = plan.GameDir, Success = false, ErrorKind = "access", Error = "Administrator permission was refused." };
        }
        finally
        {
            FileUtil.TryDeleteFile(job);
            FileUtil.TryDeleteFile(resultFile);
        }
    }

    private static TransactionResult Fail(FilePlan plan, string error) =>
        new() { GameDir = plan.GameDir, Success = false, ErrorKind = "other", Error = error };
}
