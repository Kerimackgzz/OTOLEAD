using LeadDiscovery.Web.ViewModels.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LeadDiscovery.Tests.Frontend.Hosting;

/// <summary>
/// Frontend sayfalarını gerçek Razor hattından geçiren küçük, yalıtılmış test ana bilgisayarı.
/// Web projesinin <c>Program</c>'ına bağlanmaz (o, kimlik doğrulamayı zorunlu kılar ve PostgreSQL ister);
/// yalnızca <b>derlenmiş görünümleri</b> (Web derlemesinden) ve bu test derlemesindeki referans controller'ları yükler.
/// Böylece frontend testleri Backend'in controller/DI değişikliklerinden bağımsız kalır.
/// </summary>
internal sealed class FrontendTestHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private FrontendTestHost(WebApplication app) => _app = app;

    public static async Task<FrontendTestHost> StartAsync(
        Action<IServiceCollection>? configure = null,
        Action<WebApplication>? configureApp = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(FrontendTestHost).Assembly.GetName().Name,   // test controller'ları otomatik bulunur
            ContentRootPath = TestSupport.WebProjectDirectory,
            WebRootPath = TestSupport.WebFile("wwwroot"),
            EnvironmentName = Environments.Development
        });
        builder.WebHost.UseTestServer();

        builder.Services.AddControllersWithViews()
            .ConfigureApplicationPartManager(manager =>
                // Yalnızca derlenmiş Razor görünümleri; Web derlemesindeki gerçek controller'lar yüklenmez.
                manager.ApplicationParts.Add(new CompiledRazorAssemblyPart(typeof(ViewText).Assembly)));

        builder.Services.AddFrontendShell();
        configure?.Invoke(builder.Services);

        var app = builder.Build();
        // Test kimliği gibi hat başı davranışlar (UseRouting'ten önce çalışır).
        configureApp?.Invoke(app);
        // Sunucu Türkçe kültürde çalışsa bile sayfalar doğru davranmalı (ondalık, tarih, arama): istek kültürü tr-TR.
        app.UseRequestLocalization(new RequestLocalizationOptions().SetDefaultCulture("tr-TR"));
        app.UseStatusCodePagesWithReExecute("/error/{0}");
        app.UseRouting();
        app.MapControllers();
        await app.StartAsync();
        return new FrontendTestHost(app);
    }

    /// <summary>Çerezleri (TempData, anti-forgery) taşıyan, yönlendirmeleri OTOMATİK TAKİP ETMEYEN istemci.</summary>
    public HttpClient CreateClient()
    {
        var server = _app.GetTestServer();
        var handler = new CookieContainerHandler { InnerHandler = server.CreateHandler() };
        return new HttpClient(handler) { BaseAddress = server.BaseAddress };
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}

/// <summary>Sınıf başına bir ana bilgisayar başlatan xUnit fixture'ı. Alt sınıflar ek servis kaydı yapar.</summary>
public class FrontendHostFixture : IAsyncLifetime
{
    private FrontendTestHost? _host;

    protected virtual void ConfigureServices(IServiceCollection services)
    {
    }

    protected virtual void ConfigureApp(WebApplication app)
    {
    }

    public HttpClient CreateClient() => _host!.CreateClient();

    public async Task InitializeAsync() => _host = await FrontendTestHost.StartAsync(ConfigureServices, ConfigureApp);

    public async Task DisposeAsync()
    {
        if (_host is not null) await _host.DisposeAsync();
    }
}
