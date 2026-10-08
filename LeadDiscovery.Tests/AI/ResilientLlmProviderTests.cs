using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.AI.Mock;

namespace LeadDiscovery.Tests.AI;

public sealed class ResilientLlmProviderTests
{
    private static LlmProviderException Transient() => new(LlmFailureKind.Transient);

    private static (ResilientLlmProvider Provider, List<TimeSpan> Delays) Build(
        ILlmProvider inner,
        LlmResilienceOptions? options = null,
        CapturingLogger<ResilientLlmProvider>? logger = null)
    {
        var delays = new List<TimeSpan>();
        var provider = new ResilientLlmProvider(inner, options, logger, delay: (wait, _) =>
        {
            delays.Add(wait);
            return Task.CompletedTask;
        });
        return (provider, delays);
    }

    private static MockLlmProvider NewMock() => new MockLlmProvider(new FixedTimeProvider(TestSupport.Now)).CaptureRequests();

    [Fact]
    public async Task RetriesTransientFailureWithExponentialBackoffThenSucceeds()
    {
        var mock = NewMock();
        mock.EnqueueFailure(Transient());
        mock.EnqueueFailure(Transient());
        mock.EnqueueContent("{}");
        var (provider, delays) = Build(mock);

        var response = await provider.CompleteAsync(TestSupport.Request());

        Assert.Equal("{}", response.Content);
        Assert.Equal(3, mock.Requests.Count);
        Assert.Equal([TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(1000)], delays);
    }

    [Fact]
    public async Task HonoursRetryAfterFromRateLimit()
    {
        var mock = NewMock();
        mock.EnqueueFailure(new LlmProviderException(LlmFailureKind.RateLimited, TimeSpan.FromSeconds(7)));
        mock.EnqueueContent("{}");
        var (provider, delays) = Build(mock);

        await provider.CompleteAsync(TestSupport.Request());

        Assert.Equal([TimeSpan.FromSeconds(7)], delays);
    }

    [Fact]
    public async Task BackoffIsCappedAtMaxBackoff()
    {
        var mock = NewMock();
        for (var i = 0; i < 4; i++)
            mock.EnqueueFailure(Transient());
        mock.EnqueueContent("{}");
        var options = new LlmResilienceOptions { MaxAttempts = 5, InitialBackoff = TimeSpan.FromSeconds(4), MaxBackoff = TimeSpan.FromSeconds(6) };
        var (provider, delays) = Build(mock, options);

        await provider.CompleteAsync(TestSupport.Request());

        Assert.All(delays, delay => Assert.True(delay <= TimeSpan.FromSeconds(6)));
        Assert.Equal(4, delays.Count);
    }

    [Theory]
    [InlineData(LlmFailureKind.Authentication)]
    [InlineData(LlmFailureKind.InvalidRequest)]
    [InlineData(LlmFailureKind.BudgetExceeded)]
    [InlineData(LlmFailureKind.InvalidResponse)]
    [InlineData(LlmFailureKind.ProviderError)]
    public async Task DoesNotRetryNonRetryableFailures(LlmFailureKind kind)
    {
        var mock = NewMock();
        mock.EnqueueFailure(new LlmProviderException(kind));
        var (provider, delays) = Build(mock);

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(TestSupport.Request()));

        Assert.Equal(kind, exception.Kind);
        Assert.Single(mock.Requests);
        Assert.Empty(delays);
    }

    [Fact]
    public async Task GivesUpAfterMaxAttemptsAndThrowsLastError()
    {
        var mock = NewMock();
        for (var i = 0; i < 5; i++)
            mock.EnqueueFailure(Transient());
        var (provider, _) = Build(mock, new LlmResilienceOptions { MaxAttempts = 3 });

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(TestSupport.Request()));

        Assert.Equal(LlmFailureKind.Transient, exception.Kind);
        Assert.Equal(3, mock.Requests.Count);
    }

    [Fact]
    public async Task PerAttemptTimeoutBecomesTypedTimeoutFailure()
    {
        var mock = NewMock();
        mock.EnqueueHang();
        var (provider, _) = Build(mock, new LlmResilienceOptions { MaxAttempts = 1, PerAttemptTimeout = TimeSpan.FromMilliseconds(50) });

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(TestSupport.Request()));

        Assert.Equal(LlmFailureKind.Timeout, exception.Kind);
        Assert.Equal("llm_timeout", exception.Code);
    }

    [Fact]
    public async Task TimeoutIsRetriedThenSucceeds()
    {
        var mock = NewMock();
        mock.EnqueueHang();
        mock.EnqueueContent("{}");
        var (provider, delays) = Build(mock, new LlmResilienceOptions { PerAttemptTimeout = TimeSpan.FromMilliseconds(50) });

        var response = await provider.CompleteAsync(TestSupport.Request());

        Assert.Equal("{}", response.Content);
        Assert.Single(delays);
    }

    [Fact]
    public async Task CallerCancellationIsNotWrappedAndNotRetried()
    {
        var mock = NewMock();
        mock.EnqueueHang();
        var (provider, delays) = Build(mock);
        using var cts = new CancellationTokenSource();

        var pending = provider.CompleteAsync(TestSupport.Request(), cts.Token);
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Empty(delays);
        Assert.Single(mock.Requests);
    }

    [Fact]
    public async Task CancellationDuringBackoffStopsRetrying()
    {
        var mock = NewMock();
        mock.EnqueueFailure(Transient());
        mock.EnqueueContent("{}");
        using var cts = new CancellationTokenSource();
        var provider = new ResilientLlmProvider(mock, delay: async (_, token) =>
        {
            await cts.CancelAsync();
            token.ThrowIfCancellationRequested();
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.CompleteAsync(TestSupport.Request(), cts.Token));

        Assert.Single(mock.Requests);
    }

    [Fact]
    public async Task AlreadyCancelledTokenNeverCallsProvider()
    {
        var mock = NewMock();
        var (provider, _) = Build(mock);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.CompleteAsync(TestSupport.Request(), cts.Token));

        Assert.Empty(mock.Requests);
    }

    [Fact]
    public async Task BudgetStopsCallsOnceLimitIsReached()
    {
        var mock = new MockLlmProvider(new FixedTimeProvider(TestSupport.Now)) { SimulatedCostPerCallUsd = 0.6m }.CaptureRequests();
        mock.RegisterHandler("test.prompt", _ => "{}");
        var (provider, _) = Build(mock);
        var budget = new LlmCostBudget(1.0m);

        await provider.CompleteAsync(TestSupport.Request(budget: budget));
        await provider.CompleteAsync(TestSupport.Request(budget: budget));
        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(TestSupport.Request(budget: budget)));

        Assert.Equal(LlmFailureKind.BudgetExceeded, exception.Kind);
        Assert.Equal(1.2m, budget.SpentUsd);
        Assert.Equal(2, mock.Requests.Count);
    }

    [Fact]
    public async Task ZeroBudgetBlocksTheFirstCall()
    {
        var mock = NewMock();
        var (provider, _) = Build(mock);

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() =>
            provider.CompleteAsync(TestSupport.Request(budget: new LlmCostBudget(0m))));

        Assert.Equal(LlmFailureKind.BudgetExceeded, exception.Kind);
        Assert.Empty(mock.Requests);
    }

    [Fact]
    public void DecoratorForwardsProviderIdentity()
    {
        var (provider, _) = Build(NewMock());

        Assert.Equal("mock", provider.ProviderName);
        Assert.True(provider.IsMock);
    }

    [Theory]
    [InlineData(0, 30, 500, 8000)]
    [InlineData(3, 0, 500, 8000)]
    [InlineData(3, 30, -1, 8000)]
    [InlineData(3, 30, 500, 100)]
    public void RejectsInvalidOptions(int attempts, int timeoutSeconds, int initialMs, int maxMs)
    {
        var options = new LlmResilienceOptions
        {
            MaxAttempts = attempts,
            PerAttemptTimeout = TimeSpan.FromSeconds(timeoutSeconds),
            InitialBackoff = TimeSpan.FromMilliseconds(initialMs),
            MaxBackoff = TimeSpan.FromMilliseconds(maxMs)
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => new ResilientLlmProvider(NewMock(), options));
    }

    [Fact]
    public async Task UnknownAdapterExceptionIsWrappedWithoutLeakingItsMessage()
    {
        var inner = new StubProvider(isMock: false, (_, _) => throw new InvalidOperationException("token sk-live-SECRET rejected"));
        var (provider, delays) = Build(inner);

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(TestSupport.Request()));

        Assert.Equal(LlmFailureKind.ProviderError, exception.Kind);
        AssertNoRawProviderTextCrossesTheBoundary(exception);
        Assert.Equal(1, inner.Calls);
        Assert.Empty(delays);
    }

    [Fact]
    public async Task NoRawProviderTextSurvivesInMessageToStringOrInnerException()
    {
        var inner = new StubProvider(isMock: false, (_, _) => throw new HttpRequestException("401 for key sk-live-SECRET, prompt 'Müşteri: Ali Veli'"));
        var (provider, _) = Build(inner, new LlmResilienceOptions { MaxAttempts = 1 });

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(TestSupport.Request()));

        AssertNoRawProviderTextCrossesTheBoundary(exception);
        Assert.DoesNotContain("Ali Veli", exception.ToString());
    }

    [Fact]
    public async Task NetworkExceptionsAreClassifiedAsRetryableTransient()
    {
        var inner = new StubProvider(isMock: false, (_, _) => throw new HttpRequestException("connection reset by sk-live-SECRET"));
        var (provider, delays) = Build(inner, new LlmResilienceOptions { MaxAttempts = 2 });

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(TestSupport.Request()));

        Assert.Equal(LlmFailureKind.Transient, exception.Kind);
        AssertNoRawProviderTextCrossesTheBoundary(exception);
        Assert.Equal(2, inner.Calls);
        Assert.Single(delays);
    }

    [Fact]
    public async Task TimeoutExceptionsAreClassifiedAsTimeout()
    {
        var inner = new StubProvider(isMock: false, (_, _) => throw new TimeoutException());
        var (provider, _) = Build(inner, new LlmResilienceOptions { MaxAttempts = 1 });

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(TestSupport.Request()));

        Assert.Equal(LlmFailureKind.Timeout, exception.Kind);
    }

    [Fact]
    public async Task RealProviderResponseClaimingToBeMockIsRejected()
    {
        var inner = new StubProvider(isMock: false, (request, _) => Task.FromResult(Response(request, isMock: true)));
        var (provider, _) = Build(inner);

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(TestSupport.Request()));

        Assert.Equal(LlmFailureKind.InvalidResponse, exception.Kind);
        Assert.Equal(1, inner.Calls);
    }

    [Fact]
    public async Task MockProviderResponseClaimingToBeRealIsRejected()
    {
        var inner = new StubProvider(isMock: true, (request, _) => Task.FromResult(Response(request, isMock: false)));
        var (provider, _) = Build(inner);

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(TestSupport.Request()));

        Assert.Equal(LlmFailureKind.InvalidResponse, exception.Kind);
    }

    [Fact]
    public async Task ResponseClaimingADifferentProviderIsRejected()
    {
        var inner = new StubProvider(isMock: false, (request, _) => Task.FromResult(Response(request, isMock: false, providerName: "some-other-provider")));
        var (provider, _) = Build(inner);

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(TestSupport.Request()));

        Assert.Equal(LlmFailureKind.InvalidResponse, exception.Kind);
        Assert.Equal(1, inner.Calls);
    }

    [Fact]
    public async Task ResponseWithWrongPromptVersionIsRejected()
    {
        var inner = new StubProvider(isMock: false, (request, _) => Task.FromResult(Response(request, isMock: false, promptVersion: "other.prompt@9.9.9")));
        var (provider, _) = Build(inner);

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(TestSupport.Request()));

        Assert.Equal(LlmFailureKind.InvalidResponse, exception.Kind);
    }

    [Fact]
    public async Task LogsContainOnlyIdentifiersAndCodesNeverPromptsVariablesOrErrors()
    {
        var logger = new CapturingLogger<ResilientLlmProvider>();
        var inner = new StubProvider(isMock: false, (_, _) => throw new HttpRequestException("ERR-DETAIL sk-live-SECRET"));
        var (provider, _) = Build(inner, new LlmResilienceOptions { MaxAttempts = 2 }, logger);
        var request = TestSupport.Request() with
        {
            SystemPrompt = "SYSTEM-RULES-CONTENT",
            UserPrompt = "USER-PROMPT-CONTENT Ali Veli",
            Variables = new Dictionary<string, string> { ["productInputJson"] = "VARIABLE-CONTENT" }
        };

        await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(request));

        var logged = string.Join('\n', logger.Messages);
        Assert.Contains("llm_transient", logged);
        Assert.Contains("HttpRequestException", logged);
        Assert.Contains("test.prompt", logged);
        Assert.DoesNotContain("SYSTEM-RULES-CONTENT", logged);
        Assert.DoesNotContain("USER-PROMPT-CONTENT", logged);
        Assert.DoesNotContain("VARIABLE-CONTENT", logged);
        Assert.DoesNotContain("ERR-DETAIL", logged);
        Assert.DoesNotContain("sk-live-SECRET", logged);
    }

    private static void AssertNoRawProviderTextCrossesTheBoundary(LlmProviderException exception)
    {
        Assert.Null(exception.InnerException);
        Assert.DoesNotContain("sk-live-SECRET", exception.Message);
        Assert.DoesNotContain("sk-live-SECRET", exception.ToString());
    }

    private static LlmResponse Response(LlmRequest request, bool isMock, string? promptVersion = null, string providerName = "stub") => new()
    {
        Content = "{}",
        Provenance = new AiProvenance(providerName, "stub-1", promptVersion ?? $"{request.PromptId}@{request.PromptVersion}", isMock, TestSupport.Now)
    };

    private sealed class StubProvider(bool isMock, Func<LlmRequest, CancellationToken, Task<LlmResponse>> behavior) : ILlmProvider
    {
        public int Calls { get; private set; }

        public string ProviderName => "stub";

        public bool IsMock => isMock;

        public Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken = default)
        {
            Calls++;
            return behavior(request, cancellationToken);
        }
    }
}
