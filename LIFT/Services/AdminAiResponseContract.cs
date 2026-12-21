using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LIFT.Services;

public sealed class AdminAiResponse
{
    public required string Action { get; set; }
    public required string Answer { get; set; }
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? Specialty { get; set; }
    public string? Code { get; set; }
    public decimal? DiscountPercent { get; set; }
    public JsonElement? Parameters { get; set; }
}

public static class AdminAiResponseContract
{
    private static readonly string[] Creations = ["create_client", "create_coach", "create_nutritionist", "create_promo"];
    private static IEnumerable<PropertyInfo> Fields(Type type) => type.GetProperties()
        .Where(p => !p.Name.Contains("Password", StringComparison.OrdinalIgnoreCase));

    private static bool Required(string action, PropertyInfo p) =>
        action == "edit_client" ? p.Name == "UserId" :
        p.GetCustomAttribute<RequiredAttribute>() is not null ||
        (p.PropertyType.IsValueType && Nullable.GetUnderlyingType(p.PropertyType) is null);

    private static object FieldSchema(PropertyInfo p)
    {
        var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
        var kind = t == typeof(bool) ? "boolean" : t == typeof(int) ? "integer" : t == typeof(decimal) ? "number" : "string";
        var nullable = Nullable.GetUnderlyingType(p.PropertyType) is not null ||
            (!p.PropertyType.IsValueType && new NullabilityInfoContext().Create(p).WriteState == NullabilityState.Nullable);
        var schema = new Dictionary<string, object> { ["type"] = nullable ? new[] { kind, "null" } : kind };
        if (p.GetCustomAttribute<StringLengthAttribute>() is { } length) schema["maxLength"] = length.MaximumLength;
        if (t == typeof(Guid)) schema["format"] = "uuid";
        if (t == typeof(DateOnly)) schema["format"] = "date";
        if (t == typeof(DateTimeOffset)) schema["format"] = "date-time";
        return schema;
    }

    public static object Schema => new
    {
        anyOf = new[] { "answer" }.Concat(Creations).Concat(AdminAiOperations.Forms.Keys).Select(action =>
        {
            var properties = new Dictionary<string, object>
            {
                ["action"] = new { type = "string", @enum = new[] { action } },
                ["answer"] = new { type = "string", maxLength = 8000 }
            };
            if (action.StartsWith("create_", StringComparison.Ordinal) && action != "create_promo" && action != "create_admin")
            {
                properties["fullName"] = new { type = new[] { "string", "null" }, maxLength = 120 };
                properties["email"] = new { type = new[] { "string", "null" }, maxLength = 256 };
                properties["specialty"] = new { type = new[] { "string", "null" }, maxLength = 100 };
            }
            if (action == "create_promo")
            {
                properties["code"] = new { type = new[] { "string", "null" }, maxLength = 50 };
                properties["discountPercent"] = new { type = new[] { "number", "null" }, minimum = 0.01, maximum = 99.99 };
            }
            if (AdminAiOperations.Forms.TryGetValue(action, out var form))
                properties["parameters"] = new { type = new[] { "object", "null" },
                    properties = Fields(form).ToDictionary(p => p.Name, FieldSchema), additionalProperties = false };
            return new { type = "object", properties, required = new[] { "action", "answer" }, additionalProperties = false };
        }).ToArray()
    };

    public static AdminAiResponse Parse(string raw)
    {
        var response = JsonSerializer.Deserialize<AdminAiResponse>(raw, new JsonSerializerOptions
        { PropertyNameCaseInsensitive = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow })
            ?? throw new InvalidDataException("Empty admin response.");
        if (response.Action is null || response.Answer is null || response.Answer.Length > 8000 ||
            !(response.Action == "answer" || Creations.Contains(response.Action) || AdminAiOperations.Forms.ContainsKey(response.Action)))
            throw new InvalidDataException("Unsupported admin response.");
        return response;
    }

    // Validate the actual supplied fields before displaying an executable draft.
    // Private credentials are entered only in the existing confirmation form.
    public static bool ValidParameters(string action, JsonElement parameters)
    {
        if (!AdminAiOperations.Forms.TryGetValue(action, out var type) || parameters.ValueKind != JsonValueKind.Object) return false;
        var fields = Fields(type).ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        var supplied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        object? instance;
        try { instance = parameters.Deserialize(type, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }); }
        catch (JsonException) { return false; }
        if (instance is null) return false;
        foreach (var field in parameters.EnumerateObject())
        {
            if (!fields.TryGetValue(field.Name, out var property) || !supplied.Add(field.Name)) return false;
            var value = property.GetValue(instance);
            if (value is Guid guid && guid == Guid.Empty) return false;
            if (!Validator.TryValidateProperty(value, new ValidationContext(instance) { MemberName = property.Name }, null)) return false;
        }
        return fields.Values.Where(p => Required(action, p)).All(p => supplied.Contains(p.Name));
    }
}
