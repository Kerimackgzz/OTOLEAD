using System.Reflection;
using System.Text.RegularExpressions;
using LeadDiscovery.Web.ViewModels.Adapters;

namespace LeadDiscovery.Tests.Frontend;

/// <summary>
/// Mimari korumalar (ADR-011, v1 §13, §14): Razor sunucu akışı kendi <c>/api/v1</c> uçlarına HTTP çağrısı yapmaz;
/// <c>isMock</c> yalnızca sağlayıcı/araştırma çıktılarında bulunur; dışarıya açılmaması gereken alanlar DTO'larda yoktur.
/// </summary>
public sealed partial class AdapterArchitectureTests
{
    private static readonly Assembly Web = typeof(IWorkspaceDataSource).Assembly;

    private static IEnumerable<Type> FrontendTypes() =>
        Web.GetTypes().Where(t => t.Namespace is not null && t.Namespace.StartsWith("LeadDiscovery.Web.ViewModels", StringComparison.Ordinal));

    private static IEnumerable<Type> Dtos() =>
        typeof(IWorkspaceDataSource).Assembly.GetTypes()
            .Where(t => t.Namespace == typeof(IWorkspaceDataSource).Namespace && (t.Name.EndsWith("Dto", StringComparison.Ordinal) || t.Name == "LeadQuery"));

    private static IEnumerable<Type> Flatten(Type type)
    {
        yield return type;
        if (type.HasElementType) foreach (var inner in Flatten(type.GetElementType()!)) yield return inner;
        if (type.IsGenericType) foreach (var arg in type.GetGenericArguments()) foreach (var inner in Flatten(arg)) yield return inner;
    }

    private static IEnumerable<Type> SignatureTypes(Type owner)
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        foreach (var field in owner.GetFields(all)) yield return field.FieldType;
        foreach (var property in owner.GetProperties(all)) yield return property.PropertyType;
        foreach (var constructor in owner.GetConstructors(all)) foreach (var parameter in constructor.GetParameters()) yield return parameter.ParameterType;
        foreach (var method in owner.GetMethods(all))
        {
            yield return method.ReturnType;
            foreach (var parameter in method.GetParameters()) yield return parameter.ParameterType;
        }
    }

    [Fact]
    public void Frontend_types_never_depend_on_http_clients()
    {
        var forbidden = new[] { typeof(HttpClient), typeof(IHttpClientFactory), typeof(HttpMessageHandler) };

        var offenders = FrontendTypes()
            .SelectMany(t => SignatureTypes(t).SelectMany(Flatten).Where(forbidden.Contains).Select(f => $"{t.FullName} → {f.Name}"))
            .Distinct()
            .ToList();

        Assert.True(offenders.Count == 0, "HttpClient kullanan ön yüz türleri: " + string.Join(", ", offenders));
    }

    [Fact]
    public void Frontend_source_code_never_calls_its_own_api_over_http()
    {
        var root = TestSupport.WebFile("ViewModels");
        var offenders = new List<string>();

        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            // Yorumlar kural açıklaması için bu sözcükleri içerebilir; yalnızca koda bakılır.
            var code = string.Join('\n', File.ReadAllLines(file).Select(l => LineComment().Replace(l, string.Empty)));
            foreach (var token in new[] { "HttpClient", "IHttpClientFactory", "\"/api/", "api/v1" })
                if (code.Contains(token, StringComparison.Ordinal)) offenders.Add($"{Path.GetFileName(file)}: {token}");
        }

        Assert.True(offenders.Count == 0, string.Join("; ", offenders));
    }

    [Fact]
    public void Data_sources_are_the_demo_one_and_the_in_process_application_adapter_only()
    {
        var implementations = Web.GetTypes().Where(t => typeof(IWorkspaceDataSource).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false });

        Assert.Equal(new[] { "ApplicationWorkspaceDataSource", "DemoWorkspaceDataSource" }, implementations.Select(t => t.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Is_mock_exists_only_on_provider_and_research_outputs()
    {
        var withIsMock = Dtos().Where(t => t.GetProperty("IsMock") is not null).Select(t => t.Name).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(new[] { "ApprovedIcpDto", "CandidateDto", "CurrentIcpDto", "IcpProposalDto", "LeadAnalysisDto", "ResearchJobDto" }, withIsMock);
    }

    [Theory]
    [InlineData(typeof(ProductWriteDto))]
    [InlineData(typeof(ProductDto))]
    [InlineData(typeof(ProductSummaryDto))]
    [InlineData(typeof(CampaignCreateDto))]
    [InlineData(typeof(CampaignSummaryDto))]
    [InlineData(typeof(LeadScoreDto))]
    [InlineData(typeof(EvidenceDto))]
    public void User_input_and_aggregates_carry_no_is_mock(Type dto) => Assert.Null(dto.GetProperty("IsMock"));

    [Fact]
    public void Campaign_summary_exposes_only_the_aggregate_mock_flag()
    {
        Assert.NotNull(typeof(CampaignSummaryDto).GetProperty("ContainsMockData"));
        Assert.Null(typeof(CampaignSummaryDto).GetProperty("IsMock"));
    }

    [Fact]
    public void Internal_correlation_data_raw_provider_output_and_user_edits_are_never_part_of_a_dto()
    {
        var forbidden = new[] { "SourceExternalId", "SourceKey", "RawResponse", "RawOutput", "ProviderError", "ExceptionMessage", "UserEdits" };

        var offenders = Dtos().SelectMany(t => t.GetProperties().Where(p => forbidden.Contains(p.Name, StringComparer.OrdinalIgnoreCase)).Select(p => $"{t.Name}.{p.Name}")).ToList();

        Assert.True(offenders.Count == 0, string.Join(", ", offenders));
    }

    [GeneratedRegex("//.*$")]
    private static partial Regex LineComment();
}
