using LeadDiscovery.Application.Abstractions.AI.Sources;

namespace LeadDiscovery.Application.Abstractions.AI.Icp;

// NOT (Agent 4): Bu tipler AI katmanına özgü GİRDİ/ÇIKTI modelleridir. Ortak DTO/Entity sahibi Agent 2'dir
// (docs/api-contracts/v1.md). Alan adları v1 ürün ve ICP profili ile bilerek aynıdır; eşleme INTEG-01'de yapılır.

public enum SalesModel
{
    B2B,
    B2C
}

/// <summary>
/// Kullanıcının ürün girdisi (v1 §4.1). Doğrulama (uzunluk, ISO ülke, fiyat/para birimi) Backend'indir; AI katmanı
/// eksik değerleri tahmin etmez, <see cref="IcpProposalOutput.MissingInputs"/> olarak bildirir.
/// </summary>
public sealed record ProductBrief
{
    public required string Name { get; init; }

    public required SalesModel SalesModel { get; init; }

    public string? Description { get; init; }

    public string? SolvedProblem { get; init; }

    /// <summary>ISO 3166-1 alpha-2 (ör. <c>GB</c>).</summary>
    public string? Country { get; init; }

    public string? Region { get; init; }

    public decimal? MinPrice { get; init; }

    public decimal? MaxPrice { get; init; }

    public string? Currency { get; init; }

    public IReadOnlyList<string> TargetIndustries { get; init; } = [];

    public string? Notes { get; init; }
}

/// <summary>
/// LLM'in ürettiği ICP taslağı; şema: <c>icp-proposal.v1.schema.json</c>. İlk on bir dizi v1 tam normalize
/// profilidir (§6.1). <c>proposalId</c>, <c>proposalVersion</c>, <c>revision</c>, <c>status</c> ve provenance bu
/// tipte YOKTUR: onları Application/Backend ekler.
/// </summary>
public sealed record IcpProposalOutput
{
    public IReadOnlyList<string> Segments { get; init; } = [];

    /// <summary>ISO 3166-1 alpha-2.</summary>
    public IReadOnlyList<string> Countries { get; init; } = [];

    public IReadOnlyList<string> Industries { get; init; } = [];

    public IReadOnlyList<string> SubIndustries { get; init; } = [];

    public IReadOnlyList<string> CompanySizes { get; init; } = [];

    public IReadOnlyList<string> JobTitles { get; init; } = [];

    public IReadOnlyList<string> Interests { get; init; } = [];

    public IReadOnlyList<string> PositiveKeywords { get; init; } = [];

    public IReadOnlyList<string> NegativeKeywords { get; init; } = [];

    public IReadOnlyList<SourceType> PlatformSuggestions { get; init; } = [];

    public IReadOnlyList<string> NeedSignals { get; init; } = [];

    /// <summary>v1 profilinin parçası değildir; tahmin edilmeyen eksik girdileri kullanıcıya bildirir.</summary>
    public IReadOnlyList<MissingInput> MissingInputs { get; init; } = [];

    public required string ReasoningSummary { get; init; }
}

public sealed record MissingInput(string Field, string Suggestion);
