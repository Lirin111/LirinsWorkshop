using System.Text.RegularExpressions;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Catalog;

/// <summary>Checks the meaning of a recipe beyond its JSON shape. Returns a list of problems in English (for logs and tests).</summary>
public static partial class RecipeValidator
{
    [GeneratedRegex(@"^[a-z0-9][a-z0-9-]*$")]
    private static partial Regex IdRegex();

    public static List<string> Validate(Recipe r)
    {
        var p = new List<string>();
        if (r.SchemaVersion < 1) p.Add("schemaVersion must be 1 or higher");
        if (!IdRegex().IsMatch(r.Id ?? "")) p.Add($"id '{r.Id}' must use lower-case letters, digits and dashes");
        if (string.IsNullOrWhiteSpace(r.Name)) p.Add("name is missing");
        if (string.IsNullOrWhiteSpace(r.Repo)) p.Add("repo is missing");
        if (!r.Description.ContainsKey("en")) p.Add("description needs an English (en) text");
        if (r.Source is not ("github" or "thunderstore")) p.Add($"source '{r.Source}' must be github or thunderstore");
        if (!InstallTypes.All.Contains(r.Install.Type)) p.Add($"install type '{r.Install.Type}' is unknown");
        if (r.GameCheck.AnyOf.Count == 0 || r.GameCheck.AnyOf.Any(a => a.Count == 0)) p.Add("gameCheck.anyOf needs at least one non-empty list of files");
        foreach (var f in r.GameCheck.AnyOf.SelectMany(a => a))
            if (FileUtil.SafeRelative(f) is null) p.Add($"gameCheck path '{f}' is not a safe relative path");
        if (r.GameExe is not null && FileUtil.SafeRelative(r.GameExe) is null) p.Add("gameExe is not a safe relative path");
        if (r.Stores.Steam.Count + r.Stores.Gog.Count + r.Stores.Epic.Count == 0) p.Add("stores has no store id");

        switch (r.Install.Type)
        {
            case InstallTypes.Files:
                if (r.Install.Files.Count == 0) p.Add("install type files needs install.files");
                foreach (var f in r.Install.Files)
                {
                    if (string.IsNullOrWhiteSpace(f.From)) p.Add("install.files entry without from");
                    if (f.To.Length > 0 && f.To != "/" && FileUtil.SafeRelative(f.To.TrimEnd('/')) is null) p.Add($"install.files to '{f.To}' is not a safe relative path");
                }
                break;
            case InstallTypes.Setup:
                if (r.Install.Setup is null) { p.Add("install type setup needs install.setup"); break; }
                if (r.Install.Setup.SilentArgs is not null && r.Install.Setup.SuccessExitCodes.Count == 0) p.Add("setup.successExitCodes is empty");
                if (r.InstalledCheck.Files.Count == 0 && r.InstalledCheck.RegistryKey is null) p.Add("setup mods need installedCheck.files or installedCheck.registryKey, the result is checked by them");
                break;
            case InstallTypes.Thunderstore:
                if (r.Install.Thunderstore is null || string.IsNullOrWhiteSpace(r.Install.Thunderstore.Namespace) || string.IsNullOrWhiteSpace(r.Install.Thunderstore.Name))
                    p.Add("install type thunderstore needs install.thunderstore namespace and name");
                if (r.Source != "thunderstore") p.Add("install type thunderstore needs source thunderstore");
                break;
        }
        if (r.Install.TargetFolder is not null && FileUtil.SafeRelative(r.Install.TargetFolder) is null) p.Add("install.targetFolder is not a safe relative path");
        if (r.Loader is not null)
        {
            if (!string.Equals(r.Loader.Name, "MelonLoader", StringComparison.OrdinalIgnoreCase)) p.Add($"loader '{r.Loader.Name}' is not supported");
            if (Versioning.ModVersion.ParseOrNull(r.Loader.Version) is null) p.Add("loader.version is not a version");
            if (r.Loader.Architecture is not ("auto" or "x86" or "x64")) p.Add("loader.architecture must be auto, x86 or x64");
            if (r.Loader.Architecture == "auto" && string.IsNullOrWhiteSpace(r.GameExe)) p.Add("loader.architecture auto needs gameExe");
        }
        if (r.Install.Type != InstallTypes.Setup && r.Install.Type != InstallTypes.Thunderstore && r.InstalledCheck.Files.Count == 0)
            p.Add("installedCheck.files is empty");
        foreach (var f in r.InstalledCheck.Files.Concat(r.InstalledCheck.ExactFiles).Concat(r.InstalledCheck.KnownHashes.Select(k => k.File)))
            if (FileUtil.SafeRelative(f) is null) p.Add($"installedCheck path '{f}' is not a safe relative path");
        foreach (var k in r.InstalledCheck.KnownHashes)
        {
            if (FileUtil.NormalizeSha256(k.Sha256) is null) p.Add($"known hash for '{k.File}' is not a sha256");
            if (Versioning.ModVersion.ParseOrNull(k.Version) is null) p.Add($"known hash for '{k.File}' has no valid version");
        }
        if (r.InstalledCheck.VersionFile?.Regex is { } rx)
        {
            try { _ = new Regex(rx); } catch (ArgumentException) { p.Add("installedCheck.versionFile.regex is not valid"); }
        }
        return p;
    }
}
