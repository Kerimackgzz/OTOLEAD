using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Abstractions.AI.Icp;
using LeadDiscovery.Application.Abstractions.AI;
using System.Text.Json.Nodes;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.AI.Icp;
using LeadDiscovery.Infrastructure.AI.Mock;

namespace LeadDiscovery.Tests.AI;

public sealed class IcpSuggestionServiceTests
{
    private static MockLlmProvider NewMock() => new MockLlmProvider(new FixedTimeProvider(TestSupport.Now)).UseIcpResponder().CaptureRequests();

    private static string B2cJson(Action<JsonObject>? change = null) =>
        TestSupport.Mutate(TestSupport.ReadEmbedded("icp-proposal.b2c.sample.json"), node => change?.Invoke(node));

    private static string B2bJson(Action<JsonObject>? change = null) =>
        TestSupport.Mutate(TestSupport.ReadEmbedded("icp-proposal.b2b.sample.json"), node => change?.Invoke(node));

    private static Task<IcpSuggestion> Suggest(ILlmProvider provider, ProductBrief product, string? additionalContext = null, string language = "Turkish") =>
        new IcpSuggestionService(provider).SuggestAsync(new IcpSuggestionRequest
        {
            Product = product,
            AdditionalContext = additionalContext,
            OutputLanguage = language
        });

    [Fact]
    public async Task B2cWithMockProviderReturnsLabelledMockProposalWithFullProvenance()
    {
        var suggestion = await Suggest(NewMock(), TestSupport.FintechB2C());

        Assert.True(suggestion.Provenance.IsMock);
        Assert.Equal("mock", suggestion.Provenance.Provider);
        Assert.Equal("mock-llm-1", suggestion.Provenance.Model);
        Assert.Equal("icp.generate@1.0.0", suggestion.Provenance.PromptVersion);
        Assert.Equal(TestSupport.Now, suggestion.Provenance.AnalysedAt);
        Assert.Equal(1, suggestion.Attempts);
        Assert.StartsWith("[ÖRNEK/MOCK", suggestion.Proposal.ReasoningSummary);
        Assert.Equal(["GB"], suggestion.Proposal.Countries);
        Assert.Empty(suggestion.Proposal.JobTitles);
        Assert.Empty(suggestion.Proposal.CompanySizes);
        Assert.Empty(suggestion.Proposal.MissingInputs);
        Assert.Empty(suggestion.Adjustments);
        Assert.DoesNotContain(SourceType.Mock, suggestion.Proposal.PlatformSuggestions);
    }

    [Fact]
    public async Task B2bFillsCompanyFieldsAndMapsCountryNames()
    {
        var suggestion = await Suggest(NewMock(), TestSupport.SaasB2B("UK"));

        Assert.Equal(["GB"], suggestion.Proposal.Countries);
        Assert.NotEmpty(suggestion.Proposal.JobTitles);
        Assert.NotEmpty(suggestion.Proposal.CompanySizes);
        Assert.NotEmpty(suggestion.Proposal.Industries);
        Assert.Empty(suggestion.Proposal.MissingInputs);
    }

    [Fact]
    public async Task MissingInputsAreReportedInsteadOfInventingValues()
    {
        var sparse = new ProductBrief { Name = "Sadece ad", SalesModel = SalesModel.B2C };

        var suggestion = await Suggest(NewMock(), sparse);

        Assert.Equal(
            ["description", "solvedProblem", "country", "priceRange"],
            suggestion.Proposal.MissingInputs.Select(item => item.Field));
        Assert.Empty(suggestion.Proposal.Countries);
    }

    [Fact]
    public async Task B2bWithoutTargetIndustriesAlsoReportsThatInput()
    {
        var sparse = new ProductBrief { Name = "Sadece ad", SalesModel = SalesModel.B2B };

        var suggestion = await Suggest(NewMock(), sparse);

        Assert.Contains("targetIndustries", suggestion.Proposal.MissingInputs.Select(item => item.Field));
    }

    [Fact]
    public async Task DefaultSuggestionTextFollowsTheOutputLanguage()
    {
        var sparse = new ProductBrief { Name = "Only a name", SalesModel = SalesModel.B2C };

        var english = await Suggest(NewMock(), sparse, language: "English");
        var turkish = await Suggest(NewMock(), sparse, language: "Turkish");

        Assert.Contains("Describe what the product does", english.Proposal.MissingInputs.First(item => item.Field == "description").Suggestion);
        Assert.Contains("Ürünün ne yaptığını", turkish.Proposal.MissingInputs.First(item => item.Field == "description").Suggestion);
    }

    [Fact]
    public async Task ModelClaimingAProvidedFieldIsMissingIsIgnoredAndRealGapsAreAlwaysAdded()
    {
        var provider = NewMock();
        provider.EnqueueContent(B2bJson(node => node["missingInputs"] = new JsonArray(
            new JsonObject { ["field"] = "country", ["suggestion"] = "Claims a gap that does not exist." },
            new JsonObject { ["field"] = "name", ["suggestion"] = "Claims the name is missing." })));
        var product = TestSupport.SaasB2B() with { SolvedProblem = null };

        var suggestion = await Suggest(provider, product);

        var missing = suggestion.Proposal.MissingInputs;
        Assert.Equal(["solvedProblem"], missing.Select(item => item.Field));
        Assert.DoesNotContain(missing, item => item.Suggestion.Contains("does not exist", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ModelSuggestionTextIsKeptForAGenuinelyMissingField()
    {
        var provider = NewMock();
        provider.EnqueueContent(B2bJson(node => node["missingInputs"] = new JsonArray(
            new JsonObject { ["field"] = "solvedProblem", ["suggestion"] = "  Hangi sorunu çözdüğünüzü yazın.  " })));
        var product = TestSupport.SaasB2B() with { SolvedProblem = null };

        var suggestion = await Suggest(provider, product);

        Assert.Equal("Hangi sorunu çözdüğünüzü yazın.", Assert.Single(suggestion.Proposal.MissingInputs).Suggestion);
    }

    [Fact]
    public async Task B2cCompanyFieldsFromTheModelAreClearedAndReported()
    {
        var provider = NewMock();
        provider.EnqueueContent(B2cJson(node =>
        {
            node["industries"] = new JsonArray("Banking");
            node["companySizes"] = new JsonArray("51-200");
            node["jobTitles"] = new JsonArray("CFO");
        }));

        var suggestion = await Suggest(provider, TestSupport.FintechB2C());

        Assert.Equal(1, suggestion.Attempts);
        Assert.Empty(suggestion.Proposal.Industries);
        Assert.Empty(suggestion.Proposal.SubIndustries);
        Assert.Empty(suggestion.Proposal.CompanySizes);
        Assert.Empty(suggestion.Proposal.JobTitles);
        Assert.Equal([IcpAdjustments.B2cCompanyFieldsCleared], suggestion.Adjustments);
        Assert.Single(provider.Requests);
    }

    [Fact]
    public async Task CountriesWithoutAnyBasisInTheInputAreClearedAndReported()
    {
        var provider = NewMock();
        provider.EnqueueContent(B2cJson(node => node["countries"] = new JsonArray("US")));
        var product = TestSupport.FintechB2C(country: null);

        var suggestion = await Suggest(provider, product);

        Assert.Empty(suggestion.Proposal.Countries);
        Assert.Equal([IcpAdjustments.UnsupportedCountriesCleared], suggestion.Adjustments);
        Assert.Contains("country", suggestion.Proposal.MissingInputs.Select(item => item.Field));
    }

    [Fact]
    public async Task CountriesAreKeptWhenAdditionalContextProvidesABasis()
    {
        var provider = NewMock();
        provider.EnqueueContent(B2cJson(node => node["countries"] = new JsonArray("GB")));

        var suggestion = await Suggest(provider, TestSupport.FintechB2C(country: null), additionalContext: "Prioritise UK consumers.");

        Assert.Equal(["GB"], suggestion.Proposal.Countries);
        Assert.Empty(suggestion.Adjustments);
    }

    [Fact]
    public async Task DuplicatesAndWhitespaceAreNormalizedAwayFromTheProfile()
    {
        var provider = NewMock();
        provider.EnqueueContent(B2cJson(node =>
        {
            node["positiveKeywords"] = new JsonArray(" virtual card ", "Virtual Card", "budgeting app", "  ");
            node["segments"] = new JsonArray("  Frequent travellers  ");
        }));

        var suggestion = await Suggest(provider, TestSupport.FintechB2C());

        Assert.Equal(["virtual card", "budgeting app"], suggestion.Proposal.PositiveKeywords);
        Assert.Equal(["Frequent travellers"], suggestion.Proposal.Segments);
    }

    [Fact]
    public async Task KeywordConflictTriggersRepairThenSucceeds()
    {
        var provider = NewMock();
        provider.EnqueueContent(B2cJson(node => node["negativeKeywords"] = new JsonArray("Virtual Card")));
        provider.EnqueueContent(B2cJson());

        var suggestion = await Suggest(provider, TestSupport.FintechB2C());

        Assert.Equal(2, suggestion.Attempts);
        Assert.Contains("semantic.keyword-conflict", provider.Requests.Last().UserPrompt);
        Assert.DoesNotContain("virtual card", suggestion.Proposal.NegativeKeywords, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PersistentKeywordConflictFailsWithATypedErrorAndReturnsNothing()
    {
        var provider = NewMock();
        provider.EnqueueContent(B2cJson(node => node["negativeKeywords"] = new JsonArray("virtual card")));
        provider.EnqueueContent(B2cJson(node => node["negativeKeywords"] = new JsonArray("virtual card")));

        var exception = await Assert.ThrowsAsync<LlmInvalidResponseException>(() => Suggest(provider, TestSupport.FintechB2C()));

        Assert.Equal(["/negativeKeywords/0: semantic.keyword-conflict"], exception.ValidationErrors);
        Assert.Equal(2, provider.Requests.Count);
    }

    [Fact]
    public async Task InvalidJsonIsRepairedOnce()
    {
        var provider = NewMock();
        provider.EnqueueContent("Sorry, here is the ICP: { not json");
        provider.EnqueueContent(B2cJson());

        var suggestion = await Suggest(provider, TestSupport.FintechB2C());

        Assert.Equal(2, suggestion.Attempts);
        Assert.Contains("rejected", provider.Requests.Last().UserPrompt);
    }

    [Fact]
    public async Task SchemaViolationsThatPersistAfterTheRepairLimitThrowAndNeverReturnUnvalidatedData()
    {
        var provider = NewMock();
        provider.EnqueueContent(B2cJson(node => node["platformSuggestions"] = new JsonArray("linkedin")));
        provider.EnqueueContent(B2cJson(node => node.Remove("needSignals")));

        var exception = await Assert.ThrowsAsync<LlmInvalidResponseException>(() => Suggest(provider, TestSupport.FintechB2C()));

        Assert.Equal(LlmFailureKind.InvalidResponse, exception.Kind);
        Assert.Equal(1 + IcpSuggestionService.MaxRepairAttempts, exception.Attempts);
        Assert.Equal(2, provider.Requests.Count);
        Assert.NotEmpty(exception.ValidationErrors);
    }

    [Fact]
    public async Task ServerOwnedFieldsInTheModelOutputAreRejectedNotPassedThrough()
    {
        var provider = NewMock();
        provider.EnqueueContent(B2cJson(node => node["proposalVersion"] = "pv_invented"));
        provider.EnqueueContent(B2cJson(node => node["revision"] = 7));

        var exception = await Assert.ThrowsAsync<LlmInvalidResponseException>(() => Suggest(provider, TestSupport.FintechB2C()));

        Assert.NotEmpty(exception.ValidationErrors);
    }

    [Fact]
    public async Task SendsPromptVersionAndSchemaToTheProvider()
    {
        var provider = NewMock();

        await Suggest(provider, TestSupport.FintechB2C());

        var request = Assert.Single(provider.Requests);
        Assert.Equal("icp.generate", request.PromptId);
        Assert.Equal("1.0.0", request.PromptVersion);
        Assert.NotNull(request.JsonSchema);
    }

    [Fact]
    public async Task SameInputProducesTheSameProposal()
    {
        var first = await Suggest(NewMock(), TestSupport.SaasB2B());
        var second = await Suggest(NewMock(), TestSupport.SaasB2B());

        Assert.Equal(first.Proposal.ReasoningSummary, second.Proposal.ReasoningSummary);
        Assert.Equal(first.Proposal.Segments, second.Proposal.Segments);
        Assert.Equal(first.Provenance, second.Provenance);
    }

    [Fact]
    public async Task AdditionalContextBeyondTheV1LimitIsRejectedBeforeAnyProviderCall()
    {
        var provider = NewMock();
        var tooLong = new string('x', IcpSuggestionRequest.MaxAdditionalContextLength + 1);

        await Assert.ThrowsAsync<ArgumentException>(() => Suggest(provider, TestSupport.FintechB2C(), tooLong));

        Assert.Empty(provider.Requests);
    }

    [Fact]
    public async Task CancelledTokenStopsBeforeCallingTheProvider()
    {
        var provider = NewMock();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new IcpSuggestionService(provider).SuggestAsync(new IcpSuggestionRequest { Product = TestSupport.FintechB2C() }, cts.Token));

        Assert.Empty(provider.Requests);
    }

    [Fact]
    public async Task ExhaustedBudgetStopsTheRequestBeforeTheProviderIsCalled()
    {
        var mock = NewMock();
        var resilient = new ResilientLlmProvider(mock);

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() =>
            new IcpSuggestionService(resilient).SuggestAsync(new IcpSuggestionRequest
            {
                Product = TestSupport.FintechB2C(),
                Budget = new LlmCostBudget(0m)
            }));

        Assert.Equal(LlmFailureKind.BudgetExceeded, exception.Kind);
        Assert.Empty(mock.Requests);
    }

    [Fact]
    public async Task ProviderFailureSurfacesAsATypedException()
    {
        var mock = NewMock();
        mock.EnqueueFailure(new LlmProviderException(LlmFailureKind.Authentication));

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => Suggest(mock, TestSupport.FintechB2C()));

        Assert.Equal("llm_authentication", exception.Code);
    }

    [Fact]
    public void ConflictDetectionIgnoresCaseAndSurroundingWhitespace()
    {
        var proposal = new IcpProposalOutput
        {
            PositiveKeywords = ["Cash Flow", "treasury"],
            NegativeKeywords = ["  cash flow ", "student"],
            ReasoningSummary = "x"
        };

        var conflicts = IcpProposalRules.FindConflicts(proposal);

        var conflict = Assert.Single(conflicts);
        Assert.Equal("/negativeKeywords/0", conflict.Path);
    }

    [Fact]
    public void SanitizeRemovesMockFromPlatformSuggestionsAndKeepsOrder()
    {
        var proposal = new IcpProposalOutput
        {
            PlatformSuggestions = [SourceType.Reddit, SourceType.Mock, SourceType.LinkedIn, SourceType.Reddit],
            ReasoningSummary = "  reasoning  "
        };

        var (sanitized, _) = IcpProposalRules.Sanitize(TestSupport.FintechB2C(), null, proposal, "Turkish");

        Assert.Equal([SourceType.Reddit, SourceType.LinkedIn], sanitized.PlatformSuggestions);
        Assert.Equal("reasoning", sanitized.ReasoningSummary);
    }
}
