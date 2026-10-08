using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LeadDiscovery.Web.ViewModels.Common;

/// <summary>
/// Arayüzün DEMO bandını ve alt bilgisini açıp kapatan tek kaynak. Layout veri kaynağına değil buna bağlıdır;
/// böylece kabuk (layout/tema/bileşenler) hiçbir veri adaptörüne bağımlı olmaz.
/// </summary>
public interface IDemoMode
{
    /// <summary>true ise veriler örnektir; DEMO bandı görünür.</summary>
    bool IsDemo { get; }
}

/// <summary>Varsayılan: gerçek backend/AI bağlanana kadar her zaman DEMO. Gerçek veri kaynağı bunu açıkça değiştirir.</summary>
internal sealed class AlwaysDemoMode : IDemoMode
{
    public bool IsDemo => true;
}

public static class FrontendShellServiceCollectionExtensions
{
    /// <summary>Kabuğun ihtiyaç duyduğu servisleri kaydeder (varsayılan: DEMO). Veri kaynağı kaydı bunu geçersiz kılabilir.</summary>
    public static IServiceCollection AddFrontendShell(this IServiceCollection services)
    {
        services.TryAddSingleton<IDemoMode, AlwaysDemoMode>();
        return services;
    }
}
