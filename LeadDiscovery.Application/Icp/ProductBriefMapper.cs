using LeadDiscovery.Application.Abstractions.AI.Icp;

namespace LeadDiscovery.Application.Icp;

/// <summary>Maps the stored product to the AI layer's product input (shared by ICP proposals and lead analysis).</summary>
internal static class ProductBriefMapper
{
    public static ProductBrief ToBrief(Domain.Products.Product product) => new()
    {
        Name = product.Name,
        SalesModel = product.SalesModel == Domain.Products.SalesModel.B2C
            ? Abstractions.AI.Icp.SalesModel.B2C
            : Abstractions.AI.Icp.SalesModel.B2B,
        Description = product.Description,
        SolvedProblem = product.SolvedProblem,
        Country = product.Country,
        Region = product.Region,
        MinPrice = product.MinPrice,
        MaxPrice = product.MaxPrice,
        Currency = product.Currency,
        TargetIndustries = product.TargetIndustries,
        Notes = product.Notes
    };
}
