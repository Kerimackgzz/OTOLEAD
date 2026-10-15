using LeadDiscovery.Web.ViewModels.Leads;

namespace LeadDiscovery.Tests.Frontend;

public class LeadQueryViewModelTests
{
    [Fact]
    public void Normalize_clamps_swaps_and_drops_unknown_contract_values()
    {
        var query = new LeadQueryViewModel
        {
            MinScore = 90,
            MaxScore = -5,
            Category = ["Hot", "Nope", "Hot", "Cold"],
            Platform = [" Reddit ", "Unknown", "Reddit"],
            PrefilterDecision = "Maybe",
            Sort = "drop table",
            Page = -3,
            Q = "  " + new string('x', 250) + "  "
        }.Normalize();

        Assert.Equal((0, 90), (query.MinScore, query.MaxScore));
        Assert.Equal(["Hot", "Cold"], query.Category);
        Assert.Equal(["Reddit"], query.Platform);
        Assert.Null(query.PrefilterDecision);
        Assert.Equal("score_desc", query.Sort);
        Assert.Equal(1, query.Page);
        Assert.Equal(200, query.Q!.Length);
    }

    [Fact]
    public void Defaults_apply_no_score_filter_so_unscored_leads_are_not_hidden()
    {
        var query = new LeadQueryViewModel { Q = "   " }.Normalize();

        Assert.Null(query.MinScore);
        Assert.Null(query.MaxScore);
        Assert.Null(query.Q);
        Assert.False(query.HasActiveFilters);
        Assert.Equal("/campaigns/x/leads", query.ToUrl("/campaigns/x/leads"));
    }

    [Fact]
    public void Active_filter_count_counts_each_group_once()
    {
        var query = new LeadQueryViewModel
        {
            MinScore = 10,
            MaxScore = 90,
            Category = ["Hot", "Warm"],
            Platform = ["Reddit"],
            Q = "kart",
            PrefilterDecision = "NeedsReview"
        }.Normalize();

        Assert.Equal(5, query.ActiveFilterCount);
    }

    [Fact]
    public void Url_serializes_stable_v1_filter_names_and_escaping()
    {
        var query = new LeadQueryViewModel
        {
            MinScore = 40,
            MaxScore = 80,
            Category = ["Hot", "Warm"],
            Platform = ["Reddit"],
            Q = "döviz & kart",
            PrefilterDecision = "NeedsReview",
            Sort = "score_asc"
        }.Normalize();

        Assert.Equal(
            "/p?minScore=40&maxScore=80&category=Hot&category=Warm&platform=Reddit&q=d%C3%B6viz%20%26%20kart&prefilterDecision=NeedsReview&sort=score_asc&page=2&selected=f0",
            query.ToUrl("/p", page: 2, selected: "f0"));
    }

    [Fact]
    public void Clearing_filters_keeps_sort_and_query_maps_every_v1_field()
    {
        var model = new LeadQueryViewModel
        {
            MinScore = 5,
            MaxScore = 95,
            Category = ["Hot"],
            Platform = ["Mock"],
            Industry = ["Finans"],
            Location = ["Londra"],
            Q = "kart",
            PrefilterDecision = "Included",
            Sort = "date_desc",
            Page = 3,
            DemoState = "slow"
        }.Normalize();

        var query = model.ToQuery(pageSize: 7);
        Assert.Equal((5, 95, "kart", "Included", "date_desc", 3, 7, "slow"),
            (query.MinScore, query.MaxScore, query.Q, query.PrefilterDecision, query.Sort, query.Page, query.PageSize, query.DemoState));
        Assert.Equal(["Hot"], query.Category);
        Assert.Equal(["Londra"], query.Location);
        Assert.Equal("/p?sort=date_desc&demoState=slow", model.ToUrl("/p", clearFilters: true));
    }
}
