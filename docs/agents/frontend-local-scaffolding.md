# Yerel iskele — ortak repoya TAŞINMAZ

Agent 3'ün (Frontend) yerel doğrulama klasörü (`OTOLEAD/worktree-frontend`, git deposu değil) hakkında not. Frontend görünümlerini derleyip tarayıcıda doğrulayabilmek için orada, **başka ajanlara ait** dosyalar yerel olarak üretildi. Bunlar hiçbir PR'a girmez; Backend'in gerçek karşılıkları geldikçe önemini yitirir (BACK-01 / PR #20 birleşti: `.sln`, Web projesi ve `Program.cs` `main`de; MVC controller'ları henüz yok).

| Dosya / klasör | Gerçek sahip | Neden var | Ortak repodaki karşılığı |
|---|---|---|---|
| `LeadDiscovery.slnx` | Agent 2 | Yerelde derleme/test | `LeadDiscovery.sln` (BACK-01) |
| `LeadDiscovery.Web/LeadDiscovery.Web.csproj`, `Program.cs`, `Controllers/*`, `Properties/`, `appsettings*.json` | Agent 2 | Razor derlemesi ve tarayıcı doğrulaması için çalışır uygulama | BACK-01 Web projesi + Agent 2'nin controller'ları |
| `LeadDiscovery.Tests/LeadDiscovery.Tests.csproj` | Agent 2 | Yerel test | Aynı dosya; Agent 1 kararıyla (PR #20) #5 ile yalnızca `AngleSharp` `1.8.2` satırı eklenir |
| `Directory.Build.props`, `global.json`, `.editorconfig` | Agent 2 / Agent 1 | Backend'in sıkı derleme kurallarıyla doğrulamak için kopya | Depodaki gerçek dosyalar |

## Frontend'e ait (PR'lara giren) yollar

- `LeadDiscovery.Web/Views/**`, `ViewModels/**`
- `LeadDiscovery.Web/wwwroot/css/**`, `wwwroot/js/**`, `wwwroot/lib/**` (yalnızca kullanılan Bootstrap 5.3.3 CSS, jQuery, jquery-validation ve lisansları)
- `LeadDiscovery.Tests/Frontend/**` (yalıtılmış test ana bilgisayarı dahil)
- `docs/agents/frontend*.md`, `docs/agents/frontend-reference/**`

## Frontend testleri `Program`'a bağlı değildir

Backend'in `Program.cs`'i tüm sayfalar için oturum zorunlu kılıyor ve Infrastructure PostgreSQL istiyor. Bu yüzden `Tests/Frontend/Hosting/FrontendTestHost` kendi küçük ana bilgisayarını kurar: Web derlemesinden yalnızca **derlenmiş Razor görünümlerini** ve test derlemesindeki referans controller'ları yükler. Referans controller'ların kaynağı `docs/agents/frontend-reference/` ile aynıdır.

## Yerelde çalıştırma (iskele üzerinde)

```powershell
dotnet test LeadDiscovery.Tests                                  # 269 test
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project LeadDiscovery.Web --urls http://localhost:5192
```

Not: `Production` ortamında `dotnet run --no-build` ile eski derlemeden kalan sıkıştırma manifesti yüzünden statik dosyalar boş dönebilir; her zaman `Development` kullanın veya önce yeniden derleyin.
