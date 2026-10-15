using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Application.Research;
using static LeadDiscovery.Tests.Backend.BackendTestSupport;

namespace LeadDiscovery.Tests.Backend;

public sealed class ResearchJobServiceTests
{
    [Fact]
    public async Task StartQueuesAMockMarkedJobWithDistinctSources()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);

        var job = await JobsFor(db, user).StartAsync(
            campaign.Id,
            new ResearchJobStartRequest([SourceType.LinkedIn, SourceType.CompanyWebsite, SourceType.LinkedIn]),
            CancellationToken.None);

        Assert.Equal(ResearchJobStatus.Queued, job.Status);
        Assert.Equal(0, job.Progress);
        Assert.Null(job.Error);
        Assert.Null(job.StartedAt);
        Assert.Null(job.FinishedAt);
        Assert.True(job.IsMock);
        Assert.Equal([SourceType.LinkedIn, SourceType.CompanyWebsite], job.Sources);
        Assert.Equal(campaign.Id, job.CampaignId);
    }

    [Fact]
    public async Task StartRejectsMissingEmptyAndUnknownSources()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = JobsFor(db, user);

        foreach (var request in new[]
        {
            new ResearchJobStartRequest(null),
            new ResearchJobStartRequest([]),
            new ResearchJobStartRequest([(SourceType)99])
        })
        {
            var exception = await Assert.ThrowsAsync<RequestValidationException>(
                () => service.StartAsync(campaign.Id, request, CancellationToken.None));
            Assert.Contains("sources", exception.Errors.Keys);
        }
    }

    [Fact]
    public async Task GetReturnsTheJobOnlyForItsOwnerAndCampaign()
    {
        await using var db = NewDb();
        var owner = Guid.NewGuid();
        var intruder = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, owner);
        var otherCampaign = await SeedCampaignAsync(db, owner);
        var job = await JobsFor(db, owner).StartAsync(
            campaign.Id,
            new ResearchJobStartRequest([SourceType.Mock]),
            CancellationToken.None);

        var found = await JobsFor(db, owner).GetAsync(campaign.Id, job.Id, CancellationToken.None);
        Assert.Equal(job.Id, found.Id);

        await Assert.ThrowsAsync<ResourceNotFoundException>(
            () => JobsFor(db, intruder).GetAsync(campaign.Id, job.Id, CancellationToken.None));
        await Assert.ThrowsAsync<ResourceNotFoundException>(
            () => JobsFor(db, owner).GetAsync(otherCampaign.Id, job.Id, CancellationToken.None));
        await Assert.ThrowsAsync<ResourceNotFoundException>(
            () => JobsFor(db, intruder).StartAsync(
                campaign.Id,
                new ResearchJobStartRequest([SourceType.Mock]),
                CancellationToken.None));
    }
}
