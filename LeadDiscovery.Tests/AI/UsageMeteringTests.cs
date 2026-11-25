using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Usage;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.AI.Mock;
using LeadDiscovery.Infrastructure.Integrations.Search;
using LeadDiscovery.Web.ViewModels.Usage;

namespace LeadDiscovery.Tests.AI;

public sealed class UsageMeteringTests
{
    [Fact]
    public async Task MeteredProviderRecordsTokensAndCostOfEveryResponse()
    {
        var recorder = new ListRecorder();
        var inner = new StubProvider(false, 1200, 300, 0.00033m);
        var provider = new MeteredLlmProvider(inner, recorder);

        var response = await provider.CompleteAsync(Request("lead.analyze.batch"));

        Assert.Equal(1200, response.InputTokens);
        var record = Assert.Single(recorder.Records);
        Assert.Equal(UsageKind.Llm, record.Kind);
        Assert.Equal("lead.analyze.batch", record.Operation);
        Assert.Equal(1200, record.InputTokens);
        Assert.Equal(300, record.OutputTokens);
        Assert.Equal(0.00033m, record.CostUsd);
        Assert.False(record.IsMock);
    }

    [Fact]
    public async Task MockProviderIsRecordedAsMockWithZeroCost()
    {
        var recorder = new ListRecorder();
        var mock = new MockLlmProvider(TimeProvider.System);
        mock.RegisterHandler("icp.generate", _ => "{}");
        var provider = new MeteredLlmProvider(mock, recorder);

        await provider.CompleteAsync(Request("icp.generate"));

        var record = Assert.Single(recorder.Records);
        Assert.True(record.IsMock);
        Assert.Equal(0m, record.CostUsd);
    }

    [Fact]
    public async Task FailedCallIsNotRecorded()
    {
        var recorder = new ListRecorder();
        var provider = new MeteredLlmProvider(new FailingProvider(), recorder);

        await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(Request("icp.generate")));

        Assert.Empty(recorder.Records);
    }

    [Fact]
    public async Task UsageScopeFlowsThroughAwaitsAndIsRestored()
    {
        Assert.Null(UsageContext.Current);
        var scope = new UsageScope(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        using (UsageContext.Begin(scope))
        {
            await Task.Yield();
            await Task.Delay(1);
            Assert.Equal(scope, UsageContext.Current);

            var inner = new UsageScope(scope.OwnerUserId, scope.CampaignId, null);
            using (UsageContext.Begin(inner))
                Assert.Equal(inner, UsageContext.Current);

            Assert.Equal(scope, UsageContext.Current);
        }

        Assert.Null(UsageContext.Current);
    }

    [Fact]
    public void DisplayShowsSubCentAmountsAndTurkishLiraAtTheConfiguredRate()
    {
        var totals = new UsageTotals(20, 10, 60_000, 40_000, 0.0433m, false);

        var view = UsageViewModel.View(totals, 40m);

        Assert.Equal("100.000", view.TokensTotal.Replace(".", ".", StringComparison.Ordinal));
        Assert.Equal("$0,04", view.Usd);
        Assert.Equal("1,73 ₺", view.Try);
        Assert.Equal("$0,0004", UsageViewModel.View(new UsageTotals(1, 0, 10, 10, 0.0004m, false), 40m).Usd);
        Assert.Equal("$0,00", UsageViewModel.View(UsageTotals.Empty, 40m).Usd);
    }

    [Fact]
    public async Task SerperRecordsOneSearchEntryPerSuccessfulQueryAndNothingOnFailure()
    {
        var recorder = new ListRecorder();
        var options = new SerperOptions { ApiKey = "test-key", CostPerQueryUsd = 0.002m };
        using var ok = new HttpClient(new FixedHandler(System.Net.HttpStatusCode.OK, """{"organic":[]}"""));
        var client = new SerperClient(ok, options, usage: recorder);

        await client.SearchAsync(LeadDiscovery.Application.Abstractions.AI.Sources.SourceType.LinkedIn, "q", 10, null, CancellationToken.None);

        var record = Assert.Single(recorder.Records);
        Assert.Equal(UsageKind.Search, record.Kind);
        Assert.Equal("search.LinkedIn", record.Operation);
        Assert.Equal(0.002m, record.CostUsd);

        recorder.Records.Clear();
        using var bad = new HttpClient(new FixedHandler(System.Net.HttpStatusCode.Unauthorized, "{}"));
        var failing = new SerperClient(bad, options, usage: recorder);
        await Assert.ThrowsAnyAsync<Exception>(() => failing.SearchAsync(
            LeadDiscovery.Application.Abstractions.AI.Sources.SourceType.LinkedIn, "q", 10, null, CancellationToken.None));
        Assert.Empty(recorder.Records);
    }

    private static LlmRequest Request(string promptId) => new()
    {
        PromptId = promptId,
        PromptVersion = "1.0.0",
        SystemPrompt = "system",
        UserPrompt = "user"
    };

    private sealed class ListRecorder : IUsageRecorder
    {
        public List<UsageRecord> Records { get; } = [];

        public Task RecordAsync(UsageRecord record, CancellationToken cancellationToken)
        {
            Records.Add(record);
            return Task.CompletedTask;
        }
    }

    private sealed class StubProvider(bool isMock, int input, int output, decimal cost) : ILlmProvider
    {
        public string ProviderName => "stub";

        public bool IsMock => isMock;

        public Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new LlmResponse
            {
                Content = "{}",
                Provenance = new AiProvenance("openai", "gpt-4o-mini", $"{request.PromptId}@{request.PromptVersion}", isMock, TestSupport.Now),
                InputTokens = input,
                OutputTokens = output,
                EstimatedCostUsd = cost
            });
    }

    private sealed class FailingProvider : ILlmProvider
    {
        public string ProviderName => "failing";

        public bool IsMock => false;

        public Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken = default) =>
            throw new LlmProviderException(LlmFailureKind.Transient);
    }

    private sealed class FixedHandler(System.Net.HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
    }
}
