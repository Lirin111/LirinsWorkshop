using LirinsWorkshop.Core.Settings;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Install;

/// <summary>
/// A file plan handed to the elevated helper (the same exe started with --elevated-job and administrator rights).
/// The helper accepts only job files inside an app data folder named LirinsWorkshop\jobs, takes source folders
/// from that location rather than from the file, and checks every path again.
/// </summary>
public sealed class ElevatedJob
{
    public FilePlan Plan { get; set; } = new();
    public string JournalPath { get; set; } = "";
    public string ResultPath { get; set; } = "";

    public const string Argument = "--elevated-job";

    public static string Write(AppPaths paths, FilePlan plan, string journalPath)
    {
        Directory.CreateDirectory(paths.Jobs);
        var id = Guid.NewGuid().ToString("N");
        var job = new ElevatedJob
        {
            Plan = plan,
            JournalPath = journalPath,
            ResultPath = Path.Combine(paths.Jobs, id + ".result.json"),
        };
        var file = Path.Combine(paths.Jobs, id + ".json");
        Json.WriteFileAtomic(file, job);
        return file;
    }

    /// <summary>Runs in the elevated process. Returns the exit code: 0 success, 1 failed, 2 job rejected.</summary>
    public static int Run(string jobFile)
    {
        try
        {
            var full = Path.GetFullPath(jobFile);
            var jobsDir = Path.GetDirectoryName(full)!;
            var appRoot = Path.GetDirectoryName(jobsDir)!;
            if (!string.Equals(Path.GetFileName(jobsDir), "jobs", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(Path.GetFileName(appRoot), "LirinsWorkshop", StringComparison.OrdinalIgnoreCase)
                || !Guid.TryParseExact(Path.GetFileNameWithoutExtension(full), "N", out _))
                return 2;
            if (FileUtil.HasReparsePoint(full, Path.GetPathRoot(full)!)) return 2;

            var job = Json.ReadFile<ElevatedJob>(full);
            if (job is null) return 2;
            // Sources may only come from the app's own data folder, whatever the job file says.
            job.Plan.AllowedSourceRoots = [appRoot];
            var journal = Path.GetFullPath(job.JournalPath);
            var result = Path.GetFullPath(job.ResultPath);
            if (!FileUtil.IsInside(appRoot, journal) || !FileUtil.IsInside(jobsDir, result)) return 2;
            if (!FileUtil.IsInside(appRoot, Path.GetFullPath(job.Plan.BackupDir))) return 2;
            if (job.Plan.Validate().Count > 0) return 2;

            var r = PlanExecutor.Execute(job.Plan, journal, null, CancellationToken.None);
            Json.WriteFileAtomic(result, r);
            return r.Success ? 0 : 1;
        }
        catch (Exception e)
        {
            Log.Error("Elevated job failed", e);
            return 1;
        }
    }
}
