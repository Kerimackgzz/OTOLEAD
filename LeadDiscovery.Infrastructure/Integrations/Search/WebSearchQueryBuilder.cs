using LeadDiscovery.Application.Abstractions.AI.Sources;

namespace LeadDiscovery.Infrastructure.Integrations.Search;

/// <summary>
/// Onaylı ICP'den arama sorgularını LLM'siz, kurallarla üretir (0 token). Çıktı deterministiktir, tekilleştirilmiştir ve
/// <c>maxQueries</c> ile sınırlıdır. Kullanıcı metni tırnak/denetim karakterlerinden arındırılır, böylece arama
/// operatörü enjeksiyonu (ör. <c>site:</c>) olmaz; kaynağa özgü <c>site:</c> kapsamını yalnızca bu sınıf ekler.
/// </summary>
public static class WebSearchQueryBuilder
{
    public const int MaxTermLength = 60;

    private const string SocialExclusions = "-site:linkedin.com -site:reddit.com -site:facebook.com -site:instagram.com -site:youtube.com -site:x.com -site:tiktok.com";

    public static IReadOnlyList<string> Build(SourceType sourceType, CandidateSearchQuery query, int maxQueries)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (maxQueries < 1)
            return [];

        var titles = Clean(query.JobTitles, 4);
        var industries = Clean(query.Industries, 3);
        var keywords = Clean(query.Keywords, 4);
        var negatives = string.Join(' ', Clean(query.NegativeKeywords, 3).Select(term => $"-\"{term}\""));

        var queries = sourceType switch
        {
            SourceType.LinkedIn => LinkedIn(titles, industries.Concat(keywords).ToList()),
            SourceType.Reddit => Reddit(keywords.Count > 0 ? keywords : industries),
            SourceType.CompanyWebsite => CompanyWebsite(industries, keywords),
            SourceType.IndustryForum => Forum(keywords.Count > 0 ? keywords : industries),
            _ => []
        };

        return queries
            .Select(text => string.IsNullOrEmpty(negatives) ? text : $"{text} {negatives}")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(maxQueries)
            .ToList();
    }

    private static IEnumerable<string> LinkedIn(List<string> titles, List<string> topics)
    {
        const string scope = "site:linkedin.com/in";
        if (titles.Count == 0 && topics.Count == 0)
            yield break;

        foreach (var title in titles.Count > 0 ? titles.Cast<string?>() : [null])
        {
            foreach (var topic in topics.Count > 0 ? topics.Cast<string?>().Take(3) : [null])
                yield return Join(scope, Quote(title), Quote(topic));
        }
    }

    private static IEnumerable<string> Reddit(List<string> topics)
    {
        foreach (var topic in topics)
            yield return Join("site:reddit.com", Quote(topic), "(\"looking for\" OR recommend OR alternative OR \"any suggestions\")");
    }

    private static IEnumerable<string> CompanyWebsite(List<string> industries, List<string> keywords)
    {
        if (industries.Count == 0 && keywords.Count == 0)
            yield break;

        foreach (var industry in industries.Count > 0 ? industries.Cast<string?>() : [null])
        {
            foreach (var keyword in keywords.Count > 0 ? keywords.Cast<string?>().Take(3) : [null])
                yield return Join(Quote(industry), Quote(keyword), "company", SocialExclusions);
        }
    }

    private static IEnumerable<string> Forum(List<string> topics)
    {
        foreach (var topic in topics)
            yield return Join(Quote(topic), "(forum OR community OR discussion)", SocialExclusions);
    }

    private static string Join(params string?[] parts) => string.Join(' ', parts.Where(part => !string.IsNullOrWhiteSpace(part)));

    private static string? Quote(string? term) => string.IsNullOrEmpty(term) ? null : $"\"{term}\"";

    private static List<string> Clean(IReadOnlyList<string>? values, int max) =>
        (values ?? [])
            .Select(Sanitize)
            .Where(value => value.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(max)
            .ToList();

    /// <summary>Tırnak, ters bölü ve denetim karakterlerini boşluğa çevirir, boşlukları sıkıştırır, uzunluğu sınırlar.</summary>
    internal static string Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var chars = value.Select(c => c is '"' or '\\' or '(' or ')' || char.IsControl(c) ? ' ' : c).ToArray();
        var collapsed = string.Join(' ', new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return collapsed.Length <= MaxTermLength ? collapsed : collapsed[..MaxTermLength].TrimEnd();
    }
}
