using LeadDiscovery.Infrastructure.AI.Validation;
using LeadDiscovery.Infrastructure.Integrations;

namespace LeadDiscovery.Infrastructure.AI.Icp;

/// <summary>Modelin şemaya uyan ama dayanaksız çıktısına uygulanan deterministik düzeltmelerin sabit kodları.</summary>
public static class IcpAdjustments
{
    public const string B2cCompanyFieldsCleared = "b2c_company_fields_cleared";

    public const string UnsupportedCountriesCleared = "unsupported_countries_cleared";
}

/// <summary>
/// ICP taslağı için şemanın ifade edemediği kurallar. İki türlü davranır:
/// kesin ve zararsız durumlarda (B2C'de şirket alanları, dayanaksız ülke) çıktıyı temizler ve bunu bildirir —
/// "halüsinasyon geri dönüşü"; belirsiz durumlarda (pozitif/negatif anahtar kelime çatışması) hangi tarafın doğru
/// olduğunu tahmin etmek yerine ihlal döndürür, böylece model onarım denemesinde düzeltir.
/// </summary>
public static class IcpProposalRules
{
    private static readonly string[] MissingFieldOrder = ["description", "solvedProblem", "country", "priceRange", "targetIndustries"];

    /// <summary>Onarım denemesi gerektiren (belirsiz) ihlaller.</summary>
    public static IReadOnlyList<SchemaViolation> FindConflicts(IcpProposalOutput proposal)
    {
        var positive = proposal.PositiveKeywords.Select(Canonical).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var violations = new List<SchemaViolation>();

        for (var i = 0; i < proposal.NegativeKeywords.Count; i++)
        {
            if (positive.Contains(Canonical(proposal.NegativeKeywords[i])))
            {
                violations.Add(new SchemaViolation(
                    $"/negativeKeywords/{i}",
                    "semantic.keyword-conflict",
                    "A negative keyword must not also be a positive keyword."));
            }
        }

        return violations;
    }

    /// <summary>
    /// Taslağı temizler: boşlukları ve yinelenenleri kaldırır, ülkeleri büyük harfe çevirir, dayanaksız alanları
    /// temizler ve eksik girdi listesini girdiden yeniden hesaplar (modelin iddiasına güvenilmez).
    /// </summary>
    public static (IcpProposalOutput Proposal, IReadOnlyList<string> Adjustments) Sanitize(
        ProductBrief product,
        string? additionalContext,
        IcpProposalOutput proposal,
        string outputLanguage)
    {
        var adjustments = new List<string>();

        var industries = Clean(proposal.Industries);
        var subIndustries = Clean(proposal.SubIndustries);
        var companySizes = Clean(proposal.CompanySizes);
        var jobTitles = Clean(proposal.JobTitles);
        if (product.SalesModel == SalesModel.B2C && (industries.Count + subIndustries.Count + companySizes.Count + jobTitles.Count) > 0)
        {
            industries = [];
            subIndustries = [];
            companySizes = [];
            jobTitles = [];
            adjustments.Add(IcpAdjustments.B2cCompanyFieldsCleared);
        }

        var countries = Clean(proposal.Countries).Select(code => code.ToUpperInvariant()).Distinct(StringComparer.Ordinal).ToList();
        if (countries.Count > 0 && !HasCountryBasis(product, additionalContext))
        {
            countries = [];
            adjustments.Add(IcpAdjustments.UnsupportedCountriesCleared);
        }

        var sanitized = proposal with
        {
            Segments = Clean(proposal.Segments),
            Countries = countries,
            Industries = industries,
            SubIndustries = subIndustries,
            CompanySizes = companySizes,
            JobTitles = jobTitles,
            Interests = Clean(proposal.Interests),
            PositiveKeywords = Clean(proposal.PositiveKeywords),
            NegativeKeywords = Clean(proposal.NegativeKeywords),
            PlatformSuggestions = proposal.PlatformSuggestions.Where(type => type != SourceType.Mock).Distinct().ToList(),
            NeedSignals = Clean(proposal.NeedSignals),
            MissingInputs = ResolveMissingInputs(product, proposal.MissingInputs, outputLanguage),
            ReasoningSummary = proposal.ReasoningSummary.Trim()
        };

        return (sanitized, adjustments);
    }

    /// <summary>Girdide gerçekten eksik olan alanlar; sabit sırada ve seçilen dilde varsayılan öneri metniyle.</summary>
    public static IReadOnlyList<MissingInput> DetectMissingInputs(ProductBrief product, string outputLanguage)
    {
        var missing = new List<MissingInput>();
        foreach (var field in MissingFieldOrder)
        {
            if (IsMissing(product, field))
                missing.Add(new MissingInput(field, DefaultSuggestion(field, outputLanguage)));
        }

        return missing;
    }

    // Modelin eksik girdi iddiası yalnızca gerçekten eksik alanlar için ve yalnızca öneri metni olarak kabul edilir.
    private static List<MissingInput> ResolveMissingInputs(ProductBrief product, IReadOnlyList<MissingInput> reported, string outputLanguage) =>
        DetectMissingInputs(product, outputLanguage)
            .Select(detected =>
            {
                var modelText = reported.FirstOrDefault(item => item.Field == detected.Field)?.Suggestion;
                return string.IsNullOrWhiteSpace(modelText) ? detected : detected with { Suggestion = modelText.Trim() };
            })
            .ToList();

    private static bool IsMissing(ProductBrief product, string field) => field switch
    {
        "description" => string.IsNullOrWhiteSpace(product.Description),
        "solvedProblem" => string.IsNullOrWhiteSpace(product.SolvedProblem),
        "country" => string.IsNullOrWhiteSpace(product.Country),
        "priceRange" => product.MinPrice is null && product.MaxPrice is null,
        "targetIndustries" => product.SalesModel == SalesModel.B2B && product.TargetIndustries.Count == 0,
        _ => false
    };

    private static bool HasCountryBasis(ProductBrief product, string? additionalContext) =>
        !string.IsNullOrWhiteSpace(product.Country)
        || !string.IsNullOrWhiteSpace(product.Region)
        || !string.IsNullOrWhiteSpace(product.Notes)
        || !string.IsNullOrWhiteSpace(additionalContext);

    private static string DefaultSuggestion(string field, string outputLanguage)
    {
        var english = outputLanguage.StartsWith("en", StringComparison.OrdinalIgnoreCase);
        return (field, english) switch
        {
            ("description", false) => "Ürünün ne yaptığını 2-3 cümleyle açıklayın; ICP kalitesi buna bağlıdır.",
            ("description", true) => "Describe what the product does in 2-3 sentences; ICP quality depends on it.",
            ("solvedProblem", false) => "Ürünün çözdüğü temel problemi yazın; ihtiyaç sinyalleri buradan türetilir.",
            ("solvedProblem", true) => "State the main problem the product solves; need signals are derived from it.",
            ("country", false) => "Hedef ülkeyi belirtin; belirtilmezse ülke filtresi önerilemez.",
            ("country", true) => "State the target country; without it no country filter can be suggested.",
            ("priceRange", false) => "Fiyat aralığı girilirse fiyat uyumu daha sağlıklı değerlendirilir.",
            ("priceRange", true) => "Entering a price range allows a more reliable price-fit assessment.",
            ("targetIndustries", false) => "Hedeflediğiniz sektörler varsa belirtin; belirtilmezse sektör önerileri varsayım olarak kalır.",
            ("targetIndustries", true) => "List the industries you target, if any; otherwise industry suggestions remain assumptions.",
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, null)
        };
    }

    private static List<string> Clean(IReadOnlyList<string> values) =>
        values
            .Select(Canonical)
            .Where(value => value.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string Canonical(string value) => value.Trim();
}
