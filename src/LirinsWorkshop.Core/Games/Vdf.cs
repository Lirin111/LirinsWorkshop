using System.Text;

namespace LirinsWorkshop.Core.Games;

/// <summary>A node of Valve's text KeyValues format (libraryfolders.vdf, appmanifest_*.acf).</summary>
public sealed class VdfNode
{
    public string? Value { get; }
    public List<KeyValuePair<string, VdfNode>> Children { get; } = [];

    public VdfNode(string? value = null) => Value = value;

    public bool IsObject => Value is null;

    public VdfNode? this[string key] =>
        Children.FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase)).Value;

    public string? GetString(string key) => this[key]?.Value;
}

/// <summary>
/// Parser for Valve's text KeyValues files. Supports quoted and unquoted tokens, escapes
/// (\\ \" \n \t), // comments, conditional tags like [$WIN32] (ignored), and any Unicode text.
/// </summary>
public static class VdfParser
{
    public static VdfNode Parse(string text)
    {
        int pos = 0;
        var root = new VdfNode();
        ParseObject(text, ref pos, root, topLevel: true);
        return root;
    }

    public static VdfNode ParseFile(string path) => Parse(File.ReadAllText(path, Encoding.UTF8));

    private static void ParseObject(string s, ref int pos, VdfNode target, bool topLevel)
    {
        while (true)
        {
            var key = NextToken(s, ref pos, out var kind);
            if (kind == TokenKind.End)
            {
                if (!topLevel) throw new FormatException("Unexpected end of VDF text: missing }");
                return;
            }
            if (kind == TokenKind.Close)
            {
                if (topLevel) throw new FormatException("Unexpected } in VDF text");
                return;
            }
            if (kind != TokenKind.String) throw new FormatException("Expected a key in VDF text at position " + pos);

            var val = NextToken(s, ref pos, out var vkind);
            if (vkind == TokenKind.Conditional) val = NextToken(s, ref pos, out vkind);
            if (vkind == TokenKind.Open)
            {
                var child = new VdfNode();
                ParseObject(s, ref pos, child, topLevel: false);
                target.Children.Add(new(key!, child));
            }
            else if (vkind == TokenKind.String)
            {
                target.Children.Add(new(key!, new VdfNode(val)));
            }
            else throw new FormatException("Expected a value or { after key '" + key + "'");

            // Optional conditional after a value, e.g. "key" "value" [$WIN32]
            int save = pos;
            NextToken(s, ref save, out var after);
            if (after == TokenKind.Conditional) pos = save;
        }
    }

    private enum TokenKind { String, Open, Close, Conditional, End }

    private static string? NextToken(string s, ref int pos, out TokenKind kind)
    {
        while (pos < s.Length)
        {
            char c = s[pos];
            if (char.IsWhiteSpace(c) || c == '﻿') { pos++; continue; }
            if (c == '/' && pos + 1 < s.Length && s[pos + 1] == '/')
            {
                while (pos < s.Length && s[pos] != '\n') pos++;
                continue;
            }
            break;
        }
        if (pos >= s.Length) { kind = TokenKind.End; return null; }
        char ch = s[pos];
        if (ch == '{') { pos++; kind = TokenKind.Open; return null; }
        if (ch == '}') { pos++; kind = TokenKind.Close; return null; }
        if (ch == '[')
        {
            int end = s.IndexOf(']', pos);
            if (end < 0) throw new FormatException("Unclosed [ in VDF text");
            pos = end + 1; kind = TokenKind.Conditional; return null;
        }
        var sb = new StringBuilder();
        if (ch == '"')
        {
            pos++;
            while (true)
            {
                if (pos >= s.Length) throw new FormatException("Unclosed quote in VDF text");
                char c = s[pos++];
                if (c == '"') break;
                if (c == '\\' && pos < s.Length)
                {
                    char e = s[pos++];
                    sb.Append(e switch { 'n' => '\n', 't' => '\t', 'r' => '\r', '\\' => '\\', '"' => '"', _ => e });
                    // Unknown escapes keep only the character; real Windows paths always use \\.
                    continue;
                }
                sb.Append(c);
            }
            kind = TokenKind.String;
            return sb.ToString();
        }
        while (pos < s.Length && !char.IsWhiteSpace(s[pos]) && s[pos] is not ('{' or '}' or '"'))
            sb.Append(s[pos++]);
        kind = TokenKind.String;
        return sb.ToString();
    }
}
