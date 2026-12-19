using Json.Schema;

namespace LirinsWorkshop.Core.Tests;

/// <summary>The schema is loaded once: JsonSchema.Net registers schemas by their $id.</summary>
internal static class SchemaHolder
{
    private static readonly Lazy<JsonSchema> Lazy = new(() =>
        JsonSchema.FromText(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog", "workshop.schema.json"))));

    public static JsonSchema Schema => Lazy.Value;
}
