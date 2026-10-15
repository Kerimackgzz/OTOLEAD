using System.Buffers.Text;
using System.Text;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Infrastructure.Integrations;
using LeadDiscovery.Tests.AI;

namespace LeadDiscovery.Tests.Integrations;

public sealed class MockCandidateSourceTests
{
    private const int PoolSize = 14;

    private readonly MockCandidateSource _source = new(new FixedTimeProvider(TestSupport.Now));

    private static CandidateSearchQuery All() => new() { MaxResults = 100 };

    [Fact]
    public async Task WholeMockPoolIsReturnedAndEverythingIsLabelledDemo()
    {
        var result = await _source.SearchAsync(All());

        Assert.True(result.IsMock);
        Assert.Equal(SourceType.Mock, result.SourceType);
        Assert.Equal(PoolSize, result.Candidates.Count);
        Assert.Null(result.NextCursor);
        Assert.Contains(result.Warnings, warning => warning.StartsWith("DEMO", StringComparison.Ordinal));
        Assert.All(result.Candidates, candidate =>
        {
            Assert.True(candidate.IsMock);
            Assert.Equal(SourceType.Mock, candidate.SourceType);
            Assert.Equal("demo.invalid", new Uri(candidate.SourceUrl!).Host);
            Assert.All(candidate.PublicSignals, signal => Assert.Equal("demo.invalid", new Uri(signal.SourceUrl!).Host));
        });
    }

    [Fact]
    public async Task EveryCandidateSatisfiesTheProvenanceAndUrlRules()
    {
        var result = await _source.SearchAsync(All());

        Assert.All(result.Candidates, candidate => Assert.Empty(SourceCandidateRules.Validate(candidate)));
    }

    [Fact]
    public async Task CollectedAtComesFromTheTimeProviderInUtc()
    {
        var result = await _source.SearchAsync(new CandidateSearchQuery { MaxResults = 3 });

        Assert.All(result.Candidates, candidate =>
        {
            Assert.Equal(TestSupport.Now, candidate.CollectedAt);
            Assert.Equal(TimeSpan.Zero, candidate.CollectedAt.Offset);
        });
    }

    [Fact]
    public async Task SourceKeysAreStableAndUniqueForBackendDeduplication()
    {
        var first = await _source.SearchAsync(All());
        var second = await _source.SearchAsync(All());

        var keys = first.Candidates.Select(candidate => candidate.SourceKey).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.Equal(keys, second.Candidates.Select(candidate => candidate.SourceKey));
        Assert.Contains("Mock:demo-c-001", keys);
    }

    [Fact]
    public async Task KeywordsFilterCaseInsensitively()
    {
        var result = await _source.SearchAsync(new CandidateSearchQuery { Keywords = ["VIRTUAL CARD"], MaxResults = 100 });

        var ids = result.Candidates.Select(candidate => candidate.SourceExternalId).ToList();
        Assert.Contains("demo-c-001", ids);
        Assert.Contains("demo-c-006", ids);
        Assert.DoesNotContain("demo-c-005", ids);
        Assert.DoesNotContain("demo-c-012", ids);
    }

    [Fact]
    public async Task KeywordsAreOrMatchedAndBlankKeywordsAreIgnored()
    {
        var result = await _source.SearchAsync(new CandidateSearchQuery { Keywords = ["month-end close", "  ", "student loan"], MaxResults = 100 });

        var ids = result.Candidates.Select(candidate => candidate.SourceExternalId).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["demo-c-005", "demo-c-009"], ids);
    }

    [Fact]
    public async Task NoMatchIsAnEmptySuccessfulResultNotAnError()
    {
        var result = await _source.SearchAsync(new CandidateSearchQuery { Keywords = ["zzz-no-such-term"] });

        Assert.Empty(result.Candidates);
        Assert.Null(result.NextCursor);
        Assert.True(result.IsMock);
    }

    [Fact]
    public async Task CountryAndNegativeKeywordsAreNotPreFilteredSoBackendFilterHasRealisticInput()
    {
        var result = await _source.SearchAsync(new CandidateSearchQuery
        {
            Countries = ["GB"],
            NegativeKeywords = ["crypto giveaway"],
            MaxResults = 100
        });

        var ids = result.Candidates.Select(candidate => candidate.SourceExternalId).ToList();
        Assert.Contains("demo-c-004", ids);
        Assert.Contains("demo-c-007", ids);
    }

    [Fact]
    public async Task CursorPagingWalksEveryCandidateExactlyOnce()
    {
        var seen = new List<string>();
        string? cursor = null;
        var pages = 0;

        do
        {
            var page = await _source.SearchAsync(new CandidateSearchQuery { MaxResults = 5, Cursor = cursor });
            seen.AddRange(page.Candidates.Select(candidate => candidate.SourceKey));
            cursor = page.NextCursor;
            pages++;
        }
        while (cursor is not null && pages < 10);

        Assert.Equal(3, pages);
        Assert.Equal(PoolSize, seen.Count);
        Assert.Equal(PoolSize, seen.Distinct().Count());
    }

    [Fact]
    public async Task CursorIsOpaqueAndStillWorksWithADifferentPageSize()
    {
        var first = await _source.SearchAsync(new CandidateSearchQuery { MaxResults = 4 });

        Assert.False(int.TryParse(first.NextCursor, out _));
        var second = await _source.SearchAsync(new CandidateSearchQuery { MaxResults = 100, Cursor = first.NextCursor });

        Assert.Equal(PoolSize - 4, second.Candidates.Count);
        Assert.Null(second.NextCursor);
    }

    [Fact]
    public async Task CursorFromADifferentQueryIsRejected()
    {
        var first = await _source.SearchAsync(new CandidateSearchQuery { MaxResults = 4 });

        await Assert.ThrowsAsync<InvalidSourceCursorException>(() =>
            _source.SearchAsync(new CandidateSearchQuery { Keywords = ["virtual card"], Cursor = first.NextCursor }));
    }

    [Fact]
    public async Task ReorderedAndRecasedKeywordsKeepTheSameCursorValid()
    {
        var first = await _source.SearchAsync(new CandidateSearchQuery { Keywords = ["Virtual Card", "budget"], MaxResults = 2 });
        Assert.NotNull(first.NextCursor);

        var second = await _source.SearchAsync(new CandidateSearchQuery { Keywords = ["BUDGET", " virtual card "], MaxResults = 2, Cursor = first.NextCursor });

        Assert.NotEmpty(second.Candidates);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("%%%not-base64%%%")]
    [InlineData("v1|5|x")]
    public async Task MalformedCursorsAreRejectedWithATypedError(string cursor)
    {
        var exception = await Assert.ThrowsAsync<InvalidSourceCursorException>(() =>
            _source.SearchAsync(new CandidateSearchQuery { Cursor = cursor }));

        Assert.Equal("cursor", exception.ParamName);
        Assert.DoesNotContain(cursor.Length == 0 ? "\0" : cursor, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OversizedCursorIsRejected()
    {
        await Assert.ThrowsAsync<InvalidSourceCursorException>(() =>
            _source.SearchAsync(new CandidateSearchQuery { Cursor = new string('A', 300) }));
    }

    [Theory]
    [InlineData("-3")]
    [InlineData("999")]
    [InlineData("abc")]
    [InlineData("")]
    public async Task TamperedOffsetsAreRejected(string offset)
    {
        var first = await _source.SearchAsync(new CandidateSearchQuery { MaxResults = 5 });
        var parts = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(first.NextCursor!)).Split('|');
        var tampered = Base64Url.EncodeToString(Encoding.UTF8.GetBytes($"{parts[0]}|{offset}|{parts[2]}"));

        await Assert.ThrowsAsync<InvalidSourceCursorException>(() =>
            _source.SearchAsync(new CandidateSearchQuery { Cursor = tampered }));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(500, PoolSize)]
    public async Task PageSizeIsClampedToTheSupportedRange(int requested, int expected)
    {
        var result = await _source.SearchAsync(new CandidateSearchQuery { MaxResults = requested });

        Assert.Equal(expected, result.Candidates.Count);
    }

    [Fact]
    public async Task SearchHonoursCancellation()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _source.SearchAsync(new CandidateSearchQuery(), cts.Token));
    }

    [Fact]
    public async Task PoolContainsRecordsWithMissingDataForPreFilterReviewFlagging()
    {
        var result = await _source.SearchAsync(All());

        var lurker = result.Candidates.Single(candidate => candidate.SourceExternalId == "demo-c-008");
        Assert.Null(lurker.Location);
        Assert.Null(lurker.JobTitle);
        Assert.Empty(lurker.PublicSignals);
    }

    [Fact]
    public async Task PoolContainsOutOfScopeRecordsForPreFilterElimination()
    {
        var result = await _source.SearchAsync(All());

        Assert.Contains(result.Candidates, candidate => candidate.Location == "Austin, US");
        Assert.Contains(result.Candidates, candidate => candidate.JobTitle == "Marketing Director");
        Assert.Contains(result.Candidates, candidate => candidate.CompanySizeBand == "5001+");
    }

    [Fact]
    public async Task EnrichedRecordsCarryIndustryCompanySizeAndTypedSignals()
    {
        var result = await _source.SearchAsync(All());

        var enriched = result.Candidates.Single(candidate => candidate.SourceExternalId == "demo-c-009");
        Assert.Equal("Software", enriched.Industry);
        Assert.Equal("51-200", enriched.CompanySizeBand);
        Assert.Contains(enriched.PublicSignals, signal => signal.Kind == PublicSignalKind.JobPosting);
        Assert.All(enriched.PublicSignals, signal => Assert.NotNull(signal.ObservedAt));
    }

    [Fact]
    public void DescriptorIsMockOnlyAvailableAndLabelledDemo()
    {
        Assert.True(_source.Descriptor.IsMock);
        Assert.Equal(SourceAvailability.Available, _source.Descriptor.Availability);
        Assert.Equal(SourceAccessMode.MockOnly, _source.Descriptor.AccessMode);
        Assert.Equal(SourceType.Mock, _source.Descriptor.SourceType);
        Assert.Contains("DEMO", _source.Descriptor.DisplayName, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(SourceFailureKind.NotConfigured, true)]
    [InlineData(SourceFailureKind.PermissionDenied, true)]
    [InlineData(SourceFailureKind.RateLimited, false)]
    [InlineData(SourceFailureKind.Timeout, false)]
    [InlineData(SourceFailureKind.Transient, false)]
    public async Task SimulatedUnavailabilityThrowsATypedErrorInsteadOfReturningAnEmptyResult(SourceFailureKind kind, bool blocking)
    {
        var source = new MockCandidateSource(new FixedTimeProvider(TestSupport.Now));
        source.SimulateFailure(kind, TimeSpan.FromSeconds(30));

        var exception = await Assert.ThrowsAsync<SourceUnavailableException>(() => source.SearchAsync(All()));

        Assert.Equal(kind, exception.Kind);
        Assert.Equal(SourceType.Mock, exception.SourceType);
        Assert.Equal(blocking, exception.IsBlocking);
        Assert.Equal(!blocking, exception.IsRetryable);
        Assert.Equal(TimeSpan.FromSeconds(30), exception.RetryAfter);
    }

    [Fact]
    public async Task ClearingTheSimulatedFailureRestoresNormalResults()
    {
        var source = new MockCandidateSource(new FixedTimeProvider(TestSupport.Now));
        source.SimulateFailure(SourceFailureKind.Timeout);
        await Assert.ThrowsAsync<SourceUnavailableException>(() => source.SearchAsync(All()));

        source.ClearSimulatedFailure();
        var result = await source.SearchAsync(All());

        Assert.Equal(PoolSize, result.Candidates.Count);
    }

    [Fact]
    public async Task CancellationTakesPrecedenceOverASimulatedFailure()
    {
        var source = new MockCandidateSource(new FixedTimeProvider(TestSupport.Now));
        source.SimulateFailure(SourceFailureKind.Transient);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => source.SearchAsync(All(), cts.Token));
    }
}
