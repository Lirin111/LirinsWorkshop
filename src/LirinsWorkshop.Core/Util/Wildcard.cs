using System.Text;
using System.Text.RegularExpressions;

namespace LirinsWorkshop.Core.Util;

/// <summary>
/// Wildcards for recipe patterns. * matches within one path part, ** matches any number of parts,
/// ? matches one character. Matching ignores case and treats \ as /.
/// </summary>
public static class Wildcard
{
    private static readonly Dictionary<string, Regex> Cache = new();

    public static bool IsMatch(string pattern, string text)
    {
        Regex re;
        lock (Cache)
        {
            if (!Cache.TryGetValue(pattern, out re!))
            {
                re = new Regex(ToRegex(pattern), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                Cache[pattern] = re;
            }
        }
        return re.IsMatch(text.Replace('\\', '/'));
    }

    public static bool HasWildcard(string pattern) => pattern.IndexOfAny(['*', '?']) >= 0;

    private static string ToRegex(string pattern)
    {
        var p = pattern.Replace('\\', '/');
        var sb = new StringBuilder("^");
        for (int i = 0; i < p.Length; i++)
        {
            char c = p[i];
            if (c == '*')
            {
                if (i + 1 < p.Length && p[i + 1] == '*')
                {
                    i++;
                    // "**/" matches zero or more folders
                    if (i + 1 < p.Length && p[i + 1] == '/') { i++; sb.Append("(?:.*/)?"); }
                    else sb.Append(".*");
                }
                else sb.Append("[^/]*");
            }
            else if (c == '?') sb.Append("[^/]");
            else sb.Append(Regex.Escape(c.ToString()));
        }
        sb.Append('$');
        return sb.ToString();
    }
}
