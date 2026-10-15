using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Abstractions.AI.Icp;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.AI.Icp;
using LeadDiscovery.Infrastructure.AI.Validation;

namespace LeadDiscovery.Tests.AI;

/// <summary>ICP şeması ve fixture'ları birbirini doğrular; şema gevşerse veya fixture bozulursa burada kırılır.</summary>
public sealed class IcpSchemaTests
{
    private static readonly string Schema = TestSupport.ReadEmbedded("icp-proposal.v1.schema.json");

    private static readonly string[] ProfileArrays =
    [
        "segments", "countries", "industries", "subIndustries", "companySizes", "jobTitles",
        "interests", "positiveKeywords", "negativeKeywords", "platformSuggestions", "needSignals"
    ];

    [Theory]
    [InlineData("icp-proposal.b2c.sample.json")]
    [InlineData("icp-proposal.b2b.sample.json")]
    public void FixturesValidateAndDeserialize(string fixture)
    {
        var json = TestSupport.ReadEmbedded(fixture);

        Assert.Empty(JsonSchemaValidator.Validate(JsonNode.Parse(json), Schema));
        var proposal = JsonSerializer.Deserialize<IcpProposalOutput>(json, StructuredLlmClient.JsonOptions);
        Assert.NotNull(proposal);
        Assert.NotEmpty(proposal.PositiveKeywords);
        Assert.NotEmpty(proposal.PlatformSuggestions);
    }

    [Fact]
    public void B2cFixtureLeavesCompanyFieldsEmptyAndB2bFixtureFillsThem()
    {
        var b2c = JsonSerializer.Deserialize<IcpProposalOutput>(TestSupport.ReadEmbedded("icp-proposal.b2c.sample.json"), StructuredLlmClient.JsonOptions)!;
        var b2b = JsonSerializer.Deserialize<IcpProposalOutput>(TestSupport.ReadEmbedded("icp-proposal.b2b.sample.json"), StructuredLlmClient.JsonOptions)!;

        Assert.Empty(b2c.JobTitles);
        Assert.Empty(b2c.CompanySizes);
        Assert.Empty(b2c.Industries);
        Assert.Empty(b2c.SubIndustries);
        Assert.NotEmpty(b2b.JobTitles);
        Assert.NotEmpty(b2b.CompanySizes);
    }

    [Fact]
    public void SchemaRequiresExactlyTheElevenV1ProfileArraysPlusMissingInputsAndReasoning()
    {
        var required = JsonNode.Parse(Schema)!["required"]!.AsArray().Select(node => node!.GetValue<string>()).ToList();

        Assert.Equal(11, ProfileArrays.Length);
        Assert.All(ProfileArrays, name => Assert.Contains(name, required));
        Assert.Contains("missingInputs", required);
        Assert.Contains("reasoningSummary", required);
        Assert.Equal(ProfileArrays.Length + 2, required.Count);
    }

    [Theory]
    [InlineData("segments")]
    [InlineData("countries")]
    [InlineData("industries")]
    [InlineData("subIndustries")]
    [InlineData("companySizes")]
    [InlineData("jobTitles")]
    [InlineData("interests")]
    [InlineData("positiveKeywords")]
    [InlineData("negativeKeywords")]
    [InlineData("platformSuggestions")]
    [InlineData("needSignals")]
    [InlineData("missingInputs")]
    [InlineData("reasoningSummary")]
    public void SchemaRejectsAProposalMissingAnyRequiredProperty(string property)
    {
        var json = TestSupport.Mutate(TestSupport.ReadEmbedded("icp-proposal.b2b.sample.json"), node => node.Remove(property));

        var violations = JsonSchemaValidator.Validate(JsonNode.Parse(json), Schema);

        Assert.Contains(violations, violation => violation.Keyword == "required");
    }

    [Theory]
    [InlineData("companySizes", "[\"medium\"]")]
    [InlineData("countries", "[\"gb\"]")]
    [InlineData("countries", "[\"United Kingdom\"]")]
    [InlineData("countries", "[\"GB\",\"GB\"]")]
    [InlineData("platformSuggestions", "[\"Mock\"]")]
    [InlineData("platformSuggestions", "[\"linkedin\"]")]
    [InlineData("platformSuggestions", "[\"company_website\"]")]
    [InlineData("platformSuggestions", "[\"LinkedIn\",\"LinkedIn\"]")]
    [InlineData("reasoningSummary", "\"\"")]
    [InlineData("positiveKeywords", "null")]
    [InlineData("needSignals", "[\"\"]")]
    public void SchemaRejectsInvalidValues(string property, string invalidValueJson)
    {
        var json = TestSupport.Mutate(TestSupport.ReadEmbedded("icp-proposal.b2c.sample.json"), node => node[property] = JsonNode.Parse(invalidValueJson));

        Assert.NotEmpty(JsonSchemaValidator.Validate(JsonNode.Parse(json), Schema));
    }

    [Theory]
    [InlineData("proposalId")]
    [InlineData("proposalVersion")]
    [InlineData("profileVersion")]
    [InlineData("revision")]
    [InlineData("status")]
    [InlineData("mode")]
    [InlineData("isMock")]
    [InlineData("provider")]
    [InlineData("model")]
    [InlineData("promptVersion")]
    [InlineData("createdAt")]
    [InlineData("campaignId")]
    public void SchemaRejectsFieldsThatTheApplicationOwns(string property)
    {
        var json = TestSupport.Mutate(TestSupport.ReadEmbedded("icp-proposal.b2c.sample.json"), node => node[property] = "model-invented");

        var violations = JsonSchemaValidator.Validate(JsonNode.Parse(json), Schema);

        Assert.NotEmpty(violations);
    }

    [Fact]
    public void SchemaRejectsMoreEntriesThanTheLimits()
    {
        var json = TestSupport.Mutate(
            TestSupport.ReadEmbedded("icp-proposal.b2c.sample.json"),
            node => node["positiveKeywords"] = new JsonArray(Enumerable.Range(0, 21).Select(i => (JsonNode)$"term {i}").ToArray()));

        Assert.NotEmpty(JsonSchemaValidator.Validate(JsonNode.Parse(json), Schema));
    }

    [Fact]
    public void ProposalTypesCarryNoServerOwnedIdentifiers()
    {
        string[] forbidden = ["ProposalId", "ProposalVersion", "ProfileVersion", "Revision", "Status", "CampaignId", "Mode"];
        var proposalProperties = typeof(IcpProposalOutput).GetProperties().Select(property => property.Name).ToList();
        var suggestionProperties = typeof(IcpSuggestion).GetProperties().Select(property => property.Name).ToList();

        Assert.All(forbidden, name =>
        {
            Assert.DoesNotContain(name, proposalProperties);
            Assert.DoesNotContain(name, suggestionProperties);
        });
    }

    [Fact]
    public void PlatformSuggestionEnumMatchesV1SourceTypeWithoutMock()
    {
        var schemaValues = JsonNode.Parse(Schema)!["properties"]!["platformSuggestions"]!["items"]!["enum"]!.AsArray()
            .Select(node => node!.GetValue<string>())
            .Order(StringComparer.Ordinal)
            .ToList();
        var expected = Enum.GetNames<SourceType>().Where(name => name != nameof(SourceType.Mock)).Order(StringComparer.Ordinal).ToList();

        Assert.Equal(expected, schemaValues);
        Assert.Equal(["CompanyWebsite", "IndustryForum", "LinkedIn", "OtherPermitted", "Reddit"], schemaValues);
    }

    [Fact]
    public void SourceTypeSerializesAsTheExactV1Names()
    {
        var serialized = JsonSerializer.Serialize(Enum.GetValues<SourceType>(), StructuredLlmClient.JsonOptions);

        Assert.Equal("[\"LinkedIn\",\"Reddit\",\"CompanyWebsite\",\"IndustryForum\",\"OtherPermitted\",\"Mock\"]", serialized);
    }

    [Fact]
    public void NumericEnumValuesAreNotAcceptedWhenDeserializing()
    {
        var json = TestSupport.Mutate(TestSupport.ReadEmbedded("icp-proposal.b2c.sample.json"), node => node["platformSuggestions"] = new JsonArray(0));

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<IcpProposalOutput>(json, StructuredLlmClient.JsonOptions));
    }
}
