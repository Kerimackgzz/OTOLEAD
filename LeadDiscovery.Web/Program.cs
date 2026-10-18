using System.Text.Json;
using System.Text.Json.Serialization;
using LeadDiscovery.Application.Abstractions.Authentication;
using LeadDiscovery.Application.Campaigns;
using LeadDiscovery.Application.Icp;
using LeadDiscovery.Application.Leads;
using LeadDiscovery.Application.Products;
using LeadDiscovery.Application.Research;
using LeadDiscovery.Infrastructure;
using LeadDiscovery.Web.Authentication;
using LeadDiscovery.Web.Errors;
using LeadDiscovery.Web.Security;
using LeadDiscovery.Web.Workers;
using LeadDiscovery.Web.ViewModels.Common;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ICampaignService, CampaignService>();
builder.Services.AddScoped<IIcpService, IcpService>();
builder.Services.AddScoped<IResearchJobService, ResearchJobService>();
builder.Services.AddScoped<ILeadService, LeadService>();
builder.Services.AddScoped<BackgroundUserContext>();
builder.Services.AddScoped<IResearchJobRunner, ResearchJobRunner>();
// Analysis goes through the AI port (mock today); candidates without an approved ICP stay unanalysed (v1 11.1).
builder.Services.AddScoped<ILeadAnalyzer, LeadAnalysisServiceAnalyzer>();
builder.Services.Configure<ResearchJobWorkerOptions>(builder.Configuration.GetSection("ResearchJobs:Worker"));
builder.Services.AddSingleton<ResearchJobWorker>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<ResearchJobWorker>());
builder.Services.AddFrontendShell();
builder.Services.AddScoped<ApiAntiforgeryFilter>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");
builder.Services
    .AddControllersWithViews(options => options.Filters.AddService<ApiAntiforgeryFilter>())
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        options.JsonSerializerOptions.RespectRequiredConstructorParameters = true;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
builder.Services.Configure<Microsoft.AspNetCore.Mvc.ApiBehaviorOptions>(options =>
    options.InvalidModelStateResponseFactory = ApiModelState.CreateResponse);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.ConfigureApplicationCookie(ApiAwareCookieRedirects.Configure);
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build());

var app = builder.Build();

app.UseExceptionHandler();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStatusCodePages(ApiStatusCodePages.WriteAsync);
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Static assets must stay reachable before sign-in: the login/register pages load their CSS and scripts.
app.MapStaticAssets().AllowAnonymous();
app.MapGet("/health", () => Results.Ok(new { status = "healthy" }))
    .AllowAnonymous();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program;
