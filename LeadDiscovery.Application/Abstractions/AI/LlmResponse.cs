using System.Text;

namespace LeadDiscovery.Application.Abstractions.AI;

public sealed record LlmResponse
{
    /// <summary>Ham model çıktısı. Doğrulanmadan kullanılmaz; loglanmaz ve dış API'ye verilmez.</summary>
    public required string Content { get; init; }

    public required AiProvenance Provenance { get; init; }

    public int InputTokens { get; init; }

    public int OutputTokens { get; init; }

    public decimal EstimatedCostUsd { get; init; }

    public string? FinishReason { get; init; }

    /// <summary>Ham içerik yanlışlıkla loglanmasın diye ToString çıktısından çıkarılır.</summary>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Provenance = ").Append(Provenance);
        return true;
    }
}
