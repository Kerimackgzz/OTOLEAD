using System.Text.Json;
using System.Text.Json.Nodes;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI.Icp;

namespace LeadDiscovery.Infrastructure.AI.Prompts;

internal sealed record LeadAnalyzeBatchCandidate(
    int Index,
    LeadAnalyzePromptCandidate Candidate);

internal sealed record LeadAnalyzeBatchInput(
    ProductBrief Product,
    LeadAnalysisIcp ApprovedIcp,
    IReadOnlyList<LeadAnalyzeBatchCandidate> Candidates);

/// <summary>
/// <c>lead.analyze.batch@1.0.0</c>: aynı kuralları <see cref="LeadAnalyzePromptV1"/> ile paylaşır, ama birkaç adayı TEK
/// çağrıda analiz eder. Sistem prompt'u ve şema aday başına tekrar etmediği için aday başına maliyet düşer. Yanıt
/// <c>{"analyses":[{"candidateIndex":n, ...tek adayın analizi...}]}</c> biçimindedir ve her giriş tek adaya aittir.
/// </summary>
public static class LeadAnalyzeBatchPromptV1
{
    public const string Id = "lead.analyze.batch";

    public const string Version = "1.0.0";

    /// <summary>Bir toplu çağrıdaki en çok aday. Daha fazlası birden çok çağrıya bölünür.</summary>
    public const int MaxBatchSize = 5;

    private const string BatchRules = """


        BATCH MODE: the input contains several candidates under "candidates", each with an "index". Assess every candidate
        independently with all the rules above and never mix facts between candidates. Respond with a single JSON object
        {"analyses": [ ... ]} that has exactly one entry per candidate. Each entry is that candidate's analysis object
        (the fields described by the schema) plus "candidateIndex" equal to the candidate's input index. Evidence ids only
        need to be unique within one entry. Do not add, drop or reorder fields.
        """;

    private const string UserTemplate = """
        Assess each candidate against the approved ICP.

        Output language for free-text fields: {{outputLanguage}}

        Input (JSON data only):
        {{inputJson}}
        """;

    public static readonly PromptTemplate Template = new(
        Id,
        Version,
        LeadAnalyzePromptV1.SystemPrompt + BatchRules,
        UserTemplate,
        BuildSchema(EmbeddedResources.Read("lead-analysis.v1.schema.json"), MaxBatchSize),
        MaxOutputTokens: 6000);

    public static IReadOnlyDictionary<string, string> BuildVariables(LeadAnalysisBatchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var input = new LeadAnalyzeBatchInput(
            request.Product,
            request.ApprovedIcp,
            request.Candidates
                .Select((candidate, index) => new LeadAnalyzeBatchCandidate(index, LeadAnalyzePromptV1.ToPromptCandidate(candidate)))
                .ToList());

        return new Dictionary<string, string>
        {
            ["outputLanguage"] = request.OutputLanguage,
            ["inputJson"] = JsonSerializer.Serialize(input, LeadAnalyzePromptV1.PromptJsonOptions)
        };
    }

    /// <summary>
    /// Tek adaylık şemayı <c>{"analyses":[ ... ]}</c> sarmalayıcısına gömer: <c>$defs</c> kök düzeye taşınır (<c>#/$defs/..</c>
    /// başvuruları geçerli kalır), her girişe zorunlu tamsayı <c>candidateIndex</c> eklenir.
    /// </summary>
    internal static string BuildSchema(string singleCandidateSchemaJson, int maxItems)
    {
        var item = JsonNode.Parse(singleCandidateSchemaJson)!.AsObject();
        var defs = item["$defs"]?.DeepClone();
        foreach (var key in new[] { "$schema", "$id", "title", "description", "$defs" })
            item.Remove(key);

        var properties = item["properties"]!.AsObject();
        properties["candidateIndex"] = new JsonObject
        {
            ["type"] = "integer",
            ["minimum"] = 0,
            ["maximum"] = maxItems - 1
        };
        item["required"]!.AsArray().Add("candidateIndex");

        var wrapper = new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["title"] = "LeadAnalysisBatchOutput v1",
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["required"] = new JsonArray("analyses"),
            ["properties"] = new JsonObject
            {
                ["analyses"] = new JsonObject
                {
                    ["type"] = "array",
                    ["minItems"] = 1,
                    ["maxItems"] = maxItems,
                    ["items"] = item
                }
            }
        };
        if (defs is not null)
            wrapper["$defs"] = defs;

        return wrapper.ToJsonString();
    }
}
