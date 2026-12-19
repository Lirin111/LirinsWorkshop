using System.Globalization;
using System.Text.RegularExpressions;
using LirinsWorkshop.Core.Localization;
using Xunit;

namespace LirinsWorkshop.Core.Tests;

public partial class LocalizationTests
{
    private static readonly string[] Langs = ["pl", "fr", "zh-Hant"];

    [GeneratedRegex(@"\{(\d+)[^}]*\}")]
    private static partial Regex Placeholder();

    [Fact]
    public void EveryTextExistsInEveryLanguageWithTheSamePlaceholders()
    {
        var keys = L.AllKeys().ToList();
        Assert.True(keys.Count > 200);
        var problems = new List<string>();
        foreach (var lang in Langs)
        {
            var culture = CultureInfo.GetCultureInfo(lang);
            foreach (var key in keys)
            {
                var en = L.TryGet(key, CultureInfo.InvariantCulture)!;
                var t = L.TryGet(key, culture);
                if (string.IsNullOrWhiteSpace(t)) { problems.Add($"{lang}: {key} missing"); continue; }
                var pe = Placeholder().Matches(en).Select(m => m.Groups[1].Value).Distinct().OrderBy(x => x);
                var pt = Placeholder().Matches(t).Select(m => m.Groups[1].Value).Distinct().OrderBy(x => x);
                if (!pe.SequenceEqual(pt)) problems.Add($"{lang}: {key} placeholders differ");
            }
        }
        Assert.Empty(problems);
    }

    [Fact]
    public void PluralTextsHaveAllForms()
    {
        var keys = L.AllKeys().ToList();
        foreach (var baseKey in keys.Where(k => k.EndsWith("_other")).Select(k => k[..^6]))
            foreach (var form in new[] { "one", "few", "many", "other" })
                Assert.Contains(baseKey + "_" + form, keys);
    }

    [Theory]
    [InlineData("pl", 1, "one")]
    [InlineData("pl", 2, "few")]
    [InlineData("pl", 4, "few")]
    [InlineData("pl", 5, "many")]
    [InlineData("pl", 12, "many")]
    [InlineData("pl", 22, "few")]
    [InlineData("pl", 25, "many")]
    [InlineData("fr", 0, "one")]
    [InlineData("fr", 1, "one")]
    [InlineData("fr", 2, "other")]
    [InlineData("en", 1, "one")]
    [InlineData("en", 0, "other")]
    [InlineData("zh-Hant", 1, "other")]
    public void PluralRules(string lang, int n, string expected) => Assert.Equal(expected, L.PluralCategory(lang, n));

    [Fact]
    public void PolishPluralsReadNaturally()
    {
        L.SetLanguage("pl");
        try
        {
            Assert.Equal("Znaleziono 1 mod", L.Plural("SearchResults", 1));
            Assert.Equal("Znaleziono 3 mody", L.Plural("SearchResults", 3));
            Assert.Equal("Znaleziono 5 modów", L.Plural("SearchResults", 5));
            Assert.Equal("Znaleziono 22 mody", L.Plural("SearchResults", 22));
        }
        finally { L.SetLanguage("en"); }
    }

    [Theory]
    [InlineData("pl-PL", "pl")]
    [InlineData("fr-CA", "fr")]
    [InlineData("zh-TW", "zh-Hant")]
    [InlineData("zh-HK", "zh-Hant")]
    [InlineData("zh-CN", "en")]
    [InlineData("de-DE", "en")]
    [InlineData("en-GB", "en")]
    public void FollowsWindowsLanguageWithEnglishFallback(string windows, string expected) =>
        Assert.Equal(expected, L.ResolveLanguage(null, CultureInfo.GetCultureInfo(windows)));

    /// <summary>Keys of each window; within one window no two texts may share an Alt letter, in any language.</summary>
    public static readonly Dictionary<string, string[]> Windows = new()
    {
        ["Main"] = ["LblShow", "LblSearch", "LblMods", "LblDetails", "LblStatus", "BtnInstall", "BtnUpdateTo", "BtnReinstall", "BtnDownload", "BtnPlay",
                    "BtnOpenManual", "BtnUninstall", "BtnChooseFolder", "BtnStorePage", "BtnModPage", "BtnUpdateAll_other", "BtnCheckUpdates", "BtnSettings", "BtnHelp"],
        ["Settings"] = ["LblLanguage", "ChkCheckAtStart", "ChkSpeakStatus", "ChkTestVersions", "ChkDeleteDownloads", "LblChosenFolders", "BtnRemoveFolder", "BtnOpenLogFolder"],
        ["Update"] = ["LblChanges", "BtnUpdateNow", "BtnLater", "BtnSkipVersion"],
        ["Result"] = ["LblResult", "BtnPlay", "BtnOpenManual", "BtnClose"],
        ["Help"] = ["LblHelpText", "BtnClose"],
        ["Progress"] = ["LblCurrentStep"],
        ["Dialog"] = ["BtnYes", "BtnNo"],
        ["Retry"] = ["BtnTryAgain"],
        ["Runtime"] = ["BtnOpenDownloadPage", "BtnContinue"],
    };

    [GeneratedRegex(@"&(.)")]
    private static partial Regex Mnemonic();

    [Fact]
    public void NoDuplicateAltLettersInAnyWindowAndLanguage()
    {
        var problems = new List<string>();
        foreach (var lang in new[] { "en" }.Concat(Langs))
        {
            var culture = lang == "en" ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(lang);
            foreach (var (window, keys) in Windows)
            {
                var letters = new Dictionary<char, string>();
                foreach (var key in keys)
                {
                    var text = L.TryGet(key, culture)!;
                    var m = Mnemonic().Match(text.Replace("&&", ""));
                    if (!m.Success) { if (key.StartsWith("Lbl") || key.StartsWith("Btn") && key is not ("BtnOK" or "BtnCancel")) problems.Add($"{lang} {window}: {key} has no Alt letter"); continue; }
                    var c = char.ToUpperInvariant(m.Groups[1].Value[0]);
                    if (letters.TryGetValue(c, out var other)) problems.Add($"{lang} {window}: {key} and {other} both use Alt+{c}");
                    else letters[c] = key;
                }
            }
        }
        Assert.Empty(problems);
    }
}
