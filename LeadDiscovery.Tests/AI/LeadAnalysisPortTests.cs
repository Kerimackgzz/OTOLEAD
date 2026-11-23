using System.Reflection;
using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Analysis;

namespace LeadDiscovery.Tests.AI;

/// <summary>INTEG-01 analiz portunun imza ve sınır değişmezleri (Agent 2 bu imzaya bağlanır).</summary>
public sealed class LeadAnalysisPortTests
{
    [Fact]
    public void PortAndItsTypesLiveInTheApplicationAssembly()
    {
        Type[] types = [typeof(ILeadAnalysisService), typeof(LeadAnalysisRequest), typeof(LeadAnalysisIcp)];

        Assert.All(types, type => Assert.Same(typeof(ILlmProvider).Assembly, type.Assembly));
        Assert.All(types, type => Assert.Equal("LeadDiscovery.Application.Abstractions.AI.Analysis", type.Namespace));
    }

    [Fact]
    public void PortSignatureTakesARequestAndReturnsTheRawAnalysisWithProvenance()
    {
        // The single-candidate method is the port. AnalyzeBatchAsync is a default interface method on top of it (one LLM call
        // for a few candidates); its default analyses candidates one by one, so implementers need only AnalyzeAsync.
        var method = Assert.Single(typeof(ILeadAnalysisService).GetMethods(), candidate => candidate.IsAbstract);

        Assert.Equal("AnalyzeAsync", method.Name);
        Assert.Equal(typeof(Task<LeadAnalysisResult>), method.ReturnType);
        Assert.Equal([typeof(LeadAnalysisRequest), typeof(CancellationToken)], method.GetParameters().Select(parameter => parameter.ParameterType));
        Assert.True(typeof(LeadAnalysisResult).GetProperty(nameof(LeadAnalysisResult.Provenance))!.PropertyType == typeof(AiProvenance));
    }

    [Fact]
    public void TheBatchMethodIsADefaultInterfaceMethodSoExistingImplementersKeepWorking()
    {
        var batch = Assert.Single(typeof(ILeadAnalysisService).GetMethods(), candidate => candidate.Name == "AnalyzeBatchAsync");

        Assert.False(batch.IsAbstract);
        Assert.Equal(typeof(Task<IReadOnlyList<LeadAnalysisResult>>), batch.ReturnType);
        Assert.Equal([typeof(LeadAnalysisBatchRequest), typeof(CancellationToken)], batch.GetParameters().Select(parameter => parameter.ParameterType));
    }

    [Fact]
    public void ApprovedIcpCarriesExactlyTheElevenV1ProfileArrays()
    {
        var names = typeof(LeadAnalysisIcp).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.Name != "EqualityContract")
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal)
            .ToList();
        string[] expected =
        [
            "Segments", "Countries", "Industries", "SubIndustries", "CompanySizes", "JobTitles",
            "Interests", "PositiveKeywords", "NegativeKeywords", "PlatformSuggestions", "NeedSignals"
        ];

        Assert.Equal(expected.Order(StringComparer.Ordinal), names);
    }

    [Theory]
    [InlineData(typeof(LeadAnalysisOutput))]
    [InlineData(typeof(LeadAnalysisResult))]
    [InlineData(typeof(LeadAnalysisRequest))]
    public void PortTypesNeverCarryBackendOwnedScoreFields(Type type)
    {
        string[] forbidden = ["TotalScore", "Category", "Confidence", "Breakdown", "Weight", "WeightVersion", "WeightedScore", "RawScore"];
        var names = type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(property => property.Name).ToList();

        Assert.All(forbidden, name => Assert.DoesNotContain(name, names));
    }

    [Fact]
    public void RequestRequiresProductApprovedIcpAndCandidate()
    {
        var required = typeof(LeadAnalysisRequest).GetProperties()
            .Where(property => property.GetCustomAttribute<System.Runtime.CompilerServices.RequiredMemberAttribute>() is not null)
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(["ApprovedIcp", "Candidate", "Product"], required);
    }
}
