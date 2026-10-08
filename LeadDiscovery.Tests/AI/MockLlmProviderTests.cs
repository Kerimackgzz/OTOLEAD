using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.AI.Mock;

namespace LeadDiscovery.Tests.AI;

public sealed class MockLlmProviderTests
{
    private static MockLlmProvider NewProvider() => new MockLlmProvider(new FixedTimeProvider(TestSupport.Now)).CaptureRequests();

    [Fact]
    public async Task ResponsesAreAlwaysMarkedMockWithFullProvenance()
    {
        var provider = NewProvider();
        provider.RegisterHandler("test.prompt", _ => "{}");

        var response = await provider.CompleteAsync(TestSupport.Request());

        Assert.True(provider.IsMock);
        Assert.True(response.Provenance.IsMock);
        Assert.Equal("mock", response.Provenance.Provider);
        Assert.Equal("mock-llm-1", response.Provenance.Model);
        Assert.Equal("test.prompt@1.0.0", response.Provenance.PromptVersion);
        Assert.Equal(TestSupport.Now, response.Provenance.AnalysedAt);
        Assert.Equal(TimeSpan.Zero, response.Provenance.AnalysedAt.Offset);
    }

    [Fact]
    public async Task SameRequestProducesIdenticalContentAndProvenance()
    {
        var provider = NewProvider();
        provider.RegisterHandler("test.prompt", request => $"{{\"echo\":\"{request.UserPrompt}\"}}");

        var first = await provider.CompleteAsync(TestSupport.Request());
        var second = await provider.CompleteAsync(TestSupport.Request());

        Assert.Equal(first.Content, second.Content);
        Assert.Equal(first.Provenance, second.Provenance);
        Assert.Equal(first.InputTokens, second.InputTokens);
    }

    [Fact]
    public async Task UnknownPromptWithoutScriptFailsWithTypedInvalidRequest()
    {
        var provider = NewProvider();

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(TestSupport.Request("unknown.prompt")));

        Assert.Equal(LlmFailureKind.InvalidRequest, exception.Kind);
        Assert.DoesNotContain("unknown.prompt", exception.Message);
    }

    [Fact]
    public async Task ScriptedStepsAreConsumedBeforeHandlers()
    {
        var provider = NewProvider();
        provider.RegisterHandler("test.prompt", _ => "from-handler");
        provider.EnqueueContent("from-script");

        var first = await provider.CompleteAsync(TestSupport.Request());
        var second = await provider.CompleteAsync(TestSupport.Request());

        Assert.Equal("from-script", first.Content);
        Assert.Equal("from-handler", second.Content);
    }

    [Fact]
    public async Task ScriptedFailureIsThrownAsIs()
    {
        var provider = NewProvider();
        provider.EnqueueFailure(new LlmProviderException(LlmFailureKind.RateLimited, TimeSpan.FromSeconds(2)));

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(TestSupport.Request()));

        Assert.Equal(LlmFailureKind.RateLimited, exception.Kind);
        Assert.Equal(TimeSpan.FromSeconds(2), exception.RetryAfter);
    }

    [Fact]
    public async Task HangingStepHonoursCancellation()
    {
        var provider = NewProvider();
        provider.EnqueueHang();
        using var cts = new CancellationTokenSource();

        var pending = provider.CompleteAsync(TestSupport.Request(), cts.Token);
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    [Fact]
    public async Task AlreadyCancelledTokenDoesNotRecordTheRequest()
    {
        var provider = NewProvider();
        provider.RegisterHandler("test.prompt", _ => "{}");
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.CompleteAsync(TestSupport.Request(), cts.Token));

        Assert.Empty(provider.Requests);
    }

    [Fact]
    public async Task DefaultMockRetainsNoPromptOrVariableHistory()
    {
        var provider = new MockLlmProvider(new FixedTimeProvider(TestSupport.Now));
        provider.RegisterHandler("test.prompt", _ => "{}");
        var request = TestSupport.Request() with
        {
            UserPrompt = "PRIVATE-USER-PROMPT",
            Variables = new Dictionary<string, string> { ["x"] = "PRIVATE-VARIABLE" }
        };

        await provider.CompleteAsync(request);
        await provider.CompleteAsync(request);

        Assert.Empty(provider.Requests);
    }

    [Fact]
    public async Task RequestCaptureIsOptInAndBoundedToTheLatestRequests()
    {
        var provider = new MockLlmProvider(new FixedTimeProvider(TestSupport.Now)).CaptureRequests(maxItems: 2);
        provider.RegisterHandler("test.prompt", _ => "{}");

        foreach (var index in Enumerable.Range(1, 5))
            await provider.CompleteAsync(TestSupport.Request() with { UserPrompt = $"call-{index}" });

        Assert.Equal(["call-4", "call-5"], provider.Requests.Select(request => request.UserPrompt));
    }

    [Fact]
    public async Task CapturedRequestsAreASnapshotCopy()
    {
        var provider = NewProvider();
        provider.RegisterHandler("test.prompt", _ => "{}");
        await provider.CompleteAsync(TestSupport.Request());
        var snapshot = provider.Requests;

        await provider.CompleteAsync(TestSupport.Request());

        Assert.Single(snapshot);
        Assert.Equal(2, provider.Requests.Count);
    }

    [Fact]
    public void CaptureLimitMustBePositive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MockLlmProvider().CaptureRequests(0));
    }

    [Fact]
    public async Task SimulatedCostIsReportedOnEveryResponse()
    {
        var provider = new MockLlmProvider(new FixedTimeProvider(TestSupport.Now)) { SimulatedCostPerCallUsd = 0.25m }.CaptureRequests();
        provider.RegisterHandler("test.prompt", _ => "{}");

        var response = await provider.CompleteAsync(TestSupport.Request());

        Assert.Equal(0.25m, response.EstimatedCostUsd);
    }
}
