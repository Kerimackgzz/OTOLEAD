using System.Net;
using System.Text;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Infrastructure;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.Integrations;
using LeadDiscovery.Infrastructure.Integrations.Search;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDiscovery.Tests.Integrations;

/// <summary>Web search source tests. No test contacts the network: every call goes through a stub handler.</summary>
public sealed class WebSearchTests
{
    private const string SecretKey = "serper-test-secret-key";
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 9, 0, 0, TimeSpan.Zero);

    private static CandidateSearchQuery Query(
        string[]? titles = null,
        string[]? industries = null,
        string[]? keywords = null,
        string[]? negatives = null,
        string[]? countries = null,
        int max = 10,
        string? cursor = null) => new()
        {
            JobTitles = titles ?? [],
            Industries = industries ?? [],
            Keywords = keywords ?? [],
            NegativeKeywords = negatives ?? [],
            Countries = countries ?? [],
            MaxResults = max,
            Cursor = cursor
        };

    // ---- Query generation (no LLM, 0 tokens) ----

    [Fact]
    public void LinkedInQueriesCombineTitlesWithTopicsUnderTheProfileScope()
    {
        var queries = WebSearchQueryBuilder.Build(
            SourceType.LinkedIn,
            Query(titles: ["Satın Alma Müdürü", "CFO"], industries: ["Fintech"], keywords: ["ödeme"]),
            6);

        Assert.Equal(4, queries.Count);
        Assert.All(queries, query => Assert.StartsWith("site:linkedin.com/in ", query, StringComparison.Ordinal));
        Assert.Contains("site:linkedin.com/in \"Satın Alma Müdürü\" \"Fintech\"", queries);
        Assert.Contains("site:linkedin.com/in \"CFO\" \"ödeme\"", queries);
    }

    [Fact]
    public void QueriesAreCappedDeduplicatedAndCarryNegativeKeywords()
    {
        var queries = WebSearchQueryBuilder.Build(
            SourceType.LinkedIn,
            Query(titles: ["CFO", "cfo", "CEO", "COO", "CTO"], industries: ["A", "B", "C"], negatives: ["stajyer", "öğrenci"]),
            3);

        Assert.Equal(3, queries.Count);
        Assert.Equal(queries.Count, queries.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(queries, query => Assert.EndsWith("-\"stajyer\" -\"öğrenci\"", query, StringComparison.Ordinal));
    }

    [Fact]
    public void UserTextCannotInjectSearchOperators()
    {
        var queries = WebSearchQueryBuilder.Build(
            SourceType.LinkedIn,
            Query(titles: ["CEO\" site:evil.com (x"], industries: ["a\\b\nc"]),
            6);

        var single = Assert.Single(queries);
        Assert.Equal("site:linkedin.com/in \"CEO site:evil.com x\" \"a b c\"", single);
        Assert.DoesNotContain("\\", single, StringComparison.Ordinal);
        Assert.Equal(1, single.Split("site:linkedin.com/in").Length - 1);
    }

    [Theory]
    [InlineData(SourceType.Mock)]
    [InlineData(SourceType.OtherPermitted)]
    public void SourcesWithoutWebSearchProduceNoQueries(SourceType type) =>
        Assert.Empty(WebSearchQueryBuilder.Build(type, Query(titles: ["CEO"], keywords: ["x"]), 6));

    [Fact]
    public void WithoutAnyIcpTermsThereIsNothingToSearch()
    {
        Assert.Empty(WebSearchQueryBuilder.Build(SourceType.LinkedIn, Query(), 6));
        Assert.Empty(WebSearchQueryBuilder.Build(SourceType.CompanyWebsite, Query(), 6));
        Assert.Empty(WebSearchQueryBuilder.Build(SourceType.Reddit, Query(), 6));
    }

    [Fact]
    public void RedditCompanyAndForumQueriesUseTheirOwnScopes()
    {
        var reddit = WebSearchQueryBuilder.Build(SourceType.Reddit, Query(keywords: ["sanal kart"]), 2);
        var company = WebSearchQueryBuilder.Build(SourceType.CompanyWebsite, Query(industries: ["fintech"], keywords: ["ödeme"]), 2);
        var forum = WebSearchQueryBuilder.Build(SourceType.IndustryForum, Query(keywords: ["ödeme"]), 2);

        Assert.StartsWith("site:reddit.com \"sanal kart\" (", Assert.Single(reddit), StringComparison.Ordinal);
        Assert.Contains("-site:linkedin.com", Assert.Single(company), StringComparison.Ordinal);
        Assert.Contains("(forum OR community OR discussion)", Assert.Single(forum), StringComparison.Ordinal);
    }

    // ---- Serper client ----

    private static string Organic(params (string Title, string Link, string? Snippet)[] hits) =>
        "{\"organic\":[" + string.Join(',', hits.Select(hit =>
            $"{{\"title\":{System.Text.Json.JsonSerializer.Serialize(hit.Title)},\"link\":{System.Text.Json.JsonSerializer.Serialize(hit.Link)},\"snippet\":{System.Text.Json.JsonSerializer.Serialize(hit.Snippet)}}}")) + "]}";

    private static (SerperClient Client, StubHandler Handler) CreateClient(StubHandler handler, Action<SerperOptions>? configure = null)
    {
        var options = new SerperOptions { ApiKey = SecretKey };
        configure?.Invoke(options);
        return (new SerperClient(new HttpClient(handler), options, new FixedTimeProvider(Now)), handler);
    }

    [Fact]
    public async Task ClientSendsTheKeyHeaderAndABoundedQueryAndParsesOrganicResults()
    {
        var (client, handler) = CreateClient(StubHandler.Respond(HttpStatusCode.OK, Organic(("A - B | LinkedIn", "https://www.linkedin.com/in/a", "snip"))));

        var hits = await client.SearchAsync(SourceType.LinkedIn, "site:linkedin.com/in \"CFO\"", 50, "TR", CancellationToken.None);

        var hit = Assert.Single(hits);
        Assert.Equal("snip", hit.Snippet);
        Assert.Equal("https://google.serper.dev/search", handler.LastUri);
        Assert.Equal(SecretKey, handler.LastKey);
        using var body = System.Text.Json.JsonDocument.Parse(handler.LastBody!);
        Assert.Equal(10, body.RootElement.GetProperty("num").GetInt32()); // never more than 10 (more costs 2 credits)
        Assert.Equal("tr", body.RootElement.GetProperty("gl").GetString());
        Assert.DoesNotContain(SecretKey, handler.LastBody, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, SourceFailureKind.PermissionDenied)]
    [InlineData(HttpStatusCode.PaymentRequired, SourceFailureKind.PermissionDenied)]
    [InlineData(HttpStatusCode.TooManyRequests, SourceFailureKind.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, SourceFailureKind.Transient)]
    public async Task HttpFailuresBecomeTypedSourceFailuresWithoutLeakingTheBody(HttpStatusCode status, SourceFailureKind expected)
    {
        var (client, _) = CreateClient(StubHandler.Respond(status, "{\"message\":\"bad key serper-test-secret-key query: CFO\"}"));

        var exception = await Assert.ThrowsAsync<SourceUnavailableException>(() => client.SearchAsync(SourceType.LinkedIn, "q", 10, null, CancellationToken.None));

        Assert.Equal(expected, exception.Kind);
        Assert.DoesNotContain(SecretKey, exception.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("CFO", exception.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task NetworkErrorsAndTimeoutsAreTypedAndMalformedBodiesAreTransient()
    {
        var (network, _) = CreateClient(StubHandler.Throw(new HttpRequestException("reset")));
        Assert.Equal(SourceFailureKind.Transient, (await Assert.ThrowsAsync<SourceUnavailableException>(() => network.SearchAsync(SourceType.Reddit, "q", 10, null, CancellationToken.None))).Kind);

        var (slow, _) = CreateClient(StubHandler.Throw(new TaskCanceledException()));
        Assert.Equal(SourceFailureKind.Timeout, (await Assert.ThrowsAsync<SourceUnavailableException>(() => slow.SearchAsync(SourceType.Reddit, "q", 10, null, CancellationToken.None))).Kind);

        var (garbage, _) = CreateClient(StubHandler.Respond(HttpStatusCode.OK, "not json"));
        Assert.Equal(SourceFailureKind.Transient, (await Assert.ThrowsAsync<SourceUnavailableException>(() => garbage.SearchAsync(SourceType.Reddit, "q", 10, null, CancellationToken.None))).Kind);
    }

    [Fact]
    public async Task TheDailyQueryLimitStopsFurtherCallsBeforeTheyReachTheProvider()
    {
        var (client, handler) = CreateClient(StubHandler.Respond(HttpStatusCode.OK, Organic()), options => options.DailyQueryLimit = 2);

        await client.SearchAsync(SourceType.LinkedIn, "q1", 10, null, CancellationToken.None);
        await client.SearchAsync(SourceType.LinkedIn, "q2", 10, null, CancellationToken.None);
        var exception = await Assert.ThrowsAsync<SourceUnavailableException>(() => client.SearchAsync(SourceType.LinkedIn, "q3", 10, null, CancellationToken.None));

        Assert.Equal(SourceFailureKind.RateLimited, exception.Kind);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public void TheClientRequiresAKey() =>
        Assert.Throws<ArgumentException>(() => new SerperClient(new HttpClient(), new SerperOptions { ApiKey = " " }));

    // ---- Mapping search results to candidates ----

    [Fact]
    public void ALinkedInProfileResultBecomesACandidateFromTitleAndSnippetOnly()
    {
        var candidate = SerperCandidateSource.Map(
            SourceType.LinkedIn,
            new WebSearchHit("Ayşe Demir - Satın Alma Müdürü - Acme A.Ş. | LinkedIn", "https://tr.linkedin.com/in/ayse-demir-123?trk=x", "İstanbul · Satın alma ve tedarik zinciri"),
            Now);

        Assert.NotNull(candidate);
        Assert.Equal("Ayşe Demir", candidate.DisplayName);
        Assert.Equal("Satın Alma Müdürü", candidate.JobTitle);
        Assert.Equal("Acme A.Ş.", candidate.CompanyName);
        Assert.Equal("linkedin:in/ayse-demir-123", candidate.SourceExternalId);
        Assert.Equal("https://www.linkedin.com/in/ayse-demir-123", candidate.SourceUrl);
        Assert.False(candidate.IsMock);
        Assert.Equal(SourceType.LinkedIn, candidate.SourceType);
        Assert.Equal(PublicSignalKind.Profile, Assert.Single(candidate.PublicSignals).Kind);
        Assert.Empty(SourceCandidateRules.Validate(candidate));
    }

    [Fact]
    public void ATitleAtCompanyIsSplitAndALinkedInCompanyPageIsACompanyCandidate()
    {
        var person = SerperCandidateSource.Map(SourceType.LinkedIn, new WebSearchHit("Can Öz - CFO at Beta Ltd - LinkedIn", "https://www.linkedin.com/in/can-oz", null), Now);
        Assert.Equal("CFO", person!.JobTitle);
        Assert.Equal("Beta Ltd", person.CompanyName);

        var company = SerperCandidateSource.Map(SourceType.LinkedIn, new WebSearchHit("Gamma Teknoloji | LinkedIn", "https://www.linkedin.com/company/gamma-teknoloji", "Fintech şirketi"), Now);
        Assert.Equal("Gamma Teknoloji", company!.DisplayName);
        Assert.Equal("Gamma Teknoloji", company.CompanyName);
        Assert.Equal(PublicSignalKind.CompanyPage, company.PublicSignals[0].Kind);
    }

    [Theory]
    [InlineData("https://www.linkedin.com/jobs/view/123")]
    [InlineData("https://www.linkedin.com/posts/someone_activity-1")]
    [InlineData("https://example.com/in/someone")]
    [InlineData("https://user:pass@www.linkedin.com/in/x")]
    [InlineData("javascript:alert(1)")]
    [InlineData("not a url")]
    public void NonProfileOrForeignOrUnsafeResultsAreDroppedForLinkedIn(string link) =>
        Assert.Null(SerperCandidateSource.Map(SourceType.LinkedIn, new WebSearchHit("X - Y | LinkedIn", link, "s"), Now));

    [Fact]
    public void RedditKeepsOnlyDiscussionThreadsAndWebKeepsNoSocialSites()
    {
        var thread = SerperCandidateSource.Map(SourceType.Reddit, new WebSearchHit("Best virtual card? : r/fintech", "https://www.reddit.com/r/fintech/comments/abc123/best_virtual_card/", "Looking for a virtual card"), Now);
        Assert.Equal("reddit:fintech/abc123", thread!.SourceExternalId);
        Assert.Equal(PublicSignalKind.Post, thread.PublicSignals[0].Kind);
        Assert.Null(SerperCandidateSource.Map(SourceType.Reddit, new WebSearchHit("r/fintech", "https://www.reddit.com/r/fintech/", "s"), Now));

        var site = SerperCandidateSource.Map(SourceType.CompanyWebsite, new WebSearchHit("Acme Payments", "https://www.acme.com/about/?utm=1", "We build payments"), Now);
        Assert.Equal("web:acme.com/about", site!.SourceExternalId);
        Assert.Equal("acme.com", site.CompanyName);
        Assert.Null(SerperCandidateSource.Map(SourceType.CompanyWebsite, new WebSearchHit("Acme", "https://www.facebook.com/acme", "s"), Now));
        Assert.Null(SerperCandidateSource.Map(SourceType.CompanyWebsite, new WebSearchHit("Acme", "https://www.instagram.com/acme", "s"), Now));
    }

    [Fact]
    public void OverlongFieldsAreTrimmedToTheDatabaseLimits()
    {
        var candidate = SerperCandidateSource.Map(SourceType.CompanyWebsite, new WebSearchHit(new string('T', 900), "https://example.com/x", new string('S', 5000)), Now);

        Assert.True(candidate!.DisplayName.Length <= 300);
        Assert.True(candidate.PublicSignals[0].Text.Length <= 600);
    }

    // ---- The source: one query per call, cursor walks the queries ----

    [Fact]
    public async Task EachCallRunsOneQueryAndTheCursorWalksTheRest()
    {
        var handler = StubHandler.Respond(HttpStatusCode.OK, Organic(
            ("Ayşe Demir - CFO - Acme | LinkedIn", "https://www.linkedin.com/in/ayse", "s"),
            ("Ayşe Demir - CFO - Acme | LinkedIn", "https://tr.linkedin.com/in/ayse", "s"),
            ("Jobs", "https://www.linkedin.com/jobs/view/1", "s")));
        var options = new SerperOptions { ApiKey = SecretKey, MaxQueriesPerJob = 6 };
        var source = new SerperCandidateSource(SourceType.LinkedIn, new SerperClient(new HttpClient(handler), options, new FixedTimeProvider(Now)), options, new FixedTimeProvider(Now));
        var query = Query(titles: ["CFO", "CEO"], industries: ["Fintech"]);

        var first = await source.SearchAsync(query);
        var second = await source.SearchAsync(query with { Cursor = first.NextCursor });

        Assert.Equal("q1", first.NextCursor);
        Assert.Null(second.NextCursor);
        Assert.Single(first.Candidates); // the duplicate profile and the jobs page are gone
        Assert.Equal(2, handler.Calls);
        Assert.False(first.IsMock);
        Assert.Contains(first.Warnings, warning => warning.Contains("başlığı ve özetinden", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("garbage")]
    [InlineData("q99")]
    [InlineData("q-1")]
    public async Task ACursorFromAnotherQueryIsRejectedWithoutEchoingIt(string cursor)
    {
        var options = new SerperOptions { ApiKey = SecretKey };
        var source = new SerperCandidateSource(SourceType.LinkedIn, new SerperClient(new HttpClient(StubHandler.Respond(HttpStatusCode.OK, Organic())), options), options);

        var exception = await Assert.ThrowsAsync<InvalidSourceCursorException>(() => source.SearchAsync(Query(titles: ["CFO"], industries: ["Fintech"], cursor: cursor)));

        Assert.DoesNotContain(cursor, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutSearchTermsNoCallIsMadeAndTheResultSaysWhy()
    {
        var handler = StubHandler.Respond(HttpStatusCode.OK, Organic());
        var options = new SerperOptions { ApiKey = SecretKey };
        var source = new SerperCandidateSource(SourceType.LinkedIn, new SerperClient(new HttpClient(handler), options), options);

        var result = await source.SearchAsync(Query());

        Assert.Empty(result.Candidates);
        Assert.Null(result.NextCursor);
        Assert.Equal(0, handler.Calls);
        Assert.Contains(result.Warnings, warning => warning.Contains("yeterli ICP terimi", StringComparison.Ordinal));
    }

    [Fact]
    public void TheDescriptorSaysTheSourceIsALicensedSearchApiNotDirectAccess()
    {
        var options = new SerperOptions { ApiKey = SecretKey };
        var source = new SerperCandidateSource(SourceType.LinkedIn, new SerperClient(new HttpClient(), options), options);

        Assert.Equal(SourceAccessMode.LicensedProvider, source.Descriptor.AccessMode);
        Assert.Equal(SourceAvailability.Available, source.Descriptor.Availability);
        Assert.Contains("doğrudan erişilmez", source.Descriptor.AccessNotes, StringComparison.Ordinal);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SerperCandidateSource(SourceType.Mock, new SerperClient(new HttpClient(), options), options));
    }

    // ---- Wiring ----

    private static ServiceProvider Build(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddAiAndSources(configuration);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void WithoutAKeyRealSourcesStayBlockedAndOnlyTheMockWorks()
    {
        using var provider = Build(new());
        var sources = provider.GetRequiredService<LeadDiscovery.Application.Research.ICandidateSourceProvider>();

        Assert.IsType<MockCandidateSource>(sources.Resolve(SourceType.Mock));
        Assert.IsType<UnavailableCandidateSource>(sources.Resolve(SourceType.LinkedIn));
        Assert.True(provider.GetRequiredService<LiveDataStatus>().IsDemo);
    }

    [Fact]
    public void AKeyEnablesWebSearchForTheFourWebSourcesAndNotForOtherPermitted()
    {
        using var provider = Build(new() { ["Serper:ApiKey"] = SecretKey });
        var sources = provider.GetRequiredService<LeadDiscovery.Application.Research.ICandidateSourceProvider>();

        foreach (var type in new[] { SourceType.LinkedIn, SourceType.Reddit, SourceType.CompanyWebsite, SourceType.IndustryForum })
            Assert.IsType<SerperCandidateSource>(sources.Resolve(type));
        Assert.IsType<UnavailableCandidateSource>(sources.Resolve(SourceType.OtherPermitted));
        Assert.IsType<MockCandidateSource>(sources.Resolve(SourceType.Mock));
        Assert.True(provider.GetRequiredService<LiveDataStatus>().SourcesAreLive);
    }

    [Theory]
    [InlineData("environment")]
    [InlineData("ASPNETCORE_ENVIRONMENT")]
    public void TheTestingEnvironmentNeverUsesWebSearchEvenWithAKey(string environmentKey)
    {
        using var provider = Build(new() { ["Serper:ApiKey"] = SecretKey, [environmentKey] = "Testing" });

        Assert.IsType<UnavailableCandidateSource>(provider.GetRequiredService<LeadDiscovery.Application.Research.ICandidateSourceProvider>().Resolve(SourceType.LinkedIn));
        Assert.False(provider.GetRequiredService<LiveDataStatus>().SourcesAreLive);
    }

    [Fact]
    public void DemoMarkersGoAwayOnlyWhenBothTheLlmAndTheSourcesAreLive()
    {
        using var both = Build(new() { ["Serper:ApiKey"] = SecretKey, ["OpenAI:ApiKey"] = "sk-test" });
        using var onlySources = Build(new() { ["Serper:ApiKey"] = SecretKey });
        using var onlyLlm = Build(new() { ["OpenAI:ApiKey"] = "sk-test" });

        Assert.False(both.GetRequiredService<LiveDataStatus>().IsDemo);
        Assert.True(onlySources.GetRequiredService<LiveDataStatus>().IsDemo);
        Assert.True(onlyLlm.GetRequiredService<LiveDataStatus>().IsDemo);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpResponseMessage> _respond;

        private StubHandler(Func<HttpResponseMessage> respond) => _respond = respond;

        public int Calls { get; private set; }

        public string? LastBody { get; private set; }

        public string? LastKey { get; private set; }

        public string? LastUri { get; private set; }

        public static StubHandler Respond(HttpStatusCode status, string body) =>
            new(() => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });

        public static StubHandler Throw(Exception exception) => new(() => throw exception);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            LastUri = request.RequestUri?.ToString();
            LastKey = request.Headers.TryGetValues("X-API-KEY", out var values) ? values.FirstOrDefault() : null;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return _respond();
        }
    }
}
