using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;

namespace LeadDiscovery.Infrastructure.AI.Validation;

/// <summary>AI çıktılarını kullanılmadan önce JSON Schema'ya karşı doğrular.</summary>
public static class JsonSchemaValidator
{
    // Lazy: GetOrAdd fabrikası eşzamanlı çağrılabilir; JsonSchema.Net aynı $id'yi iki kez kaydetmeyi reddeder.
    private static readonly ConcurrentDictionary<string, Lazy<JsonSchema>> Cache = new();

    /// <returns>Boş liste = geçerli.</returns>
    public static IReadOnlyList<SchemaViolation> Validate(JsonNode? instance, string schemaText)
    {
        var schema = Cache.GetOrAdd(schemaText, static text => new Lazy<JsonSchema>(() => Build(text))).Value;
        var element = JsonSerializer.SerializeToElement(instance);
        var results = schema.Evaluate(element, new EvaluationOptions { OutputFormat = OutputFormat.List });
        if (results.IsValid)
            return [];

        var violations = new List<SchemaViolation>();
        foreach (var detail in results.Details ?? [])
        {
            if (detail.Errors is null)
                continue;

            var path = detail.InstanceLocation.ToString();
            foreach (var (keyword, message) in detail.Errors)
                violations.Add(new SchemaViolation(path.Length == 0 ? "/" : path, keyword, message));
        }

        if (violations.Count == 0)
            violations.Add(new SchemaViolation("/", "schema", "Şema doğrulaması başarısız (ayrıntı yok)."));

        return violations;
    }

    // Her şema kendi kayıt defterini kullanır: küresel kayıt defterinde $id çakışması olmaz.
    private static JsonSchema Build(string schemaText) =>
        JsonSchema.FromText(schemaText, new BuildOptions { SchemaRegistry = new SchemaRegistry() });
}
