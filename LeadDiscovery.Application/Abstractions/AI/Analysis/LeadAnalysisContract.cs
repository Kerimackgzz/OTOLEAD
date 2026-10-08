using LeadDiscovery.Application.Abstractions.AI.Sources;

namespace LeadDiscovery.Application.Abstractions.AI.Analysis;

// NOT (Agent 4): Aday analizinin SAĞLAYICI ÇIKTI sözleşmesi (docs/api-contracts/v1.md §8). Analizi yapan servis ve
// prompt henüz yoktur; bu dosyalar yalnızca çıktının biçimini, doğrulanmasını ve izlenebilirliğini sabitler.
// Toplam skor, kategori, güven ve ağırlıklı kırılım BU ÇIKTIDA YOKTUR: Backend hesaplar (§9).

/// <summary>
/// Tek bir kriter ölçümü. <see cref="Value"/> null = "bu kriter için kanıt yok / uygulanamaz" demektir ve
/// KESİNLİKLE sıfır değildir (Backend null kriteri toplamdan çıkarıp kalan ağırlıkları yeniden normalize eder).
/// Değer doluysa en az bir kanıt, null ise hiç kanıt referansı bulunmaz.
/// </summary>
public sealed record AnalysisMetric
{
    public required AnalysisCriterion Criterion { get; init; }

    /// <summary><c>0..100</c> veya null (kanıt yok).</summary>
    public int? Value { get; init; }

    /// <summary>Aynı yanıttaki <see cref="LeadAnalysisOutput.Evidence"/> kimliklerine referans.</summary>
    public IReadOnlyList<string> EvidenceIds { get; init; } = [];

    public string? Summary { get; init; }
}

public sealed record AnalysisNeedSignal
{
    public required string Summary { get; init; }

    /// <summary>Aynı yanıttaki kanıt kimliklerine referans; en az bir tane.</summary>
    public IReadOnlyList<string> EvidenceIds { get; init; } = [];
}

/// <summary>
/// Kanıt kaydı: kaynak türü, isteğe bağlı bağlantı, kısa güvenli özet ve gözlem zamanı. Ham sayfa veya konuşma
/// kopyası değildir. <see cref="Id"/> aynı analiz içinde benzersizdir.
/// </summary>
public sealed record AnalysisEvidence
{
    public required string Id { get; init; }

    public required SourceType SourceType { get; init; }

    /// <summary>Yalnızca mutlak <c>http</c>/<c>https</c> bağlantısı.</summary>
    public string? SourceUrl { get; init; }

    public required string Summary { get; init; }

    /// <summary>Kaynak güvenilir bir gözlem zamanı vermiyorsa null; verilirse UTC.</summary>
    public DateTimeOffset? ObservedAt { get; init; }
}

/// <summary>LLM'in aday analizi çıktısı; şema: <c>lead-analysis.v1.schema.json</c>.</summary>
public sealed record LeadAnalysisOutput
{
    /// <summary>Her <see cref="AnalysisCriterion"/> için tam olarak bir kayıt.</summary>
    public required IReadOnlyList<AnalysisMetric> Metrics { get; init; }

    public IReadOnlyList<AnalysisNeedSignal> NeedSignals { get; init; } = [];

    public IReadOnlyList<AnalysisEvidence> Evidence { get; init; } = [];

    public IReadOnlyList<string> Uncertainties { get; init; } = [];

    public IReadOnlyList<string> WhyFit { get; init; } = [];

    public IReadOnlyList<string> WhyNotHigher { get; init; } = [];

    public IReadOnlyList<string> MissingData { get; init; } = [];

    public required string Summary { get; init; }
}

/// <summary>
/// Doğrulanmış analiz + zorunlu izlenebilirlik (provider, model, promptVersion, analysedAt, isMock).
/// Provenance sağlayıcı katmanından gelir, modelin söylediğine bırakılmaz.
/// </summary>
public sealed record LeadAnalysisResult
{
    public required LeadAnalysisOutput Analysis { get; init; }

    public required AiProvenance Provenance { get; init; }
}
