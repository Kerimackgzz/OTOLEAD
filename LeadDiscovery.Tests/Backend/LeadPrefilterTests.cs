using LeadDiscovery.Application.Leads;
using LeadDiscovery.Domain.Icp;
using static LeadDiscovery.Tests.Backend.BackendTestSupport;

namespace LeadDiscovery.Tests.Backend;

public sealed class LeadPrefilterTests
{
    private static IcpApproval Approval(
        string[]? industries = null,
        string[]? negative = null,
        string[]? sizes = null,
        string[]? titles = null,
        string[]? countries = null) => new()
        {
            Industries = industries ?? ["Financial Services"],
            NegativeKeywords = negative ?? [],
            CompanySizes = sizes ?? [],
            JobTitles = titles ?? [],
            Countries = countries ?? []
        };

    [Fact]
    public void MissingApprovedIcpNeedsReview()
    {
        var result = LeadPrefilter.Evaluate(null, Candidate("a"));

        Assert.Equal(PrefilterDecision.NeedsReview, result.Decision);
        Assert.NotNull(result.ReviewReason);
    }

    [Fact]
    public void MatchingCandidateIsIncluded()
    {
        var result = LeadPrefilter.Evaluate(Approval(), Candidate("a"));

        Assert.Equal(PrefilterDecision.Included, result.Decision);
        Assert.Null(result.ReviewReason);
    }

    [Fact]
    public void NegativeKeywordExcludesCandidate()
    {
        var result = LeadPrefilter.Evaluate(
            Approval(negative: ["student project"]),
            Candidate("a", signals: ["A student project about cash"]));

        Assert.Equal(PrefilterDecision.Excluded, result.Decision);
    }

    [Fact]
    public void IndustryOutsideProfileIsExcluded()
    {
        var result = LeadPrefilter.Evaluate(Approval(), Candidate("a", industry: "Agriculture"));

        Assert.Equal(PrefilterDecision.Excluded, result.Decision);
    }

    [Fact]
    public void MissingDataForAConstrainedFieldIsPreservedAsNeedsReview()
    {
        var result = LeadPrefilter.Evaluate(Approval(sizes: ["51-200"]), Candidate("a", sizeBand: null));

        Assert.Equal(PrefilterDecision.NeedsReview, result.Decision);
    }

    [Fact]
    public void ExclusionWinsOverNeedsReview()
    {
        var result = LeadPrefilter.Evaluate(
            Approval(sizes: ["51-200"]),
            Candidate("a", industry: "Agriculture", sizeBand: null));

        Assert.Equal(PrefilterDecision.Excluded, result.Decision);
    }
}
