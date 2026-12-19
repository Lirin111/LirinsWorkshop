// Builds index.json for Lirin's Workshop. Run by .github/workflows/index.yml every hour.
// Usage: IndexBuilder --catalog catalog/mods.json --out out/index.json [--previous old/index.json] [--owner Lirin111]
// The GitHub token is read from the GITHUB_TOKEN environment variable and never written anywhere.
using System.Text.Json;
using System.Text.Json.Nodes;
using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Util;

var opts = ParseArgs(args);
string catalogPath = opts.GetValueOrDefault("--catalog", "catalog/mods.json");
string outPath = opts.GetValueOrDefault("--out", "index.json");
string? previousPath = opts.GetValueOrDefault("--previous");
string owner = opts.GetValueOrDefault("--owner", "Lirin111");
int refreshDays = int.Parse(opts.GetValueOrDefault("--refresh-days", "7"));
var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN");
if (string.IsNullOrWhiteSpace(token)) token = null;

var catalog = CatalogFile.Parse(File.ReadAllText(catalogPath));

// Validate every catalog recipe before using it; a broken catalog must fail the run, not publish nonsense.
var problems = new List<string>();
foreach (var m in catalog.Mods)
{
    var r = Json.Deserialize<Recipe>(m);
    if (r is null) { problems.Add("unreadable recipe"); continue; }
    foreach (var p in RecipeValidator.Validate(r)) problems.Add($"{r.Id}: {p}");
}
if (problems.Count > 0)
{
    Console.Error.WriteLine("Catalog problems:");
    foreach (var p in problems) Console.Error.WriteLine("  " + p);
    return 2;
}

IndexFile? previous = previousPath is not null && File.Exists(previousPath) ? IndexClient.TryParse(File.ReadAllText(previousPath)) : null;

using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
http.DefaultRequestHeaders.UserAgent.ParseAdd("LirinsWorkshop-IndexBuilder");
var source = new GitHubIndexSource(http, owner, token) { ComputeMissingDigests = true };
IndexFile index;
try
{
    index = await source.BuildAsync(catalog, previous, CancellationToken.None);
}
catch (Exception e)
{
    Console.Error.WriteLine("Index build failed, the previous index stays published: " + e.Message);
    return 1;
}

// Workshop.json recipes from repositories are checked too; broken ones are reported but do not stop the index.
foreach (var mod in index.Mods.Where(m => m.RecipeSource == "workshop.json"))
{
    if (mod.RecipeTooNew) { Console.WriteLine($"note: {mod.Repo}: workshop.json schemaVersion {mod.RecipeSchemaVersion} is newer than this builder"); continue; }
    var r = mod.GetRecipe();
    if (r is null) { index.Warnings.Add($"{mod.Repo}: workshop.json cannot be read"); continue; }
    foreach (var p in RecipeValidator.Validate(r)) index.Warnings.Add($"{mod.Repo}: workshop.json: {p}");
}

foreach (var w in index.Warnings) Console.WriteLine("warning: " + w);
Console.WriteLine($"{index.Mods.Count(m => !m.Hidden)} visible mods, {index.Mods.Count(m => m.Hidden)} hidden, {index.Loaders.Count} loader versions, {index.App.Releases.Count} app releases");

bool changed = true;
if (previous is not null)
{
    changed = Normalize(Json.Serialize(index)) != Normalize(Json.Serialize(previous));
    if (!changed && DateTimeOffset.UtcNow - previous.Generated >= TimeSpan.FromDays(refreshDays))
    {
        Console.WriteLine($"No changes, but the index is {refreshDays} days old: refreshing its date.");
        changed = true;
    }
}
if (changed)
{
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
    File.WriteAllText(outPath, Json.Serialize(index) + "\n");
    Console.WriteLine("index written: " + outPath);
}
else Console.WriteLine("index unchanged");

var gho = Environment.GetEnvironmentVariable("GITHUB_OUTPUT");
if (!string.IsNullOrEmpty(gho)) File.AppendAllText(gho, $"changed={(changed ? "true" : "false")}\n");
return 0;

static string Normalize(string json)
{
    // Compare without the volatile fields.
    var node = JsonNode.Parse(json)!.AsObject();
    node.Remove("generated");
    node.Remove("warnings");
    return node.ToJsonString();
}

static Dictionary<string, string> ParseArgs(string[] a)
{
    var d = new Dictionary<string, string>();
    for (int i = 0; i + 1 < a.Length; i += 2) d[a[i]] = a[i + 1];
    return d;
}
