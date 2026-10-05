namespace LeadDiscovery.Web.ViewModels.Adapters.Demo;

/// <summary>
/// Yeni oluşturulan kampanyalar için ÖRNEK (mock) ICP önerisi üretir. Gerçek bir yapay zekâ çıktısı DEĞİLDİR:
/// yalnızca kullanıcının girdiği ülke/sektör bilgilerini yansıtan sabit şablondur ve bu açıkça belirtilir.
/// </summary>
internal static class DemoIcpFactory
{
    private static readonly IReadOnlyList<string> None = Array.Empty<string>();
    private static readonly string[] B2BSegments = ["Orta ölçekli şirketler"];
    private static readonly string[] B2CSegments = ["Bireysel kullanıcılar"];
    private static readonly string[] B2BCompanySizes = ["50–250 çalışan", "250–1000 çalışan"];
    private static readonly string[] B2BJobTitles = ["Genel Müdür", "Departman Yöneticisi"];
    private static readonly string[] TemplateNegativeKeywords = ["ücretsiz", "öğrenci projesi"];
    private static readonly string[] B2BPlatforms = ["LinkedIn (yalnızca izinli API)", "Şirket web siteleri"];
    private static readonly string[] B2CPlatforms = ["Sektörel forumlar", "Topluluk platformları (yalnızca izinli)"];

    public static IcpProposalDto Propose(string campaignId, ProductInputDto product)
    {
        var isB2B = string.Equals(product.SalesModel, "B2B", StringComparison.OrdinalIgnoreCase);
        var countries = string.IsNullOrWhiteSpace(product.Country) ? None : new[] { product.Country!.Trim() };
        var industries = product.TargetIndustries is { Count: > 0 } ? product.TargetIndustries : None;

        var summary = isB2B
            ? "ÖRNEK (mock) öneri: Bu liste ürün bilginize göre üretilmedi; B2B satış modeli için sabit bir şablondur. " +
              "Yalnızca girdiğiniz ülke ve sektörler yansıtıldı. Kriterleri kendi bilginize göre düzenleyin."
            : "ÖRNEK (mock) öneri: Bu liste ürün bilginize göre üretilmedi; B2C satış modeli için sabit bir şablondur. " +
              "Yalnızca girdiğiniz ülke ve sektörler yansıtıldı. Kriterleri kendi bilginize göre düzenleyin.";

        return new IcpProposalDto(
            Id: $"icp-{campaignId}-v1",
            CampaignId: campaignId,
            Segments: isB2B ? B2BSegments : B2CSegments,
            Countries: countries,
            Industries: industries,
            SubIndustries: None,
            CompanySizes: isB2B ? B2BCompanySizes : None,
            JobTitles: isB2B ? B2BJobTitles : None,
            Interests: None,
            PositiveKeywords: None,
            NegativeKeywords: TemplateNegativeKeywords,
            PlatformSuggestions: isB2B ? B2BPlatforms : B2CPlatforms,
            ReasoningSummary: summary,
            Version: 1,
            IsMock: true);
    }

    /// <summary>ICP önerisi istenmediğinde (manuel filtre) boş başlangıç kriter kümesi.</summary>
    public static IcpProposalDto Manual(string campaignId) => new(
        Id: $"icp-{campaignId}-manual",
        CampaignId: campaignId,
        Segments: None, Countries: None, Industries: None, SubIndustries: None, CompanySizes: None,
        JobTitles: None, Interests: None, PositiveKeywords: None, NegativeKeywords: None,
        PlatformSuggestions: None,
        ReasoningSummary: "Manuel ICP: Kriterler sizin tarafınızdan belirlenecek; otomatik öneri oluşturulmadı.",
        Version: 0,
        IsMock: false);
}
