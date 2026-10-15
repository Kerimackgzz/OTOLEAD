using LeadDiscovery.Application.Abstractions.Authentication;
using LeadDiscovery.Application.Abstractions.Persistence;
using LeadDiscovery.Application.Common;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Application.Products;
using LeadDiscovery.Domain.Campaigns;

namespace LeadDiscovery.Application.Campaigns;

public sealed class CampaignService(
    ICurrentUser currentUser,
    ICampaignRepository campaignRepository,
    IProductRepository productRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICampaignService
{
    public async Task<PageEnvelope<CampaignResponse>> ListAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        ValidatePage(page, pageSize);
        var result = await campaignRepository.ListAsync(currentUser.UserId, page, pageSize, cancellationToken);
        var stats = await campaignRepository.GetDerivedStatsAsync(
            currentUser.UserId,
            result.Items.Select(campaign => campaign.Id).ToArray(),
            cancellationToken);
        return new PageEnvelope<CampaignResponse>(
            result.Items.Select(campaign => Map(campaign, Stats(stats, campaign.Id))).ToArray(),
            page,
            pageSize,
            result.TotalCount);
    }

    public async Task<CampaignResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var campaign = await FindAsync(id, cancellationToken);
        return Map(campaign, await StatsAsync(campaign.Id, cancellationToken));
    }

    public async Task<CampaignResponse> CreateAsync(
        CampaignCreateRequest request,
        CancellationToken cancellationToken)
    {
        var normalized = ValidateAndNormalize(request.Name, request.Description);
        var product = await productRepository.GetAsync(
            currentUser.UserId,
            request.ProductId,
            cancellationToken) ?? throw new ResourceNotFoundException();
        var now = timeProvider.GetUtcNow();
        var campaign = new Campaign
        {
            Id = Guid.NewGuid(),
            OwnerUserId = currentUser.UserId,
            ProductId = product.Id,
            Product = product,
            Name = normalized.Name,
            Description = normalized.Description,
            Status = CampaignStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now
        };

        campaignRepository.Add(campaign);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(campaign, CampaignDerivedStats.Empty);
    }

    public async Task<CampaignResponse> UpdateAsync(
        Guid id,
        CampaignUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var normalized = ValidateAndNormalize(request.Name, request.Description);
        if (request.Status is null || !Enum.IsDefined(request.Status.Value))
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                ["status"] = ["status is invalid."]
            });

        var campaign = await FindAsync(id, cancellationToken);
        campaign.Name = normalized.Name;
        campaign.Description = normalized.Description;
        campaign.Status = request.Status!.Value;
        campaign.UpdatedAt = timeProvider.GetUtcNow();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(campaign, await StatsAsync(campaign.Id, cancellationToken));
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var campaign = await FindAsync(id, cancellationToken);
        campaignRepository.Remove(campaign);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<Campaign> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await campaignRepository.GetAsync(currentUser.UserId, id, cancellationToken)
        ?? throw new ResourceNotFoundException();

    private static (string Name, string? Description) ValidateAndNormalize(string? name, string? description)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var normalizedName = name?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedName) || normalizedName.Length > 200)
            errors["name"] = ["name must contain between 1 and 200 characters."];
        if (description?.Trim().Length > 2000)
            errors["description"] = ["description must contain at most 2000 characters."];
        if (errors.Count > 0)
            throw new RequestValidationException(errors);

        return (normalizedName!, string.IsNullOrWhiteSpace(description) ? null : description.Trim());
    }

    private async Task<CampaignDerivedStats> StatsAsync(Guid campaignId, CancellationToken cancellationToken) =>
        Stats(
            await campaignRepository.GetDerivedStatsAsync(currentUser.UserId, [campaignId], cancellationToken),
            campaignId);

    private static CampaignDerivedStats Stats(
        IReadOnlyDictionary<Guid, CampaignDerivedStats> stats,
        Guid campaignId) =>
        stats.TryGetValue(campaignId, out var value) ? value : CampaignDerivedStats.Empty;

    private static CampaignResponse Map(Campaign campaign, CampaignDerivedStats stats) => new(
        campaign.Id,
        campaign.Name,
        campaign.Description,
        campaign.Status,
        new ProductSummary(
            campaign.Product.Id,
            campaign.Product.Name,
            campaign.Product.SalesModel,
            campaign.Product.Country),
        stats.IcpStatus,
        stats.LeadCount,
        stats.ContainsMockData,
        campaign.CreatedAt,
        campaign.UpdatedAt);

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
}
