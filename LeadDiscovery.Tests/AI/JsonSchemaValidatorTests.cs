using System.Text.Json.Nodes;
using LeadDiscovery.Infrastructure.AI.Validation;

namespace LeadDiscovery.Tests.AI;

public sealed class JsonSchemaValidatorTests
{
    [Fact]
    public void ValidInstanceHasNoViolations()
    {
        var violations = JsonSchemaValidator.Validate(JsonNode.Parse(TestSupport.ValidEchoJson), TestSupport.EchoSchema);

        Assert.Empty(violations);
    }

    [Fact]
    public void ReportsLocationAndRuleForEachViolation()
    {
        var instance = JsonNode.Parse("""{ "name": "", "count": 99, "extra": 1 }""");

        var violations = JsonSchemaValidator.Validate(instance, TestSupport.EchoSchema);

        Assert.Contains(violations, violation => violation.Path == "/count" && violation.Keyword == "maximum");
        Assert.Contains(violations, violation => violation.Path == "/name" && violation.Keyword == "minLength");
        Assert.All(violations, violation => Assert.False(string.IsNullOrWhiteSpace(violation.ToSafeString())));
    }

    [Fact]
    public void MissingRequiredPropertyIsReported()
    {
        var violations = JsonSchemaValidator.Validate(JsonNode.Parse("""{ "name": "alpha" }"""), TestSupport.EchoSchema);

        Assert.Contains(violations, violation => violation.Keyword == "required");
    }

    [Fact]
    public void SafeStringNeverContainsTheOffendingValue()
    {
        var violations = JsonSchemaValidator.Validate(
            JsonNode.Parse("""{ "name": "alpha", "count": "LEAKY-VALUE" }"""),
            TestSupport.EchoSchema);

        Assert.NotEmpty(violations);
        Assert.All(violations, violation => Assert.DoesNotContain("LEAKY-VALUE", violation.ToSafeString()));
    }

    [Fact]
    public void ConcurrentValidationOfTheSameSchemaDoesNotThrow()
    {
        var instance = JsonNode.Parse(TestSupport.ValidEchoJson);

        var exception = Record.Exception(() =>
            Parallel.For(0, 64, _ => Assert.Empty(JsonSchemaValidator.Validate(instance, TestSupport.EchoSchema))));

        Assert.Null(exception);
    }

    [Fact]
    public void SchemasSharingAnIdButDifferingInTextAreEvaluatedIndependently()
    {
        const string strict = """{ "$id": "https://leaddiscovery.local/schemas/same-id.json", "type": "object", "required": ["a"] }""";
        const string relaxed = """{ "$id": "https://leaddiscovery.local/schemas/same-id.json", "type": "object" }""";
        var instance = JsonNode.Parse("{}");

        Assert.NotEmpty(JsonSchemaValidator.Validate(instance, strict));
        Assert.Empty(JsonSchemaValidator.Validate(instance, relaxed));
    }
}
