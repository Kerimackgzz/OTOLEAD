using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Campaigns;
using LeadDiscovery.Web.ViewModels.Icp;

namespace LeadDiscovery.Tests.Frontend;

public class WorkspacePresenterTests
{
    private static WorkspacePresenter NewPresenter() => new(TestSupport.NewDemoSource());

    // ---- Kampanya listesi, ürün ve ICP ----

    [Fact]
    public async Task Campaign_list_is_labelled_demo_and_uses_turkish_labels()
    {
        var list = await NewPresenter().CampaignListAsync();

        Assert.True(list.IsDemo);
        Assert.Equal(2, list.Campaigns.Count);
        var fintech = list.Campaigns.Single(c => c.Id == "cmp-demo-fintech");
        Assert.Equal(("Bireysel (B2C)", "Sonuçlar hazır", 12, "22 Eyl 2026"), (fintech.SalesModelLabel, fintech.StatusLabel, fintech.LeadCount, fintech.CreatedText));
        Assert.Equal("ICP taslağı", list.Campaigns.Single(c => c.Id == "cmp-demo-b2b").StatusLabel);
    }

    [Fact]
    public async Task Create_and_review_icp_flow_through_the_presenter()
    {
        var presenter = NewPresenter();
        var id = await presenter.CreateCampaignAsync(new ProductFormViewModel
        {
            Name = "Akış Testi",
            Description = "d",
            SalesModel = "B2B",
            Country = "Almanya",
            TargetIndustries = "SaaS"
        });

        var review = (await presenter.IcpReviewAsync(id))!;

        Assert.False(review.IsApproved);
        Assert.True(review.IsMock);
        Assert.False(review.IsManual);
        Assert.Equal(9, review.Sections.Count);
        Assert.Equal("Almanya", review.Sections.Single(s => s.Definition.Key == "Countries").Value);
        Assert.Equal(new[] { "Almanya" }, review.Sections.Single(s => s.Definition.Key == "Countries").Suggested);
        Assert.Contains(review.InputHints, h => h.Contains("Fiyat aralığı"));
        Assert.DoesNotContain(review.InputHints, h => h.Contains("Hedef ülke"));     // ülke girildi

        var input = new IcpApprovalInput { ProposalId = review.ProposalId, Industries = "SaaS\nFintech", Countries = "Almanya" };
        Assert.Equal(1, await presenter.ApproveIcpAsync(id, input));

        var approved = (await presenter.IcpReviewAsync(id))!;
        Assert.True(approved.IsApproved);
        Assert.Equal(1, approved.Revision);
        Assert.Equal("SaaS\nFintech", approved.Sections.Single(s => s.Definition.Key == "Industries").Value);
        Assert.True(approved.AddedCount >= 1);          // Fintech eklendi
        Assert.True(approved.RemovedCount >= 1);        // şablon anahtar kelimeleri/unvanlar çıkarıldı
    }

    [Fact]
    public async Task Review_keeps_the_users_unsaved_edits_when_validation_failed()
    {
        var presenter = NewPresenter();
        var edited = new IcpApprovalInput { ProposalId = "icp-demo-1", Industries = "yarım kalan\nedit" };

        var review = (await presenter.IcpReviewAsync("cmp-demo-fintech", edited))!;

        Assert.Equal("yarım kalan\nedit", review.Sections.Single(s => s.Definition.Key == "Industries").Value);
        Assert.Equal("", review.Sections.Single(s => s.Definition.Key == "Countries").Value);   // gönderilmeyen alan boş
    }

    [Fact]
    public async Task Approving_with_a_stale_proposal_id_returns_null_instead_of_throwing()
    {
        Assert.Null(await NewPresenter().ApproveIcpAsync("cmp-demo-fintech", new IcpApprovalInput { ProposalId = "eski", Industries = "x" }));
        Assert.Null(await NewPresenter().ApproveIcpAsync("nope", new IcpApprovalInput { ProposalId = "eski", Industries = "x" }));
    }

    [Fact]
    public async Task Unknown_campaign_returns_null_for_icp_and_product()
    {
        var presenter = NewPresenter();

        Assert.Null(await presenter.IcpReviewAsync("nope"));
        Assert.Null(await presenter.ProductFormAsync("nope"));
        Assert.Null(await presenter.CampaignNameAsync("nope"));
    }

    [Fact]
    public async Task Approved_fintech_icp_marks_the_users_addition_and_baseline_suggestions()
    {
        var review = (await NewPresenter().IcpReviewAsync("cmp-demo-fintech"))!;
        var negatives = review.Sections.Single(s => s.Definition.Key == "NegativeKeywords");

        Assert.True(review.IsApproved);
        Assert.Contains("reklam", negatives.Value.Split('\n'));              // kullanıcının eklediği
        Assert.DoesNotContain("reklam", negatives.Suggested);                // öneride yoktu
        Assert.Equal((1, 0), (review.AddedCount, review.RemovedCount));
    }

    [Fact]
    public void Input_hints_are_local_rules_that_list_only_missing_things()
    {
        var full = new ProductInputDto(null, "A", "B", "problem", "İngiltere", null, 1, 2, "GBP", "B2C", null, new[] { "X" });
        var bare = new ProductInputDto(null, "A", "B", null, null, null, null, null, null, "B2C", null);

        Assert.Empty(WorkspaceMapper.InputHints(full));
        Assert.Equal(4, WorkspaceMapper.InputHints(bare).Count);
    }
}
