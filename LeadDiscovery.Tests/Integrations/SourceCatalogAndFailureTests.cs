using System.Text.Json.Nodes;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Infrastructure.Integrations;
using LeadDiscovery.Tests.AI;

namespace LeadDiscovery.Tests.Integrations;

public sealed class SourceCatalogTests
{
    [Fact]
    public void EverySourceTypeHasExactlyOneCatalogEntry()
    {
        var types = Enum.GetValues<SourceType>();

        Assert.Equal(types.Length, SourceCatalog.All.Count);
        Assert.All(types, type => Assert.Single(SourceCatalog.All, descriptor => descriptor.SourceType == type));
        Assert.All(types, type => Assert.NotNull(SourceCatalog.Find(type)));
    }

    [Fact]
    public void OnlyTheMockSourceIsAvailableAndRealSourcesAreNotMarkedAsIntegrated()
    {
        var available = SourceCatalog.All.Where(descriptor => descriptor.Availability == SourceAvailability.Available).ToList();

        var only = Assert.Single(available);
        Assert.Equal(SourceType.Mock, only.SourceType);
    }

    [Fact]
    public void RealSourcesAreNeverFlaggedAsMockAndAlwaysExplainAccess()
    {
        Assert.All(SourceCatalog.All.Where(descriptor => descriptor.SourceType != SourceType.Mock), descriptor =>
        {
            Assert.False(descriptor.IsMock);
            Assert.False(string.IsNullOrWhiteSpace(descriptor.AccessNotes));
        });
    }

    [Fact]
    public void LinkedInRequiresApprovalAndRedditNeedsCredentials()
    {
        var linkedIn = SourceCatalog.Find(SourceType.LinkedIn)!;

        Assert.Equal(SourceAvailability.RequiresApproval, linkedIn.Availability);
        Assert.True(linkedIn.RequiresCredentials);
        Assert.True(SourceCatalog.Find(SourceType.Reddit)!.RequiresCredentials);
    }

    [Fact]
    public void EveryPlatformSuggestionInTheIcpSchemaHasACatalogEntryAndMockIsNeverSuggested()
    {
        var schema = JsonNode.Parse(TestSupport.ReadEmbedded("icp-proposal.v1.schema.json"))!;
        var suggested = schema["properties"]!["platformSuggestions"]!["items"]!["enum"]!.AsArray()
            .Select(node => Enum.Parse<SourceType>(node!.GetValue<string>()))
            .ToList();

        Assert.All(suggested, type => Assert.NotNull(SourceCatalog.Find(type)));
        Assert.DoesNotContain(SourceType.Mock, suggested);
    }

    [Fact]
    public void UnknownSourceTypeValueHasNoEntry()
    {
        Assert.Null(SourceCatalog.Find((SourceType)999));
    }
}

public sealed class SourceFailureTests
{
    [Theory]
    [InlineData(SourceFailureKind.NotConfigured, "source_not_configured", false, true)]
    [InlineData(SourceFailureKind.PermissionDenied, "source_permission_denied", false, true)]
    [InlineData(SourceFailureKind.RateLimited, "source_rate_limited", true, false)]
    [InlineData(SourceFailureKind.Timeout, "source_timeout", true, false)]
    [InlineData(SourceFailureKind.Transient, "source_transient", true, false)]
    public void EveryKindHasAStableCodeRetryabilityAndBlockingSemantics(SourceFailureKind kind, string code, bool retryable, bool blocking)
    {
        var exception = new SourceUnavailableException(SourceType.LinkedIn, kind);

        Assert.Equal(code, exception.Code);
        Assert.Equal(retryable, exception.IsRetryable);
        Assert.Equal(blocking, exception.IsBlocking);
        Assert.Equal(SourceType.LinkedIn, exception.SourceType);
        Assert.Null(exception.InnerException);
    }

    [Fact]
    public void MessagesAreFixedPerKindAndDistinct()
    {
        var kinds = Enum.GetValues<SourceFailureKind>();

        var messages = kinds.Select(kind => new SourceUnavailableException(SourceType.Reddit, kind).Message).ToList();

        Assert.Equal(kinds.Length, messages.Distinct().Count());
        Assert.Equal(messages, kinds.Select(kind => new SourceUnavailableException(SourceType.LinkedIn, kind, TimeSpan.FromSeconds(5)).Message));
        Assert.All(messages, message => Assert.DoesNotContain("LinkedIn", message, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(12, 12)]
    [InlineData(0, null)]
    [InlineData(-4, null)]
    public void RetryAfterKeepsOnlyPositiveWaits(int seconds, int? expectedSeconds)
    {
        var exception = new SourceUnavailableException(SourceType.Reddit, SourceFailureKind.RateLimited, TimeSpan.FromSeconds(seconds));

        Assert.Equal(expectedSeconds is null ? null : TimeSpan.FromSeconds(expectedSeconds.Value), exception.RetryAfter);
    }

    [Theory]
    [InlineData(SourceType.LinkedIn, SourceFailureKind.PermissionDenied)]
    [InlineData(SourceType.Reddit, SourceFailureKind.NotConfigured)]
    [InlineData(SourceType.CompanyWebsite, SourceFailureKind.NotConfigured)]
    [InlineData(SourceType.IndustryForum, SourceFailureKind.NotConfigured)]
    [InlineData(SourceType.OtherPermitted, SourceFailureKind.NotConfigured)]
    public async Task UnavailableRealSourcesBlockInsteadOfReturningEmptyResults(SourceType type, SourceFailureKind expected)
    {
        var source = new UnavailableCandidateSource(SourceCatalog.Find(type)!);

        var exception = await Assert.ThrowsAsync<SourceUnavailableException>(() => source.SearchAsync(new CandidateSearchQuery()));

        Assert.Equal(expected, exception.Kind);
        Assert.Equal(type, exception.SourceType);
        Assert.True(exception.IsBlocking);
        Assert.False(source.Descriptor.IsMock);
    }

    [Fact]
    public async Task RateLimitedDescriptorMapsToARetryableFailure()
    {
        var descriptor = SourceCatalog.Find(SourceType.Reddit)! with { Availability = SourceAvailability.RateLimited };
        var source = new UnavailableCandidateSource(descriptor);

        var exception = await Assert.ThrowsAsync<SourceUnavailableException>(() => source.SearchAsync(new CandidateSearchQuery()));

        Assert.Equal(SourceFailureKind.RateLimited, exception.Kind);
        Assert.True(exception.IsRetryable);
    }

    [Fact]
    public void AnAvailableDescriptorCannotBeWrappedAsUnavailable()
    {
        Assert.Throws<ArgumentException>(() => new UnavailableCandidateSource(SourceCatalog.Mock));
    }

    [Fact]
    public async Task UnavailableSourceStillHonoursCancellationFirst()
    {
        var source = new UnavailableCandidateSource(SourceCatalog.Find(SourceType.LinkedIn)!);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => source.SearchAsync(new CandidateSearchQuery(), cts.Token));
    }

    [Fact]
    public void InvalidCursorExceptionHasAFixedMessageAndNamesTheParameter()
    {
        var exception = new InvalidSourceCursorException();

        Assert.Equal("cursor", exception.ParamName);
        Assert.StartsWith("Geçersiz sayfalama imleci.", exception.Message, StringComparison.Ordinal);
        Assert.IsAssignableFrom<ArgumentException>(exception);
    }
}
