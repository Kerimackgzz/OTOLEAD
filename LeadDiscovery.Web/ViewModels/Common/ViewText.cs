using System.Globalization;

namespace LeadDiscovery.Web.ViewModels.Common;

/// <summary>Türkçe etiketler ve biçimlendirme. Sunucu kültüründen bağımsız olarak tr-TR kullanır.</summary>
public static class ViewText
{
    public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>"28 Eyl 2026" — saat dilimi kayması olmaması için UTC tarihi.</summary>
    public static string Date(DateTimeOffset value) => value.UtcDateTime.ToString("d MMM yyyy", Tr);

    public static string DateTime(DateTimeOffset value) => value.UtcDateTime.ToString("d MMM yyyy HH:mm", Tr) + " UTC";

    /// <summary>Yalnızca mutlak http/https bağlantılarına izin verir; javascript: gibi şemalar null döner.</summary>
    public static string? SafeUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? uri.AbsoluteUri
            : null;

    public static string SalesModel(string? value) => value?.ToUpperInvariant() switch
    {
        "B2B" => "Kurumsal (B2B)",
        "B2C" => "Bireysel (B2C)",
        _ => "—"
    };

    public static string CampaignStatus(string? value) => value switch
    {
        "IcpDraft" => "ICP taslağı",
        "IcpApproved" => "ICP onaylandı",
        "Researching" => "Araştırılıyor",
        "ResultsReady" => "Sonuçlar hazır",
        null or "" => "—",
        _ => value
    };

    public static string Intent(string? value) => value switch
    {
        "High" => "Yüksek niyet",
        "Medium" => "Orta niyet",
        "Low" => "Düşük niyet",
        _ => "Niyet belirsiz"
    };

    /// <summary>Skor kırılımı ölçütü. Bilinmeyen ölçütler ham anahtarıyla gösterilir (uydurma etiket üretilmez).</summary>
    public static string Criterion(string key) => key switch
    {
        "purchase_intent" => "Satın alma niyeti",
        "product_fit" => "Ürün / özellik uyumu",
        "price_fit" => "Fiyat uyumu",
        "activity" => "Aktivite",
        "interest_fit" => "İlgi alanı uyumu",
        "decision_authority" => "Karar verme yetkisi",
        "company_fit" => "Şirket uyumu",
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
