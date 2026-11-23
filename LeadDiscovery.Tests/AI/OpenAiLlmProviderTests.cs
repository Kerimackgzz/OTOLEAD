using System.Net;
using System.Text;
using System.Text.Json;
using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.AI.Mock;
using LeadDiscovery.Infrastructure.AI.OpenAI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDiscovery.Tests.AI;

/// <summary>OpenAI provider tests. No test ever contacts the network: every call goes through a stub handler.</summary>
public sealed class OpenAiLlmProviderTests
{
    private const string SecretKey = "sk-test-secret-key-123";

    private static LlmRequest Request(string? schema = "{\"type\":\"object\"}", string? hint = null) => new()
    {
        PromptId = "lead.analyze",
        PromptVersion = "1.0.0",
        SystemPrompt = "You are an analyst.",
        UserPrompt = "Analyse the candidate.",
        JsonSchema = schema,
        ModelHint = hint
    };

    private static string Success(string content = "{\"ok\":true}", string finish = "stop", int input = 1000, int output = 500) =>
        JsonSerializer.Serialize(new
        {
            model = "gpt-4o-mini-2024-07-18",
            choices = new[] { new { message = new { role = "assistant", content }, finish_reason = finish } },
            usage = new { prompt_tokens = input, completion_tokens = output }
        });

    private static (OpenAiLlmProvider Provider, StubHandler Handler) Create(
        StubHandler handler,
        Action<OpenAiOptions>? configure = null,
        TimeProvider? time = null)
    {
        var options = new OpenAiOptions { ApiKey = SecretKey };
        configure?.Invoke(options);
        return (new OpenAiLlmProvider(new HttpClient(handler), options, time ?? new FixedTimeProvider(TestSupport.Now)), handler);
    }

    [Fact]
    public async Task SuccessMapsContentProvenanceTokensAndEstimatedCost()
    {
        var (provider, handler) = Create(StubHandler.Respond(HttpStatusCode.OK, Success()));

        var response = await provider.CompleteAsync(Request());

        Assert.Equal("{\"ok\":true}", response.Content);
        Assert.Equal("openai", response.Provenance.Provider);
        Assert.Equal("gpt-4o-mini-2024-07-18", response.Provenance.Model);
        Assert.Equal("lead.analyze@1.0.0", response.Provenance.PromptVersion);
        Assert.False(response.Provenance.IsMock);
        Assert.False(provider.IsMock);
        Assert.Equal(1000, response.InputTokens);
        Assert.Equal(500, response.OutputTokens);
        // 1000 * 0.15 / 1M + 500 * 0.60 / 1M
        Assert.Equal(0.00045m, response.EstimatedCostUsd);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task RequestCarriesBearerKeyModelJsonModeSchemaAndOmitsNothingSecretElsewhere()
    {
        var (provider, handler) = Create(StubHandler.Respond(HttpStatusCode.OK, Success()));

        await provider.CompleteAsync(Request(hint: "gpt-custom"));

        Assert.Equal("Bearer " + SecretKey, handler.LastAuthorization);
        Assert.Equal("https://api.openai.com/v1/chat/completions", handler.LastUri);
        using var body = JsonDocument.Parse(handler.LastBody!);
        var root = body.RootElement;
        Assert.Equal("gpt-custom", root.GetProperty("model").GetString());
        Assert.Equal("json_object", root.GetProperty("response_format").GetProperty("type").GetString());
        Assert.Equal(2000, root.GetProperty("max_completion_tokens").GetInt32());
        Assert.True(root.TryGetProperty("temperature", out _));
        var system = root.GetProperty("messages")[0].GetProperty("content").GetString();
        Assert.Contains("JSON Schema", system, StringComparison.Ordinal);
        Assert.Contains("{\"type\":\"object\"}", system, StringComparison.Ordinal);
        Assert.DoesNotContain(SecretKey, handler.LastBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TemperatureIsOmittedWhenConfigured()
    {
        var (provider, handler) = Create(StubHandler.Respond(HttpStatusCode.OK, Success()), o => o.OmitTemperature = true);

        await provider.CompleteAsync(Request(schema: null));

        using var body = JsonDocument.Parse(handler.LastBody!);
        Assert.False(body.RootElement.TryGetProperty("temperature", out _));
        Assert.DoesNotContain("JSON Schema", body.RootElement.GetProperty("messages")[0].GetProperty("content").GetString()!, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, LlmFailureKind.Authentication)]
    [InlineData(HttpStatusCode.Forbidden, LlmFailureKind.Authentication)]
    [InlineData(HttpStatusCode.TooManyRequests, LlmFailureKind.RateLimited)]
    [InlineData(HttpStatusCode.BadRequest, LlmFailureKind.InvalidRequest)]
    [InlineData(HttpStatusCode.InternalServerError, LlmFailureKind.Transient)]
    [InlineData(HttpStatusCode.BadGateway, LlmFailureKind.Transient)]
    [InlineData(HttpStatusCode.Conflict, LlmFailureKind.ProviderError)]
    public async Task HttpFailuresMapToTypedFailuresWithoutLeakingTheBody(HttpStatusCode status, LlmFailureKind expected)
    {
        const string leaky = "{\"error\":{\"message\":\"Incorrect API key provided: sk-test-secret-key-123 and prompt: Analyse the candidate.\"}}";
        var (provider, _) = Create(StubHandler.Respond(status, leaky));

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(Request()));

        Assert.Equal(expected, exception.Kind);
        Assert.Null(exception.InnerException);
        Assert.DoesNotContain(SecretKey, exception.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Analyse the candidate", exception.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RateLimitCarriesRetryAfter()
    {
        var handler = StubHandler.Respond(HttpStatusCode.TooManyRequests, "{}", response => response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(7)));
        var (provider, _) = Create(handler);

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(Request()));

        Assert.Equal(LlmFailureKind.RateLimited, exception.Kind);
        Assert.Equal(TimeSpan.FromSeconds(7), exception.RetryAfter);
    }

    [Fact]
    public async Task NetworkErrorIsTransientAndClientTimeoutIsTimeout()
    {
        var (network, _) = Create(StubHandler.Throw(new HttpRequestException("connection reset by sk-test-secret-key-123")));
        var transient = await Assert.ThrowsAsync<LlmProviderException>(() => network.CompleteAsync(Request()));
        Assert.Equal(LlmFailureKind.Transient, transient.Kind);
        Assert.DoesNotContain(SecretKey, transient.ToString(), StringComparison.Ordinal);

        var (slow, _) = Create(StubHandler.Throw(new TaskCanceledException("client timeout")));
        var timeout = await Assert.ThrowsAsync<LlmProviderException>(() => slow.CompleteAsync(Request()));
        Assert.Equal(LlmFailureKind.Timeout, timeout.Kind);
    }

    [Fact]
    public async Task CallerCancellationIsNotReportedAsTimeout()
    {
        var (provider, _) = Create(StubHandler.Respond(HttpStatusCode.OK, Success()));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.CompleteAsync(Request(), cts.Token));
    }

    [Theory]
    [InlineData("{\"choices\":[]}")]
    [InlineData("not json at all")]
    [InlineData("{\"choices\":[{\"message\":{\"content\":\"\"},\"finish_reason\":\"stop\"}]}")]
    public async Task MalformedOrEmptySuccessBodiesAreInvalidResponse(string body)
    {
        var (provider, _) = Create(StubHandler.Respond(HttpStatusCode.OK, body));

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(Request()));

        Assert.Equal(LlmFailureKind.InvalidResponse, exception.Kind);
    }

    [Theory]
    [InlineData("length")]
    [InlineData("content_filter")]
    public async Task TruncatedOrFilteredAnswersAreInvalidResponse(string finish)
    {
        var (provider, _) = Create(StubHandler.Respond(HttpStatusCode.OK, Success(finish: finish)));

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(Request()));

        Assert.Equal(LlmFailureKind.InvalidResponse, exception.Kind);
    }

    [Fact]
    public async Task DailyBudgetStopsFurtherCallsBeforeTheyReachTheProvider()
    {
        var time = new MutableTimeProvider(TestSupport.Now);
        var (provider, handler) = Create(
            StubHandler.Respond(HttpStatusCode.OK, Success(input: 1_000_000, output: 0)),
            o => o.DailyBudgetUsd = 0.10m,
            time);

        await provider.CompleteAsync(Request()); // costs 0.15 USD, over the 0.10 cap
        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => provider.CompleteAsync(Request()));

        Assert.Equal(LlmFailureKind.BudgetExceeded, exception.Kind);
        Assert.Equal(1, handler.Calls);

        time.Advance(TimeSpan.FromDays(1)); // a new UTC day resets the counter
        await provider.CompleteAsync(Request());
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public void ConstructionRequiresAnApiKeyAndNeverEchoesIt()
    {
        var missing = Assert.Throws<ArgumentException>(() => new OpenAiLlmProvider(new HttpClient(), new OpenAiOptions { ApiKey = " " }));
        Assert.DoesNotContain("sk-", missing.Message, StringComparison.Ordinal);
    }

    // ---- Provider selection (DI) ----

    private static ILlmProvider Resolve(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLlmProvider(configuration);
        return services.BuildServiceProvider().GetRequiredService<ILlmProvider>();
    }

    [Fact]
    public void WithoutAKeyTheMockIsUsed()
    {
        var provider = Resolve(new());

        Assert.True(provider.IsMock);
        Assert.Equal(MockLlmProvider.ProviderId, provider.ProviderName);
    }

    [Fact]
    public void AKeyAloneSwitchesToOpenAi()
    {
        var provider = Resolve(new() { ["OpenAI:ApiKey"] = SecretKey });

        Assert.False(provider.IsMock);
        Assert.Equal(OpenAiLlmProvider.ProviderId, provider.ProviderName);
    }

    [Theory]
    [InlineData("Mock")]
    [InlineData("mock")]
    public void ProviderMockOverridesAKey(string value)
    {
        var provider = Resolve(new() { ["OpenAI:ApiKey"] = SecretKey, ["Llm:Provider"] = value });

        Assert.True(provider.IsMock);
    }

    [Theory]
    [InlineData("environment")]
    [InlineData("ASPNETCORE_ENVIRONMENT")]
    public void TheTestingEnvironmentNeverUsesTheRealApiEvenWithAKey(string environmentKey)
    {
        var provider = Resolve(new() { ["OpenAI:ApiKey"] = SecretKey, [environmentKey] = "Testing" });

        Assert.True(provider.IsMock);
    }

    [Fact]
    public void AskingForOpenAiWithoutAKeyFailsAtStartupWithoutSecrets()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Resolve(new() { ["Llm:Provider"] = "OpenAI" }));

        Assert.Contains("OpenAI:ApiKey", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LeadAnalysisAndIcpShareTheConfiguredProvider()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
        var services = new ServiceCollection();
        services.AddLlmProvider(configuration).AddLeadAnalysis();
        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetRequiredService<ILeadAnalysisService>());
        Assert.Same(provider.GetRequiredService<ILlmProvider>(), provider.GetRequiredService<ILlmProvider>());
    }

    private sealed class MutableTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

        private StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

        public int Calls { get; private set; }

        public string? LastBody { get; private set; }

        public string? LastAuthorization { get; private set; }

        public string? LastUri { get; private set; }

        public static StubHandler Respond(HttpStatusCode status, string body, Action<HttpResponseMessage>? configure = null) =>
            new(_ =>
            {
                var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
                configure?.Invoke(response);
                return response;
            });

        public static StubHandler Throw(Exception exception) => new(_ => throw exception);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            LastUri = request.RequestUri?.ToString();
            LastAuthorization = request.Headers.Authorization?.ToString();
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return _respond(request);
        }
    }
}
