using Json.Schema;
using LirinsWorkshop.Core.Catalog;
using Xunit;

namespace LirinsWorkshop.Core.Tests;

/// <summary>The ready-to-copy workshop.json files in docs must be valid, so Lirin can copy them as they are.</summary>
public class DocsTests
{
    public static TheoryData<string> Files()
    {
        var d = new TheoryData<string>();
        foreach (var f in Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "docs"), "*.json", SearchOption.AllDirectories))
            d.Add(Path.GetRelativePath(AppContext.BaseDirectory, f));
        return d;
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void WorkshopJsonFilesInDocsAreValid(string relative)
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, relative));
        using var doc = System.Text.Json.JsonDocument.Parse(text);
        var schema = SchemaHolder.Schema;
        var result = schema.Evaluate(doc.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
        Assert.True(result.IsValid, relative + ": " + string.Join("; ", (result.Details ?? []).Where(x => x.Errors is { Count: > 0 }).SelectMany(x => x.Errors!.Select(e => x.InstanceLocation + " " + e.Value))));
        var recipe = Core.Util.Json.Deserialize<Recipe>(text)!;
        Assert.Empty(RecipeValidator.Validate(recipe));
    }

    [Fact]
    public void ThereIsOneSuggestedFilePerCatalogMod()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "docs", "suggested-workshop-json");
        Assert.Equal(18, Directory.EnumerateFiles(dir, "*.workshop.json").Count());
    }

    [Fact]
    public void SchemaRejectsABrokenRecipe()
    {
        var schema = SchemaHolder.Schema;
        using var bad = System.Text.Json.JsonDocument.Parse("""{ "schemaVersion": 1, "id": "Bad Id", "name": "x", "repo": "x", "description": {}, "stores": {}, "gameCheck": { "anyOf": [["../evil.exe"]] }, "install": { "type": "quantum" } }""");
        Assert.False(schema.Evaluate(bad.RootElement).IsValid);
    }
}
