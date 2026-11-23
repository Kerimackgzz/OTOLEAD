using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Leads;
using LeadDiscovery.Application.Research;
using LeadDiscovery.Domain.Campaigns;
using LeadDiscovery.Infrastructure.Integrations;
using LeadDiscovery.Infrastructure.Persistence;
using LeadDiscovery.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using static LeadDiscovery.Tests.Backend.BackendTestSupport;

namespace LeadDiscovery.Tests.Backend;

public sealed class ResearchJobRunnerTests
{
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(10);

    private static async Task<ResearchJobResponse> StartAsync(
        AppDbContext db,
        Guid user,
        Guid campaignId,
        params SourceType[] sources) =>
        await JobsFor(db, user).StartAsync(campaignId, new ResearchJobStartRequest(sources), CancellationToken.None);

    /// <summary>Claims, runs as the owner and records the terminal state, exactly like the worker does.</summary>
    private static async Task<ResearchJobResult> ExecuteAsync(
        AppDbContext db,
        Guid user,
        ICandidateSourceProvider? sources = null,
        ILeadAnalyzer? analyzer = null)
    {
        var dispatcher = new ResearchJobDispatcher(db);
        var execution = await dispatcher.ClaimNextAsync(DateTimeOffset.UtcNow, Lease, CancellationToken.None);
        Assert.NotNull(execution);
        var result = await RunnerFor(db, user, sources, analyzer).RunAsync(execution, CancellationToken.None);
        await dispatcher.CompleteAsync(execution, result, DateTimeOffset.UtcNow, CancellationToken.None);
        return result;
    }

    private static async Task ApproveKeywordIcpAsync(AppDbContext db, Guid user, Guid campaignId) =>
        await ApproveIcpAsync(db, user, campaignId, Profile() with
        {
            PositiveKeywords = ["virtual card"],
            Industries = [],
            Countries = []
        });

    private static async Task<long> ExpectedMockMatchesAsync(params string[] keywords)
    {
        var result = await new MockCandidateSource().SearchAsync(
            new CandidateSearchQuery { Keywords = keywords, MaxResults = 100 },
            CancellationToken.None);
        return result.Candidates.Count;
    }

    [Fact]
    public async Task ClaimMovesAQueuedJobToRunningExactlyOnce()
    {
        var name = $"jobs-{Guid.NewGuid():N}";
        await using var db = NewDb(name);
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var job = await StartAsync(db, user, campaign.Id, SourceType.Mock);
        var now = DateTimeOffset.UtcNow;

        var first = await new ResearchJobDispatcher(db).ClaimNextAsync(now, Lease, CancellationToken.None);
        await using var other = NewDb(name);
        var second = await new ResearchJobDispatcher(other).ClaimNextAsync(now, Lease, CancellationToken.None);

        Assert.NotNull(first);
        Assert.Equal(job.Id, first.JobId);
        Assert.Equal(user, first.OwnerUserId);
        Assert.Equal(campaign.Id, first.CampaignId);
        Assert.Equal([SourceType.Mock], first.Sources);
        Assert.Null(second);
        var running = await JobsFor(db, user).GetAsync(campaign.Id, job.Id, CancellationToken.None);
        Assert.Equal(ResearchJobStatus.Running, running.Status);
        Assert.Equal(now, running.StartedAt);
        Assert.Equal(0, running.Progress);
        Assert.Null(running.FinishedAt);
    }

    [Fact]
    public async Task ConcurrentWorkersNeverClaimTheSameJobTwice()
    {
        var name = $"jobs-{Guid.NewGuid():N}";
        await using var seed = NewDb(name);
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(seed, user);
        await StartAsync(seed, user, campaign.Id, SourceType.Mock);
        await using var first = NewDb(name);
        await using var second = NewDb(name);
        var now = DateTimeOffset.UtcNow;

        var claims = await Task.WhenAll(
            new ResearchJobDispatcher(first).ClaimNextAsync(now, Lease, CancellationToken.None),
            new ResearchJobDispatcher(second).ClaimNextAsync(now, Lease, CancellationToken.None));

        Assert.Single(claims, claim => claim is not null);
    }

    [Fact]
    public async Task ARunningJobIsReclaimedOnlyAfterItsLeaseExpires()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var job = await StartAsync(db, user, campaign.Id, SourceType.Mock);
        var dispatcher = new ResearchJobDispatcher(db);
        var started = DateTimeOffset.UtcNow;
        Assert.NotNull(await dispatcher.ClaimNextAsync(started, Lease, CancellationToken.None));

        Assert.Null(await dispatcher.ClaimNextAsync(started.AddMinutes(5), Lease, CancellationToken.None));
        var reclaimed = await dispatcher.ClaimNextAsync(started.AddMinutes(11), Lease, CancellationToken.None);

        Assert.NotNull(reclaimed);
        Assert.Equal(job.Id, reclaimed.JobId);
        Assert.Equal(started.AddMinutes(11), reclaimed.StartedAt);
    }

    [Fact]
    public async Task ACompletionFromAWorkerThatLostItsLeaseIsIgnored()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var job = await StartAsync(db, user, campaign.Id, SourceType.Mock);
        var dispatcher = new ResearchJobDispatcher(db);
        var started = DateTimeOffset.UtcNow;
        var stale = await dispatcher.ClaimNextAsync(started, Lease, CancellationToken.None);
        var current = await dispatcher.ClaimNextAsync(started.AddMinutes(11), Lease, CancellationToken.None);
        Assert.NotNull(stale);
        Assert.NotNull(current);

        await dispatcher.CompleteAsync(
            stale,
            new ResearchJobResult(ResearchJobStatus.Completed, 100, null, false, null, 3),
            DateTimeOffset.UtcNow,
            CancellationToken.None);

        var state = await JobsFor(db, user).GetAsync(campaign.Id, job.Id, CancellationToken.None);
        Assert.Equal(ResearchJobStatus.Running, state.Status);
    }

    [Fact]
    public async Task MockCandidatesBecomeCampaignLeadsAndTheJobCompletes()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        await ApproveKeywordIcpAsync(db, user, campaign.Id);
        var job = await StartAsync(db, user, campaign.Id, SourceType.Mock);
        var expected = await ExpectedMockMatchesAsync("virtual card");

        var result = await ExecuteAsync(db, user);

        Assert.True(expected > 0);
        Assert.Equal(ResearchJobStatus.Completed, result.Status);
        Assert.Equal(expected, result.LeadCount);
        var state = await JobsFor(db, user).GetAsync(campaign.Id, job.Id, CancellationToken.None);
        Assert.Equal(ResearchJobStatus.Completed, state.Status);
        Assert.Equal(100, state.Progress);
        Assert.Null(state.Error);
        Assert.True(state.IsMock);
        Assert.NotNull(state.FinishedAt);

        var page = await LeadsFor(db, user).ListAsync(
            campaign.Id,
            new CampaignLeadFilter(null, null, [], [], [], [], null, null, "name_asc", 1, 100),
            CancellationToken.None);
        Assert.Equal(expected, page.TotalCount);
        Assert.All(page.Items, item =>
        {
            Assert.Equal(SourceType.Mock, item.Candidate.SourceType);
            Assert.True(item.Candidate.IsMock);
            Assert.Equal("demo.invalid", new Uri(item.Candidate.SourceUrl!).Host);
            Assert.Null(item.Score);
        });
        Assert.Equal(expected, await db.CampaignLeads.LongCountAsync());
    }

    [Fact]
    public async Task RunningTheSameSearchAgainDoesNotDuplicateLeads()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        await ApproveKeywordIcpAsync(db, user, campaign.Id);
        await StartAsync(db, user, campaign.Id, SourceType.Mock);
        await ExecuteAsync(db, user);
        var leads = await db.Leads.LongCountAsync();

        await StartAsync(db, user, campaign.Id, SourceType.Mock);
        var second = await ExecuteAsync(db, user);

        Assert.Equal(ResearchJobStatus.Completed, second.Status);
        Assert.Equal(leads, await db.Leads.LongCountAsync());
        Assert.Equal(leads, await db.CampaignLeads.LongCountAsync());
    }

    [Fact]
    public async Task WithoutAnApprovedIcpEveryMockCandidateIsStoredForReview()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        await StartAsync(db, user, campaign.Id, SourceType.Mock);

        var result = await ExecuteAsync(db, user);

        Assert.Equal(ResearchJobStatus.Completed, result.Status);
        Assert.Equal(await ExpectedMockMatchesAsync(), result.LeadCount);
        Assert.All(await db.CampaignLeads.ToListAsync(), item => Assert.Equal("NeedsReview", item.PrefilterDecision));
    }

    [Theory]
    [InlineData(SourceType.LinkedIn, ResearchJobErrorCode.PermissionDenied)]
    [InlineData(SourceType.Reddit, ResearchJobErrorCode.SourceUnavailable)]
    [InlineData(SourceType.CompanyWebsite, ResearchJobErrorCode.SourceUnavailable)]
    [InlineData(SourceType.OtherPermitted, ResearchJobErrorCode.SourceUnavailable)]
    public async Task AnUnavailableSourceBlocksTheJobInsteadOfReturningAnEmptySuccess(
        SourceType source,
        ResearchJobErrorCode expectedCode)
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var job = await StartAsync(db, user, campaign.Id, source);

        var result = await ExecuteAsync(db, user);

        Assert.Equal(ResearchJobStatus.Blocked, result.Status);
        Assert.Equal(0, result.LeadCount);
        var state = await JobsFor(db, user).GetAsync(campaign.Id, job.Id, CancellationToken.None);
        Assert.Equal(ResearchJobStatus.Blocked, state.Status);
        Assert.NotNull(state.Error);
        Assert.Equal(expectedCode, state.Error.Code);
        Assert.False(state.Error.Retryable);
        Assert.Null(state.Error.RetryAfter);
        Assert.Equal(ResearchJobErrors.Message(expectedCode), state.Error.Message);
        Assert.NotNull(state.FinishedAt);
        Assert.Empty(db.CampaignLeads);
    }

    [Fact]
    public async Task OneBlockedSourceDoesNotDiscardLeadsFoundInAnotherSource()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        await ApproveKeywordIcpAsync(db, user, campaign.Id);
        await StartAsync(db, user, campaign.Id, SourceType.Mock, SourceType.LinkedIn);

        var result = await ExecuteAsync(db, user);

        Assert.Equal(ResearchJobStatus.Blocked, result.Status);
        Assert.Equal(ResearchJobErrorCode.PermissionDenied, result.ErrorCode);
        Assert.Equal(await ExpectedMockMatchesAsync("virtual card"), result.LeadCount);
        Assert.True(await db.CampaignLeads.AnyAsync());
        Assert.InRange(result.Progress ?? -1, 1, 99);
    }

    [Theory]
    [InlineData(SourceFailureKind.RateLimited, ResearchJobErrorCode.RateLimited, true, true)]
    [InlineData(SourceFailureKind.Timeout, ResearchJobErrorCode.Timeout, true, false)]
    [InlineData(SourceFailureKind.Transient, ResearchJobErrorCode.TransientProviderFailure, true, false)]
    [InlineData(SourceFailureKind.NotConfigured, ResearchJobErrorCode.SourceUnavailable, false, false)]
    public async Task SourceFailuresMapToTypedRetryableErrors(
        SourceFailureKind kind,
        ResearchJobErrorCode expectedCode,
        bool retryableOrBlocked,
        bool withRetryAfter)
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var job = await StartAsync(db, user, campaign.Id, SourceType.Mock);
        var mock = new MockCandidateSource();
        mock.SimulateFailure(kind, withRetryAfter ? TimeSpan.FromSeconds(30) : null);
        var before = DateTimeOffset.UtcNow;

        await ExecuteAsync(db, user, new CandidateSourceProvider(mock));

        var state = await JobsFor(db, user).GetAsync(campaign.Id, job.Id, CancellationToken.None);
        Assert.Equal(kind == SourceFailureKind.NotConfigured ? ResearchJobStatus.Blocked : ResearchJobStatus.Failed, state.Status);
        Assert.Equal(expectedCode, state.Error!.Code);
        Assert.Equal(retryableOrBlocked && kind != SourceFailureKind.NotConfigured, state.Error.Retryable);
        Assert.Equal(withRetryAfter, state.Error.RetryAfter is not null);
        if (withRetryAfter)
            Assert.InRange(state.Error.RetryAfter!.Value, before.AddSeconds(29), before.AddMinutes(1));
        Assert.Equal(ResearchJobErrors.Message(expectedCode), state.Error.Message);
        Assert.Empty(db.CampaignLeads);
    }

    [Fact]
    public async Task ACandidateThatBreaksTheContractFailsTheJobWithoutStoringIt()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var job = await StartAsync(db, user, campaign.Id, SourceType.Mock);
        var broken = Candidate("broken", sourceUrl: "javascript:alert(1)");

        await ExecuteAsync(db, user, new FakeSources(new FakeSource([broken])));

        var state = await JobsFor(db, user).GetAsync(campaign.Id, job.Id, CancellationToken.None);
        Assert.Equal(ResearchJobStatus.Failed, state.Status);
        Assert.Equal(ResearchJobErrorCode.InvalidProviderResponse, state.Error!.Code);
        Assert.False(state.Error.Retryable);
        Assert.Empty(db.Leads);
    }

    [Fact]
    public async Task ErrorsNeverLeakProviderTextOrInternalSourceIdentity()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        await ApproveKeywordIcpAsync(db, user, campaign.Id);
        var job = await StartAsync(db, user, campaign.Id, SourceType.Mock, SourceType.LinkedIn);

        await ExecuteAsync(db, user);

        var json = System.Text.Json.JsonSerializer.Serialize(
            await JobsFor(db, user).GetAsync(campaign.Id, job.Id, CancellationToken.None));
        Assert.DoesNotContain("source_", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("demo-c-", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cursor", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TheAnalysisSeamStoresBackendScoredLeadsAndReceivesTheApprovedProfile()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        await ApproveKeywordIcpAsync(db, user, campaign.Id);
        await StartAsync(db, user, campaign.Id, SourceType.Mock);
        var analyzer = new FixedAnalyzer(Analysis([Metric(AnalysisCriterion.PurchaseIntent, 90, "ev-1")]));

        await ExecuteAsync(db, user, analyzer: analyzer);

        Assert.NotEmpty(analyzer.Inputs);
        Assert.All(analyzer.Inputs, input => Assert.Equal(["virtual card"], input.Profile!.PositiveKeywords));
        Assert.All(await db.LeadAnalyses.ToListAsync(), analysis =>
        {
            Assert.Equal(90, analysis.TotalScore);
            Assert.Equal("Hot", analysis.Category);
            Assert.True(analysis.IsMock);
        });
        Assert.Equal(await db.CampaignLeads.LongCountAsync(), await db.LeadAnalyses.LongCountAsync());
    }

    [Fact]
    public async Task ADeletedCampaignCancelsTheRunWithoutCallingAnySource()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var execution = new ResearchJobExecution(Guid.NewGuid(), user, Guid.NewGuid(), [SourceType.Mock], DateTimeOffset.UtcNow);
        var sources = new FakeSources(new FakeSource([]));

        var result = await RunnerFor(db, user, sources).RunAsync(execution, CancellationToken.None);

        Assert.Equal(ResearchJobStatus.Cancelled, result.Status);
        Assert.Equal(ResearchJobErrorCode.Cancelled, result.ErrorCode);
        Assert.Equal(0, sources.Calls);
        Assert.NotNull(campaign);
    }

    [Fact]
    public async Task CancellationAndUnexpectedErrorsPropagateToTheWorker()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var execution = new ResearchJobExecution(Guid.NewGuid(), user, campaign.Id, [SourceType.Mock], DateTimeOffset.UtcNow);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunnerFor(db, user).RunAsync(execution, cancelled.Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            RunnerFor(db, user, new FakeSources(new ThrowingSource())).RunAsync(execution, CancellationToken.None));
    }

    [Fact]
    public async Task ARunIsBoundedEvenWhenASourceNeverEndsItsCursorChain()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        await StartAsync(db, user, campaign.Id, SourceType.Mock);
        var endless = new FakeSource(
            Enumerable.Range(0, ResearchJobRunner.PageSize).Select(index => Candidate($"endless-{index}")).ToArray(),
            alwaysHasNextPage: true);

        var result = await ExecuteAsync(db, user, new FakeSources(endless));

        Assert.Equal(ResearchJobStatus.Completed, result.Status);
        Assert.True(endless.Calls <= ResearchJobRunner.MaxPagesPerSource);
        Assert.InRange(result.LeadCount, 1, ResearchJobRunner.MaxLeadsPerJob);
    }

    [Fact]
    public async Task TheSameCandidateReturnedTwiceInOneRunIsStoredAndCountedOnce()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        await StartAsync(db, user, campaign.Id, SourceType.Mock);
        var source = new FakeSource([Candidate("dup-a"), Candidate("dup-a"), Candidate("dup-b")]);

        var result = await ExecuteAsync(db, user, new FakeSources(source));

        Assert.Equal(ResearchJobStatus.Completed, result.Status);
        Assert.Equal(2, result.LeadCount);
        Assert.Equal(2, await db.Leads.LongCountAsync());
    }

    private sealed class FakeSources(ICandidateSource source) : ICandidateSourceProvider
    {
        public int Calls => source switch { FakeSource fake => fake.Calls, _ => 0 };

        public ICandidateSource Resolve(SourceType sourceType) => source;
    }

    private sealed class FakeSource(IReadOnlyList<SourceCandidate> candidates, bool alwaysHasNextPage = false) : ICandidateSource
    {
        public int Calls { get; private set; }

        public SourceDescriptor Descriptor => SourceCatalog.Mock;

        public Task<CandidateSearchResult> SearchAsync(CandidateSearchQuery query, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new CandidateSearchResult
            {
                SourceType = SourceType.Mock,
                IsMock = true,
                Candidates = candidates,
                NextCursor = alwaysHasNextPage ? $"page-{Calls}" : null
            });
        }
    }

    private sealed class ThrowingSource : ICandidateSource
    {
        public SourceDescriptor Descriptor => SourceCatalog.Mock;

        public Task<CandidateSearchResult> SearchAsync(CandidateSearchQuery query, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("provider-internal-detail");
    }

    [Fact]
    public async Task AWholePageIsAnalysedTogetherNotCandidateByCandidate()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        await ApproveKeywordIcpAsync(db, user, campaign.Id);
        await StartAsync(db, user, campaign.Id, SourceType.Mock);
        var analyzer = new BatchCountingAnalyzer(Analysis([Metric(AnalysisCriterion.PurchaseIntent, 70, "ev-1")]));

        var result = await ExecuteAsync(db, user, analyzer: analyzer);

        Assert.Equal(ResearchJobStatus.Completed, result.Status);
        Assert.Equal(0, analyzer.SingleCalls);
        Assert.NotEmpty(analyzer.BatchSizes);
        // Each page is one batch; every stored analysis came from a batch and no candidate was analysed twice.
        Assert.Equal(await db.LeadAnalyses.LongCountAsync(), analyzer.BatchSizes.Sum());
        Assert.All(analyzer.BatchSizes, size => Assert.InRange(size, 1, ResearchJobRunner.PageSize));
    }

    private sealed class BatchCountingAnalyzer(LeadAnalysisResult result) : ILeadAnalyzer
    {
        public int SingleCalls { get; private set; }

        public List<int> BatchSizes { get; } = [];

        public Task<LeadAnalysisResult?> AnalyzeAsync(LeadAnalysisInput input, CancellationToken cancellationToken)
        {
            SingleCalls++;
            return Task.FromResult<LeadAnalysisResult?>(result);
        }

        public Task<IReadOnlyList<LeadAnalysisResult?>> AnalyzeBatchAsync(IReadOnlyList<LeadAnalysisInput> inputs, CancellationToken cancellationToken)
        {
            BatchSizes.Add(inputs.Count);
            return Task.FromResult<IReadOnlyList<LeadAnalysisResult?>>(inputs.Select(_ => (LeadAnalysisResult?)result).ToList());
        }
    }

    private sealed class FixedAnalyzer(LeadAnalysisResult result) : ILeadAnalyzer
    {
        public List<LeadAnalysisInput> Inputs { get; } = [];

        public Task<LeadAnalysisResult?> AnalyzeAsync(LeadAnalysisInput input, CancellationToken cancellationToken)
        {
            Inputs.Add(input);
            return Task.FromResult<LeadAnalysisResult?>(result);
        }
    }
}
