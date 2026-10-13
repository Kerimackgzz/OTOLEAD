using LeadDiscovery.Application.Abstractions.Authentication;
using LeadDiscovery.Application.Abstractions.Persistence;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Application.Products;
using LeadDiscovery.Domain.Products;

namespace LeadDiscovery.Tests.Application;

public sealed class ProductServiceTests
{
    [Fact]
    public async Task CreateRejectsPriceWithoutCurrencyUsingContractFieldName()
    {
        var service = new ProductService(
            new StubCurrentUser(),
            new StubProductRepository(),
            new StubUnitOfWork(),
            TimeProvider.System);
        var request = new ProductWriteRequest(
            "Product",
            "Description",
            null,
            null,
            null,
            10m,
            null,
            null,
            SalesModel.B2B,
            [],
            null);

        var exception = await Assert.ThrowsAsync<RequestValidationException>(
            () => service.CreateAsync(request, CancellationToken.None));

        Assert.Contains("currency", exception.Errors.Keys);
    }

    private sealed class StubCurrentUser : ICurrentUser
    {
        public Guid UserId { get; } = Guid.NewGuid();
    }

    private sealed class StubUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);
    }

    private sealed class StubProductRepository : IProductRepository
    {
        public void Add(Product product)
        {
        }

        public Task<Product?> GetAsync(Guid ownerUserId, Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<Product?>(null);

        public Task<(IReadOnlyList<Product> Items, long TotalCount)> ListAsync(
            Guid ownerUserId,
            int page,
            int pageSize,
            CancellationToken cancellationToken) =>
            Task.FromResult<(IReadOnlyList<Product>, long)>(([], 0));

        public void Remove(Product product)
        {
        }
    }
}
