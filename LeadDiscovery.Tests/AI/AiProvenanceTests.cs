using System.Text.Json;
using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Infrastructure.AI;

namespace LeadDiscovery.Tests.AI;

public sealed class AiProvenanceTests
{
    [Fact]
    public void CarriesAllMandatoryFields()
    {
        var provenance = new AiProvenance("mock", "mock-llm-1", "icp.generate@1.0.0", isMock: true, TestSupport.Now);

        Assert.Equal("mock", provenance.Provider);
        Assert.Equal("mock-llm-1", provenance.Model);
        Assert.Equal("icp.generate@1.0.0", provenance.PromptVersion);
        Assert.True(provenance.IsMock);
        Assert.Equal(TestSupport.Now, provenance.AnalysedAt);
    }

    [Theory]
    [InlineData("", "model", "prompt@1")]
    [InlineData("  ", "model", "prompt@1")]
    [InlineData("provider", "", "prompt@1")]
    [InlineData("provider", "model", " ")]
    public void RejectsBlankTextFields(string provider, string model, string promptVersion)
    {
        Assert.Throws<ArgumentException>(() => new AiProvenance(provider, model, promptVersion, true, TestSupport.Now));
    }

    [Fact]
    public void RejectsMissingTimestamp()
    {
        Assert.Throws<ArgumentException>(() => new AiProvenance("p", "m", "x@1", true, default));
    }

    [Fact]
    public void RejectsNonUtcTimestamp()
    {
        var local = new DateTimeOffset(2026, 10, 8, 12, 30, 0, TimeSpan.FromHours(3));

        Assert.Throws<ArgumentException>(() => new AiProvenance("p", "m", "x@1", true, local));
    }

    [Fact]
    public void IsImmutableSoValidatedValuesCannotBeBlankedLaterWithAWithExpression()
    {
        var properties = typeof(AiProvenance).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

        Assert.Equal(5, properties.Length);
        Assert.All(properties, property => Assert.Null(property.SetMethod));
    }

    [Fact]
    public void SerializesAndDeserializesWithoutLosingFields()
    {
        var provenance = new AiProvenance("mock", "mock-llm-1", "icp.generate@1.0.0", true, TestSupport.Now);

        var json = JsonSerializer.Serialize(provenance, JsonSerializerOptions.Web);
        var roundTripped = JsonSerializer.Deserialize<AiProvenance>(json, JsonSerializerOptions.Web);

        Assert.Equal(provenance, roundTripped);
        Assert.Contains("\"isMock\":true", json);
        Assert.Contains("\"analysedAt\"", json);
    }
}
