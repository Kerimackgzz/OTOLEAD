using LeadDiscovery.Application.Common;

namespace LeadDiscovery.Application.Products;

public interface IProductService
{
    Task<PagedResponse<ProductResponse>> ListAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<ProductResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<ProductResponse> CreateAsync(ProductWriteRequest request, CancellationToken cancellationToken);
    Task<ProductResponse> UpdateAsync(Guid id, ProductWriteRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
