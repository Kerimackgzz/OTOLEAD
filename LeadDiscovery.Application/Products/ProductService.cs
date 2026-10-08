using LeadDiscovery.Application.Abstractions.Authentication;
using LeadDiscovery.Application.Abstractions.Persistence;
using LeadDiscovery.Application.Common;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Domain.Products;

namespace LeadDiscovery.Application.Products;

public sealed class ProductService(
    ICurrentUser currentUser,
    IProductRepository repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IProductService
{
    public async Task<PagedResponse<ProductResponse>> ListAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        ValidatePage(page, pageSize);
        var result = await repository.ListAsync(currentUser.UserId, page, pageSize, cancellationToken);
        return new PagedResponse<ProductResponse>(
            result.Items.Select(Map).ToArray(),
            page,
            pageSize,
            result.TotalItems,
            (int)Math.Ceiling(result.TotalItems / (double)pageSize));
    }

    public async Task<ProductResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Map(await FindAsync(id, cancellationToken));

    public async Task<ProductResponse> CreateAsync(
        ProductWriteRequest request,
        CancellationToken cancellationToken)
    {
        var normalized = ValidateAndNormalize(request);
        var now = timeProvider.GetUtcNow();
        var product = new Product
        {
            Id = Guid.NewGuid(),
            OwnerUserId = currentUser.UserId,
            CreatedAt = now,
            UpdatedAt = now
        };

        Apply(product, normalized);
        repository.Add(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(product);
    }

    public async Task<ProductResponse> UpdateAsync(
        Guid id,
        ProductWriteRequest request,
        CancellationToken cancellationToken)
    {
        var normalized = ValidateAndNormalize(request);
        var product = await FindAsync(id, cancellationToken);
        Apply(product, normalized);
        product.UpdatedAt = timeProvider.GetUtcNow();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(product);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var product = await FindAsync(id, cancellationToken);
        repository.Remove(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<Product> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await repository.GetAsync(currentUser.UserId, id, cancellationToken)
        ?? throw new ResourceNotFoundException();

    private static ProductWriteRequest ValidateAndNormalize(ProductWriteRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var name = request.Name?.Trim();
        var description = request.Description?.Trim();
        var country = request.Country?.Trim().ToUpperInvariant();
        var currency = request.Currency?.Trim().ToUpperInvariant();

        ValidateRequired(name, 200, "name", errors);
        ValidateRequired(description, 4000, "description", errors);
        ValidateOptional(request.SolvedProblem, 2000, "solvedProblem", errors);
        ValidateOptional(request.Region, 100, "region", errors);
        ValidateOptional(request.Notes, 4000, "notes", errors);

        if (country is not null && (country.Length != 2 || !country.All(char.IsAsciiLetter)))
            errors["country"] = ["country must be an ISO 3166-1 alpha-2 code."];
        if (request.MinPrice < 0)
            errors["minPrice"] = ["minPrice must be greater than or equal to 0."];
        if (request.MaxPrice < 0 || request.MaxPrice < request.MinPrice)
            errors["maxPrice"] = ["maxPrice must be greater than or equal to minPrice."];
        if ((request.MinPrice is not null || request.MaxPrice is not null)
            && (currency is null || currency.Length != 3 || !currency.All(char.IsAsciiLetter)))
            errors["currency"] = ["currency must be a three-letter ISO 4217 code when a price is provided."];
        if (request.SalesModel is null || !Enum.IsDefined(request.SalesModel.Value))
            errors["salesModel"] = ["salesModel is invalid."];
        if (request.TargetIndustries is null)
            errors["targetIndustries"] = ["targetIndustries is required; use an empty array for an intentional empty value."];

        if (errors.Count > 0)
            throw new RequestValidationException(errors);

        var industries = request.TargetIndustries!
            .Select(value => value.Trim())
            .Where(value => value.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return request with
        {
            Name = name,
            Description = description,
            SolvedProblem = NormalizeOptional(request.SolvedProblem),
            Country = country,
            Region = NormalizeOptional(request.Region),
            Currency = currency,
            TargetIndustries = industries,
            Notes = NormalizeOptional(request.Notes)
        };
    }

    private static void Apply(Product product, ProductWriteRequest request)
    {
        product.Name = request.Name!;
        product.Description = request.Description!;
        product.SolvedProblem = request.SolvedProblem;
        product.Country = request.Country;
        product.Region = request.Region;
        product.MinPrice = request.MinPrice;
        product.MaxPrice = request.MaxPrice;
        product.Currency = request.Currency;
        product.SalesModel = request.SalesModel!.Value;
        product.TargetIndustries = request.TargetIndustries!;
        product.Notes = request.Notes;
    }

    private static ProductResponse Map(Product product) => new(
        product.Id,
        product.Name,
        product.Description,
        product.SolvedProblem,
        product.Country,
        product.Region,
        product.MinPrice,
        product.MaxPrice,
        product.Currency,
        product.SalesModel,
        product.TargetIndustries,
        product.Notes,
        product.CreatedAt,
        product.UpdatedAt);

    private static void ValidatePage(int page, int pageSize)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (page < 1)
            errors["page"] = ["page must be greater than or equal to 1."];
        if (pageSize is < 1 or > 100)
            errors["pageSize"] = ["pageSize must be between 1 and 100."];
        if (errors.Count > 0)
            throw new RequestValidationException(errors);
    }

    private static void ValidateRequired(
        string? value,
        int maxLength,
        string field,
        Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
            errors[field] = [$"{field} must contain between 1 and {maxLength} characters."];
    }

    private static void ValidateOptional(
        string? value,
        int maxLength,
        string field,
        Dictionary<string, string[]> errors)
    {
        if (value?.Trim().Length > maxLength)
            errors[field] = [$"{field} must contain at most {maxLength} characters."];
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
