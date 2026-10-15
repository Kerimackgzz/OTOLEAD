using System.Text.Json;
using System.Text.Json.Nodes;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.Integrations;
using LeadDiscovery.Tests.AI;

namespace LeadDiscovery.Tests.Integrations;

public sealed class SourceCandidateContractTests
{
    private static SourceCandidate Valid() => new()
    {
        SourceType = SourceType.LinkedIn,
        SourceExternalId = "ext-1",
        SourceUrl = "https://example.test/profiles/1",
        DisplayName = "Example Person",
        CollectedAt = TestSupport.Now,
        IsMock = false,
        PublicSignals =
        [
            new PublicSignal
            {
                Kind = PublicSignalKind.Post,
                Text = "Looking for tooling",
                SourceUrl = "https://example.test/posts/1",
                ObservedAt = TestSupport.Now
            }
        ]
    };

    [Fact]
    public void SerializedCandidateNeverCarriesTheSourceKeyOrTheExternalId()
    {
        var json = JsonNode.Parse(JsonSerializer.Serialize(Valid(), StructuredLlmClient.JsonOptions))!.AsObject();

        var names = json.Select(property => property.Key).Order(StringComparer.Ordinal).ToList();
        string[] expected =
        [
            "sourceType", "sourceUrl", "displayName", "companyName", "jobTitle",
            "location", "industry", "companySizeBand", "publicSignals", "collectedAt", "isMock"
        ];

        Assert.Equal(expected.Order(StringComparer.Ordinal), names);
        Assert.False(json.ContainsKey("sourceKey"));
        Assert.False(json.ContainsKey("sourceExternalId"));
        Assert.DoesNotContain("LinkedIn:ext-1", json.ToJsonString(), StringComparison.Ordinal);
        Assert.DoesNotContain("ext-1", json.ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public void SourceKeyCombinesTypeAndExternalIdAndIsOnlyAnInMemoryDeduplicationValue()
    {
        var candidate = Valid();

        Assert.Equal("LinkedIn:ext-1", candidate.SourceKey);
        Assert.NotEqual(candidate.SourceKey, (candidate with { SourceType = SourceType.Reddit }).SourceKey);
        Assert.NotEqual(candidate.SourceKey, (candidate with { SourceExternalId = "ext-2" }).SourceKey);
    }

    [Fact]
    public void ValidRealCandidateHasNoViolations()
    {
        Assert.Empty(SourceCandidateRules.Validate(Valid()));
    }

    [Fact]
    public void PublicSignalKindsSerializeAsStableEnglishNames()
    {
        var serialized = JsonSerializer.Serialize(Enum.GetValues<PublicSignalKind>(), StructuredLlmClient.JsonOptions);

        Assert.Equal("[\"Post\",\"Profile\",\"CompanyPage\",\"JobPosting\",\"Other\"]", serialized);
    }

    [Theory]
    [InlineData("blank-external-id", "/sourceExternalId")]
    [InlineData("blank-name", "/displayName")]
    [InlineData("ftp-url", "/sourceUrl")]
    [InlineData("credential-url", "/sourceUrl")]
    [InlineData("local-collected-at", "/collectedAt")]
    [InlineData("missing-collected-at", "/collectedAt")]
    [InlineData("real-claims-mock", "/isMock")]
    [InlineData("mock-claims-real", "/isMock")]
    [InlineData("blank-signal-text", "/publicSignals/0/text")]
    [InlineData("signal-bad-url", "/publicSignals/0/sourceUrl")]
    [InlineData("signal-local-time", "/publicSignals/0/observedAt")]
    public void RulesFlagEveryInvariantBreach(string scenario, string expectedPath)
    {
        var candidate = scenario switch
        {
            "blank-external-id" => Valid() with { SourceExternalId = " " },
            "blank-name" => Valid() with { DisplayName = "" },
            "ftp-url" => Valid() with { SourceUrl = "ftp://example.test/x" },
            "credential-url" => Valid() with { SourceUrl = "https://user:secret@example.test/x" },
            "local-collected-at" => Valid() with { CollectedAt = new DateTimeOffset(2026, 10, 8, 12, 0, 0, TimeSpan.FromHours(3)) },
            "missing-collected-at" => Valid() with { CollectedAt = default },
            "real-claims-mock" => Valid() with { IsMock = true },
            "mock-claims-real" => Valid() with { SourceType = SourceType.Mock, IsMock = false },
            "blank-signal-text" => Valid() with { PublicSignals = [Valid().PublicSignals[0] with { Text = " " }] },
            "signal-bad-url" => Valid() with { PublicSignals = [Valid().PublicSignals[0] with { SourceUrl = "javascript:alert(1)" }] },
            "signal-local-time" => Valid() with { PublicSignals = [Valid().PublicSignals[0] with { ObservedAt = new DateTimeOffset(2026, 10, 8, 12, 0, 0, TimeSpan.FromHours(2)) }] },
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null)
        };

        var violations = SourceCandidateRules.Validate(candidate);

        Assert.Contains(violations, violation => violation.Path == expectedPath);
    }

    [Fact]
    public void ARealSourceNeverPassesAsMockAndTheMockNeverPassesAsReal()
    {
        Assert.NotEmpty(SourceCandidateRules.Validate(Valid() with { IsMock = true }));
        Assert.NotEmpty(SourceCandidateRules.Validate(Valid() with { SourceType = SourceType.Mock, IsMock = false }));
        Assert.Empty(SourceCandidateRules.Validate(Valid() with { SourceType = SourceType.Mock, IsMock = true }));
    }
}
