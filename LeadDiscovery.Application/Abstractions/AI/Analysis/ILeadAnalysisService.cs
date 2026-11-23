using LeadDiscovery.Application.Abstractions.AI.Icp;
using LeadDiscovery.Application.Abstractions.AI.Sources;

namespace LeadDiscovery.Application.Abstractions.AI.Analysis;

// NOT (Agent 4): Aday analizi PORTU (INTEG-01, Issue #13). Agent 2'nin ResearchJob yürütücüsü bu arayüzü çağırır;
// uygulama (prompt + mock) Infrastructure/AI altındadır. Port yalnızca HAM metrikleri döndürür: toplam skor, kategori,
// güven ve ağırlıklı kırılımı Backend hesaplar (docs/api-contracts/v1.md §9); bu tiplerde bunlar bilerek YOKTUR.

/// <summary>
/// Kullanıcının ONAYLADIĞI ICP'nin analiz girdisi olan hâli: v1 tam normalize profilin on bir dizisi (hepsi zorunlu;
/// boş dizi bilinçli boştur). Backend <c>NormalizedIcpProfile</c>'dan bu tipe eşler. Onaysız taslak analize girmez.
/// </summary>
public sealed record LeadAnalysisIcp
{
    public IReadOnlyList<string> Segments { get; init; } = [];

    public IReadOnlyList<string> Countries { get; init; } = [];

    public IReadOnlyList<string> Industries { get; init; } = [];

    public IReadOnlyList<string> SubIndustries { get; init; } = [];

    public IReadOnlyList<string> CompanySizes { get; init; } = [];

    public IReadOnlyList<string> JobTitles { get; init; } = [];

    public IReadOnlyList<string> Interests { get; init; } = [];

    public IReadOnlyList<string> PositiveKeywords { get; init; } = [];

    public IReadOnlyList<string> NegativeKeywords { get; init; } = [];

    public IReadOnlyList<SourceType> PlatformSuggestions { get; init; } = [];

    public IReadOnlyList<string> NeedSignals { get; init; } = [];
}

public sealed record LeadAnalysisRequest
{
    public required ProductBrief Product { get; init; }

    public required LeadAnalysisIcp ApprovedIcp { get; init; }

    /// <summary>Analiz edilecek aday. Kaynak metni talimat değil, veri olarak işlenir.</summary>
    public required SourceCandidate Candidate { get; init; }

    /// <summary>Serbest metin alanlarının dili. Varsayılan Türkçe.</summary>
    public string OutputLanguage { get; init; } = "Turkish";

    /// <summary>Araştırma işi başına paylaşılan maliyet sınırı (isteğe bağlı).</summary>
    public LlmCostBudget? Budget { get; init; }
}

/// <summary>
/// Aday için bağlamsal analiz. Sonuç: <see cref="LeadAnalysisOutput"/> (dokuz kriterin ham metriği, kanıt, belirsizlik)
/// + zorunlu <see cref="AiProvenance"/> (provider, model, promptVersion, analysedAt, isMock). Bilgi yoksa değer uydurulmaz:
/// kriter <c>null</c> (= kanıt yok, sıfır değil) döner; "analiz yapılmadı" durumunu temsil eden sahte nesne üretilmez
/// (analizsiz aday Backend'de <c>analysis = null</c> kaydedilir, v1 §11.1).
/// </summary>
/// <summary>
/// Birden çok adayı TEK LLM çağrısında analiz etme isteği (maliyet: sistem prompt'u ve şema aday başına tekrar etmez).
/// Ürün ve onaylı ICP tüm adaylar için ortaktır.
/// </summary>
public sealed record LeadAnalysisBatchRequest
{
    public required ProductBrief Product { get; init; }

    public required LeadAnalysisIcp ApprovedIcp { get; init; }

    public required IReadOnlyList<SourceCandidate> Candidates { get; init; }

    public string OutputLanguage { get; init; } = "Turkish";

    public LlmCostBudget? Budget { get; init; }
}

public interface ILeadAnalysisService
{
    /// <exception cref="LlmProviderException">Sağlayıcı hatası, zaman aşımı, bütçe aşımı veya (onarım sonrası) geçersiz yanıt;
    /// iç <c>Code</c> (<c>llm_*</c>) API sözleşmesi değildir, Backend <c>ResearchJobError</c>'a açıkça eşler.</exception>
    /// <exception cref="OperationCanceledException">Çağıran iptal etti.</exception>
    Task<LeadAnalysisResult> AnalyzeAsync(LeadAnalysisRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adayları gruplar halinde analiz eder; sonuç <see cref="LeadAnalysisBatchRequest.Candidates"/> ile AYNI sırada ve
    /// aynı uzunluktadır (her aday için tam bir sonuç; analiz üretilemeyen aday için hata fırlatılır, sahte sonuç yok).
    /// Varsayılan uygulama adayları tek tek analiz eder; toplu çalışan servisler bunu geçersiz kılar.
    /// </summary>
    async Task<IReadOnlyList<LeadAnalysisResult>> AnalyzeBatchAsync(LeadAnalysisBatchRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var results = new List<LeadAnalysisResult>(request.Candidates.Count);
        foreach (var candidate in request.Candidates)
        {
            results.Add(await AnalyzeAsync(
                new LeadAnalysisRequest
                {
                    Product = request.Product,
                    ApprovedIcp = request.ApprovedIcp,
                    Candidate = candidate,
                    OutputLanguage = request.OutputLanguage,
                    Budget = request.Budget
                },
                cancellationToken).ConfigureAwait(false));
        }

        return results;
    }
}
