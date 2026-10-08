using LeadDiscovery.Web.ViewModels.Adapters.Demo;
using LeadDiscovery.Web.ViewModels.Common;

namespace LeadDiscovery.Web.ViewModels.Adapters;

public static class WorkspaceServiceCollectionExtensions
{
    /// <summary>
    /// Arayüz veri kaynağını kaydeder; DEMO bandı kaynağın kendi <see cref="IWorkspaceDataSource.IsDemo"/> bayrağını izler,
    /// yani gerçek bir kaynak <c>IsDemo = false</c> dediğinde bant kendiliğinden kalkar. INTEG-02'de yalnızca bu fabrika,
    /// Application servislerini <b>süreç içinde</b> çağıran uygulamayla değişir (ADR-011: kendi <c>/api/v1</c>'ine <c>HttpClient</c> yok).
    /// </summary>
    public static IServiceCollection AddWorkspaceDataSource(this IServiceCollection services, Func<IServiceProvider, IWorkspaceDataSource> factory)
    {
        services.AddSingleton(factory);
        services.AddSingleton<IDemoMode>(sp => new DataSourceDemoMode(sp.GetRequiredService<IWorkspaceDataSource>()));
        services.AddScoped<WorkspacePresenter>();
        return services;
    }

    /// <summary>
    /// Arayüz veri kaynağını DEMO (bellek içi, v1 şekilli fixture) olarak kaydeder.
    /// INTEG-02'de bu çağrı, gerçek <see cref="IWorkspaceDataSource"/> uygulamasını kaydeden
    /// <see cref="AddWorkspaceDataSource"/> çağrısıyla değiştirilir.
    /// </summary>
    public static IServiceCollection AddDemoWorkspace(this IServiceCollection services) =>
        services.AddWorkspaceDataSource(sp =>
        {
            var env = sp.GetRequiredService<IWebHostEnvironment>();
            var file = env.ContentRootFileProvider.GetFileInfo(DemoWorkspaceDataSource.FixturePath);
            if (!file.Exists)
                throw new FileNotFoundException("Demo fixture bulunamadı.", DemoWorkspaceDataSource.FixturePath);

            using var stream = file.CreateReadStream();
            return new DemoWorkspaceDataSource(stream);
        });
}

/// <summary>DEMO bandı, veri kaynağının kendi bayrağını izler: kaynak değişince (gerçek API) bant kendiliğinden kalkar.</summary>
internal sealed class DataSourceDemoMode : IDemoMode
{
    private readonly IWorkspaceDataSource _source;

    public DataSourceDemoMode(IWorkspaceDataSource source) => _source = source;

    public bool IsDemo => _source.IsDemo;
}
