namespace LeadDiscovery.Infrastructure.Integrations.Search;

/// <summary>
/// Serper.dev (Google arama sonuçları API'si) ayarları, yapılandırma bölümü <see cref="SectionName"/>. <b>ApiKey repoya
/// veya appsettings dosyasına yazılmaz</b>: <c>dotnet user-secrets set "Serper:ApiKey" "..." --project LeadDiscovery.Web</c>
/// ya da <c>Serper__ApiKey</c> ortam değişkeni. Anahtar yoksa gerçek kaynaklar <c>Blocked</c> kalır (mock çalışır).
/// </summary>
public sealed class SerperOptions
{
    public const string SectionName = "Serper";

    public string? ApiKey { get; set; }

    public string BaseUrl { get; set; } = "https://google.serper.dev/";

    /// <summary>Arama sonuçlarının dili (<c>hl</c>).</summary>
    public string Language { get; set; } = "tr";

    public int RequestTimeoutSeconds { get; set; } = 20;

    /// <summary>Bir araştırma işinde bir kaynak için en çok kaç arama sorgusu çalışır (her sorgu ~1 kredi).</summary>
    public int MaxQueriesPerJob { get; set; } = 6;

    /// <summary>Bir sorguda istenen sonuç sayısı (10'u aşmak 2 kredi tutar, bu yüzden en çok 10).</summary>
    public int ResultsPerQuery { get; set; } = 10;

    /// <summary>
    /// Süreç başına günlük (UTC) sorgu sınırı. Aşılınca <c>source_rate_limited</c>. Bellekte tutulur, yeniden başlatmada
    /// sıfırlanır; asıl güvence Serper hesabındaki kredidir. 0 veya negatif = sınırsız (önerilmez).
    /// </summary>
    public int DailyQueryLimit { get; set; } = 100;

    /// <summary>
    /// Bir arama sorgusunun tahmini USD maliyeti (yalnızca maliyet gösterimi içindir, Serper'e gönderilmez). Varsayılan
    /// 0,001 $ (1.000 sorgu ≈ 1 $); kendi Serper paketinizin fiyatına göre güncelleyin.
    /// </summary>
    public decimal CostPerQueryUsd { get; set; } = 0.001m;
}
