using System.Text.Json;
using System.Text.Json.Nodes;
using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Infrastructure.AI.Prompts;
using LeadDiscovery.Infrastructure.AI.Validation;

namespace LeadDiscovery.Infrastructure.AI.Analysis;

/// <summary>
/// <c>lead.analyze@1.0.0</c> ile aday analizi. Yanıt şemaya, <see cref="LeadAnalysisValidator"/> kurallarına (kriter
/// bütünlüğü, kanıt kimliği ve referans bütünlüğü, null = kanıt yok) ve aday dayanağına
/// (<see cref="LeadAnalysisGrounding"/>) karşı doğrulanır; ihlal tek onarım denemesine döner, hâlâ geçersizse tipli
/// <see cref="LlmInvalidResponseException"/> fırlar ve doğrulanmamış analiz asla döndürülmez. Toplam skor, kategori ve güven
/// ÜRETİLMEZ (Backend hesaplar). Provenance sağlayıcı katmanından gelir.
/// <para>
/// <see cref="AnalyzeBatchAsync"/> birkaç adayı tek çağrıda analiz eder (<c>lead.analyze.batch</c>): her giriş tek tek aynı
/// doğrulamalardan geçer. Toplu yanıt geçersiz kalırsa (onarım dahil) o grup tek tek analize düşer; hiçbir aday
/// doğrulanmadan kaydedilmez ve hiçbiri sessizce atlanmaz.
/// </para>
/// </summary>
public sealed class LeadAnalysisService(ILlmProvider provider) : ILeadAnalysisService
{
    /// <summary>Geçersiz/dayanaksız yanıt için tek onarım denemesi: maliyeti ve gecikmeyi sınırlar.</summary>
    public const int MaxRepairAttempts = 1;

    private readonly StructuredLlmClient _client = new(provider);

    public async Task<LeadAnalysisResult> AnalyzeAsync(LeadAnalysisRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await _client.CompleteAsync<LeadAnalysisOutput>(
            LeadAnalyzePromptV1.Template,
            LeadAnalyzePromptV1.BuildVariables(request),
            request.Budget,
            MaxRepairAttempts,
            output => Validate(request.Candidate, output),
            cancellationToken).ConfigureAwait(false);

        return new LeadAnalysisResult { Analysis = result.Value, Provenance = result.Provenance };
    }

    public async Task<IReadOnlyList<LeadAnalysisResult>> AnalyzeBatchAsync(LeadAnalysisBatchRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var results = new List<LeadAnalysisResult>(request.Candidates.Count);
        foreach (var chunk in request.Candidates.Chunk(LeadAnalyzeBatchPromptV1.MaxBatchSize))
        {
            if (chunk.Length == 1)
            {
                results.Add(await AnalyzeAsync(ForSingle(request, chunk[0]), cancellationToken).ConfigureAwait(false));
                continue;
            }

            results.AddRange(await AnalyzeChunkAsync(request, chunk, cancellationToken).ConfigureAwait(false));
        }

        return results;
    }

    private async Task<IReadOnlyList<LeadAnalysisResult>> AnalyzeChunkAsync(
        LeadAnalysisBatchRequest request,
        SourceCandidate[] chunk,
        CancellationToken cancellationToken)
    {
        var chunkRequest = new LeadAnalysisBatchRequest
        {
            Product = request.Product,
            ApprovedIcp = request.ApprovedIcp,
            Candidates = chunk,
            OutputLanguage = request.OutputLanguage,
            Budget = request.Budget
        };

        try
        {
            var result = await _client.CompleteAsync<JsonObject>(
                LeadAnalyzeBatchPromptV1.Template,
                LeadAnalyzeBatchPromptV1.BuildVariables(chunkRequest),
                request.Budget,
                MaxRepairAttempts,
                root => ValidateBatch(chunk, root, out _),
                cancellationToken).ConfigureAwait(false);

            // The semantic validator already accepted this response, so reading it again cannot fail.
            ValidateBatch(chunk, result.Value, out var outputs);
            return outputs
                .Select(output => new LeadAnalysisResult { Analysis = output!, Provenance = result.Provenance })
                .ToList();
        }
        catch (LlmInvalidResponseException)
        {
            // The grouped answer stayed invalid after its repair attempt: analyse this chunk candidate by candidate
            // (each with its own validation and repair). Provider failures are not caught and propagate as before.
            var singles = new List<LeadAnalysisResult>(chunk.Length);
            foreach (var candidate in chunk)
                singles.Add(await AnalyzeAsync(ForSingle(request, candidate), cancellationToken).ConfigureAwait(false));

            return singles;
        }
    }

    private static LeadAnalysisRequest ForSingle(LeadAnalysisBatchRequest request, SourceCandidate candidate) => new()
    {
        Product = request.Product,
        ApprovedIcp = request.ApprovedIcp,
        Candidate = candidate,
        OutputLanguage = request.OutputLanguage,
        Budget = request.Budget
    };

    private static List<SchemaViolation> Validate(SourceCandidate candidate, LeadAnalysisOutput output)
    {
        var violations = LeadAnalysisValidator.Validate(output).ToList();
        violations.AddRange(LeadAnalysisGrounding.Validate(candidate, output));
        return violations;
    }

    /// <summary>
    /// Toplu yanıtı doğrular: her aday için tam bir giriş (<c>candidateIndex</c> benzersiz ve aralıkta), her giriş tek
    /// adaylık analizle AYNI kurallardan (kriter/kanıt bütünlüğü ve aday dayanağı) geçer. <paramref name="outputs"/> aday
    /// sırasındadır.
    /// </summary>
    public static List<SchemaViolation> ValidateBatch(SourceCandidate[] candidates, JsonObject root, out LeadAnalysisOutput?[] outputs)
    {
        outputs = new LeadAnalysisOutput?[candidates.Length];
        var violations = new List<SchemaViolation>();
        var entries = root["analyses"] as JsonArray;
        if (entries is null)
            return [new SchemaViolation("/analyses", "semantic.required", "analyses must be an array.")];

        foreach (var (entry, position) in entries.Select((node, index) => (node as JsonObject, index)))
        {
            var path = $"/analyses/{position}";
            if (entry is null || entry["candidateIndex"] is not JsonValue indexValue || !indexValue.TryGetValue<int>(out var index)
                || index < 0 || index >= candidates.Length)
            {
                violations.Add(new SchemaViolation(path + "/candidateIndex", "semantic.index", "candidateIndex must be an input candidate index."));
                continue;
            }

            if (outputs[index] is not null)
            {
                violations.Add(new SchemaViolation(path + "/candidateIndex", "semantic.duplicate", "candidateIndex must appear once."));
                continue;
            }

            // Work on a copy: the same response is validated and then read again, so the input must stay untouched.
            var analysis = entry.DeepClone().AsObject();
            analysis.Remove("candidateIndex");
            LeadAnalysisOutput? output;
            try
            {
                output = analysis.Deserialize<LeadAnalysisOutput>(StructuredLlmClient.JsonOptions);
            }
            catch (JsonException)
            {
                violations.Add(new SchemaViolation(path, "deserialize", "Entry could not be converted to an analysis."));
                continue;
            }

            if (output is null)
            {
                violations.Add(new SchemaViolation(path, "deserialize", "Entry is empty."));
                continue;
            }

            violations.AddRange(Validate(candidates[index], output).Select(v => v with { Path = $"{path}{v.Path}" }));
            outputs[index] = output;
        }

        for (var i = 0; i < outputs.Length; i++)
        {
            if (outputs[i] is null)
                violations.Add(new SchemaViolation("/analyses", "semantic.missing", $"Missing analysis for candidateIndex {i}."));
        }

        return violations;
    }
}
