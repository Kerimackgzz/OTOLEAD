using System.Text;

namespace LeadDiscovery.Application.Abstractions.AI;

public sealed record LlmRequest
{
    public required string PromptId { get; init; }

    public required string PromptVersion { get; init; }

    public required string SystemPrompt { get; init; }

    public required string UserPrompt { get; init; }

    /// <summary>Verilirse sağlayıcıdan bu JSON Schema'ya uyan tek bir JSON nesnesi istenir.</summary>
    public string? JsonSchema { get; init; }

    /// <summary>
    /// Şablona yerleştirilen ham değişkenler. Gerçek sağlayıcılar yok sayar; mock sağlayıcı prompt metnini
    /// ayrıştırmak yerine bunlardan deterministik örnek çıktı üretir. Kullanıcı verisi içerebilir; loglanmaz.
    /// </summary>
    public IReadOnlyDictionary<string, string> Variables { get; init; } = new Dictionary<string, string>();

    public double Temperature { get; init; } = 0.2;

    public int MaxOutputTokens { get; init; } = 2000;

    public string? ModelHint { get; init; }

    /// <summary>Bir araştırma işi/kampanya için paylaşılan maliyet sınırı (isteğe bağlı).</summary>
    public LlmCostBudget? Budget { get; init; }

    /// <summary>Prompt metni ve değişkenler kullanıcı verisi içerebilir; yanlışlıkla loglanmasın diye gizlenir.</summary>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("PromptId = ").Append(PromptId).Append(", PromptVersion = ").Append(PromptVersion);
        return true;
    }
}
