using LeadDiscovery.Domain.Products;

namespace LeadDiscovery.Application.Products;

public interface IProductRepository
{
    Task<(IReadOnlyList<Product> Items, long TotalItems)> ListAsync(
        Guid ownerUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<Product?> GetAsync(Guid ownerUserId, Guid id, CancellationToken cancellationToken);
    void Add(Product product);
    void Remove(Product product);
}
