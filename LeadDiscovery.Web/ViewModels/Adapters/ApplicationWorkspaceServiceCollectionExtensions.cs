using LeadDiscovery.Web.ViewModels.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace LeadDiscovery.Web.ViewModels.Adapters;

public static class ApplicationWorkspaceServiceCollectionExtensions
{
    /// <summary>
    /// Arayüz veri kaynağını GERÇEK Application servisleri olarak kaydeder (INTEG-02; <c>AddDemoWorkspace</c> yerine).
    /// Servisler istek kapsamlıdır (kiracı kimliği <c>ICurrentUser</c>'dan gelir), bu yüzden kaynak ve sunum sınıfları
    /// <b>scoped</b> kaydedilir. JSON ayarları uygulamanın MVC ayarlarıdır (API ile aynı tel biçimi).
    /// <paramref name="keepDemoMarkers"/> true iken (varsayılan) DEMO bandı ve "(örnek)" etiketleri, AI ve aday kaynakları
    /// mock olduğu sürece kalır (ikisi de gerçekse, yani OpenAI ve arama anahtarları tanımlıysa, kalkar); kayıt başına <c>isMock</c> rozetleri bundan bağımsız olarak Backend verisinden gelir.
    /// </summary>
    public static IServiceCollection AddApplicationWorkspace(this IServiceCollection services, bool keepDemoMarkers = true)
    {
        services.AddScoped<IWorkspaceDataSource>(sp => new ApplicationWorkspaceDataSource(
            sp.GetRequiredService<Application.Products.IProductService>(),
            sp.GetRequiredService<Application.Campaigns.ICampaignService>(),
            sp.GetRequiredService<Application.Icp.IIcpService>(),
            sp.GetRequiredService<Application.Leads.ILeadService>(),
            sp.GetRequiredService<Application.Research.IResearchJobService>(),
            sp.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions,
            // DEMO markers stay until the LLM AND the candidate sources are both real (LiveDataStatus); unknown = demo.
            keepDemoMarkers && (sp.GetService<LeadDiscovery.Infrastructure.LiveDataStatus>()?.IsDemo ?? true)));
        services.AddScoped<IDemoMode>(sp => new DataSourceDemoMode(sp.GetRequiredService<IWorkspaceDataSource>()));
        services.AddScoped<WorkspacePresenter>();
        return services;
    }
}
