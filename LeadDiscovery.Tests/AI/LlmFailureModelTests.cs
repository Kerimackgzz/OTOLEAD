using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.AI.Validation;

namespace LeadDiscovery.Tests.AI;

public sealed class LlmFailureModelTests
{
    [Theory]
    [InlineData(LlmFailureKind.Timeout, "llm_timeout", true)]
    [InlineData(LlmFailureKind.RateLimited, "llm_rate_limited", true)]
    [InlineData(LlmFailureKind.Transient, "llm_transient", true)]
    [InlineData(LlmFailureKind.InvalidRequest, "llm_invalid_request", false)]
    [InlineData(LlmFailureKind.Authentication, "llm_authentication", false)]
    [InlineData(LlmFailureKind.BudgetExceeded, "llm_budget_exceeded", false)]
    [InlineData(LlmFailureKind.InvalidResponse, "llm_invalid_response", false)]
    [InlineData(LlmFailureKind.ProviderError, "llm_provider_error", false)]
    public void EveryKindHasAStableCodeAndRetryability(LlmFailureKind kind, string code, bool retryable)
    {
        var exception = new LlmProviderException(kind);

        Assert.Equal(code, exception.Code);
        Assert.Equal(retryable, exception.IsRetryable);
        Assert.Equal(kind, exception.Kind);
    }

    [Fact]
    public void AllKindsAreCoveredByTheCodeTable()
    {
        var kinds = Enum.GetValues<LlmFailureKind>();

        var codes = kinds.Select(kind => kind.ToCode()).ToList();

        Assert.Equal(kinds.Length, codes.Distinct().Count());
        Assert.All(kinds, kind => Assert.False(string.IsNullOrWhiteSpace(new LlmProviderException(kind).Message)));
    }

    [Fact]
    public void ExceptionCannotCarryAnInnerExceptionAndHasAFixedMessagePerKind()
    {
        var constructors = typeof(LlmProviderException).GetConstructors(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        Assert.All(constructors, constructor =>
            Assert.DoesNotContain(constructor.GetParameters(), parameter => typeof(Exception).IsAssignableFrom(parameter.ParameterType)));
        Assert.All(Enum.GetValues<LlmFailureKind>(), kind =>
        {
            var first = new LlmProviderException(kind);
            var second = new LlmProviderException(kind, TimeSpan.FromSeconds(3));

            Assert.Null(first.InnerException);
            Assert.Equal(first.Message, second.Message);
            Assert.DoesNotContain("Inner", first.ToString(), StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData(7, 7)]
    [InlineData(0, null)]
    [InlineData(-3, null)]
    public void RetryAfterKeepsOnlyPositiveWaits(int seconds, int? expectedSeconds)
    {
        var exception = new LlmProviderException(LlmFailureKind.RateLimited, TimeSpan.FromSeconds(seconds));

        Assert.Equal(expectedSeconds is null ? null : TimeSpan.FromSeconds(expectedSeconds.Value), exception.RetryAfter);
    }

    [Fact]
    public void InvalidResponseExposesOnlyLocationAndRule()
    {
        IReadOnlyList<SchemaViolation> violations =
        [
            new("/countries/0", "pattern", "Value 'CUSTOMER-SECRET-VALUE' does not match"),
            new("/", "json", "Unexpected token near CUSTOMER-SECRET-VALUE")
        ];

        var exception = new LlmInvalidResponseException("icp.generate@1.0.0", 2, violations.Select(violation => violation.ToSafeString()).ToList());

        Assert.Equal(LlmFailureKind.InvalidResponse, exception.Kind);
        Assert.Equal("llm_invalid_response", exception.Code);
        Assert.False(exception.IsRetryable);
        Assert.Equal(["/countries/0: pattern", "/: json"], exception.ValidationErrors);
        Assert.Contains("icp.generate@1.0.0", exception.Message);
        Assert.Contains("2 deneme", exception.Message);
        Assert.DoesNotContain("CUSTOMER-SECRET-VALUE", exception.ToString());
        Assert.DoesNotContain("CUSTOMER-SECRET-VALUE", string.Join('|', exception.ValidationErrors));
    }

    [Fact]
    public void ResponseAndRequestToStringHideContentAndPrompts()
    {
        var response = new LlmResponse
        {
            Content = """{"secret":"MODEL-OUTPUT"}""",
            Provenance = new AiProvenance("mock", "m", "p@1", true, TestSupport.Now)
        };
        var request = new LlmRequest
        {
            PromptId = "icp.generate",
            PromptVersion = "1.0.0",
            SystemPrompt = "SYSTEM-RULES",
            UserPrompt = "USER-DATA Ali Veli"
        };

        var rendered = response + " " + request;

        Assert.DoesNotContain("MODEL-OUTPUT", rendered);
        Assert.DoesNotContain("SYSTEM-RULES", rendered);
        Assert.DoesNotContain("Ali Veli", rendered);
        Assert.Contains("icp.generate", rendered);
    }
}
