using System.Text.Json;

namespace KotoPeek.Services;

internal static class JsonExtensions
{
    /// <summary>The value, or null when it is missing or null.</summary>
    public static JsonElement? Get(this JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out JsonElement value) && value.ValueKind != JsonValueKind.Null
            ? value
            : null;

    public static IEnumerable<JsonElement> Items(this JsonElement? json) =>
        json is { ValueKind: JsonValueKind.Array } list ? list.EnumerateArray() : Enumerable.Empty<JsonElement>();

    /// <summary>[["shop", "store"], ...] -> "shop; store", ...</summary>
    public static string[] Meanings(this IEnumerable<JsonElement> groups) =>
        groups.Select(group => string.Join("; ", group.EnumerateArray().Select(meaning => meaning.GetString()))).ToArray();
}
