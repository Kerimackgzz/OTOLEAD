using System.Net;
using System.Text.RegularExpressions;
using LeadDiscovery.Application.Research;
using LeadDiscovery.Infrastructure.Persistence;
using LeadDiscovery.Web.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDiscovery.Tests.Web;

/// <summary>The thin <c>POST /campaigns/{id}/research</c> action behind the "Araştırmayı başlat" button.</summary>
public sealed partial class ResearchStartActionTests
{
    [GeneratedRegex("/campaigns/([0-9a-f-]{36})/icp")]
    private static partial Regex CampaignPattern();

    [GeneratedRegex("name=\"ProposalId\" value=\"([^\"]+)\"")]
    private static partial Regex ProposalIdPattern();

    [GeneratedRegex("name=\"ProposalVersion\" value=\"([^\"]+)\"")]
    private static partial Regex ProposalVersionPattern();

    [Fact]
    public async Task ThePostWithoutAnAntiforgeryTokenIsRejectedAndCreatesNoJob()
    {
        await using var factory = new AuthWebApplicationFactory();
        using var alice = factory.NewClient();
        await PagesFlow.RegisterAsync(alice);
        var campaignId = await CreateCampaignAsync(alice, approve: true);

        using var response = await alice.PostAsync(
            $"/campaigns/{campaignId}/research",
            new FormUrlEncodedContent(new Dictionary<string, string>()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await JobCountAsync(factory));
    }

    [Fact]
    public async Task AnAnonymousPostIsSentToSignInWithoutCreatingAJob()
    {
        await using var factory = new AuthWebApplicationFactory();
        using var alice = factory.NewClient();
        await PagesFlow.RegisterAsync(alice);
        var campaignId = await CreateCampaignAsync(alice, approve: true);
        var token = await PagesFlow.ReadTokenAsync(alice, $"/campaigns/{campaignId}/icp");

        using var anonymous = factory.NewClient();
        using var response = await anonymous.PostAsync(
            $"/campaigns/{campaignId}/research",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(0, await JobCountAsync(factory));
    }

    [Fact]
    public async Task AnotherUsersOrUnknownCampaignIsTheSame404AndCreatesNoJob()
    {
        await using var factory = new AuthWebApplicationFactory();
        using var alice = factory.NewClient();
        await PagesFlow.RegisterAsync(alice);
        var aliceCampaign = await CreateCampaignAsync(alice, approve: true);
        using var bob = factory.NewClient();
        await PagesFlow.RegisterAsync(bob);
        var bobCampaign = await CreateCampaignAsync(bob, approve: true);

        foreach (var campaignId in new[] { aliceCampaign, Guid.NewGuid().ToString() })
        {
            // Bob's own antiforgery token is valid; only the campaign does not belong to him (or does not exist).
            using var response = await PagesFlow.PostAsync(
                bob, $"/campaigns/{campaignId}/research", new(), $"/campaigns/{bobCampaign}/icp");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.DoesNotContain("Virtual cards", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        Assert.Equal(0, await JobCountAsync(factory));
    }

    [Fact]
    public async Task WithoutAnApprovedIcpNoJobIsCreatedAndTheUserSeesTheSafeMessage()
    {
        await using var factory = new AuthWebApplicationFactory();
        using var alice = factory.NewClient();
        await PagesFlow.RegisterAsync(alice);
        var campaignId = await CreateCampaignAsync(alice, approve: false);

        using var response = await PagesFlow.PostAsync(
            alice, $"/campaigns/{campaignId}/research", new(), $"/campaigns/{campaignId}/icp");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.DoesNotContain("job=", response.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(0, await JobCountAsync(factory));
        using var page = await alice.GetAsync($"/campaigns/{campaignId}/leads");
        Assert.Contains(
            "önce ICP kriterlerini onaylayın",
            WebUtility.HtmlDecode(await page.Content.ReadAsStringAsync()),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASuccessfulPostQueuesExactlyOneOwnedJobAndTheWorkerCompletesIt()
    {
        await using var factory = new AuthWebApplicationFactory();
        using var alice = factory.NewClient();
        await PagesFlow.RegisterAsync(alice);
        var campaignId = await CreateCampaignAsync(alice, approve: true);

        using var response = await PagesFlow.PostAsync(
            alice, $"/campaigns/{campaignId}/research", new(), $"/campaigns/{campaignId}/icp");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var job = await db.ResearchJobs.AsNoTracking().SingleAsync();
            Assert.Equal(campaignId, job.CampaignId.ToString());
            Assert.Equal(nameof(ResearchJobStatus.Queued), job.Status);
            Assert.True(job.IsMock);
            Assert.Equal(["Mock"], job.Sources);
            Assert.Equal(
                (await db.Campaigns.AsNoTracking().SingleAsync(campaign => campaign.Id == job.CampaignId)).OwnerUserId,
                job.OwnerUserId);
            Assert.EndsWith($"job={job.Id}", response.Headers.Location?.OriginalString, StringComparison.Ordinal);
        }

        using (var queued = await alice.GetAsync(response.Headers.Location!))
        {
            Assert.Equal(HttpStatusCode.OK, queued.StatusCode);
            Assert.Contains("Araştırma başlatıldı.", WebUtility.HtmlDecode(await queued.Content.ReadAsStringAsync()), StringComparison.Ordinal);
        }

        Assert.True(await factory.Services.GetRequiredService<ResearchJobWorker>().RunOnceAsync(CancellationToken.None));
        using var leads = await alice.GetAsync($"/campaigns/{campaignId}/leads");
        Assert.Contains("demo_", await leads.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    private static async Task<int> JobCountAsync(AuthWebApplicationFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ResearchJobs.CountAsync();
    }

    private static async Task<string> CreateCampaignAsync(HttpClient client, bool approve)
    {
        using var created = await PagesFlow.PostAsync(client, "/campaigns/new", new()
        {
            ["Name"] = "Virtual cards",
            ["Description"] = "Travel-friendly virtual cards without foreign fees",
            ["SalesModel"] = "B2C",
            ["Country"] = "GB",
            ["TargetIndustries"] = "Fintech",
            ["UseIcpProposal"] = "true"
        });
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        var campaignId = CampaignPattern().Match(created.Headers.Location!.OriginalString).Groups[1].Value;
        if (!approve)
            return campaignId;

        string proposalId;
        string proposalVersion;
        using (var review = await client.GetAsync($"/campaigns/{campaignId}/icp"))
        {
            var html = await review.Content.ReadAsStringAsync();
            proposalId = WebUtility.HtmlDecode(ProposalIdPattern().Match(html).Groups[1].Value);
            proposalVersion = WebUtility.HtmlDecode(ProposalVersionPattern().Match(html).Groups[1].Value);
        }

        using var approved = await PagesFlow.PostAsync(client, $"/campaigns/{campaignId}/icp", new()
        {
            ["ProposalId"] = proposalId,
            ["ProposalVersion"] = proposalVersion,
            ["Segments"] = "Everyday card users",
            ["Countries"] = "GB",
            ["Interests"] = "travel",
            ["PositiveKeywords"] = "virtual card",
            ["NeedSignals"] = "foreign transaction fees",
            ["PlatformSuggestions"] = "Mock"
        });
        Assert.Equal(HttpStatusCode.Redirect, approved.StatusCode);
        return campaignId;
    }
}
