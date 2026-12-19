using System.Security.Cryptography;
using System.Text;

namespace LirinsWorkshop.Core.Util;

public static class FileUtil
{
    public static void WriteAllTextAtomic(string path, string text)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(dir);
        var tmp = path + ".tmp-" + Environment.ProcessId;
        File.WriteAllText(tmp, text, new UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
    }

    public static string Sha256File(string path)
    {
        using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16);
        return Convert.ToHexStringLower(SHA256.HashData(s));
    }

    public static string Sha256Bytes(ReadOnlySpan<byte> data) => Convert.ToHexStringLower(SHA256.HashData(data));

    private static readonly Dictionary<string, (long size, DateTime time, string hash)> HashCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>sha256 of a file, remembered while its size and change time stay the same.</summary>
    public static string? Sha256Cached(string path)
    {
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists) return null;
            lock (HashCache)
            {
                if (HashCache.TryGetValue(fi.FullName, out var c) && c.size == fi.Length && c.time == fi.LastWriteTimeUtc) return c.hash;
            }
            var h = Sha256File(fi.FullName);
            lock (HashCache) HashCache[fi.FullName] = (fi.Length, fi.LastWriteTimeUtc, h);
            return h;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    private sealed record SavedHash(string Path, long Size, DateTime Time, string Hash);

    /// <summary>Loads remembered hashes (so large game files are not hashed again at every start).</summary>
    public static void LoadHashCache(string file)
    {
        try
        {
            var list = Json.ReadFile<List<SavedHash>>(file);
            if (list is null) return;
            lock (HashCache) foreach (var h in list) HashCache[h.Path] = (h.Size, h.Time, h.Hash);
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException) { }
    }

    public static void SaveHashCache(string file)
    {
        List<SavedHash> list;
        lock (HashCache) list = HashCache.Where(kv => kv.Value.size > 1_000_000).Select(kv => new SavedHash(kv.Key, kv.Value.size, kv.Value.time, kv.Value.hash)).ToList();
        try { Json.WriteFileAtomic(file, list); } catch (IOException) { }
    }

    /// <summary>Searches a file for a byte sequence without loading it all at once.</summary>
    public static bool FileContains(string path, byte[] needle)
    {
        if (needle.Length == 0) return true;
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var buf = new byte[1 << 20];
            int keep = 0;
            while (true)
            {
                int n = fs.Read(buf, keep, buf.Length - keep);
                if (n == 0) return false;
                int len = keep + n;
                if (buf.AsSpan(0, len).IndexOf(needle) >= 0) return true;
                keep = Math.Min(needle.Length - 1, len);
                Buffer.BlockCopy(buf, len - keep, buf, 0, keep);
            }
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>Normalizes "sha256:abc" and upper case into plain lower-case hex.</summary>
    public static string? NormalizeSha256(string? digest)
    {
        if (string.IsNullOrWhiteSpace(digest)) return null;
        var d = digest.Trim();
        if (d.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) d = d[7..];
        return d.Length == 64 ? d.ToLowerInvariant() : null;
    }

    /// <summary>Converts a recipe path (forward slashes) into a relative OS path. Returns null for unsafe paths.</summary>
    public static string? SafeRelative(string relative)
    {
        if (string.IsNullOrWhiteSpace(relative)) return null;
        var r = relative.Replace('\\', '/').Trim();
        if (r.StartsWith('/') || r.Contains(':')) return null;
        var parts = r.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return null;
        foreach (var p in parts)
        {
            if (p == ".." || p == ".") return null;
            if (p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
        }
        return string.Join(Path.DirectorySeparatorChar, parts);
    }

    /// <summary>Combines base and a relative path and checks that the result stays inside base.</summary>
    public static string? CombineInside(string baseDir, string relative)
    {
        var rel = SafeRelative(relative);
        if (rel is null) return null;
        var full = Path.GetFullPath(Path.Combine(baseDir, rel));
        return IsInside(baseDir, full) ? full : null;
    }

    public static bool IsInside(string baseDir, string fullPath)
    {
        var b = Path.GetFullPath(baseDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var f = Path.GetFullPath(fullPath);
        return f.StartsWith(b, StringComparison.OrdinalIgnoreCase);
    }

    public static string ToForward(string relative) => relative.Replace('\\', '/');

    public static string RelativeTo(string baseDir, string fullPath) => ToForward(Path.GetRelativePath(baseDir, fullPath));

    /// <summary>True when the path or one of its parents up to stopAt is a reparse point (symbolic link or junction).</summary>
    public static bool HasReparsePoint(string path, string stopAt)
    {
        var stop = Path.GetFullPath(stopAt).TrimEnd('\\', '/');
        var cur = Path.GetFullPath(path);
        while (!string.IsNullOrEmpty(cur) && cur.Length > stop.Length)
        {
            try
            {
                if ((File.Exists(cur) || Directory.Exists(cur)) &&
                    (File.GetAttributes(cur) & FileAttributes.ReparsePoint) != 0) return true;
            }
            catch (IOException) { }
            cur = Path.GetDirectoryName(cur) ?? "";
        }
        return false;
    }

    public static bool CanWriteTo(string dir)
    {
        try
        {
            var probe = Path.Combine(dir, ".lirinsworkshop-write-test-" + Guid.NewGuid().ToString("N"));
            using (File.Create(probe, 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return false; }
    }

    public static void TryDeleteDirectory(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    public static void TryDeleteFile(string file)
    {
        try { if (File.Exists(file)) { File.SetAttributes(file, FileAttributes.Normal); File.Delete(file); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
