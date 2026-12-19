using System.Globalization;
using System.Resources;

namespace LirinsWorkshop.Core.Localization;

/// <summary>
/// Interface texts from Strings.resx (English) and Strings.pl/fr/zh-Hant.resx.
/// Plural texts use keys ending in _one, _few, _many and _other (CLDR rules).
/// </summary>
public static class L
{
    public static readonly string[] Languages = ["en", "pl", "fr", "zh-Hant"];

    private static readonly ResourceManager Rm = new("LirinsWorkshop.Core.Localization.Strings", typeof(L).Assembly);

    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("en");

    /// <summary>Picks the language: the saved choice, else the Windows language, else English.</summary>
    public static string ResolveLanguage(string? saved, CultureInfo? windowsUi = null)
    {
        if (saved is not null && Languages.Contains(saved)) return saved;
        var ui = windowsUi ?? CultureInfo.InstalledUICulture;
        for (var c = ui; c != CultureInfo.InvariantCulture && !string.IsNullOrEmpty(c.Name); c = c.Parent)
        {
            if (c.Name.Equals("zh-Hant", StringComparison.OrdinalIgnoreCase) || c.Name is "zh-TW" or "zh-HK" or "zh-MO") return "zh-Hant";
            if (c.TwoLetterISOLanguageName == "pl") return "pl";
            if (c.TwoLetterISOLanguageName == "fr") return "fr";
            if (c.TwoLetterISOLanguageName == "en") return "en";
            if (c.Name is "zh-CN" or "zh-SG" or "zh-Hans") return "en";
        }
        return "en";
    }

    public static void SetLanguage(string lang)
    {
        var name = lang == "zh-Hant" ? "zh-TW" : lang;
        var c = CultureInfo.GetCultureInfo(lang == "zh-Hant" ? "zh-Hant" : lang);
        Culture = c;
        // Formatting of dates and numbers follows the user's Windows settings when they use the same language.
        var current = CultureInfo.CurrentCulture;
        var format = current.TwoLetterISOLanguageName == c.TwoLetterISOLanguageName ? current : CultureInfo.GetCultureInfo(name);
        CultureInfo.DefaultThreadCurrentUICulture = c;
        CultureInfo.DefaultThreadCurrentCulture = format;
        CultureInfo.CurrentUICulture = c;
        CultureInfo.CurrentCulture = format;
    }

    public static string T(string key) => Rm.GetString(key, Culture) ?? Rm.GetString(key, CultureInfo.InvariantCulture) ?? key;

    public static string T(string key, params object?[] args) => string.Format(CultureInfo.CurrentCulture, T(key), args);

    public static string? TryGet(string key, CultureInfo culture) => Rm.GetResourceSet(culture, true, false)?.GetString(key);

    public static IEnumerable<string> AllKeys()
    {
        var set = Rm.GetResourceSet(CultureInfo.InvariantCulture, true, true)!;
        foreach (System.Collections.DictionaryEntry e in set) yield return (string)e.Key;
    }

    public static string PluralCategory(string lang, long n)
    {
        n = Math.Abs(n);
        return lang switch
        {
            "pl" => n == 1 ? "one" : (n % 10 is >= 2 and <= 4 && n % 100 is < 12 or > 14) ? "few" : "many",
            "fr" => n is 0 or 1 ? "one" : "other",
            "zh-Hant" => "other",
            _ => n == 1 ? "one" : "other",
        };
    }

    /// <summary>Picks the plural form for n. {0} in the text is n.</summary>
    public static string Plural(string key, long n, params object?[] more)
    {
        var lang = Culture.Name.StartsWith("zh") ? "zh-Hant" : Culture.TwoLetterISOLanguageName;
        var cat = PluralCategory(lang, n);
        var text = Rm.GetString(key + "_" + cat, Culture) ?? Rm.GetString(key + "_other", Culture) ?? Rm.GetString(key + "_other", CultureInfo.InvariantCulture) ?? key;
        var args = new object?[] { n.ToString("N0", CultureInfo.CurrentCulture) }.Concat(more).ToArray();
        return string.Format(CultureInfo.CurrentCulture, text, args);
    }

    /// <summary>A text from a recipe dictionary (description, notes) in the current language, else English, else any.</summary>
    public static string? Pick(Dictionary<string, string>? texts)
    {
        if (texts is null || texts.Count == 0) return null;
        var lang = Culture.Name.StartsWith("zh") ? "zh-Hant" : Culture.TwoLetterISOLanguageName;
        if (texts.TryGetValue(lang, out var t) && !string.IsNullOrWhiteSpace(t)) return t;
        if (texts.TryGetValue("en", out t) && !string.IsNullOrWhiteSpace(t)) return t;
        return texts.Values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
    }

    public static string FormatSize(long bytes)
    {
        if (bytes < 1024 * 1024) return T("SizeKB", Math.Max(1, (bytes + 1023) / 1024).ToString("N0", CultureInfo.CurrentCulture));
        return T("SizeMB", (bytes / 1024d / 1024d).ToString("N1", CultureInfo.CurrentCulture));
    }

    public static string FormatDate(DateTimeOffset? d) => d is null ? "" : d.Value.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);
}
