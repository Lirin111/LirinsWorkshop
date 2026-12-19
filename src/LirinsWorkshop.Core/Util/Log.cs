using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace LirinsWorkshop.Core.Util;

/// <summary>Simple thread-safe file log. One file per day, kept for 14 days. Tokens are never written.</summary>
public static partial class Log
{
    private static readonly object Gate = new();
    private static string? _dir;

    public static string? Folder => _dir;

    public static void Init(string dir)
    {
        _dir = dir;
        Directory.CreateDirectory(dir);
        try
        {
            foreach (var f in Directory.EnumerateFiles(dir, "*.log"))
                if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-14)) File.Delete(f);
        }
        catch (IOException) { }
    }

    [GeneratedRegex(@"(gh[opsu]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|(?i:authorization:\s*\S+(\s+\S+)?))")]
    private static partial Regex SecretRegex();

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message, Exception? e = null) => Write("ERROR", e is null ? message : message + Environment.NewLine + e);

    private static void Write(string level, string message)
    {
        var text = SecretRegex().Replace(message, "[hidden]");
        var line = $"{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)} {level} {text}{Environment.NewLine}";
        System.Diagnostics.Debug.Write(line);
        if (_dir is null) return;
        lock (Gate)
        {
            try
            {
                File.AppendAllText(Path.Combine(_dir, $"workshop-{DateTime.Now:yyyy-MM-dd}.log"), line, Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
