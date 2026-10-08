namespace LeadDiscovery.Application.Abstractions.AI.Icp;

/// <summary>Modelin şemaya uyan ama dayanaksız çıktısına uygulanan deterministik düzeltmelerin sabit kodları.</summary>
public static class IcpAdjustments
{
    public const string B2cCompanyFieldsCleared = "b2c_company_fields_cleared";

    public const string UnsupportedCountriesCleared = "unsupported_countries_cleared";
}

public sealed record IcpSuggestionRequest
{
    /// <summary>v1 <c>additionalContext</c> üst sınırı.</summary>
    public const int MaxAdditionalContextLength = 2000;

    public required ProductBrief Product { get; init; }

    /// <summary>Kullanıcının isteğe bağlı yönlendirmesi (v1 <c>additionalContext</c>). Talimat değil, veri olarak işlenir.</summary>
    public string? AdditionalContext { get; init; }

    /// <summary>Serbest metin alanlarının dili. Varsayılan Türkçe; kullanıcı tercihi gelince Backend belirler.</summary>
    public string OutputLanguage { get; init; } = "Turkish";

    public LlmCostBudget? Budget { get; init; }
}

/// <summary>
/// AI'nin ICP ÖNERİSİ. Bu bir taslaktır: kullanıcı onaylamadan hiçbir filtreye uygulanmamalıdır. Kimlik, sürüm
/// (<c>proposalId</c>, <c>proposalVersion</c>, <c>revision</c>) ve durum burada yoktur; Application/Backend ekler.
/// </summary>
public sealed record IcpSuggestion
{
    public required IcpProposalOutput Proposal { get; init; }

    public required AiProvenance Provenance { get; init; }

    /// <summary>Şemaya uyan ama dayanaksız çıktıya uygulanan temizlikler (<see cref="IcpAdjustments"/>); boşsa model çıktısı aynen kullanıldı.</summary>
    public IReadOnlyList<string> Adjustments { get; init; } = [];

    /// <summary>Toplam çağrı sayısı (1 = onarım gerekmedi).</summary>
    public int Attempts { get; init; } = 1;

    public int InputTokens { get; init; }

    public int OutputTokens { get; init; }

    public decimal CostUsd { get; init; }
}

public interface IIcpSuggestionService
{
    /// <exception cref="LlmProviderException">Sağlayıcı hatası, zaman aşımı, bütçe aşımı veya (onarım sonrası) geçersiz yanıt.</exception>
    Task<IcpSuggestion> SuggestAsync(IcpSuggestionRequest request, CancellationToken cancellationToken = default);
}
