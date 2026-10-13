namespace LeadDiscovery.Application.Abstractions.AI;

/// <summary>
/// Her AI çıktısının izlenebilirlik bilgisi (API v1: provider, model, promptVersion, analysedAt, isMock).
/// Değişmezdir ve doğrulanmış kurulur: hiçbir alan boş olamaz, <see cref="AnalysedAt"/> UTC olmalıdır; özellikler
/// yalnızca get-only olduğundan <c>with</c> ifadesiyle sonradan geçersizleştirilemez. Mock sağlayıcı çıktısı
/// <see cref="IsMock"/> = true taşımak zorundadır; gerçek çıktı olarak sunulamaz.
/// </summary>
public sealed record AiProvenance
{
    public AiProvenance(string provider, string model, string promptVersion, bool isMock, DateTimeOffset analysedAt)
    {
        Provider = RequireText(provider, nameof(provider));
        Model = RequireText(model, nameof(model));
        PromptVersion = RequireText(promptVersion, nameof(promptVersion));
        if (analysedAt == default || analysedAt.Offset != TimeSpan.Zero)
            throw new ArgumentException("analysedAt dolu ve UTC olmalıdır.", nameof(analysedAt));

        IsMock = isMock;
        AnalysedAt = analysedAt;
    }

    public string Provider { get; }

    public string Model { get; }

    /// <summary>Tam prompt kimliği, ör. <c>icp.generate@1.0.0</c>.</summary>
    public string PromptVersion { get; }

    public bool IsMock { get; }

    public DateTimeOffset AnalysedAt { get; }

    private static string RequireText(string value, string parameterName) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Provenance alanı boş olamaz.", parameterName)
            : value;
}
