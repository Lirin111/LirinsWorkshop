using System.IO.Compression;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Install;

public sealed class UnsafeArchiveException(string message) : Exception(message);

public static class SafeZip
{
    /// <summary>Most a package may unpack to; protects against zip bombs.</summary>
    public const long MaxTotalBytes = 8L * 1024 * 1024 * 1024;

    /// <summary>
    /// Unpacks a zip into an empty folder. Rejects absolute paths, drive letters, "..", links and
    /// anything that would land outside the folder. Returns the relative paths of the files (forward slashes).
    /// </summary>
    public static List<string> Extract(string zipPath, string targetDir, CancellationToken ct = default)
    {
        Directory.CreateDirectory(targetDir);
        var root = Path.GetFullPath(targetDir);
        var files = new List<string>();
        using var zip = ZipFile.OpenRead(zipPath);
        long total = 0;
        foreach (var e in zip.Entries)
        {
            total += e.Length;
            if (total > MaxTotalBytes) throw new UnsafeArchiveException("The package is too large when unpacked.");
            CheckEntry(e);
        }
        foreach (var e in zip.Entries)
        {
            ct.ThrowIfCancellationRequested();
            var name = e.FullName.Replace('\\', '/');
            bool isDir = name.EndsWith('/');
            var rel = name.TrimEnd('/');
            if (rel.Length == 0) continue;
            var full = FileUtil.CombineInside(root, rel) ?? throw new UnsafeArchiveException("Unsafe path in package: " + e.FullName);
            if (isDir) { Directory.CreateDirectory(full); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            e.ExtractToFile(full, overwrite: true);
            files.Add(FileUtil.ToForward(rel));
        }
        return files;
    }

    /// <summary>Lists the file entries of a zip after the same safety checks, without unpacking.</summary>
    public static List<string> ListFiles(string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        var list = new List<string>();
        foreach (var e in zip.Entries)
        {
            CheckEntry(e);
            var name = e.FullName.Replace('\\', '/');
            if (!name.EndsWith('/')) list.Add(name);
        }
        return list;
    }

    private static void CheckEntry(ZipArchiveEntry e)
    {
        var name = e.FullName.Replace('\\', '/');
        if (name.StartsWith('/') || name.Contains(':') || name.Split('/').Any(p => p is ".." or "."))
            throw new UnsafeArchiveException("Unsafe path in package: " + e.FullName);
        // Unix file type bits in the external attributes: 0xA000 is a symbolic link.
        int unixMode = (e.ExternalAttributes >> 16) & 0xF000;
        if (unixMode == 0xA000) throw new UnsafeArchiveException("The package contains a link: " + e.FullName);
        // Windows attribute 0x400 is a reparse point.
        if ((e.ExternalAttributes & 0x400) != 0) throw new UnsafeArchiveException("The package contains a link: " + e.FullName);
        var rel = name.TrimEnd('/');
        if (rel.Length > 0 && FileUtil.SafeRelative(rel) is null) throw new UnsafeArchiveException("Unsafe path in package: " + e.FullName);
    }

    /// <summary>When every file sits inside one single top folder, returns that folder's name.</summary>
    public static string? SingleTopFolder(IEnumerable<string> files)
    {
        string? top = null;
        foreach (var f in files)
        {
            var i = f.IndexOf('/');
            if (i < 0) return null;
            var t = f[..i];
            if (top is null) top = t;
            else if (!string.Equals(top, t, StringComparison.OrdinalIgnoreCase)) return null;
        }
        return top;
    }
}
