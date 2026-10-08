using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.AI.Analysis;
using LeadDiscovery.Infrastructure.AI.Mock;
using LeadDiscovery.Infrastructure.AI.Prompts;
using LeadDiscovery.Infrastructure.AI.Validation;

namespace LeadDiscovery.Tests.AI;

/// <summary>API v1 §8-9 analiz sözleşmesi: 9 kriter, 0..100|null, kanıt bütünlüğü, Backend'e ait alanların yokluğu.</summary>
public sealed class LeadAnalysisContractTests
{
    private const string StrongFixture = "lead-analysis.strong-signal.sample.json";
    private const string InsufficientFixture = "lead-analysis.insufficient-data.sample.json";

    private static readonly string Schema = TestSupport.ReadEmbedded("lead-analysis.v1.schema.json");

    private static readonly string[] V1Criteria =
    [
        "purchase_intent", "need_signal", "product_fit", "customer_fit", "decision_authority",
        "price_fit", "interest_fit", "activity", "purchase_timing"
    ];

    private static string Strong(Action<JsonObject>? change = null) =>
        TestSupport.Mutate(TestSupport.ReadEmbedded(StrongFixture), node => change?.Invoke(node));

    private static JsonObject Metric(JsonObject root, string criterion) =>
        root["metrics"]!.AsArray().Select(node => node!.AsObject()).Single(metric => metric["criterion"]!.GetValue<string>() == criterion);

    private static LeadAnalysisOutput Parse(string json) =>
        JsonSerializer.Deserialize<LeadAnalysisOutput>(json, StructuredLlmClient.JsonOptions)!;

    private static IReadOnlyList<SchemaViolation> SchemaViolations(string json) =>
        JsonSchemaValidator.Validate(JsonNode.Parse(json), Schema);

    [Theory]
    [InlineData(StrongFixture)]
    [InlineData(InsufficientFixture)]
    public void FixturesPassSchemaDeserializationAndSemanticValidation(string fixture)
    {
        var json = TestSupport.ReadEmbedded(fixture);

        Assert.Empty(SchemaViolations(json));
        var analysis = Parse(json);
        Assert.Empty(LeadAnalysisValidator.Validate(analysis));
        Assert.Equal(9, analysis.Metrics.Count);
    }

    [Fact]
    public void CriterionKeysAreExactlyTheV1Set()
    {
        var serialized = Enum.GetValues<AnalysisCriterion>()
            .Select(criterion => JsonSerializer.Serialize(criterion, StructuredLlmClient.JsonOptions).Trim('"'))
            .ToList();
        var schemaKeys = JsonNode.Parse(Schema)!["$defs"]!["metric"]!["properties"]!["criterion"]!["enum"]!.AsArray()
            .Select(node => node!.GetValue<string>())
            .ToList();

        Assert.Equal(V1Criteria, serialized);
        Assert.Equal(V1Criteria, schemaKeys);
    }

    [Fact]
    public void EvidenceSourceTypeEnumMatchesV1SourceTypeIncludingMock()
    {
        var schemaValues = JsonNode.Parse(Schema)!["properties"]!["evidence"]!["items"]!["properties"]!["sourceType"]!["enum"]!.AsArray()
            .Select(node => node!.GetValue<string>())
            .ToList();

        Assert.Equal(Enum.GetNames<SourceType>(), schemaValues);
    }

    [Fact]
    public void NullMeansNoEvidenceAndIsNeverZero()
    {
        var analysis = Parse(TestSupport.ReadEmbedded(InsufficientFixture));

        Assert.All(analysis.Metrics, metric =>
        {
            Assert.Null(metric.Value);
            Assert.Empty(metric.EvidenceIds);
        });
        Assert.Empty(analysis.Evidence);
    }

    [Fact]
    public void ZeroIsARealValueThatNeedsEvidenceAndDiffersFromNull()
    {
        var json = Strong(node => Metric(node, "price_fit").Remove("value"));
        Assert.NotEmpty(SchemaViolations(json));

        var zero = Strong(node =>
        {
            var metric = Metric(node, "price_fit");
            metric["value"] = 0;
            metric["evidenceIds"] = new JsonArray("ev-3");
        });

        Assert.Empty(SchemaViolations(zero));
        var parsed = Parse(zero).Metrics.Single(metric => metric.Criterion == AnalysisCriterion.PriceFit);
        Assert.Equal(0, parsed.Value);
        Assert.Empty(LeadAnalysisValidator.Validate(Parse(zero)));
    }

    [Theory]
    [InlineData("totalScore")]
    [InlineData("score")]
    [InlineData("category")]
    [InlineData("confidence")]
    [InlineData("informationConfidence")]
    [InlineData("breakdown")]
    [InlineData("weights")]
    [InlineData("weightVersion")]
    [InlineData("provider")]
    [InlineData("model")]
    [InlineData("promptVersion")]
    [InlineData("analysedAt")]
    [InlineData("isMock")]
    public void SchemaRejectsFieldsThatBelongToTheBackendOrToProvenance(string property)
    {
        var json = Strong(node => node[property] = 88);

        Assert.NotEmpty(SchemaViolations(json));
    }

    [Theory]
    [InlineData("rawScore")]
    [InlineData("weight")]
    [InlineData("weightedScore")]
    public void SchemaRejectsScoringFieldsInsideAMetric(string property)
    {
        var json = Strong(node => Metric(node, "product_fit")[property] = 0.5);

        Assert.NotEmpty(SchemaViolations(json));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void SchemaRejectsOutOfRangeValues(int value)
    {
        var json = Strong(node => Metric(node, "product_fit")["value"] = value);

        Assert.NotEmpty(SchemaViolations(json));
    }

    [Fact]
    public void SchemaRejectsNonIntegerValues()
    {
        var json = Strong(node => Metric(node, "product_fit")["value"] = 50.5);

        Assert.NotEmpty(SchemaViolations(json));
    }

    [Fact]
    public void SchemaRejectsAValueWithoutEvidence()
    {
        var json = Strong(node => Metric(node, "product_fit")["evidenceIds"] = new JsonArray());

        Assert.NotEmpty(SchemaViolations(json));
    }

    [Fact]
    public void SchemaRejectsNullValueThatStillCitesEvidence()
    {
        var json = Strong(node =>
        {
            var metric = Metric(node, "price_fit");
            metric["value"] = null;
            metric["evidenceIds"] = new JsonArray("ev-1");
        });

        Assert.NotEmpty(SchemaViolations(json));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(10)]
    public void SchemaRequiresExactlyNineMetrics(int count)
    {
        var json = Strong(node =>
        {
            var metrics = node["metrics"]!.AsArray();
            while (metrics.Count > count)
                metrics.RemoveAt(metrics.Count - 1);
            while (metrics.Count < count)
                metrics.Add(JsonNode.Parse("""{ "criterion": "activity", "value": null, "evidenceIds": [], "summary": null }"""));
        });

        Assert.NotEmpty(SchemaViolations(json));
    }

    [Theory]
    [InlineData("company_fit")]
    [InlineData("intent")]
    [InlineData("PurchaseIntent")]
    [InlineData("")]
    public void SchemaRejectsCriteriaOutsideTheV1Set(string criterion)
    {
        var json = Strong(node => Metric(node, "activity")["criterion"] = criterion);

        Assert.NotEmpty(SchemaViolations(json));
    }

    [Theory]
    [InlineData("linkedin")]
    [InlineData("web")]
    [InlineData("")]
    public void SchemaRejectsEvidenceSourceTypesOutsideTheV1Set(string sourceType)
    {
        var json = Strong(node => node["evidence"]![0]!["sourceType"] = sourceType);

        Assert.NotEmpty(SchemaViolations(json));
    }

    [Theory]
    [InlineData("ftp://demo.invalid/file")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///etc/passwd")]
    [InlineData("demo.invalid/no-scheme")]
    public void SchemaRejectsNonHttpSourceUrls(string url)
    {
        var json = Strong(node => node["evidence"]![0]!["sourceUrl"] = url);

        Assert.NotEmpty(SchemaViolations(json));
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("")]
    [InlineData("-leading-dash")]
    public void SchemaRejectsMalformedEvidenceIds(string id)
    {
        var json = Strong(node => node["evidence"]![0]!["id"] = id);

        Assert.NotEmpty(SchemaViolations(json));
    }

    [Fact]
    public void SchemaRequiresEvidenceToHaveAllFieldsExplicitly()
    {
        var json = Strong(node => node["evidence"]![0]!.AsObject().Remove("observedAt"));

        Assert.NotEmpty(SchemaViolations(json));
    }

    [Fact]
    public void ValidatorRejectsDanglingMetricEvidenceReference()
    {
        var analysis = Parse(Strong(node => Metric(node, "product_fit")["evidenceIds"] = new JsonArray("ev-1", "ev-99")));

        var violations = LeadAnalysisValidator.Validate(analysis);

        var violation = Assert.Single(violations);
        Assert.Equal("semantic.evidence-dangling", violation.Keyword);
        Assert.Equal("/metrics/2/evidenceIds/1", violation.Path);
    }

    [Fact]
    public void ValidatorRejectsDanglingNeedSignalReference()
    {
        var analysis = Parse(Strong(node => node["needSignals"]![0]!["evidenceIds"] = new JsonArray("missing-evidence")));

        var violations = LeadAnalysisValidator.Validate(analysis);

        Assert.Contains(violations, violation => violation.Keyword == "semantic.evidence-dangling" && violation.Path.StartsWith("/needSignals/0", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidatorRejectsNeedSignalWithoutEvidence()
    {
        var analysis = Parse(Strong(node => node["needSignals"]![0]!["evidenceIds"] = new JsonArray()));

        Assert.Contains(LeadAnalysisValidator.Validate(analysis), violation => violation.Keyword == "semantic.need-signal-evidence");
    }

    [Fact]
    public void ValidatorRejectsDuplicateEvidenceIdsWhichSchemaCannotSee()
    {
        var json = Strong(node => node["evidence"]![1]!["id"] = "ev-1");
        Assert.Empty(SchemaViolations(json));

        var violations = LeadAnalysisValidator.Validate(Parse(json));

        Assert.Contains(violations, violation => violation.Keyword == "semantic.evidence-id-duplicate" && violation.Path == "/evidence/1/id");
    }

    [Fact]
    public void ValidatorRejectsDuplicateAndMissingCriteria()
    {
        var json = Strong(node => Metric(node, "activity")["criterion"] = "product_fit");
        Assert.Empty(SchemaViolations(json));

        var violations = LeadAnalysisValidator.Validate(Parse(json));

        Assert.Contains(violations, violation => violation.Keyword == "semantic.criteria" && violation.Message.Contains("'Activity'", StringComparison.Ordinal));
        Assert.Contains(violations, violation => violation.Keyword == "semantic.criteria" && violation.Message.Contains("'ProductFit'", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidatorRejectsMetricValueWithoutEvidenceAndNullWithEvidence()
    {
        var withoutEvidence = Parse(Strong(node => Metric(node, "product_fit")["evidenceIds"] = new JsonArray()));
        var nullWithEvidence = Parse(Strong(node => Metric(node, "price_fit")["evidenceIds"] = new JsonArray("ev-1")));

        Assert.Contains(LeadAnalysisValidator.Validate(withoutEvidence), violation => violation.Keyword == "semantic.metric-evidence-required");
        Assert.Contains(LeadAnalysisValidator.Validate(nullWithEvidence), violation => violation.Keyword == "semantic.null-metric-evidence");
    }

    [Theory]
    [InlineData("https://user:secret@demo.invalid/profile")]
    [InlineData("https:///no-host")]
    public void ValidatorRejectsUrlsThatLeakCredentialsOrHaveNoHost(string url)
    {
        var analysis = Parse(Strong(node => node["evidence"]![0]!["sourceUrl"] = url));

        Assert.Contains(LeadAnalysisValidator.Validate(analysis), violation => violation.Keyword == "semantic.source-url");
    }

    [Fact]
    public void ValidatorRejectsNonUtcObservationTimes()
    {
        var analysis = Parse(Strong(node => node["evidence"]![0]!["observedAt"] = "2026-03-01T10:00:00+03:00"));

        Assert.Contains(LeadAnalysisValidator.Validate(analysis), violation => violation.Keyword == "semantic.observed-at-utc");
    }

    [Fact]
    public void ResultAlwaysPairsTheAnalysisWithProvenanceAndSerializesIsMock()
    {
        var result = new LeadAnalysisResult
        {
            Analysis = Parse(TestSupport.ReadEmbedded(InsufficientFixture)),
            Provenance = new AiProvenance("mock", "mock-llm-1", "lead.analyze@1.0.0", isMock: true, TestSupport.Now)
        };

        var json = JsonNode.Parse(JsonSerializer.Serialize(result, StructuredLlmClient.JsonOptions))!;

        Assert.True(json["provenance"]!["isMock"]!.GetValue<bool>());
        Assert.Equal("mock", json["provenance"]!["provider"]!.GetValue<string>());
        Assert.Equal("lead.analyze@1.0.0", json["provenance"]!["promptVersion"]!.GetValue<string>());
        Assert.NotNull(json["provenance"]!["analysedAt"]);
        Assert.Null(json["totalScore"]);
    }

    [Fact]
    public async Task StructuredClientRepairsADanglingReferenceThroughTheSemanticValidator()
    {
        var provider = new MockLlmProvider(new FixedTimeProvider(TestSupport.Now)).CaptureRequests();
        provider.EnqueueContent(Strong(node => Metric(node, "product_fit")["evidenceIds"] = new JsonArray("ev-99")));
        provider.EnqueueContent(Strong());

        var result = await AnalysisClient(provider).CompleteAsync<LeadAnalysisOutput>(
            AnalysisPrompt(), TestSupport.EchoVariables(), budget: null, maxRepairAttempts: 1, LeadAnalysisValidator.Validate);

        Assert.Equal(2, result.Attempts);
        Assert.True(result.Provenance.IsMock);
        Assert.Contains("semantic.evidence-dangling", provider.Requests.Last().UserPrompt);
    }

    [Fact]
    public async Task StructuredClientNeverReturnsAnAnalysisWithBrokenReferences()
    {
        var provider = new MockLlmProvider(new FixedTimeProvider(TestSupport.Now)).CaptureRequests();
        var broken = Strong(node => Metric(node, "product_fit")["evidenceIds"] = new JsonArray("ev-99"));
        provider.EnqueueContent(broken);
        provider.EnqueueContent(broken);

        var exception = await Assert.ThrowsAsync<LlmInvalidResponseException>(() =>
            AnalysisClient(provider).CompleteAsync<LeadAnalysisOutput>(
                AnalysisPrompt(), TestSupport.EchoVariables(), budget: null, maxRepairAttempts: 1, LeadAnalysisValidator.Validate));

        Assert.Equal(["/metrics/2/evidenceIds/0: semantic.evidence-dangling"], exception.ValidationErrors);
        Assert.DoesNotContain("ev-99", exception.ToString());
    }

    private static StructuredLlmClient AnalysisClient(ILlmProvider provider) => new(provider);

    private static PromptTemplate AnalysisPrompt() =>
        new("test.analysis", "1.0.0", "system", "Analyse candidate {{name}}", Schema);
}

public sealed class HttpUrlRuleTests
{
    [Theory]
    [InlineData("https://demo.invalid/candidates/1")]
    [InlineData("http://demo.invalid/a?b=c#d")]
    public void AllowsAbsoluteHttpAndHttps(string url)
    {
        Assert.True(HttpUrlRule.IsAllowed(url));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("/relative/path")]
    [InlineData("ftp://demo.invalid/x")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///etc/passwd")]
    [InlineData("mailto:someone@demo.invalid")]
    [InlineData("data:text/html;base64,PHNjcmlwdD4=")]
    [InlineData("https://user:pass@demo.invalid/x")]
    [InlineData("https://user@demo.invalid/x")]
    public void RejectsEverythingElse(string? url)
    {
        Assert.False(HttpUrlRule.IsAllowed(url));
    }
}
