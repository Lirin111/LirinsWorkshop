using System.Text.Json;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Index;

/// <summary>catalog/mods.json: recipes for mods whose repository has no workshop.json, and repositories to hide.</summary>
public sealed class CatalogFile
{
    public int SchemaVersion { get; set; } = 1;
    /// <summary>Repository names never shown.</summary>
    public List<string> Hidden { get; set; } = [];
    /// <summary>Recipes as raw JSON objects.</summary>
    public List<JsonElement> Mods { get; set; } = [];

    public static CatalogFile Parse(string json) => Json.Deserialize<CatalogFile>(json) ?? new CatalogFile();

    public static string? RecipeRepo(JsonElement recipe) =>
        recipe.TryGetProperty("repo", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() : null;

    public static IEnumerable<string> RecipeExtraRepos(JsonElement recipe) =>
        recipe.TryGetProperty("extraRepos", out var r) && r.ValueKind == JsonValueKind.Array
            ? r.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!)
            : [];
}
