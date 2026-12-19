using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LirinsWorkshop.Core.Util;

public static class Json
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static T? Deserialize<T>(string text) => JsonSerializer.Deserialize<T>(text, Options);
    public static T? Deserialize<T>(JsonElement el) => el.Deserialize<T>(Options);
    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T? ReadFile<T>(string path) where T : class
    {
        if (!File.Exists(path)) return null;
        return Deserialize<T>(File.ReadAllText(path));
    }

    /// <summary>Writes through a temporary file and a rename so that a crash never leaves half a file.</summary>
    public static void WriteFileAtomic<T>(string path, T value) => FileUtil.WriteAllTextAtomic(path, Serialize(value));
}
