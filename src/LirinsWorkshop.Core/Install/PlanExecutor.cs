using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Install;

/// <summary>
/// Runs a FilePlan as one transaction. Every change is written to a journal on disk before it happens,
/// so that a failure, a cancel or even a crash can be undone (see RollbackJournal).
/// </summary>
public static class PlanExecutor
{
    public sealed class Journal
    {
        public string GameDir { get; set; } = "";
        public string BackupDir { get; set; } = "";
        public List<JournalEntry> Entries { get; set; } = [];
    }

    public static TransactionResult Execute(FilePlan plan, string journalPath, IProgress<double>? progress, CancellationToken ct)
    {
        var problems = plan.Validate();
        if (problems.Count > 0)
            return new TransactionResult { GameDir = plan.GameDir, Success = false, Error = string.Join("; ", problems), ErrorKind = "invalid" };

        var journal = new Journal { GameDir = plan.GameDir, BackupDir = plan.BackupDir };
        void Save() => Json.WriteFileAtomic(journalPath, journal);
        Directory.CreateDirectory(plan.BackupDir);
        Save();

        long total = Math.Max(1, plan.Ops.Count);
        int done = 0;
        try
        {
            foreach (var op in plan.Ops)
            {
                ct.ThrowIfCancellationRequested();
                var target = FileUtil.CombineInside(plan.GameDir, op.Target)
                    ?? throw new InvalidOperationException("Unsafe path: " + op.Target);
                if (FileUtil.HasReparsePoint(Path.GetDirectoryName(target)!, plan.GameDir))
                    throw new InvalidOperationException("Path goes through a link: " + op.Target);

                switch (op.Kind)
                {
                    case PlanOpKind.CreateDir:
                        CreateDirs(plan.GameDir, target, op.Tag, journal, Save);
                        break;

                    case PlanOpKind.Write:
                    {
                        CreateDirs(plan.GameDir, Path.GetDirectoryName(target)!, op.Tag, journal, Save);
                        if (op.Sha256 is not null && !string.Equals(FileUtil.Sha256File(op.Source!), op.Sha256, StringComparison.OrdinalIgnoreCase))
                            throw new InstallVerifyException("The prepared file changed before copying: " + op.Target);
                        var entry = new JournalEntry { Target = op.Target, Tag = op.Tag };
                        if (Directory.Exists(target)) throw new InvalidOperationException("A folder is in the way of file " + op.Target);
                        if (File.Exists(target))
                        {
                            entry.Kind = JournalKind.ReplacedFile;
                            entry.OriginalSha256 = FileUtil.Sha256File(target);
                            entry.Backup = BackupPath(plan.BackupDir, op.Target, journal);
                            Directory.CreateDirectory(Path.GetDirectoryName(entry.Backup)!);
                            File.Copy(target, entry.Backup, overwrite: true);
                        }
                        else entry.Kind = JournalKind.AddedFile;
                        journal.Entries.Add(entry);
                        Save();
                        CopyReplacing(op.Source!, target);
                        entry.NewSha256 = FileUtil.Sha256File(target);
                        entry.Size = new FileInfo(target).Length;
                        if (op.Sha256 is not null && !string.Equals(entry.NewSha256, op.Sha256, StringComparison.OrdinalIgnoreCase))
                            throw new InstallVerifyException("The copied file is different from the package: " + op.Target);
                        Save();
                        break;
                    }

                    case PlanOpKind.Delete:
                    {
                        if (!File.Exists(target)) break;
                        var entry = new JournalEntry
                        {
                            Kind = JournalKind.DeletedFile, Target = op.Target, Tag = op.Tag,
                            OriginalSha256 = FileUtil.Sha256File(target),
                            Backup = BackupPath(plan.BackupDir, op.Target, journal),
                        };
                        Directory.CreateDirectory(Path.GetDirectoryName(entry.Backup)!);
                        File.Copy(target, entry.Backup, overwrite: true);
                        journal.Entries.Add(entry);
                        Save();
                        File.SetAttributes(target, FileAttributes.Normal);
                        File.Delete(target);
                        break;
                    }

                    case PlanOpKind.RemoveDirIfEmpty:
                        if (Directory.Exists(target) && !Directory.EnumerateFileSystemEntries(target).Any())
                        {
                            journal.Entries.Add(new JournalEntry { Kind = JournalKind.RemovedDir, Target = op.Target, Tag = op.Tag });
                            Save();
                            Directory.Delete(target);
                        }
                        break;

                    case PlanOpKind.RemoveTree:
                        if (Directory.Exists(target))
                        {
                            var backup = BackupPath(plan.BackupDir, op.Target, journal);
                            var entry = new JournalEntry { Kind = JournalKind.MovedTree, Target = op.Target, Backup = backup, Tag = op.Tag };
                            journal.Entries.Add(entry);
                            Save();
                            CopyTree(target, backup);
                            Directory.Delete(target, true);
                        }
                        break;
                }
                done++;
                progress?.Report((double)done / total);
            }
            File.Delete(journalPath);
            return new TransactionResult { GameDir = plan.GameDir, Entries = journal.Entries, Success = true };
        }
        catch (Exception e)
        {
            Log.Error("Transaction failed, undoing changes", e);
            var rollbackErrors = Rollback(journal);
            if (rollbackErrors.Count == 0) FileUtil.TryDeleteFile(journalPath);
            else Log.Error("Undo was not complete: " + string.Join("; ", rollbackErrors));
            return new TransactionResult
            {
                GameDir = plan.GameDir, Entries = [], Success = false, Error = e.Message,
                ErrorKind = e switch
                {
                    OperationCanceledException => "cancelled",
                    UnauthorizedAccessException => "access",
                    InstallVerifyException => "verify",
                    IOException io when IsDiskFull(io) => "diskfull",
                    _ => "other",
                },
            };
        }
    }

    public static bool IsDiskFull(IOException e) => (e.HResult & 0xFFFF) is 112 or 39; // ERROR_DISK_FULL, ERROR_HANDLE_DISK_FULL

    private static string BackupPath(string backupDir, string rel, Journal journal)
    {
        var path = Path.Combine(backupDir, FileUtil.SafeRelative(rel)!);
        // The same path can be backed up twice in one transaction (for example delete, then write); keep both.
        int n = 1;
        var candidate = path;
        while (File.Exists(candidate) || Directory.Exists(candidate) || journal.Entries.Any(e => string.Equals(e.Backup, candidate, StringComparison.OrdinalIgnoreCase)))
            candidate = path + ".bak" + n++;
        return candidate;
    }

    private static void CreateDirs(string gameDir, string dir, string tag, Journal journal, Action save)
    {
        var stack = new Stack<string>();
        var cur = Path.GetFullPath(dir);
        var root = Path.GetFullPath(gameDir).TrimEnd('\\');
        while (cur.Length > root.Length && !Directory.Exists(cur))
        {
            stack.Push(cur);
            cur = Path.GetDirectoryName(cur)!;
        }
        while (stack.Count > 0)
        {
            var d = stack.Pop();
            journal.Entries.Add(new JournalEntry { Kind = JournalKind.CreatedDir, Target = FileUtil.RelativeTo(gameDir, d), Tag = tag });
            save();
            Directory.CreateDirectory(d);
        }
    }

    private static void CopyReplacing(string source, string target)
    {
        var tmp = target + ".lwtmp";
        File.Copy(source, tmp, overwrite: true);
        if (File.Exists(target)) File.SetAttributes(target, FileAttributes.Normal);
        File.Move(tmp, target, overwrite: true);
    }

    private static void CopyTree(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var dir in Directory.EnumerateDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)), true);
    }

    /// <summary>Undoes the journal in reverse order. Returns problems that could not be undone.</summary>
    public static List<string> Rollback(Journal journal)
    {
        var errors = new List<string>();
        for (int i = journal.Entries.Count - 1; i >= 0; i--)
        {
            var e = journal.Entries[i];
            var target = FileUtil.CombineInside(journal.GameDir, e.Target);
            if (target is null) continue;
            try
            {
                switch (e.Kind)
                {
                    case JournalKind.AddedFile:
                        FileUtil.TryDeleteFile(target + ".lwtmp");
                        if (File.Exists(target)) { File.SetAttributes(target, FileAttributes.Normal); File.Delete(target); }
                        break;
                    case JournalKind.ReplacedFile:
                    case JournalKind.DeletedFile:
                        FileUtil.TryDeleteFile(target + ".lwtmp");
                        if (e.Backup is not null && File.Exists(e.Backup))
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                            if (File.Exists(target)) File.SetAttributes(target, FileAttributes.Normal);
                            File.Copy(e.Backup, target, overwrite: true);
                        }
                        else if (e.Backup is not null) errors.Add("Backup missing for " + e.Target);
                        break;
                    case JournalKind.CreatedDir:
                        if (Directory.Exists(target) && !Directory.EnumerateFileSystemEntries(target).Any()) Directory.Delete(target);
                        break;
                    case JournalKind.RemovedDir:
                        Directory.CreateDirectory(target);
                        break;
                    case JournalKind.MovedTree:
                        if (e.Backup is not null && Directory.Exists(e.Backup)) CopyTree(e.Backup, target);
                        break;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add(e.Target + ": " + ex.Message);
            }
        }
        return errors;
    }

    /// <summary>At start: undo transactions that were interrupted by a crash or power loss.</summary>
    public static int RecoverInterrupted(string journalsDir)
    {
        int n = 0;
        if (!Directory.Exists(journalsDir)) return 0;
        foreach (var f in Directory.EnumerateFiles(journalsDir, "*.json"))
        {
            try
            {
                var j = Json.ReadFile<Journal>(f);
                if (j is null) continue;
                var errors = Rollback(j);
                if (errors.Count == 0) File.Delete(f);
                Log.Warn($"Undid an interrupted installation in {j.GameDir}" + (errors.Count > 0 ? ", problems: " + string.Join("; ", errors) : ""));
                n++;
            }
            catch (Exception e) when (e is IOException or System.Text.Json.JsonException)
            {
                Log.Error("Could not read journal " + f, e);
            }
        }
        return n;
    }
}

public sealed class InstallVerifyException(string message) : Exception(message);
