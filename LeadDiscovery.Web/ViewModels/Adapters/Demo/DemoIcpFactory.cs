namespace LeadDiscovery.Web.ViewModels.Adapters.Demo;

/// <summary>
/// Yeni oluşturulan kampanyalar için ÖRNEK (mock) ICP önerisi üretir. Gerçek bir yapay zekâ çıktısı DEĞİLDİR:
/// yalnızca kullanıcının girdiği ülke/sektör bilgilerini yansıtan sabit şablondur ve <c>isMock = true</c> ile işaretlenir.
/// </summary>
internal static class DemoIcpFactory
{
    public const string MockProvider = "deterministic-mock";
    public const string MockModel = "mock-icp-v1";
    public const string MockPromptVersion = "icp-v1";

    private static readonly string[] B2BSegments = ["Orta ölçekli şirketler"];
    private static readonly string[] B2CSegments = ["Bireysel kullanıcılar"];
    private static readonly string[] B2BCompanySizes = ["51-200", "201-500"];
    private static readonly string[] B2BJobTitles = ["Genel Müdür", "Departman Yöneticisi"];
    private static readonly string[] TemplateNegativeKeywords = ["ücretsiz", "öğrenci projesi"];
    private static readonly string[] B2BPlatforms = ["LinkedIn", "CompanyWebsite"];
    private static readonly string[] B2CPlatforms = ["Reddit", "IndustryForum"];
    private static readonly string[] B2BNeedSignals = ["Mevcut çözümden memnuniyetsizlik", "Yeni sağlayıcı arayışı"];
    private static readonly string[] B2CNeedSignals = ["Benzer çözümleri karşılaştırma", "Mevcut yöntemden şikâyet"];

    public static IcpProfileDto EmptyProfile { get; } = new([], [], [], [], [], [], [], [], [], [], []);

    public static IcpProposalDto Propose(string campaignId, string proposalId, string version, ProductDto product, DateTimeOffset now)
    {
        var isB2B = string.Equals(product.SalesModel, "B2B", StringComparison.Ordinal);
        IReadOnlyList<string> countries = string.IsNullOrWhiteSpace(product.Country) ? [] : [product.Country];

        var summary = $"ÖRNEK (mock) öneri: Bu liste ürün bilginize göre üretilmedi; {(isB2B ? "B2B" : "B2C")} satış modeli için sabit bir şablondur. " +
                      "Yalnızca girdiğiniz ülke ve sektörler yansıtıldı. Kriterleri kendi bilginize göre düzenleyin.";

        var profile = new IcpProfileDto(
            Segments: isB2B ? B2BSegments : B2CSegments,
            Countries: countries,
            Industries: product.TargetIndustries,
            SubIndustries: [],
            CompanySizes: isB2B ? B2BCompanySizes : [],
            JobTitles: isB2B ? B2BJobTitles : [],
            Interests: [],
            PositiveKeywords: [],
            NegativeKeywords: TemplateNegativeKeywords,
            PlatformSuggestions: isB2B ? B2BPlatforms : B2CPlatforms,
            NeedSignals: isB2B ? B2BNeedSignals : B2CNeedSignals);

        return new IcpProposalDto(
            ProposalId: proposalId,
            CampaignId: campaignId,
            ProposalVersion: version,
            Revision: 1,
            Status: "Proposed",
            Mode: "Ai",
            Profile: profile,
            ReasoningSummary: summary,
            Provider: MockProvider,
            Model: MockModel,
            PromptVersion: MockPromptVersion,
            IsMock: true,
            CreatedAt: now);
    }

    /// <summary>ICP önerisi istenmediğinde (manuel): boş ama sürümlü profil. Sağlayıcı çalışmadığı için provider/model null, isMock false.</summary>
    public static IcpProposalDto Manual(string campaignId, string proposalId, string version, DateTimeOffset now) => new(
        ProposalId: proposalId,
        CampaignId: campaignId,
        ProposalVersion: version,
        Revision: 1,
        Status: "Proposed",
        Mode: "Manual",
        Profile: EmptyProfile,
        ReasoningSummary: "Manuel ICP: Kriterler sizin tarafınızdan belirlenecek; otomatik öneri oluşturulmadı.",
        Provider: null,
        Model: null,
        PromptVersion: null,
        IsMock: false,
        CreatedAt: now);
}
