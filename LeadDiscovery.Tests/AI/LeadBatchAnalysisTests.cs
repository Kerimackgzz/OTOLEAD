using System.Text.Json.Nodes;
using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI.Icp;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.AI.Analysis;
using LeadDiscovery.Infrastructure.AI.Mock;
using LeadDiscovery.Infrastructure.AI.Prompts;
using LeadDiscovery.Infrastructure.AI.Validation;
using LeadDiscovery.Infrastructure.Integrations;

namespace LeadDiscovery.Tests.AI;

public sealed class LeadBatchAnalysisTests
{
    private static MockLlmProvider NewMock() => new MockLlmProvider(new FixedTimeProvider(TestSupport.Now)).UseLeadAnalysisResponder().CaptureRequests(64);

    private static async Task<IReadOnlyList<SourceCandidate>> CandidatesAsync(int count)
    {
        var result = await new MockCandidateSource(new FixedTimeProvider(TestSupport.Now)).SearchAsync(new CandidateSearchQuery { MaxResults = 100 });
        return result.Candidates.Take(count).ToList();
    }

    private static LeadAnalysisBatchRequest Request(IReadOnlyList<SourceCandidate> candidates) => new()
    {
        Product = new ProductBrief { Name = "Virtual cards", Description = "Travel cards without foreign fees", SalesModel = SalesModel.B2C, Country = "GB" },
        ApprovedIcp = new LeadAnalysisIcp
        {
            Countries = ["GB"],
            PositiveKeywords = ["virtual card", "travel"],
            NeedSignals = ["foreign transaction fees"]
        },
        Candidates = candidates
    };

    [Fact]
    public async Task SeveralCandidatesAreAnalysedInOneCallAndComeBackInOrder()
    {
        var candidates = await CandidatesAsync(4);
        var provider = NewMock();

        var results = await new LeadAnalysisService(provider).AnalyzeBatchAsync(Request(candidates));

        Assert.Equal(candidates.Count, results.Count);
        Assert.Single(provider.Requests);
        Assert.Equal(LeadAnalyzeBatchPromptV1.Id, provider.Requests.Single().PromptId);
        Assert.All(results, result =>
        {
            Assert.True(result.Provenance.IsMock);
            Assert.Equal("lead.analyze.batch@1.0.0", result.Provenance.PromptVersion);
        });
        // Evidence links come only from the matching candidate (no mixing between candidates).
        for (var i = 0; i < candidates.Count; i++)
        {
            var allowed = candidates[i].PublicSignals.Select(signal => signal.SourceUrl).Append(candidates[i].SourceUrl).ToHashSet();
            Assert.All(results[i].Analysis.Evidence.Where(evidence => evidence.SourceUrl is not null), evidence => Assert.Contains(evidence.SourceUrl, allowed));
        }
    }

    [Fact]
    public async Task MoreThanFiveCandidatesAreSplitIntoCallsOfAtMostFive()
    {
        var candidates = await CandidatesAsync(Math.Min(12, (await CandidatesAsync(100)).Count));
        Assert.True(candidates.Count > LeadAnalyzeBatchPromptV1.MaxBatchSize, "fixture needs more than one batch");
        var provider = NewMock();

        var results = await new LeadAnalysisService(provider).AnalyzeBatchAsync(Request(candidates));

        Assert.Equal(candidates.Count, results.Count);
        var expectedCalls = (int)Math.Ceiling(candidates.Count / (double)LeadAnalyzeBatchPromptV1.MaxBatchSize);
        Assert.True(provider.Requests.Count >= expectedCalls && provider.Requests.Count <= expectedCalls + 1);
    }

    [Fact]
    public async Task ABatchCostsLessInputThanTheSameCandidatesOneByOne()
    {
        var candidates = await CandidatesAsync(5);
        var batch = NewMock();
        var single = NewMock();
        var service = new LeadAnalysisService(single);

        await new LeadAnalysisService(batch).AnalyzeBatchAsync(Request(candidates));
        foreach (var candidate in candidates)
        {
            await service.AnalyzeAsync(new LeadAnalysisRequest
            {
                Product = Request(candidates).Product,
                ApprovedIcp = Request(candidates).ApprovedIcp,
                Candidate = candidate
            });
        }

        int Size(MockLlmProvider provider) => provider.Requests.Sum(request => request.SystemPrompt.Length + request.UserPrompt.Length + (request.JsonSchema?.Length ?? 0));
        Assert.True(Size(batch) < Size(single) * 0.6, $"batch {Size(batch)} vs single {Size(single)}");
    }

    [Fact]
    public async Task AnInvalidGroupedAnswerFallsBackToAnalysingThatGroupCandidateByCandidate()
    {
        var candidates = await CandidatesAsync(3);
        var provider = NewMock();
        provider.EnqueueContent("not json at all");   // first batch attempt
        provider.EnqueueContent("{\"analyses\":[]}"); // its repair attempt

        var results = await new LeadAnalysisService(provider).AnalyzeBatchAsync(Request(candidates));

        Assert.Equal(3, results.Count);
        Assert.Equal(2 + 3, provider.Requests.Count);
        Assert.All(results, result => Assert.Equal("lead.analyze@1.0.0", result.Provenance.PromptVersion));
    }

    [Fact]
    public async Task ProviderFailuresPropagateInsteadOfBeingHiddenByTheFallback()
    {
        var candidates = await CandidatesAsync(3);
        var provider = NewMock();
        provider.EnqueueFailure(new LlmProviderException(LlmFailureKind.RateLimited));

        var exception = await Assert.ThrowsAsync<LlmProviderException>(() => new LeadAnalysisService(provider).AnalyzeBatchAsync(Request(candidates)));

        Assert.Equal(LlmFailureKind.RateLimited, exception.Kind);
    }

    [Fact]
    public async Task OneCandidateAndNoCandidatesNeedNoBatchPrompt()
    {
        var one = await CandidatesAsync(1);
        var provider = NewMock();
        var service = new LeadAnalysisService(provider);

        Assert.Empty(await service.AnalyzeBatchAsync(Request([])));
        Assert.Single(await service.AnalyzeBatchAsync(Request(one)));
        Assert.Equal(LeadAnalyzePromptV1.Id, Assert.Single(provider.Requests).PromptId);
    }

    // ---- Validation of the grouped answer ----

    /// <summary>The mock's real grouped answer for these candidates, as a mutable JSON tree.</summary>
    private static async Task<JsonObject> MockAnswerAsync(SourceCandidate[] candidates)
    {
        var response = await NewMock().CompleteAsync(new LlmRequest
        {
            PromptId = LeadAnalyzeBatchPromptV1.Id,
            PromptVersion = LeadAnalyzeBatchPromptV1.Version,
            SystemPrompt = "s",
            UserPrompt = "u",
            Variables = LeadAnalyzeBatchPromptV1.BuildVariables(Request(candidates))
        });
        return JsonNode.Parse(response.Content)!.AsObject();
    }

    private static JsonObject With(JsonObject answer, Action<JsonArray> change)
    {
        var copy = answer.DeepClone().AsObject();
        change(copy["analyses"]!.AsArray());
        return copy;
    }

    [Fact]
    public async Task ValidationRequiresExactlyOneEntryPerCandidateAndDoesNotMutateTheResponse()
    {
        var candidates = (await CandidatesAsync(3)).ToArray();
        var answer = await MockAnswerAsync(candidates);
        var snapshot = answer.ToJsonString();

        var good = LeadAnalysisService.ValidateBatch(candidates, answer, out var outputs);
        Assert.Empty(good);
        Assert.All(outputs, Assert.NotNull);
        Assert.Equal(snapshot, answer.ToJsonString());

        var missing = With(answer, entries => entries.RemoveAt(1));
        Assert.Contains(LeadAnalysisService.ValidateBatch(candidates, missing, out _), violation => violation.Keyword == "semantic.missing");

        var duplicate = With(answer, entries => entries.Add(entries[0]!.DeepClone()));
        Assert.Contains(LeadAnalysisService.ValidateBatch(candidates, duplicate, out _), violation => violation.Keyword == "semantic.duplicate");

        var outOfRange = With(answer, entries => entries[0]!["candidateIndex"] = 7);
        Assert.Contains(LeadAnalysisService.ValidateBatch(candidates, outOfRange, out _), violation => violation.Keyword == "semantic.index");
    }

    [Fact]
    public async Task EvidenceThatBelongsToAnotherCandidateIsRejected()
    {
        var candidates = (await CandidatesAsync(2)).ToArray();
        Assert.NotEqual(candidates[0].SourceUrl, candidates[1].SourceUrl);
        var answer = await MockAnswerAsync(candidates);

        // Swap the indices: each analysis now claims to belong to the other candidate.
        var swapped = With(answer, entries =>
        {
            entries[0]!["candidateIndex"] = 1;
            entries[1]!["candidateIndex"] = 0;
        });

        Assert.Contains(
            LeadAnalysisService.ValidateBatch(candidates, swapped, out _),
            violation => violation.Keyword.StartsWith("semantic.evidence", StringComparison.Ordinal));
    }
    [Fact]
    public void TheBatchSchemaWrapsTheSingleSchemaAndRequiresACandidateIndex()
    {
        var schema = JsonNode.Parse(LeadAnalyzeBatchPromptV1.Template.OutputSchemaJson)!.AsObject();

        Assert.NotNull(schema["$defs"]);
        var items = schema["properties"]!["analyses"]!["items"]!.AsObject();
        Assert.Contains("candidateIndex", items["required"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.Equal(LeadAnalyzeBatchPromptV1.MaxBatchSize - 1, items["properties"]!["candidateIndex"]!["maximum"]!.GetValue<int>());
        Assert.Null(items["$defs"]);
        Assert.Equal(6000, LeadAnalyzeBatchPromptV1.Template.MaxOutputTokens);
    }

    [Fact]
    public async Task AValidMockBatchAnswerPassesTheBatchSchema()
    {
        var candidates = (await CandidatesAsync(2)).ToArray();

        Assert.Empty(JsonSchemaValidator.Validate(await MockAnswerAsync(candidates), LeadAnalyzeBatchPromptV1.Template.OutputSchemaJson));
    }
}
