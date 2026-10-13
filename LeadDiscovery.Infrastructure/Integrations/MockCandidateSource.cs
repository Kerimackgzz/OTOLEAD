using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Infrastructure.AI;

namespace LeadDiscovery.Infrastructure.Integrations;

/// <summary>
/// Açıkça DEMO olan, kurgusal aday havuzu (gömülü fixture). Hiçbir ağ çağrısı yapmaz. Yalnızca anahtar kelime
/// eşleşmesi ve imleçli sayfalama yapar; ülke, pozisyon ve negatif kelime elemesi bilerek Backend'in kural bazlı ön
/// filtresine bırakılır ki o katman gerçekçi (hedef dışı, eksik verili) girdilerle test edilebilsin. Tüm adaylar
/// <c>sourceType = Mock</c>, <c>isMock = true</c> ve <c>demo.invalid</c> bağlantısı taşır; kişiler ve şirketler kurgusaldır.
/// </summary>
public sealed class MockCandidateSource : ICandidateSource
{
    private const string FixtureName = "mock-candidates.uk-fintech.json";
    private const string CursorVersion = "v1";
    private const string DemoWarning = "DEMO: örnek (mock) veri — sonuçlar gerçek kişi veya şirket değildir.";

    private static readonly JsonSerializerOptions FixtureJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) }
    };

    private static readonly Lazy<List<FixtureItem>> Pool = new(LoadFixture);

    private readonly TimeProvider _time;
    private volatile SimulatedFailure? _simulatedFailure;

    public MockCandidateSource(TimeProvider? time = null) => _time = time ?? TimeProvider.System;

    public SourceDescriptor Descriptor => SourceCatalog.Mock;

    /// <summary>Test/DEMO için: sonraki aramalar boş sonuç yerine tipli <see cref="SourceUnavailableException"/> fırlatır.</summary>
    public void SimulateFailure(SourceFailureKind kind, TimeSpan? retryAfter = null) =>
        _simulatedFailure = new SimulatedFailure(kind, retryAfter);

    public void ClearSimulatedFailure() => _simulatedFailure = null;

    public Task<CandidateSearchResult> SearchAsync(CandidateSearchQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        if (_simulatedFailure is { } failure)
            throw new SourceUnavailableException(SourceType.Mock, failure.Kind, failure.RetryAfter);

        var keywords = CanonicalKeywords(query.Keywords);
        var fingerprint = Fingerprint(keywords);
        var offset = DecodeCursor(query.Cursor, fingerprint);

        var matches = Pool.Value.Where(item => Matches(item, keywords)).ToList();
        if (query.Cursor is not null && offset >= matches.Count)
            throw new InvalidSourceCursorException();

        var pageSize = Math.Clamp(query.MaxResults, CandidateSearchQuery.MinPageSize, CandidateSearchQuery.MaxPageSize);
        var page = matches.Skip(offset).Take(pageSize).ToList();
        var nextOffset = offset + page.Count;
        var collectedAt = _time.GetUtcNow();

        return Task.FromResult(new CandidateSearchResult
        {
            SourceType = SourceType.Mock,
            IsMock = true,
            Candidates = page.Select(item => ToCandidate(item, collectedAt)).ToList(),
            NextCursor = nextOffset < matches.Count ? EncodeCursor(nextOffset, fingerprint) : null,
            Warnings = [DemoWarning]
        });
    }

    private static List<string> CanonicalKeywords(IReadOnlyList<string> keywords) =>
        keywords
            .Select(keyword => keyword.Trim().ToLowerInvariant())
            .Where(keyword => keyword.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

    // İmleç sorguya bağlıdır: anahtar kelimeler değişirse eski imleç başka bir sonuç kümesini işaret eder, bu yüzden reddedilir.
    private static string Fingerprint(List<string> keywords) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\u001f', keywords))))[..16];

    private static string EncodeCursor(int offset, string fingerprint) =>
        Base64Url.EncodeToString(Encoding.UTF8.GetBytes($"{CursorVersion}|{offset.ToString(CultureInfo.InvariantCulture)}|{fingerprint}"));

    private static int DecodeCursor(string? cursor, string fingerprint)
    {
        if (cursor is null)
            return 0;

        if (cursor.Length is 0 or > 200)
            throw new InvalidSourceCursorException();

        string decoded;
        try
        {
            decoded = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(cursor));
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            throw new InvalidSourceCursorException();
        }

        var parts = decoded.Split('|');
        if (parts.Length != 3
            || parts[0] != CursorVersion
            || parts[2] != fingerprint
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var offset))
        {
            throw new InvalidSourceCursorException();
        }

        return offset;
    }

    private static bool Matches(FixtureItem item, List<string> keywords)
    {
        if (keywords.Count == 0)
            return true;

        var haystack = string.Join(' ', new[] { item.DisplayName, item.CompanyName, item.JobTitle }
            .Concat(item.Signals.Select(signal => signal.Text))
            .Where(text => !string.IsNullOrEmpty(text)));
        return keywords.Any(keyword => haystack.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }

    private static SourceCandidate ToCandidate(FixtureItem item, DateTimeOffset collectedAt)
    {
        var url = $"https://demo.invalid/candidates/{item.Id}";
        return new SourceCandidate
        {
            SourceType = SourceType.Mock,
            SourceExternalId = item.Id,
            SourceUrl = url,
            DisplayName = item.DisplayName,
            CompanyName = item.CompanyName,
            JobTitle = item.JobTitle,
            Location = item.Location,
            Industry = item.Industry,
            CompanySizeBand = item.CompanySizeBand,
            PublicSignals = item.Signals.Select(signal => new PublicSignal
            {
                Kind = signal.Kind,
                Text = signal.Text,
                SourceUrl = url,
                ObservedAt = signal.ObservedAt
            }).ToList(),
            CollectedAt = collectedAt,
            IsMock = true
        };
    }

    private static List<FixtureItem> LoadFixture() =>
        JsonSerializer.Deserialize<List<FixtureItem>>(EmbeddedResources.Read(FixtureName), FixtureJson)
        ?? throw new InvalidOperationException("Mock aday fixture'ı okunamadı.");

    private sealed record SimulatedFailure(SourceFailureKind Kind, TimeSpan? RetryAfter);

    private sealed record FixtureItem
    {
        public required string Id { get; init; }

        public required string DisplayName { get; init; }

        public string? CompanyName { get; init; }

        public string? JobTitle { get; init; }

        public string? Location { get; init; }

        public string? Industry { get; init; }

        public string? CompanySizeBand { get; init; }

        [JsonPropertyName("signals")]
        public List<FixtureSignal> Signals { get; init; } = [];
    }

    private sealed record FixtureSignal(PublicSignalKind Kind, string Text, DateTimeOffset? ObservedAt);
}
