using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Application.Icp;
using Microsoft.EntityFrameworkCore;
using static LeadDiscovery.Tests.Backend.BackendTestSupport;

namespace LeadDiscovery.Tests.Backend;

public sealed class IcpServiceTests
{
    private static readonly IcpProposeRequest Manual = new(IcpProposalMode.Manual, null);

    [Fact]
    public async Task ManualProposalIsVersionedWithAllElevenEmptyArrays()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);

        var proposal = await IcpFor(db, user).ProposeAsync(campaign.Id, Manual, CancellationToken.None);

        Assert.Equal(1, proposal.Revision);
        Assert.Equal("Proposed", proposal.Status);
        Assert.Equal(IcpProposalMode.Manual, proposal.Mode);
        Assert.False(string.IsNullOrWhiteSpace(proposal.ProposalVersion));
        Assert.False(proposal.IsMock);
        Assert.Null(proposal.Provider);
        var profile = proposal.Profile;
        Assert.Empty(profile.Segments!);
        Assert.Empty(profile.Countries!);
        Assert.Empty(profile.Industries!);
        Assert.Empty(profile.SubIndustries!);
        Assert.Empty(profile.CompanySizes!);
        Assert.Empty(profile.JobTitles!);
        Assert.Empty(profile.Interests!);
        Assert.Empty(profile.PositiveKeywords!);
        Assert.Empty(profile.NegativeKeywords!);
        Assert.Empty(profile.PlatformSuggestions!);
        Assert.Empty(profile.NeedSignals!);
    }

    [Fact]
    public async Task AiModeFailsClosedBecauseNoProviderIsWiredIntoTheBackendYet()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);

        await Assert.ThrowsAsync<ServiceUnavailableException>(() => IcpFor(db, user).ProposeAsync(
            campaign.Id,
            new IcpProposeRequest(IcpProposalMode.Ai, null),
            CancellationToken.None));
        Assert.Empty(db.IcpProposals);
    }

    [Fact]
    public async Task ProposeValidatesModeAndContextLength()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = IcpFor(db, user);

        var missing = await Assert.ThrowsAsync<RequestValidationException>(() =>
            service.ProposeAsync(campaign.Id, new IcpProposeRequest(null, null), CancellationToken.None));
        var tooLong = await Assert.ThrowsAsync<RequestValidationException>(() =>
            service.ProposeAsync(
                campaign.Id,
                new IcpProposeRequest(IcpProposalMode.Manual, new string('x', 2001)),
                CancellationToken.None));

        Assert.Contains("mode", missing.Errors.Keys);
        Assert.Contains("additionalContext", tooLong.Errors.Keys);
    }

    [Fact]
    public async Task ApproveStoresFullNormalizedProfileAndReturnsNewOpaqueProfileVersion()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = IcpFor(db, user);
        var proposal = await service.ProposeAsync(campaign.Id, Manual, CancellationToken.None);

        var approved = await service.ApproveAsync(
            campaign.Id,
            new IcpApproveRequest(
                proposal.ProposalId,
                proposal.ProposalVersion,
                Profile(countries: ["gb", " GB ", "de"], industries: ["SaaS", "saas", " "])),
            CancellationToken.None);

        Assert.Equal("Approved", approved.Status);
        Assert.Equal(2, approved.Revision);
        Assert.Equal(proposal.ProposalId, approved.ProposalId);
        Assert.Equal(proposal.ProposalVersion, approved.ProposalVersion);
        Assert.NotEqual(proposal.ProposalVersion, approved.ProfileVersion);
        Assert.Equal(["GB", "DE"], approved.Profile.Countries);
        Assert.Equal(["SaaS"], approved.Profile.Industries);
        Assert.Equal([SourceType.Mock], approved.Profile.PlatformSuggestions);
    }

    [Fact]
    public async Task OriginalProposalStaysImmutableAfterApproval()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = IcpFor(db, user);
        var proposal = await service.ProposeAsync(campaign.Id, Manual, CancellationToken.None);
        await service.ApproveAsync(
            campaign.Id,
            new IcpApproveRequest(proposal.ProposalId, proposal.ProposalVersion, Profile()),
            CancellationToken.None);

        var original = await service.GetProposalAsync(campaign.Id, proposal.ProposalId, CancellationToken.None);

        Assert.Equal("Proposed", original.Status);
        Assert.Empty(original.Profile.Countries!);
    }

    [Fact]
    public async Task CurrentStateIsProposedThenApproved()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = IcpFor(db, user);
        await Assert.ThrowsAsync<ResourceNotFoundException>(
            () => service.GetCurrentAsync(campaign.Id, CancellationToken.None));
        var proposal = await service.ProposeAsync(campaign.Id, Manual, CancellationToken.None);

        var proposed = await service.GetCurrentAsync(campaign.Id, CancellationToken.None);
        Assert.Equal("Proposed", proposed.Status);
        Assert.Null(proposed.ProfileVersion);
        Assert.Null(proposed.ApprovedAt);

        await service.ApproveAsync(
            campaign.Id,
            new IcpApproveRequest(proposal.ProposalId, proposal.ProposalVersion, Profile()),
            CancellationToken.None);
        var approved = await service.GetCurrentAsync(campaign.Id, CancellationToken.None);
        Assert.Equal("Approved", approved.Status);
        Assert.NotNull(approved.ProfileVersion);
        Assert.NotNull(approved.ApprovedAt);
        Assert.Equal(["GB"], approved.Profile.Countries);
    }

    [Fact]
    public async Task StaleProposalVersionReturnsVersionConflict()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = IcpFor(db, user);
        var proposal = await service.ProposeAsync(campaign.Id, Manual, CancellationToken.None);

        await Assert.ThrowsAsync<IcpVersionConflictException>(() => service.ApproveAsync(
            campaign.Id,
            new IcpApproveRequest(proposal.ProposalId, "pv_stale", Profile()),
            CancellationToken.None));
        Assert.Empty(db.IcpApprovals);
    }

    [Fact]
    public async Task SupersededProposalCannotBeApproved()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = IcpFor(db, user);
        var first = await service.ProposeAsync(campaign.Id, Manual, CancellationToken.None);
        var second = await service.ProposeAsync(campaign.Id, Manual, CancellationToken.None);

        Assert.Equal(2, second.Revision);
        await Assert.ThrowsAsync<IcpVersionConflictException>(() => service.ApproveAsync(
            campaign.Id,
            new IcpApproveRequest(first.ProposalId, first.ProposalVersion, Profile()),
            CancellationToken.None));
        var approved = await service.ApproveAsync(
            campaign.Id,
            new IcpApproveRequest(second.ProposalId, second.ProposalVersion, Profile()),
            CancellationToken.None);
        Assert.Equal(3, approved.Revision);
    }

    [Fact]
    public async Task ProposalAfterApprovalGetsAHigherRevisionThanTheApproval()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var approved = await ApproveIcpAsync(db, user, campaign.Id);

        var next = await IcpFor(db, user).ProposeAsync(campaign.Id, Manual, CancellationToken.None);

        Assert.Equal(2, approved.Revision);
        Assert.Equal(3, next.Revision);
    }

    [Fact]
    public async Task ApprovingTheSameProposalTwiceReturnsVersionConflict()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = IcpFor(db, user);
        var proposal = await service.ProposeAsync(campaign.Id, Manual, CancellationToken.None);
        var request = new IcpApproveRequest(proposal.ProposalId, proposal.ProposalVersion, Profile());
        await service.ApproveAsync(campaign.Id, request, CancellationToken.None);

        await Assert.ThrowsAsync<IcpVersionConflictException>(
            () => service.ApproveAsync(campaign.Id, request, CancellationToken.None));
    }

    [Fact]
    public async Task ApproveRejectsMissingArraysWithContractFieldPaths()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = IcpFor(db, user);
        var proposal = await service.ProposeAsync(campaign.Id, Manual, CancellationToken.None);
        var incomplete = Profile() with { NegativeKeywords = null, NeedSignals = null };

        var exception = await Assert.ThrowsAsync<RequestValidationException>(() => service.ApproveAsync(
            campaign.Id,
            new IcpApproveRequest(proposal.ProposalId, proposal.ProposalVersion, incomplete),
            CancellationToken.None));

        Assert.Contains("profile.negativeKeywords", exception.Errors.Keys);
        Assert.Contains("profile.needSignals", exception.Errors.Keys);
        Assert.Contains("use an empty array", exception.Errors["profile.needSignals"][0]);
    }

    [Fact]
    public async Task ApproveRejectsMissingVersionProfileAndUnknownCountry()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, user);
        var service = IcpFor(db, user);
        var proposal = await service.ProposeAsync(campaign.Id, Manual, CancellationToken.None);

        var noVersion = await Assert.ThrowsAsync<RequestValidationException>(() => service.ApproveAsync(
            campaign.Id,
            new IcpApproveRequest(proposal.ProposalId, null, Profile()),
            CancellationToken.None));
        var noProfile = await Assert.ThrowsAsync<RequestValidationException>(() => service.ApproveAsync(
            campaign.Id,
            new IcpApproveRequest(proposal.ProposalId, proposal.ProposalVersion, null),
            CancellationToken.None));
        var badCountry = await Assert.ThrowsAsync<RequestValidationException>(() => service.ApproveAsync(
            campaign.Id,
            new IcpApproveRequest(proposal.ProposalId, proposal.ProposalVersion, Profile(countries: ["ZZ"])),
            CancellationToken.None));

        Assert.Contains("proposalVersion", noVersion.Errors.Keys);
        Assert.Contains("profile", noProfile.Errors.Keys);
        Assert.Contains("profile.countries", badCountry.Errors.Keys);
    }

    [Fact]
    public async Task AnotherUsersCampaignAndProposalLookLikeMissingResources()
    {
        await using var db = NewDb();
        var owner = Guid.NewGuid();
        var intruder = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(db, owner);
        var proposal = await IcpFor(db, owner).ProposeAsync(campaign.Id, Manual, CancellationToken.None);
        var intruderService = IcpFor(db, intruder);

        await Assert.ThrowsAsync<ResourceNotFoundException>(
            () => intruderService.ProposeAsync(campaign.Id, Manual, CancellationToken.None));
        await Assert.ThrowsAsync<ResourceNotFoundException>(
            () => intruderService.GetCurrentAsync(campaign.Id, CancellationToken.None));
        await Assert.ThrowsAsync<ResourceNotFoundException>(
            () => intruderService.GetProposalAsync(campaign.Id, proposal.ProposalId, CancellationToken.None));
        await Assert.ThrowsAsync<ResourceNotFoundException>(() => intruderService.ApproveAsync(
            campaign.Id,
            new IcpApproveRequest(proposal.ProposalId, proposal.ProposalVersion, Profile()),
            CancellationToken.None));
        Assert.Equal(1, await db.IcpProposals.CountAsync());
    }

    [Fact]
    public async Task ProposalFromAnotherCampaignOfTheSameUserIsNotFound()
    {
        await using var db = NewDb();
        var user = Guid.NewGuid();
        var first = await SeedCampaignAsync(db, user);
        var second = await SeedCampaignAsync(db, user);
        var service = IcpFor(db, user);
        var proposal = await service.ProposeAsync(first.Id, Manual, CancellationToken.None);

        await Assert.ThrowsAsync<ResourceNotFoundException>(
            () => service.GetProposalAsync(second.Id, proposal.ProposalId, CancellationToken.None));
    }
}
