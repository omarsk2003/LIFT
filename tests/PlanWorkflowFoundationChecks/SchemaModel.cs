using System.Text.Json;
using System.Text.Json.Nodes;
using LIFT.Services;

/// <summary>Answers any structured request with values the request's own format allows, so checks follow the real contract.</summary>
internal static class SchemaModel
{
    public static string Answer(object? format, Func<int, int>? pick = null) =>
        Value(JsonSerializer.SerializeToNode(format)!, "", pick ?? (_ => 0))!.ToJsonString();

    private static JsonNode? Value(JsonNode schema, string key, Func<int, int> pick)
    {
        if (schema["enum"] is JsonArray options) return options[pick(options.Count)]!.DeepClone();
        if ((string?)schema["type"] != "object") return JsonValue.Create(key == "title" ? "Synthetic plan" : "Easy pace");
        var result = new JsonObject();
        foreach (var (name, child) in schema["properties"]!.AsObject()) result[name] = Value(child!, name, pick);
        return result;
    }
}
