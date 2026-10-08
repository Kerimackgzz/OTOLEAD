using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Icp;
using LeadDiscovery.Infrastructure.AI.Prompts;

namespace LeadDiscovery.Infrastructure.AI.Icp;

public sealed class IcpSuggestionService(ILlmProvider provider) : IIcpSuggestionService
{
    /// <summary>Geçersiz/çatışan yanıt için tek onarım denemesi: maliyeti ve gecikmeyi sınırlar.</summary>
    public const int MaxRepairAttempts = 1;

    private readonly StructuredLlmClient _client = new(provider);

    public async Task<IcpSuggestion> SuggestAsync(IcpSuggestionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.AdditionalContext is { Length: > IcpSuggestionRequest.MaxAdditionalContextLength })
            throw new ArgumentException($"AdditionalContext en fazla {IcpSuggestionRequest.MaxAdditionalContextLength} karakter olabilir.", nameof(request));

        var variables = IcpPromptV1.BuildVariables(request.Product, request.AdditionalContext, request.OutputLanguage);
        var result = await _client.CompleteAsync<IcpProposalOutput>(
            IcpPromptV1.Template,
            variables,
            request.Budget,
            MaxRepairAttempts,
            IcpProposalRules.FindConflicts,
            cancellationToken).ConfigureAwait(false);

        var (proposal, adjustments) = IcpProposalRules.Sanitize(request.Product, request.AdditionalContext, result.Value, request.OutputLanguage);

        return new IcpSuggestion
        {
            Proposal = proposal,
            Provenance = result.Provenance,
            Adjustments = adjustments,
            Attempts = result.Attempts,
            InputTokens = result.InputTokens,
            OutputTokens = result.OutputTokens,
            CostUsd = result.TotalCostUsd
        };
    }
}
