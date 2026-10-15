using System.Text.Json;
using System.Text.Json.Nodes;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Infrastructure.Integrations;
using LeadDiscovery.Tests.AI;

namespace LeadDiscovery.Tests.Integrations;

/// <summary>Fixture'daki tüm kişi ve şirketlerin kurgusal olduğunu ve güvenli bağlantı kullandığını korur.</summary>
public sealed class MockFixtureSafetyTests
{
    private static readonly string[] PlaceholderSurnames = ["Example", "Sample", "Placeholder", "Fixture", "Demo"];

    private static readonly JsonArray Fixture = JsonNode.Parse(TestSupport.ReadEmbedded("mock-candidates.uk-fintech.json"))!.AsArray();

    [Fact]
    public void FixtureContainsNoLinksOrEmailAddressesOfAnyKind()
    {
        var raw = TestSupport.ReadEmbedded("mock-candidates.uk-fintech.json");

        Assert.DoesNotContain("http", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("www.", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@", raw, StringComparison.Ordinal);
    }

    [Fact]
    public void NoTextValueContainsAPhoneNumberLikeDigitRun()
    {
        // Tarih alanları (observedAt) hariç tüm metinlerde 7 veya daha fazla rakam (ayraçlar yok sayılarak) bulunmaz.
        var texts = Fixture
            .SelectMany(item => item!.AsObject())
            .SelectMany(property => property.Key switch
            {
                "signals" => property.Value!.AsArray().SelectMany(signal => signal!.AsObject()).Where(field => field.Key != "observedAt").Select(field => field.Value!.ToString()),
                _ => [property.Value?.ToString() ?? string.Empty]
            })
            .ToList();

        Assert.NotEmpty(texts);
        Assert.All(texts, text => Assert.True(text.Count(char.IsAsciiDigit) < 7, $"Telefon benzeri rakam dizisi: '{text}'"));
    }

    [Fact]
    public void EveryPersonIsObviouslyFictional()
    {
        var names = Fixture.Select(item => item!["displayName"]!.GetValue<string>()).ToList();

        Assert.All(names, name =>
            Assert.True(
                name.StartsWith("demo_", StringComparison.Ordinal) || PlaceholderSurnames.Contains(name.Split(' ')[^1]),
                $"'{name}' kurgusal görünmüyor."));
    }

    [Fact]
    public void EveryCompanyIsMarkedAsDemo()
    {
        var companies = Fixture
            .Select(item => item!["companyName"]?.GetValue<string>())
            .Where(name => name is not null)
            .ToList();

        Assert.NotEmpty(companies);
        Assert.All(companies, name => Assert.Contains("Demo", name!, StringComparison.Ordinal));
    }

    [Fact]
    public void FixtureIdsAreUniqueAndFollowTheDemoNamingScheme()
    {
        var ids = Fixture.Select(item => item!["id"]!.GetValue<string>()).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.All(ids, id => Assert.Matches(@"^demo-c-\d{3}$", id));
    }

    [Fact]
    public async Task EveryGeneratedLinkUsesTheReservedInvalidTld()
    {
        var result = await new MockCandidateSource(new FixedTimeProvider(TestSupport.Now)).SearchAsync(new CandidateSearchQuery { MaxResults = 100 });

        var urls = result.Candidates.Select(candidate => candidate.SourceUrl!)
            .Concat(result.Candidates.SelectMany(candidate => candidate.PublicSignals).Select(signal => signal.SourceUrl!))
            .ToList();

        Assert.NotEmpty(urls);
        Assert.All(urls, url => Assert.EndsWith(".invalid", new Uri(url).Host, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("lead-analysis.strong-signal.sample.json")]
    [InlineData("lead-analysis.insufficient-data.sample.json")]
    public async Task AnalysisFixtureEvidenceOnlyPointsAtCandidatesThatExistInTheMockPool(string analysisFixture)
    {
        var pool = await new MockCandidateSource(new FixedTimeProvider(TestSupport.Now)).SearchAsync(new CandidateSearchQuery { MaxResults = 100 });
        var knownUrls = pool.Candidates.Select(candidate => candidate.SourceUrl).ToHashSet(StringComparer.Ordinal);
        var evidence = JsonNode.Parse(TestSupport.ReadEmbedded(analysisFixture))!["evidence"]!.AsArray();

        var urls = evidence.Select(item => item!["sourceUrl"]?.GetValue<string>()).Where(url => url is not null).ToList();

        Assert.All(urls, url => Assert.Contains(url, knownUrls));
        Assert.All(evidence, item => Assert.Equal("Mock", item!["sourceType"]!.GetValue<string>()));
    }

    [Fact]
    public void FixtureDeserializesIntoTypedSignalsWithUtcObservationTimes()
    {
        var times = Fixture
            .SelectMany(item => item!["signals"]!.AsArray())
            .Select(signal => JsonSerializer.Deserialize<DateTimeOffset>(signal!["observedAt"]!.ToJsonString()))
            .ToList();

        Assert.NotEmpty(times);
        Assert.All(times, time => Assert.Equal(TimeSpan.Zero, time.Offset));
    }
}
