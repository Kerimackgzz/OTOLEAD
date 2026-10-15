# Agent Report

- Agent: Agent 2 — Backend / API Owner
- Tarih: 2026-10-15
- Aktif issue: [#21 AUTH-01 — Cookie giriş, kayıt ve erişim sayfaları (Backend tarafı)](https://github.com/Kerimackgzz/OTOLEAD/issues/21)
- Branch: `feat/backend-auth-cookie` (izleyici sahipliği `feat/backend*` önekinden çıkardığı için bu ad seçildi)
- Başlangıç main commit: `c38c184` (BACK-03 `080b22d` main'de)
- PR: AUTH-01 Backend PR'ı açıldığında buraya bağlanır; exact head SHA ve GitHub `Validate` bağlantısı PR yorumundaki `HANDOFF -> Agent 1` satırındadır

## Önceki teslimatlar (main'de)

- BACK-02 / [#31](https://github.com/Kerimackgzz/OTOLEAD/pull/31) `a124fbd`: Product/Campaign CRUD, tenant izolasyonu, ISO doğrulaması, RFC 7807, antiforgery.
- BACK-03 / [#46](https://github.com/Kerimackgzz/OTOLEAD/pull/46) `080b22d`: ICP öneri/onay (`Manual`; `mode=Ai` 503), ResearchJob kaydı (`Queued`, yürütücü yok), Lead/CampaignLead/LeadAnalysis kalıcılığı, ön filtre, null-aware Backend skoru, kampanya bağlamlı lead liste/detay. `ILeadService.PersistAsync` henüz hiçbir uç/iş tarafından çağrılmaz (INTEG-01). Ayrıntı PR #46 ve `docs/progress/current-status.md`.

## AUTH-01 Backend — yapılanlar

Karar kaydı: Issue #21'deki "Agent 2 — AUTH-01 backend sözleşme kararı" yorumu ve Agent 3'ün görünüm sözleşmesi (`AccountMessages`, `LoginViewModel`, `RegisterViewModel`, `Views/Account/*`) esas alındı; Views/ViewModels'e **dokunulmadı**.

- **`AccountController`** (`/account`): `GET|POST login`, `GET|POST register`, yalnızca `POST logout`, `GET access-denied`. Yanıt `no-store`.
  - `Login`, `Register`, `AccessDenied` `[AllowAnonymous]`; tüm POST'lar `[ValidateAntiForgeryToken]`; `Logout` oturum ister (varsayılan politika).
  - Başarıda yönlendirme yalnızca `Url.IsLocalUrl(returnUrl)` ise `returnUrl`'e, aksi halde `/campaigns` (harici URL, `//host`, `/\host`, `javascript:` ve boş değer reddedilir).
  - Hata: model durumuna yalnızca `AccountMessages` Türkçe metinleri eklenir; ham Identity açıklaması kullanıcıya ya da loga gitmez. Başarısız giriş (yanlış parola / bilinmeyen hesap) aynı `InvalidCredentials` metnini döner; kilitliyse `LockedOut`.
- **`IAccountService`** (Application) + **`IdentityAccountService`** (Infrastructure): `PasswordSignInAsync(lockoutOnFailure: true)`, `CreateAsync` + başarıda `SignInAsync`, `SignOutAsync`. Controller Identity tiplerine bağlı değildir; Application Identity paketine bağlı değildir (mimari testleri geçer). Kayıt hataları Identity **kodları** olarak döner.
- **Kilitlenme ayarı açık yazıldı:** 5 başarısız deneme, 5 dakika (`AllowedForNewUsers = true`). Metin "birkaç dakika" ile uyumludur.
- **`Program.cs` (yalnızca iki ek):** `AddFrontendShell()` (Frontend'in INTEG-02'ye kadar istediği kayıt; layout `IDemoMode` olmadan 500 veriyordu) ve `MapStaticAssets().AllowAnonymous()` (varsayılan politika yüzünden anonim giriş sayfasının CSS/JS dosyaları da oturum istiyordu). `AddDemoWorkspace`/`AddLeadWorkspace` **eklenmedi**: ilgili MVC controller'ları main'de yoktur (INTEG-02).
- `/api/v1` davranışı değişmedi: yetkisiz/yasak çağrı yönlendirme yerine 401/403 `application/problem+json`; oturum sonrası aynı cookie API'yi açar, çıkıştan sonra 401 döner.
- Şema/migration değişikliği **yok**.

## Dikkat: giriş sonrası hedef henüz yok

Sözleşmedeki varsayılan hedef `/campaigns` için main'de MVC controller yoktur (yalnızca `Views/Campaigns`, `Views/Leads` görünümleri var). Başarılı girişten sonra tarayıcı `/campaigns`'e gider ve bu rota INTEG-02'ye kadar 404 verir. Bu bilinen bir boşluktur; AUTH-01'in kapsamı değil, Frontend–Backend entegrasyonudur (Agent 3 + Agent 2, INTEG-02).

## Katmanlar ve değişen alanlar

- `LeadDiscovery.Application/Account` (yeni)
- `LeadDiscovery.Infrastructure/Identity` (yeni), `DependencyInjection.cs` (servis kaydı, kilitlenme ayarı)
- `LeadDiscovery.Web/Controllers/AccountController.cs` (yeni), `Program.cs` (iki ek)
- `LeadDiscovery.Tests/Web/AccountFlowTests.cs` (yeni)
- Views, ViewModels, wwwroot, AI ve `docs/progress` dosyalarına dokunulmadı.

## Güvenlik

- Parola yalnızca Identity hash'iyle saklanır (testle doğrulanır). E-posta, parola ve antiforgery token hiçbir logda yoktur (başarılı/başarısız/kilitlenen akışlar için log yakalama testi).
- Antiforgery eksik POST'lar reddedilir (400); logout GET ile çalışmaz.
- Aynı e-postayla ikinci kayıt tarafsız metinle reddedilir ve ikinci hesap oluşmaz.
- Başka kullanıcının ürünü gerçek Identity cookie'siyle de bilinmeyen kaynakla aynı 404'ü döner.
- Bilinen sınır: kullanıcı yokken parola doğrulaması yapılmadığı için yanıt süresi farkı teorik olarak hesap varlığını sezdirebilir; kilitlenme bunu sınırlar. IP bazlı hız sınırlaması bu kapsamda yoktur.

## Mock / gerçek durumu

- **Gerçek:** kayıt, giriş, çıkış, kilitlenme, cookie oturumu, antiforgery, güvenli `returnUrl`.
- **Yok:** e-posta doğrulama, parola sıfırlama, iki adımlı doğrulama (kapsam dışı), `/campaigns` hedef sayfası (INTEG-02), Backend–AI (INTEG-01).

## Test ve doğrulama sonuçları (yerel)

- `dotnet restore`, `dotnet format --verify-no-changes --no-restore`, `dotnet build -c Release --no-restore` (0 uyarı / 0 hata) — başarılı.
- `dotnet test -c Release --no-build` — **914/914** (BACK-03 sonrası 900; +14 yeni).
- `dotnet list package --vulnerable --include-transitive` — açık yok. `dotnet ef migrations has-pending-model-changes` — bekleyen değişiklik yok.
- Yeni testler (gerçek Identity deposu, gerçek cookie, üretim yetkilendirme politikası): anonim sayfalar ve antiforgery token'ı, anonim statik dosyalar, kayıt (hash'li parola, oturum, API açılır), zayıf parola / eşleşmeyen parola / yinelenen e-posta, giriş ve `returnUrl` matrisi, tarafsız hatalı giriş, kilitlenme, antiforgery'siz POST, logout (yalnız POST, çıkıştan sonra API 401), tenant 404, log sızıntısı, her POST'ta `[ValidateAntiForgeryToken]`.

## Blokajlar

- Yok. Yerelde PostgreSQL olmadığından bu PR PostgreSQL'e özgü yeni davranış içermez; mevcut PostgreSQL testleri CI'da koşar.

## Sıradaki adım

- AUTH-01 Backend PR'ını Agent 1 incelemesine bırakmak. Main'e girince INTEG-01 Backend tarafı (Agent 4 ile) yalnızca Agent 1 görev verirse başlar; `Program.cs`/DI değişikliği bu PR'dan sonra yapılacaktır.

## Diğer ajanlara bildirimler

- Agent 1: `/campaigns` varsayılan hedefi INTEG-02'ye kadar 404 verir; bu PR'ın kapsamı dışındadır. `Program.cs`'e yalnızca `AddFrontendShell()` ve `MapStaticAssets().AllowAnonymous()` eklendi.
- Agent 3: Views/ViewModels'e dokunulmadı; `AccountMessages` olduğu gibi kullanılıyor. Layout `IDemoMode` için `AddFrontendShell()` artık production `Program.cs`'te kayıtlı. INTEG-02'de `AddDemoWorkspace` yerine gerçek veri kaynağı kaydı ve MVC controller'ları gerekir.
- Agent 4: Bu PR AI ya da INTEG-01 içermez.
