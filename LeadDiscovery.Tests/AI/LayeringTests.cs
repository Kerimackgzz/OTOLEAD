using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI.Icp;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Infrastructure.AI;
using LeadDiscovery.Infrastructure.AI.Icp;
using LeadDiscovery.Infrastructure.AI.Mock;

namespace LeadDiscovery.Tests.AI;

/// <summary>docs/architecture/overview.md: sağlayıcı arayüzleri Application'dadır, uygulamaları Infrastructure'dadır.</summary>
public sealed class LayeringTests
{
    private static readonly System.Reflection.Assembly Application = typeof(ILlmProvider).Assembly;

    private static readonly System.Reflection.Assembly Infrastructure = typeof(ResilientLlmProvider).Assembly;

    [Fact]
    public void ProviderContractLivesInApplicationAndImplementationsInInfrastructure()
    {
        Assert.Equal("LeadDiscovery.Application", Application.GetName().Name);
        Assert.Equal("LeadDiscovery.Infrastructure", Infrastructure.GetName().Name);
        Assert.Contains(typeof(ILlmProvider), typeof(ResilientLlmProvider).GetInterfaces());
        Assert.Contains(typeof(ILlmProvider), typeof(MockLlmProvider).GetInterfaces());
    }

    [Fact]
    public void PortableContractTypesAreInApplication()
    {
        Type[] contract =
        [
            typeof(ILlmProvider), typeof(LlmRequest), typeof(LlmResponse), typeof(AiProvenance),
            typeof(LlmFailureKind), typeof(LlmProviderException), typeof(LlmInvalidResponseException), typeof(LlmCostBudget)
        ];

        Assert.All(contract, type => Assert.Same(Application, type.Assembly));
        Assert.All(contract, type => Assert.Equal("LeadDiscovery.Application.Abstractions.AI", type.Namespace));
    }

    [Fact]
    public void IcpAnalysisAndSourceTypeContractsAreInApplicationAndImplementedInInfrastructure()
    {
        Type[] contract =
        [
            typeof(IIcpSuggestionService), typeof(IcpSuggestionRequest), typeof(IcpSuggestion), typeof(IcpAdjustments),
            typeof(ProductBrief), typeof(SalesModel), typeof(IcpProposalOutput), typeof(MissingInput), typeof(SourceType),
            typeof(AnalysisCriterion), typeof(AnalysisMetric), typeof(AnalysisNeedSignal), typeof(AnalysisEvidence),
            typeof(LeadAnalysisOutput), typeof(LeadAnalysisResult)
        ];

        Assert.All(contract, type => Assert.Same(Application, type.Assembly));
        Assert.All(contract, type => Assert.StartsWith("LeadDiscovery.Application.Abstractions.AI", type.Namespace, StringComparison.Ordinal));
        Assert.Contains(typeof(IIcpSuggestionService), typeof(IcpSuggestionService).GetInterfaces());
        Assert.Same(Infrastructure, typeof(IcpSuggestionService).Assembly);
    }

    [Fact]
    public void ApplicationDoesNotReferenceInfrastructureOrWeb()
    {
        var referenced = Application.GetReferencedAssemblies().Select(name => name.Name).ToList();

        Assert.DoesNotContain("LeadDiscovery.Infrastructure", referenced);
        Assert.DoesNotContain("LeadDiscovery.Web", referenced);
    }

    [Fact]
    public void ApplicationContractHasNoJsonSchemaOrLoggingDependency()
    {
        var referenced = Application.GetReferencedAssemblies().Select(name => name.Name).ToList();

        Assert.DoesNotContain(referenced, name => name!.StartsWith("JsonSchema", StringComparison.Ordinal));
        Assert.DoesNotContain(referenced, name => name!.StartsWith("Microsoft.EntityFramework", StringComparison.Ordinal));
    }
}
