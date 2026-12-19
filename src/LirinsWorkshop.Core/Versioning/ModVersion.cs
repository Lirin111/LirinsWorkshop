using System.Globalization;
using System.Text.RegularExpressions;

namespace LirinsWorkshop.Core.Versioning;

/// <summary>
/// A release version taken from a tag such as "v1.0", "1.4.1", "V1.3.2" or "1.2".
/// A leading v or V is ignored and missing parts count as zero, so 1.2 equals 1.2.0.
/// Anything after the numbers (for example "-beta" or "-ci.2367") is a suffix;
/// a version with a suffix sorts below the same version without one.
/// </summary>
public sealed partial class ModVersion : IComparable<ModVersion>, IEquatable<ModVersion>
{
    private readonly int[] _parts;

    public string Original { get; }
    public string Suffix { get; }
    public IReadOnlyList<int> Parts => _parts;

    private ModVersion(string original, int[] parts, string suffix)
    {
        Original = original;
        _parts = parts;
        Suffix = suffix;
    }

    [GeneratedRegex(@"^\s*[vV]?\s*(?<nums>\d+(?:\.\d+)*)(?<suffix>.*)$")]
    private static partial Regex VersionRegex();

    public static bool TryParse(string? text, out ModVersion version)
    {
        version = null!;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var m = VersionRegex().Match(text);
        if (!m.Success) return false;
        var nums = m.Groups["nums"].Value.Split('.');
        var parts = new int[nums.Length];
        for (int i = 0; i < nums.Length; i++)
        {
            if (!int.TryParse(nums[i], NumberStyles.None, CultureInfo.InvariantCulture, out parts[i]))
                return false;
        }
        // Drop trailing zero parts so that 1.2 and 1.2.0 compare and hash equal.
        int len = parts.Length;
        while (len > 1 && parts[len - 1] == 0) len--;
        if (len != parts.Length) Array.Resize(ref parts, len);
        var suffix = m.Groups["suffix"].Value.Trim().TrimStart('-', '+', '_', ' ').Trim();
        version = new ModVersion(text.Trim(), parts, suffix);
        return true;
    }

    public static ModVersion Parse(string text) =>
        TryParse(text, out var v) ? v : throw new FormatException($"Not a version: '{text}'");

    public static ModVersion? ParseOrNull(string? text) => TryParse(text, out var v) ? v : null;

    public int CompareTo(ModVersion? other)
    {
        if (other is null) return 1;
        int n = Math.Max(_parts.Length, other._parts.Length);
        for (int i = 0; i < n; i++)
        {
            int a = i < _parts.Length ? _parts[i] : 0;
            int b = i < other._parts.Length ? other._parts[i] : 0;
            if (a != b) return a.CompareTo(b);
        }
        bool aHas = Suffix.Length > 0, bHas = other.Suffix.Length > 0;
        if (aHas != bHas) return aHas ? -1 : 1;
        return string.Compare(Suffix, other.Suffix, StringComparison.OrdinalIgnoreCase);
    }

    public bool Equals(ModVersion? other) => other is not null && CompareTo(other) == 0;
    public override bool Equals(object? obj) => obj is ModVersion v && Equals(v);
    public override int GetHashCode()
    {
        var h = new HashCode();
        foreach (var p in _parts) h.Add(p);
        h.Add(Suffix.ToLowerInvariant());
        return h.ToHashCode();
    }

    /// <summary>Normalized display form: numbers joined by dots, at least two parts (1 becomes 1.0).</summary>
    public string Display
    {
        get
        {
            var p = _parts.Length == 1 ? new[] { _parts[0], 0 } : _parts;
            var s = string.Join('.', p.Select(x => x.ToString(CultureInfo.InvariantCulture)));
            return Suffix.Length > 0 ? s + "-" + Suffix : s;
        }
    }

    public override string ToString() => Display;

    public static bool operator <(ModVersion a, ModVersion b) => a.CompareTo(b) < 0;
    public static bool operator >(ModVersion a, ModVersion b) => a.CompareTo(b) > 0;
    public static bool operator <=(ModVersion a, ModVersion b) => a.CompareTo(b) <= 0;
    public static bool operator >=(ModVersion a, ModVersion b) => a.CompareTo(b) >= 0;
}
