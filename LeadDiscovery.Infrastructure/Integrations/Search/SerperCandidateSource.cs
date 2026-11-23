using System.Globalization;
using System.Text.RegularExpressions;
using LeadDiscovery.Application.Abstractions.AI.Sources;

namespace LeadDiscovery.Infrastructure.Integrations.Search;

/// <summary>
/// Google arama sonuçlarından (Serper) aday üreten kaynak. Bir <see cref="SourceType"/> için çalışır: LinkedIn
/// (<c>site:linkedin.com/in</c> sonuçlarının başlık/özeti), Reddit, şirket siteleri ve forumlar. <b>Sonuç sayfalarına,
/// LinkedIn dahil, hiçbir istek yapılmaz</b>; aday bilgisi yalnızca arama sonucunun başlığı ve özetidir, bu yüzden ayrıntı
/// sınırlıdır. Bir <see cref="SearchAsync"/> çağrısı tek sorgu çalıştırır; imleç bir sonraki sorgunun sırasıdır.
/// </summary>
public sealed partial class SerperCandidateSource : ICandidateSource
{
    private static readonly string[] NonCompanyHosts =
        ["linkedin.com", "reddit.com", "facebook.com", "instagram.com", "youtube.com", "youtu.be", "x.com", "twitter.com", "tiktok.com", "pinterest.com"];

    private readonly SourceType _sourceType;
    private readonly SerperClient _client;
    private readonly SerperOptions _options;
    private readonly TimeProvider _time;

    public SerperCandidateSource(SourceType sourceType, SerperClient client, SerperOptions options, TimeProvider? time = null)
    {
        if (sourceType is not (SourceType.LinkedIn or SourceType.Reddit or SourceType.CompanyWebsite or SourceType.IndustryForum))
            throw new ArgumentOutOfRangeException(nameof(sourceType), sourceType, "Web search does not support this source type.");

        _sourceType = sourceType;
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _time = time ?? TimeProvider.System;
        Descriptor = new SourceDescriptor
        {
            SourceType = sourceType,
            DisplayName = Label(sourceType) + " (Google arama özeti)",
            AccessMode = SourceAccessMode.LicensedProvider,
            Availability = SourceAvailability.Available,
            RequiresCredentials = true,
            AccessNotes = "Lisanslı bir arama API'si (Serper) üzerinden Google sonuçlarının başlığı ve özeti kullanılır. Sonuç sayfalarına doğrudan erişilmez; bilgi sınırlıdır ve kişi içeren sonuçlar kişisel veridir."
        };
    }

    public SourceDescriptor Descriptor { get; }

    public async Task<CandidateSearchResult> SearchAsync(CandidateSearchQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        var queries = WebSearchQueryBuilder.Build(_sourceType, query, Math.Max(1, _options.MaxQueriesPerJob));
        var index = ParseCursor(query.Cursor, queries.Count);
        if (queries.Count == 0)
        {
            return Result([], null, "Arama için yeterli ICP terimi (unvan, sektör veya anahtar kelime) yok.");
        }

        var hits = await _client.SearchAsync(
            _sourceType,
            queries[index],
            Math.Min(query.MaxResults, _options.ResultsPerQuery),
            FirstCountry(query),
            cancellationToken).ConfigureAwait(false);

        var now = _time.GetUtcNow();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var candidates = hits
            .Select(hit => Map(_sourceType, hit, now))
            .OfType<SourceCandidate>()
            .Where(candidate => SourceCandidateRules.Validate(candidate).Count == 0 && seen.Add(candidate.SourceKey))
            .ToList();

        var next = index + 1 < queries.Count ? $"q{(index + 1).ToString(CultureInfo.InvariantCulture)}" : null;
        return Result(candidates, next, null);
    }

    private CandidateSearchResult Result(IReadOnlyList<SourceCandidate> candidates, string? nextCursor, string? extraWarning)
    {
        var warnings = new List<string> { "Aday bilgisi Google arama sonucunun başlığı ve özetinden gelir; kaynak sayfası ziyaret edilmedi." };
        if (extraWarning is not null)
            warnings.Add(extraWarning);

        return new CandidateSearchResult
        {
            SourceType = _sourceType,
            IsMock = false,
            Candidates = candidates,
            NextCursor = nextCursor,
            Warnings = warnings
        };
    }

    private static int ParseCursor(string? cursor, int queryCount)
    {
        if (cursor is null)
            return 0;

        var match = CursorPattern().Match(cursor);
        if (!match.Success || !int.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out var index) || index >= Math.Max(queryCount, 1))
            throw new InvalidSourceCursorException();

        return index;
    }

    private static string? FirstCountry(CandidateSearchQuery query) =>
        query.Countries.FirstOrDefault(country => country is { Length: 2 });

    /// <summary>Bir arama sonucunu adaya çevirir (saf, ağ yok); uygun değilse null. Testlenebilir olsun diye açıktır.</summary>
    public static SourceCandidate? Map(SourceType sourceType, WebSearchHit hit, DateTimeOffset collectedAt)
    {
        if (!Uri.TryCreate(hit.Link, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0)
            return null;

        var host = uri.Host.ToLowerInvariant();
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var snippet = Trim(hit.Snippet, 600);

        return sourceType switch
        {
            SourceType.LinkedIn => LinkedIn(host, segments, hit, snippet, collectedAt),
            SourceType.Reddit => Reddit(host, segments, hit, snippet, collectedAt),
            SourceType.CompanyWebsite or SourceType.IndustryForum => Web(sourceType, host, uri, hit, snippet, collectedAt),
            _ => null
        };
    }

    private static SourceCandidate? LinkedIn(string host, string[] segments, WebSearchHit hit, string? snippet, DateTimeOffset collectedAt)
    {
        if (!IsHost(host, "linkedin.com") || segments.Length < 2)
            return null;

        var kind = segments[0].ToLowerInvariant();
        if (kind is not ("in" or "pub" or "company"))
            return null;

        var title = Trim(StripSite(hit.Title), 300);
        if (title is null)
            return null;

        string display = title;
        string? job = null;
        string? company = null;
        if (kind == "company")
        {
            company = title;
        }
        else
        {
            var parts = title.Split([" - ", " – ", " — ", " | "], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            display = parts[0];
            if (parts.Length >= 2)
                (job, company) = SplitJobAndCompany(parts[1], parts.Length >= 3 ? parts[2] : null);
        }

        return Build(
            SourceType.LinkedIn,
            $"linkedin:{kind}/{segments[1].ToLowerInvariant()}",
            $"https://www.linkedin.com/{kind}/{segments[1]}",
            display,
            company,
            job,
            kind == "company" ? PublicSignalKind.CompanyPage : PublicSignalKind.Profile,
            snippet ?? title,
            hit.Link,
            collectedAt);
    }

    private static SourceCandidate? Reddit(string host, string[] segments, WebSearchHit hit, string? snippet, DateTimeOffset collectedAt)
    {
        // Only discussion threads: /r/{sub}/comments/{id}/...
        if (!IsHost(host, "reddit.com") || segments.Length < 4 || !segments[0].Equals("r", StringComparison.OrdinalIgnoreCase)
            || !segments[2].Equals("comments", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var title = Trim(StripSite(hit.Title), 300);
        if (title is null)
            return null;

        return Build(
            SourceType.Reddit,
            $"reddit:{segments[1].ToLowerInvariant()}/{segments[3].ToLowerInvariant()}",
            $"https://www.reddit.com/r/{segments[1]}/comments/{segments[3]}/",
            title,
            null,
            null,
            PublicSignalKind.Post,
            snippet ?? title,
            hit.Link,
            collectedAt);
    }

    private static SourceCandidate? Web(SourceType sourceType, string host, Uri uri, WebSearchHit hit, string? snippet, DateTimeOffset collectedAt)
    {
        if (NonCompanyHosts.Any(blocked => IsHost(host, blocked)))
            return null;

        var title = Trim(StripSite(hit.Title), 300);
        if (title is null)
            return null;

        var path = uri.AbsolutePath.TrimEnd('/').ToLowerInvariant();
        var bareHost = host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
        return Build(
            sourceType,
            $"web:{bareHost}{path}",
            $"{uri.Scheme}://{uri.Host}{uri.AbsolutePath}",
            title,
            bareHost,
            null,
            sourceType == SourceType.IndustryForum ? PublicSignalKind.Post : PublicSignalKind.CompanyPage,
            snippet ?? title,
            hit.Link,
            collectedAt);
    }

    private static SourceCandidate? Build(
        SourceType sourceType,
        string externalId,
        string url,
        string display,
        string? company,
        string? job,
        PublicSignalKind kind,
        string signalText,
        string signalUrl,
        DateTimeOffset collectedAt)
    {
        var displayName = Trim(display, 300);
        if (displayName is null || externalId.Length > 500)
            return null;

        return new SourceCandidate
        {
            SourceType = sourceType,
            SourceExternalId = externalId,
            SourceUrl = url,
            DisplayName = displayName,
            CompanyName = Trim(company, 300),
            JobTitle = Trim(job, 300),
            PublicSignals =
            [
                new PublicSignal { Kind = kind, Text = Trim(signalText, 600) ?? displayName, SourceUrl = signalUrl }
            ],
            CollectedAt = collectedAt,
            IsMock = false
        };
    }

    /// <summary>"Satın Alma Müdürü at ABC" / "Müdür @ ABC" biçimini ayırır; aksi halde ikinci parça unvan, üçüncü şirkettir.</summary>
    private static (string? Job, string? Company) SplitJobAndCompany(string second, string? third)
    {
        var at = second.Split([" at ", " @ ", " - "], 2, StringSplitOptions.TrimEntries);
        if (at.Length == 2)
            return (at[0], at[1]);

        return (second, third);
    }

    private static string StripSite(string title) =>
        SiteSuffix().Replace(title, string.Empty).Trim();

    private static bool IsHost(string host, string domain) =>
        host.Equals(domain, StringComparison.Ordinal) || host.EndsWith("." + domain, StringComparison.Ordinal);

    private static string? Trim(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var text = string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length <= max ? text : text[..max].TrimEnd();
    }

    private static string Label(SourceType sourceType) => sourceType switch
    {
        SourceType.LinkedIn => "LinkedIn",
        SourceType.Reddit => "Reddit",
        SourceType.CompanyWebsite => "Şirket web siteleri",
        _ => "Sektörel forumlar"
    };

    [GeneratedRegex(@"^q(\d{1,2})$")]
    private static partial Regex CursorPattern();

    [GeneratedRegex(@"\s*[\|\-–—]\s*(LinkedIn|Reddit)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex SiteSuffix();
}
