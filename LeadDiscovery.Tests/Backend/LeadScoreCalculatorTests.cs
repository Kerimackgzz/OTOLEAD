using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Application.Leads;
using LeadDiscovery.Domain.Products;
using static LeadDiscovery.Tests.Backend.BackendTestSupport;

namespace LeadDiscovery.Tests.Backend;

public sealed class LeadScoreCalculatorTests
{
    private static LeadScoreResponse B2c(params (AnalysisCriterion, int?, string[])[] metrics) =>
        LeadScoreCalculator.Calculate(SalesModel.B2C, Analysis(metrics).Analysis);

    [Fact]
    public void AllMetricsPresentUsesConfiguredWeightsAndFullConfidence()
    {
        var score = B2c(
            Metric(AnalysisCriterion.PurchaseIntent, 80, "e1"),
            Metric(AnalysisCriterion.ProductFit, 60, "e1"),
            Metric(AnalysisCriterion.PriceFit, 40, "e1"),
            Metric(AnalysisCriterion.Activity, 20, "e1"),
            Metric(AnalysisCriterion.InterestFit, 100, "e1"));

        // 80*.35 + 60*.20 + 40*.20 + 20*.15 + 100*.10 = 61
        Assert.Equal(61, score.TotalScore);
        Assert.Equal(LeadCategory.Warm, score.Category);
        Assert.Equal(100, score.Confidence);
        Assert.Equal("b2c-v1", score.WeightVersion);
        Assert.Equal(5, score.Breakdown.Count);
        Assert.Equal(1m, score.Breakdown.Sum(item => item.Weight), 3);
    }

    [Fact]
    public void NullMetricsAreRemovedAndRemainingWeightsRenormalizedNeverTreatedAsZero()
    {
        var score = B2c(
            Metric(AnalysisCriterion.PurchaseIntent, 80, "e1"),
            Metric(AnalysisCriterion.ProductFit, 60, "e2"));

        // coverage 0.55 -> (80*.35 + 60*.20) / .55 = 72.7 -> 73; treating nulls as zero would give 40.
        Assert.Equal(73, score.TotalScore);
        Assert.Equal(LeadCategory.Warm, score.Category);
        Assert.Equal(55, score.Confidence);
        var intent = score.Breakdown.Single(item => item.Criterion == AnalysisCriterion.PurchaseIntent);
        var priceFit = score.Breakdown.Single(item => item.Criterion == AnalysisCriterion.PriceFit);
        Assert.Equal(0.6364m, intent.Weight);
        Assert.Null(priceFit.RawScore);
        Assert.Equal(0m, priceFit.Weight);
        Assert.Null(priceFit.WeightedScore);
    }

    [Fact]
    public void MetricWithoutEvidenceKeepsScoreButLowersConfidence()
    {
        var score = B2c(
            Metric(AnalysisCriterion.PurchaseIntent, 80, "e1"),
            Metric(AnalysisCriterion.ProductFit, 60));

        Assert.Equal(73, score.TotalScore);
        Assert.Equal(35, score.Confidence);
    }

    [Fact]
    public void AllMetricsNullYieldsNullScoreCategoryAndZeroConfidence()
    {
        var score = B2c();

        Assert.Null(score.TotalScore);
        Assert.Null(score.Category);
        Assert.Equal(0, score.Confidence);
        Assert.All(score.Breakdown, item =>
        {
            Assert.Equal(0m, item.Weight);
            Assert.Null(item.WeightedScore);
        });
    }

    [Theory]
    [InlineData(100, LeadCategory.Hot)]
    [InlineData(81, LeadCategory.Hot)]
    [InlineData(80, LeadCategory.Warm)]
    [InlineData(61, LeadCategory.Warm)]
    [InlineData(60, LeadCategory.Potential)]
    [InlineData(41, LeadCategory.Potential)]
    [InlineData(40, LeadCategory.Cold)]
    [InlineData(21, LeadCategory.Cold)]
    [InlineData(20, LeadCategory.OutOfScope)]
    [InlineData(0, LeadCategory.OutOfScope)]
    public void CategoryThresholdsAreInclusive(int value, LeadCategory expected)
    {
        var score = B2c(Metric(AnalysisCriterion.PurchaseIntent, value, "e1"));

        Assert.Equal(value, score.TotalScore);
        Assert.Equal(expected, score.Category);
    }

    [Fact]
    public void ZeroValueIsAScoreNotMissingData()
    {
        var score = B2c(
            Metric(AnalysisCriterion.PurchaseIntent, 0, "e1"),
            Metric(AnalysisCriterion.ProductFit, 100, "e1"));

        // (0*.35 + 100*.20) / .55 = 36.4 -> 36
        Assert.Equal(36, score.TotalScore);
    }

    [Fact]
    public void B2bUsesNineConfiguredCriteriaWhoseWeightsSumToOne()
    {
        var score = LeadScoreCalculator.Calculate(
            SalesModel.B2B,
            Analysis(Enum.GetValues<AnalysisCriterion>()
                .Select(criterion => Metric(criterion, 50, "e1"))).Analysis);

        Assert.Equal(50, score.TotalScore);
        Assert.Equal(9, score.Breakdown.Count);
        Assert.Equal(1m, score.Breakdown.Sum(item => item.Weight), 3);
        Assert.Equal("b2b-v1", score.WeightVersion);
    }

    [Fact]
    public void DanglingEvidenceReferenceIsRejected()
    {
        var analysis = Analysis(
            [Metric(AnalysisCriterion.PurchaseIntent, 80, "missing")],
            evidenceIds: ["e1"]).Analysis;

        var exception = Assert.Throws<RequestValidationException>(
            () => LeadScoreCalculator.Calculate(SalesModel.B2C, analysis));
        Assert.Contains("analysis.evidence", exception.Errors.Keys);
    }

    [Fact]
    public void DuplicateEvidenceIdIsRejected()
    {
        var analysis = Analysis([Metric(AnalysisCriterion.PurchaseIntent, 80, "e1")]).Analysis;
        var duplicated = analysis with { Evidence = [analysis.Evidence[0], analysis.Evidence[0]] };

        Assert.Throws<RequestValidationException>(
            () => LeadScoreCalculator.Calculate(SalesModel.B2C, duplicated));
    }

    [Fact]
    public void NullMetricReferencingEvidenceIsRejected()
    {
        var analysis = Analysis(
            [Metric(AnalysisCriterion.PurchaseIntent, null, "e1")],
            evidenceIds: ["e1"]).Analysis;

        Assert.Throws<RequestValidationException>(
            () => LeadScoreCalculator.Calculate(SalesModel.B2C, analysis));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void OutOfRangeMetricValueIsRejected(int value)
    {
        var analysis = Analysis([Metric(AnalysisCriterion.PurchaseIntent, value, "e1")]).Analysis;

        Assert.Throws<RequestValidationException>(
            () => LeadScoreCalculator.Calculate(SalesModel.B2C, analysis));
    }
}
