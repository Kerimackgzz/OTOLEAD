using LeadDiscovery.Web.ViewModels.Adapters.Demo;
using LeadDiscovery.Web.ViewModels.Common;

namespace LeadDiscovery.Web.ViewModels.Adapters;

public static class WorkspaceServiceCollectionExtensions
{
    /// <summary>
    /// Arayüz veri kaynağını DEMO (bellek içi, fixture tabanlı) olarak kaydeder.
    /// INTEG-02'de bu çağrı, gerçek API'ye bağlanan <see cref="IWorkspaceDataSource"/> uygulamasıyla değiştirilir.
    /// </summary>
    public static IServiceCollection AddDemoWorkspace(this IServiceCollection services)
    {
        services.AddSingleton<IWorkspaceDataSource>(sp =>
        {
            var env = sp.GetRequiredService<IWebHostEnvironment>();
            var file = env.ContentRootFileProvider.GetFileInfo(DemoWorkspaceDataSource.FixturePath);
            if (!file.Exists)
                throw new FileNotFoundException("Demo fixture bulunamadı.", DemoWorkspaceDataSource.FixturePath);

            using var stream = file.CreateReadStream();
            return new DemoWorkspaceDataSource(stream);
        });
        services.AddSingleton<IDemoMode>(sp => new DataSourceDemoMode(sp.GetRequiredService<IWorkspaceDataSource>()));
        services.AddScoped<WorkspacePresenter>();
        return services;
    }
}

/// <summary>DEMO bandı, veri kaynağının kendi bayrağını izler: kaynak değişince (gerçek API) bant kendiliğinden kalkar.</summary>
internal sealed class DataSourceDemoMode : IDemoMode
{
    private readonly IWorkspaceDataSource _source;
    public DataSourceDemoMode(IWorkspaceDataSource source) => _source = source;
    public bool IsDemo => _source.IsDemo;
}
