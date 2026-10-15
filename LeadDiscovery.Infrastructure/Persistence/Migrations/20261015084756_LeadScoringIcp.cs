using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861 // EF Core scaffolds composite key column arrays inline.

namespace LeadDiscovery.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LeadScoringIcp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_Campaigns_Id_OwnerUserId",
                table: "Campaigns",
                columns: new[] { "Id", "OwnerUserId" });

            migrationBuilder.CreateTable(
                name: "IcpProposals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProposalVersion = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    Mode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Segments = table.Column<string[]>(type: "text[]", nullable: false),
                    Countries = table.Column<string[]>(type: "text[]", nullable: false),
                    Industries = table.Column<string[]>(type: "text[]", nullable: false),
                    SubIndustries = table.Column<string[]>(type: "text[]", nullable: false),
                    CompanySizes = table.Column<string[]>(type: "text[]", nullable: false),
                    JobTitles = table.Column<string[]>(type: "text[]", nullable: false),
                    Interests = table.Column<string[]>(type: "text[]", nullable: false),
                    PositiveKeywords = table.Column<string[]>(type: "text[]", nullable: false),
                    NegativeKeywords = table.Column<string[]>(type: "text[]", nullable: false),
                    PlatformSuggestions = table.Column<string[]>(type: "text[]", nullable: false),
                    NeedSignals = table.Column<string[]>(type: "text[]", nullable: false),
                    ReasoningSummary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    Provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PromptVersion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    IsMock = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IcpProposals", x => x.Id);
                    table.UniqueConstraint("AK_IcpProposals_Id_OwnerUserId_CampaignId", x => new { x.Id, x.OwnerUserId, x.CampaignId });
                    table.ForeignKey(
                        name: "FK_IcpProposals_Campaigns_CampaignId_OwnerUserId",
                        columns: x => new { x.CampaignId, x.OwnerUserId },
                        principalTable: "Campaigns",
                        principalColumns: new[] { "Id", "OwnerUserId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Leads",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SourceExternalId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    SourceKey = table.Column<string>(type: "character varying(550)", maxLength: 550, nullable: false),
                    SourceUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    DisplayName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CompanyName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    JobTitle = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Location = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Industry = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CompanySizeBand = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CollectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    IsMock = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Leads", x => x.Id);
                    table.UniqueConstraint("AK_Leads_Id_OwnerUserId", x => new { x.Id, x.OwnerUserId });
                    table.ForeignKey(
                        name: "FK_Leads_AspNetUsers_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ResearchJobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                    Sources = table.Column<string[]>(type: "text[]", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Progress = table.Column<int>(type: "integer", nullable: true),
                    ErrorCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    ErrorRetryable = table.Column<bool>(type: "boolean", nullable: true),
                    ErrorRetryAfter = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ErrorMessage = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsMock = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    FinishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResearchJobs", x => x.Id);
                    table.CheckConstraint("CK_ResearchJobs_Progress", "\"Progress\" IS NULL OR (\"Progress\" >= 0 AND \"Progress\" <= 100)");
                    table.ForeignKey(
                        name: "FK_ResearchJobs_Campaigns_CampaignId_OwnerUserId",
                        columns: x => new { x.CampaignId, x.OwnerUserId },
                        principalTable: "Campaigns",
                        principalColumns: new[] { "Id", "OwnerUserId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IcpApprovals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProposalId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfileVersion = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    Segments = table.Column<string[]>(type: "text[]", nullable: false),
                    Countries = table.Column<string[]>(type: "text[]", nullable: false),
                    Industries = table.Column<string[]>(type: "text[]", nullable: false),
                    SubIndustries = table.Column<string[]>(type: "text[]", nullable: false),
                    CompanySizes = table.Column<string[]>(type: "text[]", nullable: false),
                    JobTitles = table.Column<string[]>(type: "text[]", nullable: false),
                    Interests = table.Column<string[]>(type: "text[]", nullable: false),
                    PositiveKeywords = table.Column<string[]>(type: "text[]", nullable: false),
                    NegativeKeywords = table.Column<string[]>(type: "text[]", nullable: false),
                    PlatformSuggestions = table.Column<string[]>(type: "text[]", nullable: false),
                    NeedSignals = table.Column<string[]>(type: "text[]", nullable: false),
                    IsMock = table.Column<bool>(type: "boolean", nullable: false),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IcpApprovals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IcpApprovals_IcpProposals_ProposalId_OwnerUserId_CampaignId",
                        columns: x => new { x.ProposalId, x.OwnerUserId, x.CampaignId },
                        principalTable: "IcpProposals",
                        principalColumns: new[] { "Id", "OwnerUserId", "CampaignId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CampaignLeads",
                columns: table => new
                {
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                    LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    PrefilterDecision = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ReviewReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignLeads", x => new { x.CampaignId, x.LeadId });
                    table.UniqueConstraint("AK_CampaignLeads_CampaignId_LeadId_OwnerUserId", x => new { x.CampaignId, x.LeadId, x.OwnerUserId });
                    table.ForeignKey(
                        name: "FK_CampaignLeads_Campaigns_CampaignId_OwnerUserId",
                        columns: x => new { x.CampaignId, x.OwnerUserId },
                        principalTable: "Campaigns",
                        principalColumns: new[] { "Id", "OwnerUserId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CampaignLeads_Leads_LeadId_OwnerUserId",
                        columns: x => new { x.LeadId, x.OwnerUserId },
                        principalTable: "Leads",
                        principalColumns: new[] { "Id", "OwnerUserId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LeadSignals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    SourceUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    ObservedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeadSignals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeadSignals_Leads_LeadId",
                        column: x => x.LeadId,
                        principalTable: "Leads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LeadAnalyses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                    LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                    MetricsJson = table.Column<string>(type: "jsonb", nullable: false),
                    NeedSignalsJson = table.Column<string>(type: "jsonb", nullable: false),
                    EvidenceJson = table.Column<string>(type: "jsonb", nullable: false),
                    UncertaintiesJson = table.Column<string>(type: "jsonb", nullable: false),
                    WhyFitJson = table.Column<string>(type: "jsonb", nullable: false),
                    WhyNotHigherJson = table.Column<string>(type: "jsonb", nullable: false),
                    MissingDataJson = table.Column<string>(type: "jsonb", nullable: false),
                    Summary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    Provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PromptVersion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AnalysedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    IsMock = table.Column<bool>(type: "boolean", nullable: false),
                    TotalScore = table.Column<int>(type: "integer", nullable: true),
                    Category = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Confidence = table.Column<int>(type: "integer", nullable: false),
                    BreakdownJson = table.Column<string>(type: "jsonb", nullable: false),
                    WeightVersion = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeadAnalyses", x => x.Id);
                    table.CheckConstraint("CK_LeadAnalyses_CategoryRequiresScore", "(\"TotalScore\" IS NULL) = (\"Category\" IS NULL)");
                    table.CheckConstraint("CK_LeadAnalyses_Confidence", "\"Confidence\" >= 0 AND \"Confidence\" <= 100");
                    table.CheckConstraint("CK_LeadAnalyses_TotalScore", "\"TotalScore\" IS NULL OR (\"TotalScore\" >= 0 AND \"TotalScore\" <= 100)");
                    table.ForeignKey(
                        name: "FK_LeadAnalyses_CampaignLeads_CampaignId_LeadId_OwnerUserId",
                        columns: x => new { x.CampaignId, x.LeadId, x.OwnerUserId },
                        principalTable: "CampaignLeads",
                        principalColumns: new[] { "CampaignId", "LeadId", "OwnerUserId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignLeads_CampaignId_OwnerUserId",
                table: "CampaignLeads",
                columns: new[] { "CampaignId", "OwnerUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignLeads_LeadId_OwnerUserId",
                table: "CampaignLeads",
                columns: new[] { "LeadId", "OwnerUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignLeads_OwnerUserId_CampaignId",
                table: "CampaignLeads",
                columns: new[] { "OwnerUserId", "CampaignId" });

            migrationBuilder.CreateIndex(
                name: "IX_IcpApprovals_CampaignId_Revision",
                table: "IcpApprovals",
                columns: new[] { "CampaignId", "Revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IcpApprovals_ProposalId",
                table: "IcpApprovals",
                column: "ProposalId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IcpApprovals_ProposalId_OwnerUserId_CampaignId",
                table: "IcpApprovals",
                columns: new[] { "ProposalId", "OwnerUserId", "CampaignId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IcpProposals_CampaignId_OwnerUserId",
                table: "IcpProposals",
                columns: new[] { "CampaignId", "OwnerUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_IcpProposals_CampaignId_Revision",
                table: "IcpProposals",
                columns: new[] { "CampaignId", "Revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LeadAnalyses_CampaignId_LeadId",
                table: "LeadAnalyses",
                columns: new[] { "CampaignId", "LeadId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LeadAnalyses_CampaignId_LeadId_OwnerUserId",
                table: "LeadAnalyses",
                columns: new[] { "CampaignId", "LeadId", "OwnerUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LeadAnalyses_CampaignId_TotalScore",
                table: "LeadAnalyses",
                columns: new[] { "CampaignId", "TotalScore" });

            migrationBuilder.CreateIndex(
                name: "IX_Leads_OwnerUserId_SourceKey",
                table: "Leads",
                columns: new[] { "OwnerUserId", "SourceKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LeadSignals_LeadId",
                table: "LeadSignals",
                column: "LeadId");

            migrationBuilder.CreateIndex(
                name: "IX_ResearchJobs_CampaignId_CreatedAt",
                table: "ResearchJobs",
                columns: new[] { "CampaignId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ResearchJobs_CampaignId_OwnerUserId",
                table: "ResearchJobs",
                columns: new[] { "CampaignId", "OwnerUserId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IcpApprovals");

            migrationBuilder.DropTable(
                name: "LeadAnalyses");

            migrationBuilder.DropTable(
                name: "LeadSignals");

            migrationBuilder.DropTable(
                name: "ResearchJobs");

            migrationBuilder.DropTable(
                name: "IcpProposals");

            migrationBuilder.DropTable(
                name: "CampaignLeads");

            migrationBuilder.DropTable(
                name: "Leads");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Campaigns_Id_OwnerUserId",
                table: "Campaigns");
        }
    }
}
