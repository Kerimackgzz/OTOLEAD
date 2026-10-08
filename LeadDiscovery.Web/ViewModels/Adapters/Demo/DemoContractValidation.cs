using System.Text.RegularExpressions;

namespace LeadDiscovery.Web.ViewModels.Adapters.Demo;

/// <summary>
/// DEMO kaynağının, gerçek backend'in uygulayacağı v1 doğrulama kurallarını taklit eden sunucu tarafı denetimi.
/// Hata anahtarları v1 §12.4'teki gibi istek alan yollarıdır (camelCase). Mesajlar İNGİLİZCE teknik metindir;
/// arayüz bunları kullanıcıya göstermez, kendi Türkçe metnini üretir (v1 §12: istemci <c>type</c>'a göre yerelleştirir).
/// </summary>
internal sealed partial class DemoContractValidation
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);

    public bool IsValid => _errors.Count == 0;

    public void Add(string path, string message)
    {
        if (!_errors.TryGetValue(path, out var list)) _errors[path] = list = [];
        list.Add(message);
    }

    public void ThrowIfInvalid(string? traceId = null)
    {
        if (IsValid) return;
        throw new ContractProblemException(
            ProblemKind.Validation,
            _errors.ToDictionary(e => e.Key, e => e.Value.ToArray(), StringComparer.Ordinal),
            traceId);
    }

    // ---- Product (v1 §4.1) ----

    public static DemoContractValidation ForProduct(ProductWriteDto p)
    {
        var v = new DemoContractValidation();
        var name = p.Name?.Trim() ?? string.Empty;
        if (name.Length is < 1 or > 200) v.Add("name", "name must be 1..200 characters.");
        if (string.IsNullOrWhiteSpace(p.Description) || p.Description.Length > 4000) v.Add("description", "description must be 1..4000 characters.");
        if (p.SolvedProblem is { Length: > 2000 }) v.Add("solvedProblem", "solvedProblem must be at most 2000 characters.");
        if (p.Country is not null && !IsoAlpha2().IsMatch(p.Country)) v.Add("country", "country must be an ISO 3166-1 alpha-2 code.");
        if (p.Region is { Length: > 100 }) v.Add("region", "region must be at most 100 characters.");
        if (p.MinPrice is < 0) v.Add("minPrice", "minPrice must be >= 0.");
        if (p.MaxPrice is < 0) v.Add("maxPrice", "maxPrice must be >= 0.");
        else if (p.MaxPrice is not null && p.MinPrice is not null && p.MaxPrice < p.MinPrice) v.Add("maxPrice", "maxPrice must be >= minPrice.");
        if (p.Currency is not null && !IsoCurrency().IsMatch(p.Currency)) v.Add("currency", "currency must be an ISO 4217 code.");
        if ((p.MinPrice is not null || p.MaxPrice is not null) && p.Currency is null) v.Add("currency", "currency is required when a price is set.");
        if (!ContractEnums.SalesModel.Contains(p.SalesModel, StringComparer.Ordinal)) v.Add("salesModel", "salesModel must be B2B or B2C.");
        if (p.TargetIndustries is null) v.Add("targetIndustries", "targetIndustries is required; use an empty array for an intentional empty value.");
        else if (p.TargetIndustries.Count != p.TargetIndustries.Distinct(StringComparer.OrdinalIgnoreCase).Count())
            v.Add("targetIndustries", "targetIndustries must be unique after case-insensitive normalization.");
        if (p.Notes is { Length: > 4000 }) v.Add("notes", "notes must be at most 4000 characters.");
        return v;
    }

    // ---- ICP onayı (v1 §6.1, §6.4) ----

    public static DemoContractValidation ForApproval(ApproveIcpRequestDto r)
    {
        var v = new DemoContractValidation();
        if (string.IsNullOrWhiteSpace(r.ProposalId)) v.Add("proposalId", "proposalId is required.");
        if (string.IsNullOrWhiteSpace(r.ProposalVersion)) v.Add("proposalVersion", "proposalVersion is required.");

        if (r.Profile is null)
        {
            v.Add("profile", "profile is required.");
            return v;
        }

        foreach (var (name, values) in ProfileArrays(r.Profile))
            if (values is null) v.Add($"profile.{name}", $"profile.{name} is required; use an empty array for an intentional empty value.");

        if (r.Profile.Countries is { } countries && countries.Any(c => !IsoAlpha2().IsMatch(c)))
            v.Add("profile.countries", "profile.countries must contain ISO 3166-1 alpha-2 codes.");
        if (r.Profile.PlatformSuggestions is { } platforms && platforms.Any(p => !ContractEnums.SourceType.Contains(p, StringComparer.Ordinal)))
            v.Add("profile.platformSuggestions", "profile.platformSuggestions must contain SourceType values.");
        return v;
    }

    private static IEnumerable<(string Name, IReadOnlyList<string>? Values)> ProfileArrays(IcpProfileDto p)
    {
        yield return ("segments", p.Segments);
        yield return ("countries", p.Countries);
        yield return ("industries", p.Industries);
        yield return ("subIndustries", p.SubIndustries);
        yield return ("companySizes", p.CompanySizes);
        yield return ("jobTitles", p.JobTitles);
        yield return ("interests", p.Interests);
        yield return ("positiveKeywords", p.PositiveKeywords);
        yield return ("negativeKeywords", p.NegativeKeywords);
        yield return ("platformSuggestions", p.PlatformSuggestions);
        yield return ("needSignals", p.NeedSignals);
    }

    // ---- Lead sorgusu (v1 §10) ----

    public static DemoContractValidation ForLeadQuery(LeadQuery q)
    {
        var v = new DemoContractValidation();
        if (q.Page < 1) v.Add("page", "page must be >= 1.");
        if (q.PageSize is < 1 or > 100) v.Add("pageSize", "pageSize must be 1..100.");
        if (q.MinScore is < 0 or > 100) v.Add("minScore", "minScore must be 0..100.");
        if (q.MaxScore is < 0 or > 100) v.Add("maxScore", "maxScore must be 0..100.");
        else if (q.MaxScore is not null && q.MinScore is not null && q.MaxScore < q.MinScore) v.Add("maxScore", "maxScore must be >= minScore.");
        if (!ContractEnums.LeadSort.Contains(q.Sort, StringComparer.Ordinal)) v.Add("sort", "sort must be score_desc, score_asc, date_desc or name_asc.");
        if (q.Q is { Length: > 200 }) v.Add("q", "q must be at most 200 characters.");
        if (q.Category is { } categories && categories.Any(c => !ContractEnums.LeadCategory.Contains(c, StringComparer.Ordinal))) v.Add("category", "category contains an unknown LeadCategory.");
        if (q.Platform is { } platforms && platforms.Any(p => !ContractEnums.SourceType.Contains(p, StringComparer.Ordinal))) v.Add("platform", "platform contains an unknown SourceType.");
        if (q.PrefilterDecision is not null && !ContractEnums.PrefilterDecision.Contains(q.PrefilterDecision, StringComparer.Ordinal)) v.Add("prefilterDecision", "prefilterDecision is not a PrefilterDecision value.");
        return v;
    }

    [GeneratedRegex("^[A-Z]{2}$")]
    private static partial Regex IsoAlpha2();

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex IsoCurrency();
}
