using System.Net.Http;
using System.Reflection;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Infrastructure.Integrations;
using LeadDiscovery.Web.Authentication;

namespace LeadDiscovery.Tests.Integrations;

/// <summary>Gerçek platform adaptörü ve kaynak kimliği sızıntısı olmadığını yapısal olarak korur.</summary>
public sealed class SourceBoundaryTests
{
    private const BindingFlags AllMembers = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly Assembly Infrastructure = typeof(MockCandidateSource).Assembly;

    [Fact]
    public void OnlyTheMockAndTheUnavailablePlaceholderImplementTheSourcePort()
    {
        var implementations = Infrastructure.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(ICandidateSource).IsAssignableFrom(type))
            .Select(type => type.Name)
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(["MockCandidateSource", "UnavailableCandidateSource"], implementations);
    }

    [Fact]
    public void SourceImplementationsHaveNoHttpClientDependencyAndMakeNoNetworkCalls()
    {
        Type[] sources = [typeof(MockCandidateSource), typeof(UnavailableCandidateSource)];

        var usedTypes = sources.SelectMany(type =>
            type.GetFields(AllMembers).Select(field => field.FieldType)
                .Concat(type.GetProperties(AllMembers).Select(property => property.PropertyType))
                .Concat(type.GetConstructors(AllMembers).SelectMany(constructor => constructor.GetParameters()).Select(parameter => parameter.ParameterType))
                .Concat(type.GetMethods(AllMembers).SelectMany(method => method.GetParameters()).Select(parameter => parameter.ParameterType)))
            .ToList();

        Assert.DoesNotContain(usedTypes, type => type.Namespace?.StartsWith("System.Net", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(usedTypes, type => typeof(HttpMessageHandler).IsAssignableFrom(type) || type == typeof(HttpClient));
    }

    [Fact]
    public void NoPublicWebOrApplicationTypeOutsideTheSourcePortExposesTheSourceKeyOrExternalId()
    {
        string[] forbidden = ["SourceKey", "SourceExternalId", "ExternalId"];
        var assemblies = new[] { typeof(ApiAwareCookieRedirects).Assembly, typeof(ICandidateSource).Assembly };

        var offenders = assemblies
            .SelectMany(assembly => assembly.GetExportedTypes())
            .Where(type => type.Namespace != "LeadDiscovery.Application.Abstractions.AI.Sources")
            .SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance), (type, property) => $"{type.FullName}.{property.Name}")
            .Where(name => forbidden.Any(word => name.EndsWith("." + word, StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(offenders);
    }
}
