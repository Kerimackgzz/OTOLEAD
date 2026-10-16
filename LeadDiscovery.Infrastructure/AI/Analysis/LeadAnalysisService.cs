using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Infrastructure.AI.Prompts;
using LeadDiscovery.Infrastructure.AI.Validation;

namespace LeadDiscovery.Infrastructure.AI.Analysis;

/// <summary>
/// <c>lead.analyze@1.0.0</c> ile aday analizi. Yanıt şemaya, <see cref="LeadAnalysisValidator"/> kurallarına (kriter
/// bütünlüğü, kanıt kimliği ve referans bütünlüğü, null = kanıt yok) ve aday dayanağına
/// (<see cref="LeadAnalysisGrounding"/>) karşı doğrulanır; ihlal tek onarım denemesine döner, hâlâ geçersizse tipli
/// <see cref="LlmInvalidResponseException"/> fırlar ve doğrulanmamış analiz asla döndürülmez. Toplam skor, kategori ve güven
/// ÜRETİLMEZ (Backend hesaplar). Provenance sağlayıcı katmanından gelir.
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
            output => Validate(request, output),
            cancellationToken).ConfigureAwait(false);

        return new LeadAnalysisResult { Analysis = result.Value, Provenance = result.Provenance };
    }

    private static List<SchemaViolation> Validate(LeadAnalysisRequest request, LeadAnalysisOutput output)
    {
        var violations = LeadAnalysisValidator.Validate(output).ToList();
        violations.AddRange(LeadAnalysisGrounding.Validate(request.Candidate, output));
        return violations;
    }
}
