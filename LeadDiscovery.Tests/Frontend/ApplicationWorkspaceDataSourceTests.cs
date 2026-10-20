using System.Text.Json;
using System.Text.Json.Serialization;
using LeadDiscovery.Application.Abstractions.AI.Analysis;
using LeadDiscovery.Application.Abstractions.AI.Sources;
using LeadDiscovery.Application.Campaigns;
using LeadDiscovery.Application.Common;
using LeadDiscovery.Application.Common.Exceptions;
using LeadDiscovery.Application.Icp;
using LeadDiscovery.Application.Leads;
using LeadDiscovery.Application.Products;
using LeadDiscovery.Application.Research;
using LeadDiscovery.Domain.Campaigns;
using LeadDiscovery.Domain.Products;
using LeadDiscovery.Web.ViewModels.Adapters;
using LeadDiscovery.Web.ViewModels.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using AppLeadCategory = LeadDiscovery.Application.Leads.LeadCategory;

namespace LeadDiscovery.Tests.Frontend;

/// <summary>
/// INTEG-02: gerçek (süreç içi) Application adaptörü. Sahte servisler Application kayıtlarını döner; adaptör bunları v1 sözleşme
/// DTO'larına çevirir. Sözleşme kayarsa (alan adı, enum) dönüşüm düşer — sessiz yanlış gösterim olmaz.
/// </summary>
public sealed class ApplicationWorkspaceDataSourceTests
{
    private static readonly Guid CampaignId = Guid.Parse("c0a00000-0000-4000-8000-0000000000aa");
    private static readonly Guid ProductId = Guid.Parse("d0a00000-0000-4000-8000-0000000000aa");
    private static readonly Guid ProposalId = Guid.Parse("e0a00000-0000-4000-8000-0000000000aa");
    private static readonly Guid LeadId = Guid.Parse("f0a00000-0000-4000-8000-0000000000aa");
    private static readonly DateTimeOffset Now = new(2026, 10, 18, 9, 0, 0, TimeSpan.Zero);

    /// <summary><c>Program.cs</c> ile aynı JSON ayarları.</summary>
    internal static JsonSerializerOptions AppJson()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            RespectRequiredConstructorParameters = true
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    private static CampaignResponse Campaign() => new(
        CampaignId, "Kampanya", "Açıklama", CampaignStatus.Draft, new ProductSummary(ProductId, "Ürün", SalesModel.B2B, "GB"),
        IcpStatusSummary.Approved, 3, true, Now, Now);

    private static ProductResponse Product() => new(
        ProductId, "Ürün", "Açıklama", "Problem", "GB", "Londra", 10m, 20m, "GBP", SalesModel.B2B, ["SaaS"], "Not", Now, Now);

    private static NormalizedIcpProfile Profile() => new(
        ["Segment"], ["GB"], ["SaaS"], [], ["51-200"], ["CTO"], [], ["pozitif"], ["negatif"], [SourceType.Reddit, SourceType.Mock], ["sinyal"]);

    private static CandidateResponse Candidate() => new(
        LeadId, SourceType.Mock, "https://demo.invalid/p/1", "Aday", "Şirket", "CTO", "Londra, GB", "SaaS", "51-200", ["sinyal"], Now, true);

    private static CampaignLeadDetailResponse Detail(bool analysed) => new(
        CampaignId, Candidate(), new PrefilterResponse(PrefilterDecision.Included, null),
        analysed
            ? new LeadAnalysisResponse(
                [new AnalysisMetric { Criterion = AnalysisCriterion.PurchaseIntent, Value = 80, EvidenceIds = ["ev-1"], Summary = "Niyet" },
                 new AnalysisMetric { Criterion = AnalysisCriterion.DecisionAuthority, Value = null, EvidenceIds = [], Summary = null }],
                [new AnalysisNeedSignal { Summary = "İhtiyaç", EvidenceIds = ["ev-1"] }],
                [new AnalysisEvidence { Id = "ev-1", SourceType = SourceType.Mock, SourceUrl = null, Summary = "Kanıt", ObservedAt = Now }],
                ["Belirsiz"], ["Uygun"], ["Eksik"], [], "Özet metni", "deterministic-mock", "mock-analysis-v1", "lead-analysis-v1", Now, true)
            : null,
        analysed
            ? new LeadScoreResponse(71, AppLeadCategory.Warm, 70,
                [new ScoreBreakdownResponse(AnalysisCriterion.PurchaseIntent, 80, 1m, 80m),
                 new ScoreBreakdownResponse(AnalysisCriterion.DecisionAuthority, null, 0m, null)], "b2b-v1")
            : null);

    private sealed class Fakes : IProductService, ICampaignService, IIcpService, ILeadService, IResearchJobService
    {
        public Exception? Fault { get; set; }
        public ProductWriteRequest? LastProduct { get; private set; }
        public IcpApproveRequest? LastApprove { get; private set; }
        public IcpProposeRequest? LastPropose { get; private set; }
        public CampaignLeadFilter? LastFilter { get; private set; }
        public bool Analysed { get; set; } = true;

        private Task<T> Run<T>(T value) => Fault is null ? Task.FromResult(value) : Task.FromException<T>(Fault);

        public Task<PageEnvelope<ProductResponse>> ListAsync(int page, int pageSize, CancellationToken cancellationToken) =>
            Run(new PageEnvelope<ProductResponse>([Product()], page, pageSize, 1));

        Task<PageEnvelope<CampaignResponse>> ICampaignService.ListAsync(int page, int pageSize, CancellationToken cancellationToken) =>
            Run(new PageEnvelope<CampaignResponse>([Campaign()], page, pageSize, 1));

        Task<ProductResponse> IProductService.GetAsync(Guid id, CancellationToken cancellationToken) => Run(Product());

        Task<CampaignResponse> ICampaignService.GetAsync(Guid id, CancellationToken cancellationToken) => Run(Campaign());

        public Task<ProductResponse> CreateAsync(ProductWriteRequest request, CancellationToken cancellationToken)
        {
            LastProduct = request;
            return Run(Product());
        }

        public Task<ProductResponse> UpdateAsync(Guid id, ProductWriteRequest request, CancellationToken cancellationToken)
        {
            LastProduct = request;
            return Run(Product());
        }

        public Task<CampaignResponse> CreateAsync(CampaignCreateRequest request, CancellationToken cancellationToken) => Run(Campaign());

        public Task<CampaignResponse> UpdateAsync(Guid id, CampaignUpdateRequest request, CancellationToken cancellationToken) => Run(Campaign());

        public Task DeleteAsync(Guid id, CancellationToken cancellationToken) => Run(true);

        public Task<IcpProposalResponse> ProposeAsync(Guid campaignId, IcpProposeRequest request, CancellationToken cancellationToken)
        {
            LastPropose = request;
            return Run(new IcpProposalResponse(ProposalId, campaignId, "pv_1", 1, "Proposed", IcpProposalMode.Ai, Profile(), "Gerekçe",
                "deterministic-mock", "mock-icp-v1", "icp-v1", true, Now));
        }

        public Task<CurrentIcpResponse> GetCurrentAsync(Guid campaignId, CancellationToken cancellationToken) =>
            Run(new CurrentIcpResponse(campaignId, ProposalId, "pv_1", "iv_1", 2, "Approved", IcpProposalMode.Ai, Profile(), "Gerekçe",
                "deterministic-mock", "mock-icp-v1", "icp-v1", true, Now, Now));

        public Task<IcpProposalResponse> GetProposalAsync(Guid campaignId, Guid proposalId, CancellationToken cancellationToken) =>
            ProposeAsync(campaignId, new IcpProposeRequest(IcpProposalMode.Ai), cancellationToken);

        public Task<ApprovedIcpResponse> ApproveAsync(Guid campaignId, IcpApproveRequest request, CancellationToken cancellationToken)
        {
            LastApprove = request;
            return Run(new ApprovedIcpResponse(campaignId, ProposalId, "pv_1", "iv_1", 2, "Approved", Profile(), true, Now));
        }

        public Task<CampaignLeadPage> ListAsync(Guid campaignId, CampaignLeadFilter filter, CancellationToken cancellationToken)
        {
            LastFilter = filter;
            var item = new LeadListItemResponse(LeadId, Candidate(),
                Analysed ? new LeadScoreSummary(71, AppLeadCategory.Warm, 70) : null,
                Analysed ? "Sinyal" : null, Analysed ? "Özet metni" : null, IntentLevel.Medium, PrefilterDecision.Included, null);
            return Run(new CampaignLeadPage([item], filter.Page, filter.PageSize, 1,
                new LeadFacetsResponse([new FacetValueResponse("Mock", 1)], [new FacetValueResponse("SaaS", 1)], [new FacetValueResponse("Londra, GB", 1)])));
        }

        public Task<CampaignLeadDetailResponse> GetAsync(Guid campaignId, Guid leadId, CancellationToken cancellationToken) => Run(Detail(Analysed));

        public ResearchJobStartRequest? LastResearch { get; private set; }

        public Task<ResearchJobResponse> StartAsync(Guid campaignId, ResearchJobStartRequest request, CancellationToken cancellationToken)
        {
            LastResearch = request;
            return Run(Job(ResearchJobStatus.Queued));
        }

        Task<ResearchJobResponse> IResearchJobService.GetAsync(Guid campaignId, Guid jobId, CancellationToken cancellationToken) =>
            Run(Job(ResearchJobStatus.Blocked, new ResearchJobErrorResponse(ResearchJobErrorCode.SourceUnavailable, false, null, "The requested source is not configured.")));

        private static ResearchJobResponse Job(ResearchJobStatus status, ResearchJobErrorResponse? error = null) =>
            new(Guid.Parse("b0b00000-0000-4000-8000-0000000000aa"), CampaignId, [SourceType.Mock], status, status == ResearchJobStatus.Queued ? 0 : null, error, true, Now, null, null);

        public Task<CampaignLeadDetailResponse> PersistAsync(LeadIngestionRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private static ApplicationWorkspaceDataSource Source(Fakes fakes, bool isDemo = true) =>
        new(fakes, fakes, fakes, fakes, fakes, AppJson(), isDemo);

    [Fact]
    public async Task Campaigns_products_and_icp_convert_to_v1_dtos_with_string_ids_and_enums()
    {
        var source = Source(new Fakes());

        var campaigns = await source.GetCampaignsAsync(1, 100);
        var product = await source.GetProductAsync(ProductId.ToString());
        var icp = await source.GetCurrentIcpAsync(CampaignId.ToString());

        Assert.Equal(CampaignId.ToString(), campaigns.Items.Single().Id);
        Assert.Equal(("Draft", "Approved", true), (campaigns.Items[0].Status, campaigns.Items[0].IcpStatus, campaigns.Items[0].ContainsMockData));
        Assert.Equal(("B2B", "GBP"), (product.SalesModel, product.Currency));
        Assert.True(icp.IsApproved);
        Assert.Equal(("iv_1", "Ai", ProposalId.ToString()), (icp.ProfileVersion, icp.Mode, icp.ProposalId));
        Assert.Equal(new[] { "Reddit", "Mock" }, icp.Profile.PlatformSuggestions);
    }

    [Fact]
    public async Task Requests_cross_the_boundary_with_the_same_wire_names()
    {
        var fakes = new Fakes();
        var source = Source(fakes);

        await source.CreateProductAsync(new ProductWriteDto("Ad", "Açıklama", null, "GB", null, 1m, 2m, "GBP", "B2B", ["SaaS"], null));
        await source.ProposeIcpAsync(CampaignId.ToString(), new IcpProposeRequestDto("Ai", "bağlam"));
        await source.ApproveIcpAsync(CampaignId.ToString(), new ApproveIcpRequestDto(
            ProposalId.ToString(), "pv_1",
            new IcpProfileDto(["s"], ["GB"], ["SaaS"], [], [], [], [], [], [], ["Mock"], [])));

        Assert.Equal((SalesModel.B2B, "GBP"), (fakes.LastProduct!.SalesModel, fakes.LastProduct.Currency));
        Assert.Equal((IcpProposalMode.Ai, "bağlam"), (fakes.LastPropose!.Mode, fakes.LastPropose.AdditionalContext));
        Assert.Equal((ProposalId, "pv_1"), (fakes.LastApprove!.ProposalId, fakes.LastApprove.ProposalVersion));
        Assert.Equal(new[] { SourceType.Mock }, fakes.LastApprove.Profile!.PlatformSuggestions);
    }

    [Fact]
    public async Task Lead_page_and_detail_convert_including_snake_case_criteria_null_metrics_and_summary()
    {
        var source = Source(new Fakes());

        var page = await source.GetLeadsAsync(CampaignId.ToString(), new LeadQuery());
        var detail = await source.GetLeadAsync(CampaignId.ToString(), LeadId.ToString());

        Assert.Equal(1, page.TotalCount);
        Assert.Equal(("Warm", 70, "Özet metni"), (page.Items[0].Score!.Category, page.Items[0].Score!.Confidence, page.Items[0].AnalysisSummary));
        Assert.Equal("Mock", page.Facets.Platforms.Single().Value);
        Assert.Equal(new[] { "purchase_intent", "decision_authority" }, detail.Analysis!.Metrics.Select(m => m.Criterion));
        Assert.Null(detail.Analysis.Metrics[1].Value);
        Assert.Null(detail.Score!.Breakdown[1].RawScore);
        Assert.Equal("Özet metni", detail.Analysis.Summary);
        Assert.True(detail.Analysis.IsMock);
        Assert.Equal("Mock", detail.Candidate.SourceType);
    }

    [Fact]
    public async Task Leads_without_an_analysis_keep_score_and_analysis_null_and_nothing_is_invented()
    {
        var source = Source(new Fakes { Analysed = false });

        var page = await source.GetLeadsAsync(CampaignId.ToString(), new LeadQuery());
        var detail = await source.GetLeadAsync(CampaignId.ToString(), LeadId.ToString());

        Assert.Null(page.Items[0].Score);
        Assert.Null(page.Items[0].AnalysisSummary);
        Assert.Null(detail.Analysis);
        Assert.Null(detail.Score);
    }

    [Fact]
    public async Task Research_jobs_start_with_string_sources_and_convert_status_and_error_codes()
    {
        var fakes = new Fakes();
        var source = Source(fakes);

        var started = await source.StartResearchAsync(CampaignId.ToString(), new ResearchStartRequestDto(["Mock"]));
        var blocked = await source.GetResearchJobAsync(CampaignId.ToString(), started.Id);

        Assert.Equal(new[] { SourceType.Mock }, fakes.LastResearch!.Sources);
        Assert.Equal(("Queued", 0, true), (started.Status, started.Progress, started.IsMock));
        Assert.Equal(("Blocked", "SourceUnavailable", false), (blocked.Status, blocked.Error!.Code, blocked.Error.Retryable));
        Assert.Null(blocked.Progress);
    }

    [Fact]
    public async Task Lead_query_maps_filters_sort_and_paging_to_the_application_filter()
    {
        var fakes = new Fakes();
        await Source(fakes).GetLeadsAsync(CampaignId.ToString(), new LeadQuery(
            MinScore: 10, MaxScore: 90, Category: ["Hot", "Warm"], Platform: ["Reddit", "Mock"], Industry: ["SaaS"], Location: ["Londra, GB"],
            Q: "kart", PrefilterDecision: "NeedsReview", Sort: "name_asc", Page: 2, PageSize: 20));

        var filter = fakes.LastFilter!;
        Assert.Equal((10, 90, "kart", PrefilterDecision.NeedsReview, "name_asc", 2, 20),
            (filter.MinScore, filter.MaxScore, filter.Query, filter.PrefilterDecision, filter.Sort, filter.Page, filter.PageSize));
        Assert.Equal(new[] { AppLeadCategory.Hot, AppLeadCategory.Warm }, filter.Categories);
        Assert.Equal(new[] { SourceType.Reddit, SourceType.Mock }, filter.Platforms);
    }

    [Fact]
    public async Task Unknown_filter_values_are_a_validation_problem_instead_of_being_dropped()
    {
        var problem = await Assert.ThrowsAsync<ContractProblemException>(() =>
            Source(new Fakes()).GetLeadsAsync(CampaignId.ToString(), new LeadQuery(Category: ["Lukewarm"], Platform: ["Nope"])));

        Assert.Equal(ProblemKind.Validation, problem.Kind);
        Assert.Contains("category", problem.Errors.Keys);
        Assert.Contains("platform", problem.Errors.Keys);
    }

    public static TheoryData<Exception, ProblemKind> ContractFaults() => new()
    {
        { new RequestValidationException(new Dictionary<string, string[]> { ["name"] = ["gizli"] }), ProblemKind.Validation },
        { new ResourceNotFoundException(), ProblemKind.NotFound },
        { new IcpVersionConflictException(), ProblemKind.IcpVersionConflict }
    };

    [Theory]
    [MemberData(nameof(ContractFaults))]
    public async Task Application_exceptions_map_to_the_v1_problem_kinds(Exception fault, ProblemKind expected)
    {
        var problem = await Assert.ThrowsAsync<ContractProblemException>(() =>
            Source(new Fakes { Fault = fault }).GetCampaignAsync(CampaignId.ToString()));

        Assert.Equal(expected, problem.Kind);
    }

    public static TheoryData<Exception> UnavailableFaults() => new()
    {
        new ServiceUnavailableException("SQL-GIZLI-AYRINTI"),
        new PersistenceConflictException(),
        new InvalidOperationException("SQL-GIZLI-AYRINTI")
    };

    [Theory]
    [MemberData(nameof(UnavailableFaults))]
    public async Task Service_failures_become_a_safe_unavailable_error_without_leaking_the_message(Exception fault)
    {
        var error = await Assert.ThrowsAsync<DataSourceUnavailableException>(() =>
            Source(new Fakes { Fault = fault }).GetLeadsAsync(CampaignId.ToString(), new LeadQuery()));

        Assert.DoesNotContain("SQL-GIZLI", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Opaque_non_guid_ids_behave_like_missing_resources()
    {
        var source = Source(new Fakes());

        foreach (var call in new Func<Task>[]
                 {
                     () => source.GetCampaignAsync("cmp-demo"),
                     () => source.GetProductAsync("x"),
                     () => source.GetLeadAsync(CampaignId.ToString(), "../etc")
                 })
        {
            var problem = await Assert.ThrowsAsync<ContractProblemException>(call);
            Assert.Equal(ProblemKind.NotFound, problem.Kind);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Registration_is_scoped_and_the_demo_markers_follow_the_option(bool keepDemoMarkers)
    {
        var fakes = new Fakes();
        var services = new ServiceCollection();
        services.AddSingleton<IProductService>(fakes);
        services.AddSingleton<ICampaignService>(fakes);
        services.AddSingleton<IIcpService>(fakes);
        services.AddSingleton<ILeadService>(fakes);
        services.AddSingleton<IResearchJobService>(fakes);
        services.AddFrontendShell();
        services.Configure<JsonOptions>(options =>
        {
            options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        });
        services.AddApplicationWorkspace(keepDemoMarkers);

        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = false });
        await using var scope = provider.CreateAsyncScope();

        var presenter = scope.ServiceProvider.GetRequiredService<WorkspacePresenter>();
        var list = await presenter.CampaignListAsync();

        Assert.Equal(keepDemoMarkers, list.IsDemo);
        Assert.Equal(keepDemoMarkers, scope.ServiceProvider.GetRequiredService<IDemoMode>().IsDemo);
        Assert.Single(list.Campaigns);
        Assert.IsType<ApplicationWorkspaceDataSource>(scope.ServiceProvider.GetRequiredService<IWorkspaceDataSource>());
    }
}
