using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Infrastructure.AI.Prompts;
using LeadDiscovery.Infrastructure.AI.Validation;

namespace LeadDiscovery.Infrastructure.AI;

/// <summary>Doğrulanmış yapılandırılmış çıktı. Ham model içeriği bilerek taşınmaz.</summary>
/// <param name="Provenance">Başarılı denemenin izlenebilirlik bilgisi.</param>
/// <param name="Attempts">Toplam çağrı sayısı (1 = onarım gerekmedi).</param>
/// <param name="InputTokens">Tüm denemelerin toplamı.</param>
/// <param name="OutputTokens">Tüm denemelerin toplamı.</param>
/// <param name="TotalCostUsd">Tüm denemelerin toplam tahmini maliyeti.</param>
public sealed record StructuredResult<T>(
    T Value,
    AiProvenance Provenance,
    int Attempts,
    int InputTokens,
    int OutputTokens,
    decimal TotalCostUsd);

/// <summary>
/// Prompt şablonunu çalıştırır, yanıtı JSON'a çevirir, şemaya (ve isteğe bağlı anlamsal kurallara) karşı doğrular
/// ve tipli nesneye dönüştürür. Geçersiz yanıtta ihlal listesini modele bildirerek sınırlı sayıda onarım denemesi
/// yapar; hâlâ geçersizse <see cref="LlmInvalidResponseException"/> fırlatır — doğrulanmamış çıktı asla döndürülmez.
/// </summary>
public sealed class StructuredLlmClient(ILlmProvider provider)
{
    /// <summary>Çağrı başına en fazla onarım denemesi. Maliyet ve gecikme sınırıdır.</summary>
    public const int MaxRepairAttemptsLimit = 3;

    /// <summary>Bundan uzun yanıtlar ayrıştırılmadan reddedilir.</summary>
    public const int MaxContentChars = 200_000;

    private const int MaxReportedViolations = 10;

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        // Sayısal enum değerleri kabul edilmez: sözleşme yalnızca sabit İngilizce string anahtarlar tanımlar.
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
        PropertyNameCaseInsensitive = true
    };

    /// <param name="maxRepairAttempts">0..<see cref="MaxRepairAttemptsLimit"/>; 0 = tek deneme.</param>
    /// <param name="semanticValidator">Şemanın ifade edemediği kurallar (ör. kimlik referans bütünlüğü).</param>
    /// <exception cref="LlmInvalidResponseException">Onarım denemeleri tükendi.</exception>
    /// <exception cref="LlmProviderException">Sağlayıcı hatası, zaman aşımı veya bütçe aşımı.</exception>
    public async Task<StructuredResult<T>> CompleteAsync<T>(
        PromptTemplate prompt,
        IReadOnlyDictionary<string, string> variables,
        LlmCostBudget? budget = null,
        int maxRepairAttempts = 1,
        Func<T, IReadOnlyList<SchemaViolation>>? semanticValidator = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        ArgumentNullException.ThrowIfNull(variables);
        ArgumentOutOfRangeException.ThrowIfNegative(maxRepairAttempts);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxRepairAttempts, MaxRepairAttemptsLimit);

        var userPrompt = prompt.RenderUser(variables);
        var totalCost = 0m;
        var inputTokens = 0;
        var outputTokens = 0;
        IReadOnlyList<SchemaViolation> violations = [];
        var maxAttempts = 1 + maxRepairAttempts;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            var request = new LlmRequest
            {
                PromptId = prompt.Id,
                PromptVersion = prompt.Version,
                SystemPrompt = prompt.SystemPrompt,
                UserPrompt = attempt == 1 ? userPrompt : userPrompt + BuildRepairSuffix(violations),
                JsonSchema = prompt.OutputSchemaJson,
                Variables = variables,
                Budget = budget,
                MaxOutputTokens = prompt.MaxOutputTokens ?? 2000
            };

            var response = await provider.CompleteAsync(request, cancellationToken).ConfigureAwait(false);
            totalCost += response.EstimatedCostUsd;
            inputTokens += response.InputTokens;
            outputTokens += response.OutputTokens;

            if (TryParseAndValidate(response.Content, prompt.OutputSchemaJson, semanticValidator, out var value, out violations))
                return new StructuredResult<T>(value, response.Provenance, attempt, inputTokens, outputTokens, totalCost);
        }

        throw new LlmInvalidResponseException(prompt.VersionId, maxAttempts, violations.Select(violation => violation.ToSafeString()).ToList());
    }

    private static bool TryParseAndValidate<T>(
        string content,
        string schema,
        Func<T, IReadOnlyList<SchemaViolation>>? semanticValidator,
        out T value,
        out IReadOnlyList<SchemaViolation> violations)
    {
        value = default!;

        if (content.Length > MaxContentChars)
        {
            violations = [new SchemaViolation("/", "size", "Response is too long.")];
            return false;
        }

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(ExtractJsonObject(content));
        }
        catch (JsonException ex)
        {
            violations = [new SchemaViolation("/", "json", $"Response is not valid JSON: {ex.Message}")];
            return false;
        }

        var schemaViolations = JsonSchemaValidator.Validate(node, schema);
        if (schemaViolations.Count > 0)
        {
            violations = schemaViolations.Take(MaxReportedViolations).ToList();
            return false;
        }

        T? parsed;
        try
        {
            parsed = node.Deserialize<T>(JsonOptions);
        }
        catch (JsonException ex)
        {
            violations = [new SchemaViolation("/", "deserialize", $"Response could not be converted to the expected type: {ex.Message}")];
            return false;
        }

        if (parsed is null)
        {
            violations = [new SchemaViolation("/", "deserialize", "Response converted to an empty object.")];
            return false;
        }

        var semanticViolations = semanticValidator?.Invoke(parsed) ?? [];
        if (semanticViolations.Count > 0)
        {
            violations = semanticViolations.Take(MaxReportedViolations).ToList();
            return false;
        }

        value = parsed;
        violations = [];
        return true;
    }

    /// <summary>Modeller bazen JSON'u ```json çiti veya açıklama metniyle sarar; ilk '{' ile son '}' arasını alır.</summary>
    internal static string ExtractJsonObject(string content)
    {
        var start = content.IndexOf('{');
        var end = content.LastIndexOf('}');
        return start >= 0 && end > start ? content[start..(end + 1)] : content;
    }

    private static string BuildRepairSuffix(IReadOnlyList<SchemaViolation> violations) =>
        "\n\nYour previous response was rejected for these problems:\n- " +
        string.Join("\n- ", violations.Select(violation => $"{violation.Path}: {violation.Keyword} — {violation.Message}")) +
        "\nReturn only the corrected JSON object, with no markdown and no commentary.";
}
