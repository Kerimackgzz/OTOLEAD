namespace LeadDiscovery.Application.Abstractions.AI.Sources;

public sealed record CandidateSearchQuery
{
    /// <summary><see cref="MaxResults"/> için izin verilen aralık; dışındaki değerler sınıra çekilir.</summary>
    public const int MinPageSize = 1;

    public const int MaxPageSize = 100;

    /// <summary>Kaynakta aranacak terimler (VEYA ile eşleşir). Boş liste = kısıtlama yok.</summary>
    public IReadOnlyList<string> Keywords { get; init; } = [];

    /// <summary>Kaynak düzeyinde uygulanmayabilir; ön filtre Backend'in kural katmanındadır.</summary>
    public IReadOnlyList<string> NegativeKeywords { get; init; } = [];

    public IReadOnlyList<string> Countries { get; init; } = [];

    public IReadOnlyList<string> JobTitles { get; init; } = [];

    public IReadOnlyList<string> Industries { get; init; } = [];

    public int MaxResults { get; init; } = 25;

    /// <summary>Önceki sonucun <see cref="CandidateSearchResult.NextCursor"/> değeri. Kaynağa özgüdür ve opaktır.</summary>
    public string? Cursor { get; init; }
}

public sealed record CandidateSearchResult
{
    public required SourceType SourceType { get; init; }

    public required bool IsMock { get; init; }

    public IReadOnlyList<SourceCandidate> Candidates { get; init; } = [];

    /// <summary>Sonraki sayfa yoksa null.</summary>
    public string? NextCursor { get; init; }

    /// <summary>Kullanıcıya gösterilebilir güvenli uyarılar (ör. mock verinin gerçek olmadığı).</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

/// <summary>Platformdan bağımsız aday kaynağı sözleşmesi.</summary>
public interface ICandidateSource
{
    SourceDescriptor Descriptor { get; }

    /// <exception cref="SourceUnavailableException">Kaynak yapılandırılmamış, izin yok, hız sınırında, zaman aşımı veya geçici hata. Boş sonuç DEĞİL, hata olarak bildirilir.</exception>
    /// <exception cref="InvalidSourceCursorException"><see cref="CandidateSearchQuery.Cursor"/> bu kaynaktan/sorgudan gelmedi veya bozuk.</exception>
    /// <exception cref="OperationCanceledException">Çağıran iptal etti.</exception>
    Task<CandidateSearchResult> SearchAsync(CandidateSearchQuery query, CancellationToken cancellationToken = default);
}
