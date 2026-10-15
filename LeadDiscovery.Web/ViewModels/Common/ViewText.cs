using System.Globalization;

namespace LeadDiscovery.Web.ViewModels.Common;

/// <summary>Türkçe etiketler ve biçimlendirme. Sunucu kültüründen bağımsız olarak tr-TR kullanır.</summary>
public static class ViewText
{
    public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>"28 Eyl 2026" — saat dilimi kayması olmaması için UTC tarihi.</summary>
    public static string Date(DateTimeOffset value) => value.UtcDateTime.ToString("d MMM yyyy", Tr);

    public static string DateTime(DateTimeOffset value) => value.UtcDateTime.ToString("d MMM yyyy HH:mm", Tr) + " UTC";

    /// <summary>Yalnızca kimlik bilgisi içermeyen mutlak http/https bağlantılarına izin verir.</summary>
    public static string? SafeUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && string.IsNullOrEmpty(uri.UserInfo)
            ? uri.AbsoluteUri
            : null;

    public static string SalesModel(string? value) => value?.ToUpperInvariant() switch
    {
        "B2B" => "Kurumsal (B2B)",
        "B2C" => "Bireysel (B2C)",
        _ => "—"
    };

    /// <summary>v1 §3.2 CampaignStatus. Bilinmeyen değer ham gösterilir.</summary>
    public static string CampaignStatus(string? value) => value switch
    {
        "Draft" => "Taslak",
        "Active" => "Aktif",
        "Paused" => "Duraklatıldı",
        "Completed" => "Tamamlandı",
        "Archived" => "Arşivlendi",
        null or "" => "—",
        _ => value
    };

    /// <summary>v1 §3.2 IcpStatusSummary.</summary>
    public static string IcpSummary(string? value) => value switch
    {
        "None" => "ICP yok",
        "Proposed" => "ICP onay bekliyor",
        "Approved" => "ICP onaylandı",
        null or "" => "—",
        _ => value
    };

    /// <summary>
    /// Liste ve başlıkta gösterilen tek durum rozeti. v1 yaşam döngüsü (Draft…Archived) ile ICP özeti ve aday sayısı ayrı alanlardır;
    /// duraklatılmış/tamamlanmış/arşivlenmiş durum her zaman önce gelir, aksi hâlde ilerleme (sonuç/ICP) gösterilir.
    /// </summary>
    public static (string Key, string Label) CampaignPill(string status, string icpStatus, int leadCount)
    {
        if (status is "Paused" or "Completed" or "Archived") return (status, CampaignStatus(status));
        if (leadCount > 0) return ("ResultsReady", "Sonuçlar hazır");
        return icpStatus switch
        {
            "Approved" => ("IcpApproved", IcpSummary(icpStatus)),
            "Proposed" => ("IcpDraft", IcpSummary(icpStatus)),
            _ => ("Draft", CampaignStatus(status))
        };
    }

    /// <summary>ISO 3166-1 alpha-2 kodu için Türkçe ad; listede olmayan kod ham gösterilir.</summary>
    public static string Country(string? code) =>
        code is not null && CountryNames.TryGetValue(code, out var name) ? name : code ?? "—";

    /// <summary>Ürün formundaki ülke seçenekleri (kod, ad). v1 yalnızca ISO alpha-2 kabul eder; liste bir sunum alt kümesidir.</summary>
    public static readonly IReadOnlyList<(string Code, string Name)> CountryOptions =
    [
        ("GB", "İngiltere"), ("DE", "Almanya"), ("FR", "Fransa"), ("NL", "Hollanda"), ("ES", "İspanya"), ("IT", "İtalya"),
        ("IE", "İrlanda"), ("SE", "İsveç"), ("CH", "İsviçre"), ("US", "ABD"), ("CA", "Kanada"), ("TR", "Türkiye")
    ];

    private static readonly Dictionary<string, string> CountryNames = CountryOptions.ToDictionary(c => c.Code, c => c.Name, StringComparer.Ordinal);

    /// <summary>v1 §3.2 SourceType. Örnek (mock) kayıtlarda "(örnek)" eklenir; bilinmeyen değer ham gösterilir.</summary>
    public static string SourceType(string? value, bool isMock = false)
    {
        var label = value switch
        {
            "LinkedIn" => "LinkedIn",
            "Reddit" => "Reddit",
            "CompanyWebsite" => "Şirket web siteleri",
            "IndustryForum" => "Sektör forumu",
            "OtherPermitted" => "Diğer izinli kaynaklar",
            "Mock" => "Örnek kaynak",
            null or "" => "—",
            _ => value
        };
        return isMock && value is not "Mock" ? label + " (örnek)" : label;
    }

    public static string PrefilterDecision(string? value) => value switch
    {
        "Included" => "Dahil",
        "Excluded" => "Elendi",
        "NeedsReview" => "İncelenecek",
        null or "" => "—",
        _ => value
    };

    public static string Intent(string? value) => value switch
    {
        "High" => "Yüksek niyet",
        "Medium" => "Orta niyet",
        "Low" => "Düşük niyet",
        "Unknown" => "Niyet belirsiz",
        _ => "Niyet belirsiz"
    };

    /// <summary>Skor kırılımı ölçütü. Bilinmeyen ölçütler ham anahtarıyla gösterilir (uydurma etiket üretilmez).</summary>
    public static string Criterion(string key) => key switch
    {
        "purchase_intent" => "Satın alma niyeti",
        "need_signal" => "İhtiyaç sinyali",
        "product_fit" => "Ürün / özellik uyumu",
        "customer_fit" => "Müşteri uyumu",
        "decision_authority" => "Karar verme yetkisi",
        "price_fit" => "Fiyat uyumu",
        "interest_fit" => "İlgi alanı uyumu",
        "activity" => "Aktivite",
        "purchase_timing" => "Satın alma zamanlaması",
        _ => key
    };

    /// <summary>Güven düzeyi 0–100. Bantlar yalnızca sunum içindir; skor mantığı backend'dedir.</summary>
    public static string ConfidenceLevel(int confidence) => confidence switch
    {
        >= 75 => "Yüksek",
        >= 50 => "Orta",
        _ => "Düşük"
    };

    public static string Percent(int value, int max) =>
        max <= 0 ? "0" : Math.Clamp((int)Math.Round(value * 100.0 / max), 0, 100).ToString(CultureInfo.InvariantCulture);

    public static string SortLabel(string sort) => sort switch
    {
        "score_asc" => "Skor (düşükten yükseğe)",
        "name_asc" => "Ad (A–Z)",
        "date_desc" => "Toplanma tarihi (yeniden eskiye)",
        _ => "Skor (yüksekten düşüğe)"
    };

    public static readonly IReadOnlyList<string> SortKeys = new[] { "score_desc", "score_asc", "date_desc", "name_asc" };
}
