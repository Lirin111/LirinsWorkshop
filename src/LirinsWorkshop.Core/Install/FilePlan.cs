using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Install;

public enum PlanOpKind
{
    /// <summary>Copy Source to Target (relative to the game folder), backing up an existing file.</summary>
    Write,
    /// <summary>Delete Target, backing it up first.</summary>
    Delete,
    /// <summary>Create the folder Target.</summary>
    CreateDir,
    /// <summary>Remove folder Target if it is empty.</summary>
    RemoveDirIfEmpty,
    /// <summary>Move the whole folder Target into the backup (used for folders a loader generates).</summary>
    RemoveTree,
}

public sealed class PlanOp
{
    public PlanOpKind Kind { get; set; }
    /// <summary>Relative to the game folder, forward slashes.</summary>
    public string Target { get; set; } = "";
    /// <summary>Full path of the file to copy, for Write.</summary>
    public string? Source { get; set; }
    /// <summary>Expected sha256 of Source, checked again before and after copying.</summary>
    public string? Sha256 { get; set; }
    /// <summary>Free label: "mod" or "loader". Used to split the result into receipts.</summary>
    public string Tag { get; set; } = "mod";
}

/// <summary>A list of file operations on one game folder, executed as one transaction.</summary>
public sealed class FilePlan
{
    public string GameDir { get; set; } = "";
    /// <summary>Where originals are backed up for this transaction.</summary>
    public string BackupDir { get; set; } = "";
    /// <summary>Folders the sources may come from (download, temp and backup folders of the app).</summary>
    public List<string> AllowedSourceRoots { get; set; } = [];
    public List<PlanOp> Ops { get; set; } = [];

    public long BytesToWrite => Ops.Where(o => o.Kind == PlanOpKind.Write && o.Source is not null && File.Exists(o.Source))
                                   .Sum(o => new FileInfo(o.Source!).Length);

    /// <summary>Checks every path. Used by the app and again by the elevated helper, which trusts nothing.</summary>
    public List<string> Validate()
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(GameDir) || !Path.IsPathFullyQualified(GameDir) || !Directory.Exists(GameDir))
            problems.Add("Game folder does not exist: " + GameDir);
        else
        {
            var full = Path.GetFullPath(GameDir).TrimEnd('\\');
            var root = Path.GetPathRoot(full)?.TrimEnd('\\');
            if (string.Equals(full, root, StringComparison.OrdinalIgnoreCase)) problems.Add("Game folder must not be a drive root");
            foreach (var sys in new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.System, Environment.SpecialFolder.SystemX86 })
            {
                var s = Environment.GetFolderPath(sys);
                if (!string.IsNullOrEmpty(s) && (string.Equals(full, s, StringComparison.OrdinalIgnoreCase) || FileUtil.IsInside(s, full)))
                    problems.Add("Game folder must not be a Windows system folder");
            }
        }
        if (string.IsNullOrWhiteSpace(BackupDir) || !Path.IsPathFullyQualified(BackupDir)) problems.Add("Backup folder is not valid");
        foreach (var op in Ops)
        {
            if (FileUtil.SafeRelative(op.Target) is null) { problems.Add("Unsafe target: " + op.Target); continue; }
            if (op.Kind == PlanOpKind.Write)
            {
                if (op.Source is null || !Path.IsPathFullyQualified(op.Source)) { problems.Add("Write without source: " + op.Target); continue; }
                if (!AllowedSourceRoots.Any(r => FileUtil.IsInside(r, op.Source))) problems.Add("Source outside the app's folders: " + op.Source);
            }
        }
        return problems;
    }
}

public enum JournalKind { AddedFile, ReplacedFile, DeletedFile, CreatedDir, RemovedDir, MovedTree }

public sealed class JournalEntry
{
    public JournalKind Kind { get; set; }
    public string Target { get; set; } = "";
    public string? Backup { get; set; }
    public string? OriginalSha256 { get; set; }
    public string? NewSha256 { get; set; }
    public long Size { get; set; }
    public string Tag { get; set; } = "mod";
}

/// <summary>What a finished (committed) transaction did.</summary>
public sealed class TransactionResult
{
    public string GameDir { get; set; } = "";
    public List<JournalEntry> Entries { get; set; } = [];
    public bool Success { get; set; }
    public string? Error { get; set; }
    /// <summary>Error code for the interface: diskfull, access, cancelled, verify, other.</summary>
    public string? ErrorKind { get; set; }
}
