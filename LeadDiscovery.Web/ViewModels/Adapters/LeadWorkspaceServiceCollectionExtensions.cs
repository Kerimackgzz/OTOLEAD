namespace LeadDiscovery.Web.ViewModels.Adapters;

public static class LeadWorkspaceServiceCollectionExtensions
{
    /// <summary>Lead çalışma ekranı sunum katmanını kaydeder. Veri kaynağı kaydı (ör. <c>AddDemoWorkspace</c>) ayrıdır.</summary>
    public static IServiceCollection AddLeadWorkspace(this IServiceCollection services)
    {
        services.AddScoped<LeadWorkspacePresenter>();
        return services;
    }
}
