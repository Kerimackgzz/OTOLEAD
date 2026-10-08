using LeadDiscovery.Domain.Products;

namespace LeadDiscovery.Application.Products;

public sealed record ProductWriteRequest(
    string? Name,
    string? Description,
    string? SolvedProblem,
    string? Country,
    string? Region,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? Currency,
    SalesModel? SalesModel,
    string[]? TargetIndustries,
    string? Notes);

public sealed record ProductResponse(
    Guid Id,
    string Name,
    string Description,
    string? SolvedProblem,
    string? Country,
    string? Region,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? Currency,
    SalesModel SalesModel,
    IReadOnlyList<string> TargetIndustries,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record ProductSummary(Guid Id, string Name, SalesModel SalesModel, string? Country);
