using System.Text.Json;
using System.Text.Json.Serialization;
using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Util;
using LirinsWorkshop.Core.Versioning;

namespace LirinsWorkshop.Core.Index;

/// <summary>index.json: everything the app needs to know about the mods, built every hour by tools/IndexBuilder.</summary>
public sealed class IndexFile
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public DateTimeOffset Generated { get; set; }
    /// <summary>Where the data came from: index, github-api, built-in or cache.</summary>
    public string? Origin { get; set; }
    public string Owner { get; set; } = "Lirin111";
    public AppReleases App { get; set; } = new();
    public List<IndexMod> Mods { get; set; } = [];
    public List<LoaderRelease> Loaders { get; set; } = [];
    public List<string> Warnings { get; set; } = [];

    public IndexMod? FindMod(string id) => Mods.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase));

    public LoaderRelease? FindLoader(string name, string version)
    {
        var want = ModVersion.ParseOrNull(version);
        return Loaders.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)
            && want is not null && ModVersion.ParseOrNull(l.Version)?.Equals(want) == true);
    }
}

public sealed class AppReleases
{
    public string Repo { get; set; } = "Lirin111/LirinsWorkshop";
    public List<IndexRelease> Releases { get; set; } = [];
}

public sealed class IndexMod
{
    public string Id { get; set; } = "";
    public string Repo { get; set; } = "";
    public List<string> Repos { get; set; } = [];
    public string Name { get; set; } = "";
    /// <summary>The GitHub repository description.</summary>
    public string? RepoDescription { get; set; }
    public string HtmlUrl { get; set; } = "";
    public string? DefaultBranch { get; set; }
    /// <summary>workshop.json, catalog or none.</summary>
    public string RecipeSource { get; set; } = "none";
    /// <summary>The recipe as raw JSON, so that recipes with a newer schema survive and can be reported.</summary>
    public JsonElement? Recipe { get; set; }
    public List<IndexRelease> Releases { get; set; } = [];
    public bool Hidden { get; set; }
    /// <summary>Thunderstore packages needed by this mod (the mod itself first), for source thunderstore.</summary>
    public List<ThunderstorePackage> ThunderstorePackages { get; set; } = [];

    [JsonIgnore] private Recipe? _recipe;
    [JsonIgnore] private bool _recipeParsed;

    public int RecipeSchemaVersion =>
        Recipe is { ValueKind: JsonValueKind.Object } r && r.TryGetProperty("schemaVersion", out var v) && v.TryGetInt32(out var n) ? n : 0;

    /// <summary>True when the recipe needs a newer version of the app.</summary>
    public bool RecipeTooNew => Recipe is not null && RecipeSchemaVersion > Catalog.Recipe.SupportedSchemaVersion;

    /// <summary>The parsed recipe, or null when there is none, it is too new, or it is broken.</summary>
    public Recipe? GetRecipe()
    {
        if (_recipeParsed) return _recipe;
        _recipeParsed = true;
        if (Recipe is null || RecipeTooNew) return null;
        try { _recipe = Json.Deserialize<Recipe>(Recipe.Value); }
        catch (JsonException) { _recipe = null; }
        return _recipe;
    }
}

public sealed class IndexRelease
{
    public string Tag { get; set; } = "";
    public string? Name { get; set; }
    public DateTimeOffset? Date { get; set; }
    public bool Prerelease { get; set; }
    public string? Notes { get; set; }
    public List<IndexAsset> Assets { get; set; } = [];

    [JsonIgnore] public ModVersion? Version => ModVersion.ParseOrNull(Tag);
}

public sealed class IndexAsset
{
    public string Name { get; set; } = "";
    public long Size { get; set; }
    public string Url { get; set; } = "";
    /// <summary>Lower-case hex sha256, or null for old files without a digest.</summary>
    public string? Sha256 { get; set; }
}

public sealed class LoaderRelease
{
    public string Name { get; set; } = "MelonLoader";
    public string Version { get; set; } = "";
    public string Tag { get; set; } = "";
    public List<IndexAsset> Assets { get; set; } = [];
}

public sealed class ThunderstorePackage
{
    /// <summary>Namespace-Name, for example Lirin-Blind_Accessibility.</summary>
    public string FullName { get; set; } = "";
    public string Version { get; set; } = "";
    public string DownloadUrl { get; set; } = "";
    public long Size { get; set; }
    public string? Sha256 { get; set; }
    public DateTimeOffset? Date { get; set; }
    public List<string> Dependencies { get; set; } = [];
    public string? PackageUrl { get; set; }
}
