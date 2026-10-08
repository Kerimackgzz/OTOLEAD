using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.AI.Mock;
using LeadDiscovery.Infrastructure.AI.Validation;

namespace LeadDiscovery.Tests.AI;

public sealed class StructuredLlmClientTests
{
    private static MockLlmProvider NewProvider(decimal costPerCall = 0m) =>
        new MockLlmProvider(new FixedTimeProvider(TestSupport.Now)) { SimulatedCostPerCallUsd = costPerCall }.CaptureRequests();

    private static Task<StructuredResult<EchoOutput>> Run(
        MockLlmProvider provider,
        int repairs = 1,
        Func<EchoOutput, IReadOnlyList<SchemaViolation>>? semanticValidator = null) =>
        new StructuredLlmClient(provider).CompleteAsync(
            TestSupport.EchoPrompt(),
            TestSupport.EchoVariables(),
            budget: null,
            repairs,
            semanticValidator);

    [Fact]
    public async Task ParsesJsonWrappedInMarkdownFenceAndCommentary()
    {
        var provider = NewProvider();
        provider.EnqueueContent($"Here you go:\n```json\n{TestSupport.ValidEchoJson}\n```\nHope it helps!");

        var result = await Run(provider);

        Assert.Equal(1, result.Attempts);
        Assert.Equal(new EchoOutput("alpha", 3), result.Value);
    }

    [Fact]
    public async Task ResultCarriesProviderProvenanceIncludingMockFlag()
    {
        var provider = NewProvider();
        provider.EnqueueContent(TestSupport.ValidEchoJson);

        var result = await Run(provider);

        Assert.True(result.Provenance.IsMock);
        Assert.Equal("mock", result.Provenance.Provider);
        Assert.Equal("test.echo@1.0.0", result.Provenance.PromptVersion);
        Assert.Equal(TestSupport.Now, result.Provenance.AnalysedAt);
    }

    [Fact]
    public async Task InvalidJsonTriggersOneRepairAttemptWithViolationsInThePrompt()
    {
        var provider = NewProvider();
        provider.EnqueueContent("{ this is not json");
        provider.EnqueueContent(TestSupport.ValidEchoJson);

        var result = await Run(provider);

        Assert.Equal(2, result.Attempts);
        var repairRequest = provider.Requests.Last();
        Assert.Contains("rejected", repairRequest.UserPrompt);
        Assert.Contains("not valid JSON", repairRequest.UserPrompt);
        Assert.StartsWith(provider.Requests.First().UserPrompt, repairRequest.UserPrompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SchemaViolationTriggersRepairThenSucceeds()
    {
        var provider = NewProvider();
        provider.EnqueueContent("""{ "name": "alpha", "count": 99 }""");
        provider.EnqueueContent(TestSupport.ValidEchoJson);

        var result = await Run(provider);

        Assert.Equal(2, result.Attempts);
        Assert.Contains("/count", provider.Requests.Last().UserPrompt);
    }

    [Fact]
    public async Task WhenRepairsAreExhaustedThrowsTypedErrorWithoutRawContent()
    {
        var provider = NewProvider();
        provider.EnqueueContent("""{ "name": "RAW-MODEL-OUTPUT-1", "count": 99 }""");
        provider.EnqueueContent("""{ "name": "RAW-MODEL-OUTPUT-2", "extra": true }""");

        var exception = await Assert.ThrowsAsync<LlmInvalidResponseException>(() => Run(provider));

        Assert.Equal("llm_invalid_response", exception.Code);
        Assert.Equal(2, exception.Attempts);
        Assert.Equal("test.echo@1.0.0", exception.PromptVersion);
        Assert.NotEmpty(exception.ValidationErrors);
        var everything = exception + string.Join('|', exception.ValidationErrors);
        Assert.DoesNotContain("RAW-MODEL-OUTPUT", everything);
    }

    [Fact]
    public async Task ZeroRepairsMeansSingleAttempt()
    {
        var provider = NewProvider();
        provider.EnqueueContent("nope");

        await Assert.ThrowsAsync<LlmInvalidResponseException>(() => Run(provider, repairs: 0));

        Assert.Single(provider.Requests);
    }

    [Fact]
    public async Task RepairLimitIsEnforcedExactly()
    {
        var provider = NewProvider();
        for (var i = 0; i < 10; i++)
            provider.EnqueueContent("nope");

        var exception = await Assert.ThrowsAsync<LlmInvalidResponseException>(() =>
            Run(provider, repairs: StructuredLlmClient.MaxRepairAttemptsLimit));

        Assert.Equal(1 + StructuredLlmClient.MaxRepairAttemptsLimit, provider.Requests.Count);
        Assert.Equal(provider.Requests.Count, exception.Attempts);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(StructuredLlmClient.MaxRepairAttemptsLimit + 1)]
    public async Task RejectsRepairCountsOutsideTheAllowedRange(int repairs)
    {
        var provider = NewProvider();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Run(provider, repairs));

        Assert.Empty(provider.Requests);
    }

    [Fact]
    public async Task TotalsSumAllAttempts()
    {
        var provider = NewProvider(costPerCall: 0.01m);
        provider.EnqueueContent("nope");
        provider.EnqueueContent(TestSupport.ValidEchoJson);

        var result = await Run(provider);

        Assert.Equal(0.02m, result.TotalCostUsd);
        Assert.True(result.InputTokens > 0);
        Assert.True(result.OutputTokens > 0);
    }

    [Fact]
    public async Task ProviderExceptionPropagatesUnchanged()
    {
        var provider = NewProvider();
        provider.EnqueueFailure(new LlmProviderException(LlmFailureKind.Authentication));

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => Run(provider));

        Assert.Equal(LlmFailureKind.Authentication, exception.Kind);
    }

    [Fact]
    public async Task SendsRenderedVariablesAndSchemaOnEveryAttempt()
    {
        var provider = NewProvider();
        provider.EnqueueContent("nope");
        provider.EnqueueContent(TestSupport.ValidEchoJson);

        await Run(provider);

        Assert.All(provider.Requests, request =>
        {
            Assert.Equal(TestSupport.EchoSchema, request.JsonSchema);
            Assert.Equal("alpha", request.Variables["name"]);
            Assert.Contains("Echo this name: alpha", request.UserPrompt);
        });
    }

    [Fact]
    public async Task SemanticViolationTriggersRepairAndIsReportedToTheModel()
    {
        var provider = NewProvider();
        provider.EnqueueContent("""{ "name": "forbidden", "count": 1 }""");
        provider.EnqueueContent(TestSupport.ValidEchoJson);

        var result = await Run(provider, semanticValidator: value =>
            value.Name == "forbidden" ? [new SchemaViolation("/name", "semantic.forbidden", "Name must not be 'forbidden'.")] : []);

        Assert.Equal(2, result.Attempts);
        Assert.Contains("semantic.forbidden", provider.Requests.Last().UserPrompt);
    }

    [Fact]
    public async Task PersistentSemanticViolationExhaustsRepairsWithSafeErrors()
    {
        var provider = NewProvider();
        provider.EnqueueContent("""{ "name": "forbidden", "count": 1 }""");
        provider.EnqueueContent("""{ "name": "forbidden", "count": 1 }""");

        var exception = await Assert.ThrowsAsync<LlmInvalidResponseException>(() => Run(provider, semanticValidator: _ =>
            [new SchemaViolation("/name", "semantic.forbidden", "Value 'forbidden' is not allowed.")]));

        Assert.Equal(["/name: semantic.forbidden"], exception.ValidationErrors);
    }

    [Fact]
    public async Task OversizedResponseIsRejectedWithoutParsing()
    {
        var provider = NewProvider();
        provider.EnqueueContent(new string('x', StructuredLlmClient.MaxContentChars + 1));

        var exception = await Assert.ThrowsAsync<LlmInvalidResponseException>(() => Run(provider, repairs: 0));

        Assert.Equal(["/: size"], exception.ValidationErrors);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\"just a string\"")]
    [InlineData("")]
    public async Task NonObjectResponsesAreRejected(string content)
    {
        var provider = NewProvider();
        provider.EnqueueContent(content);

        await Assert.ThrowsAsync<LlmInvalidResponseException>(() => Run(provider, repairs: 0));
    }
}
