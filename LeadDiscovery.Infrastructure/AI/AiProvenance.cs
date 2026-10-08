namespace LeadDiscovery.Infrastructure.AI;

/// <summary>
/// Her AI çıktısının izlenebilirlik bilgisi (API v1: provider, model, promptVersion, analysedAt, isMock).
/// Hiçbir alan boş bırakılamaz; <see cref="AnalysedAt"/> UTC olmalıdır. Mock sağlayıcı çıktısı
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

    public string Provider { get; init; }

    public string Model { get; init; }

    /// <summary>Tam prompt kimliği, ör. <c>icp.generate@1.0.0</c>.</summary>
    public string PromptVersion { get; init; }

    public bool IsMock { get; init; }

    public DateTimeOffset AnalysedAt { get; init; }

    private static string RequireText(string value, string parameterName) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Provenance alanı boş olamaz.", parameterName)
            : value;
}
