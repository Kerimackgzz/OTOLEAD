using LeadDiscovery.Application.Products;
using LeadDiscovery.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace LeadDiscovery.Infrastructure.Persistence.Repositories;

public sealed class ProductRepository(AppDbContext dbContext) : IProductRepository
{
    public async Task<(IReadOnlyList<Product> Items, long TotalItems)> ListAsync(
        Guid ownerUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Products
            .AsNoTracking()
            .Where(product => product.OwnerUserId == ownerUserId)
            .OrderByDescending(product => product.UpdatedAt)
            .ThenBy(product => product.Id);
        var totalItems = await query.LongCountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, totalItems);
    }

    public Task<Product?> GetAsync(Guid ownerUserId, Guid id, CancellationToken cancellationToken) =>
        dbContext.Products.SingleOrDefaultAsync(
            product => product.Id == id && product.OwnerUserId == ownerUserId,
            cancellationToken);

    public void Add(Product product) => dbContext.Products.Add(product);
    public void Remove(Product product) => dbContext.Products.Remove(product);
}
