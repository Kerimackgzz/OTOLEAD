# Agent Report

- Agent: Agent 2 — Backend / API Owner
- Tarih: 2026-10-18
- Aktif issue: [#14 INTEG-02 / INTEG-03 smoke bulgusu — başlangıçta migration](https://github.com/Kerimackgzz/OTOLEAD/issues/14)
- Branch: `feat/backend-migrate-on-startup`
- Başlangıç main commit: `018b2e3` (INTEG-02 #57/#58 ve INTEG-03 smoke #59/#60 main'de)
- PR: açıldığında buraya bağlanır; exact head SHA ve `Validate` bağlantısı PR yorumundaki `HANDOFF -> Agent 1` satırındadır

## Başlangıçta migration (smoke bulgusu)

- **Ayar:** `Database:MigrateOnStartup`. `appsettings.json`'da `false` (üretim varsayılanı: kendiliğinden şema değiştirmez), `appsettings.Development.json`'da `true` (yerel demo/smoke: temiz bir PostgreSQL ayrı `dotnet ef database update` istemez).
- **`DatabaseMigration.ApplyPendingMigrationsAsync`** (Infrastructure), `Program.cs`'te `Build()` sonrası ve ilk istekten önce çağrılır. EF Core migration sırasında veritabanı kilidi aldığından birden çok örnek aynı anda başlayabilir.
- **Başarısızlıkta host başlamaz.** Fırlatılan hata yalnızca istisna **türünü** taşır; iç istisna eklenmez. Migration sırasında EF/Npgsql günlüklemesi kapalı ayrı bir bağlam kullanılır, çünkü EF'in kendi bağlantı hatası satırı veritabanı adını ve sunucuyu yazar. Sonuç: bağlantı dizesi, kullanıcı, parola, sunucu ve veritabanı adı ne loga ne istisnaya girer (test: ulaşılamaz sunucu + gizli parola).
- **Test:** (a) ayar varsayılanları, (b) başarısız başlangıçta sızıntı yok ve host kalkmaz, (c) CI'da boş bir PostgreSQL veritabanı oluşturulur, ayar `true` iken ilk başlangıç ve ilk istek çalışır, bekleyen migration kalmaz, ikinci başlangıç de çalışır (idempotent), veritabanı silinir. (c) yerelde PostgreSQL olmadığından yalnızca CI'da koşar.
- `HostSmokeTests` varsayılan (Development) ortamda çalıştığından veritabansız ayağa kalkmayı sınadığı için ayarı açıkça `false` yapar.

## Test yalıtımı: aralıklı PostgreSQL kırığı (Issue #14)

- **Belirti:** CI'da `PostgreSqlIntegrationTests...` aralıklı olarak `Npgsql.PostgresException 42P07: relation "Products" already exists` ile kırıldı (koşu 39405835574); aynı kod bir önceki koşuda geçmişti.
- **Neden:** `PostgreSqlMigrationTests`, `PostgreSqlIntegrationTests`, `DatabaseMigrationTests` ve `PagesEndToEndPostgreSqlTests` farklı xUnit koleksiyonlarında **paralel** koşup aynı veritabanını (`ConnectionStrings__DefaultConnection`) aynı anda migrate ediyordu. Önceki `PostgreSqlJobsGroup` koleksiyonu yalnızca iki sınıfı kendi aralarında seri yapıyor, diğerlerini kapsamıyordu.
- **Çözüm (yalnızca test kodu):** `PostgreSqlTestDatabase` her teste benzersiz, atılabilir bir veritabanı (`leaddiscovery_test_<guid>`) açar ve sonunda siler (`DROP DATABASE ... WITH (FORCE)`, yalnızca o veritabanının havuzu temizlenir). Tüm PostgreSQL testleri bunu kullanır; ortak veritabanını migrate eden test kalmadı, bu yüzden `PostgreSqlJobsGroup` koleksiyonu kaldırıldı ve testler paralel koşabilir. Bağlantı dizesi yokken `CreateAsync` `null` döner (yerelde atlanır). Üretim kodu değişmedi.

## Önceki teslimatlar (main'de)

- BACK-02 [#31](https://github.com/Kerimackgzz/OTOLEAD/pull/31): Product/Campaign CRUD, tenant izolasyonu, ISO doğrulaması, RFC 7807, antiforgery.
- BACK-03 [#46](https://github.com/Kerimackgzz/OTOLEAD/pull/46): ICP öneri/onay, ResearchJob kaydı, Lead/CampaignLead/LeadAnalysis kalıcılığı, ön filtre, null-aware Backend skoru, lead liste/detay. O sürümde `mode=Ai` 503 veriyordu, ResearchJob yalnızca `Queued` kalıyordu, `ILeadService.PersistAsync` çağrılmıyordu.
- AUTH-01 Backend [#49](https://github.com/Kerimackgzz/OTOLEAD/pull/49): cookie giriş/kayıt/çıkış, antiforgery, güvenli `returnUrl`.

## INTEG-02 Backend payı — yapılanlar

Agent 3'ün #57 isteği ve Issue #14 görevi uygulandı. Views/ViewModels'e **dokunulmadı**.

- **MVC controller'ları** (`Controllers/`), `docs/agents/frontend-reference/*.txt` referanslarından; ince: yalnızca rota, model bağlama ve sonuç seçimi, tüm kullanım senaryosu `WorkspacePresenter` / `LeadWorkspacePresenter`'dadır (test: controller bağımlılıkları yalnızca presenter'lar ve `IAccountService`).
  - `CampaignsController`: liste, yeni/oluştur, düzenle/güncelle, ICP gözden geçir/onayla. ICP onayında sürüm çakışması `409` durumuyla yeniden gösterilir (düzenlemeler korunur), doğrulama `400` form alanlarına bağlanır.
  - `LeadsController`: `GET /campaigns/{id}/leads` (liste hatasında `503`) ve `GET …/leads/{leadId}/detail` parçası.
  - `HomeController`: `GET /` → `/campaigns`. Anonim ziyaretçi yedek yetkilendirme politikasıyla giriş sayfasına (`ReturnUrl` ile) yönlenir. Giriş sonrası varsayılan hedef `/campaigns` artık var.
  - `SystemController`: `/error` ve `/error/{code}` HTML hata sayfaları (anonim).
  - `[ContractProblems]`: 401 → giriş, 403 → erişim yok, 404 → tek "bulunamadı" sayfası (eksik ve başka kullanıcının kaydı aynı).
- **`Program.cs`:** `AddApplicationWorkspace()` ve `AddLeadWorkspace()` (`AddDemoWorkspace` kullanılmaz; kaynak ve sunum sınıfları scoped, kiracıyı `ICurrentUser` verir). `MapControllerRoute` yerine `MapControllers()` (hepsi öznitelik rotalı).
- **İstisna ve durum kodu boru hattı:** `UseExceptionHandler("/error")` isteğin yolunu işleyiciler çalışmadan önce `/error` yaptığı için `ApiExceptionHandler`'ın `/api/v1` kontrolünü kırıyordu (testler 500 verdi). Bu yüzden iki dal: `/api/v1` için `UseExceptionHandler()` (problem+json), diğerleri için `UseExceptionHandler("/error")`. Sayfa dalında `UseStatusCodePagesWithReExecute("/error/{0}")`; API dalında önceki problem+json sayfaları.
- **Detay parçası ve oturum:** sayfa betiği `fetch` isteklerine `X-Requested-With: fetch` ekler. Çerez işleyicisi artık bu başlığı taşıyan isteklerde (ve `/api/v1`'de) oturum yoksa **401**, yetki yoksa **403** döner; yönlendirme yapmaz, bu yüzden panele giriş sayfası basılmaz.
- **Uçtan uca test** (`PagesFlow`): gerçek Identity çerezi, gerçek sayfalar, süreç içi adaptör, gerçek worker. Akış: anonim `/` → giriş; kayıt; `/` → `/campaigns`; kampanya + ürün formu (mock ICP önerisi); ICP onayı; araştırma işi (API, aynı oturum) → worker; lead sayfası mock adayları, DEMO bandı ve `badge-demo` rozetleriyle gösterir, `SourceKey` yok; detay parçası 200; başka kullanıcı (ICP, lead, düzenle, yabancı ve rastgele kimlik) **404** ve veri yok; çıkış sonrası sayfa yönlenir, `fetch` ve API **401**. Aynı akış bellek içi depoda her zaman, PostgreSQL'de CI'da koşar.
- Şema/migration değişikliği yok.

## Araştırma başlatma eylemi (INTEG-02 dilimi, #62 üzerine)

- `CampaignsController.StartResearch`: `POST /campaigns/{id}/research`, `[ValidateAntiForgeryToken]`. İnce: `WorkspacePresenter.StartResearchAsync(id)` çağırır; `null` (eksik veya başkasının kampanyası) → tek 404 sayfası; başarıda `TempData["Success"]` ile `LeadsController.Index`'e (`job=<id>`) yönlendirir; hatada `TempData["Error"]` (güvenli Türkçe metin, varsa başvuru kodu) ile aynı sayfaya yönlendirir. Agent 3'ün sapması: 409/503 durum kodu taşınmaz (PRG).
- Frontend (`StartResearchAsync`, düğme, durum) PR #62'dedir; bu eylem onun üzerine yığılıdır ve o main'e girmeden tek başına derlenmez. Düğme yalnızca onaylı ICP varken görünür; ICP onaylı değilse Backend'e gidilmez ve iş oluşmaz.
- Testler (`ResearchStartActionTests`): antiforgery'siz 400 ve iş yok; anonim POST oturum ister, iş yok; başkasının/bilinmeyen kampanya 404, iş yok; ICP onaysız → iş yok, güvenli mesaj; başarıda tam bir `Queued` iş (sahip, kampanya, `Mock` kaynak, `isMock`), yönlendirme `job=<id>`, worker tamamlar, lead sayfası mock adayları gösterir. `PagesFlow` artık işi **arayüz düğmesiyle** başlatır (API ile değil).

## Bulgular (Agent 1 / Agent 3'e)

1. **Arayüzde araştırma başlatma yolu yok.** Sayfalar bir `ResearchJob` başlatmaz; lead sayfası ancak iş API ile başlatılırsa dolar. Uçtan uca testte iş API'den başlatılıyor. Kullanıcı için "Araştırmayı başlat" düğmesi (Views, Agent 3) ve ona bağlı ince bir POST eylemi gerekir; eylemi ben eklerim, düğmeyi Agent 3.
2. Anonim kullanıcı bilinmeyen bir adres istediğinde 404 yerine giriş sayfasına yönlenir (yedek yetkilendirme politikası); adresin varlığı sızmaz. Oturumlu kullanıcı HTML 404 sayfası görür.
3. `MockCandidateSource` aday `sourceUrl`'ine fixture kimliğini gömer (`demo.invalid`); kalıcı `SourceKey` biçimi sayfada yok (test).

## INTEG-01 Backend — yapılanlar

Hepsi **DEMO/mock**'tur: canlı LLM veya gerçek platform çağrısı yoktur; sağlayıcı ve kaynak kayıtları açıkça mock'tur.

### 1) ICP `mode=Ai` artık çalışır
- `IcpService`, `IIcpSuggestionService` (Infrastructure/AI) üzerinden öneri üretir; ürün `ProductBrief`'e eşlenir, `additionalContext` veri olarak iletilir.
- Çıktı yine Backend kurallarından geçer (ISO ülke, tekilleştirme, boyut sınırı). Sağlayıcı kimliği, model, `promptVersion` ve `isMock` önerinin kalıcı alanlarına yazılır; ICP onayında `isMock` korunur.
- **Hata:** her `LlmProviderException` (zaman aşımı, kimlik, bütçe, geçersiz yanıt…) ve Backend kurallarına uymayan çıktı tek bir güvenli `503 urn:leaddiscovery:problem:service-unavailable` olur. `llm_*` kodları, ham sağlayıcı/model metni ve doğrulama ayrıntısı yanıta, loga ve istisna metnine girmez; hiçbir öneri kaydedilmez (testlerle doğrulandı).
- Revision, sürüm çatışması ve onay kuralları BACK-03'teki gibidir.

### 2) ResearchJob yürütücüsü
Tasarım (veritabanı kuyruk olarak kullanılır, sınırlı ve yeniden başlatmaya dayanıklı):
- **`ResearchJobWorker`** (`BackgroundService`, Web): `ResearchJobs:Worker` ayarıyla (`Enabled` varsayılan `true`, `PollInterval` 2 sn, `Lease` 10 dk). Tek iterasyon `RunOnceAsync`: sahiplen → sahibi olarak çalıştır → sonucu **yeni scope**'ta kaydet (başarısız bir çalışmadan kalan kirli context son durumu engellemez). Bir worker işleri sırayla çalıştırır.
- **Sahiplenme (`ResearchJobDispatcher`, Infrastructure):** `Status` ve `StartedAt` concurrency token'dır; `Queued -> Running` iyimser karşılaştır-ve-ayarla ile yapılır, birden çok worker aynı işi alamaz. `Running` kalıp `Lease` süresini aşan iş (worker çökmüş) yeniden sahiplenilir; kaybedilmiş lease'ten gelen tamamlama yok sayılır. Bu tek yer kasıtlı olarak kullanıcılar arasıdır ve istek işleme tarafından kullanılmaz.
- **Sahip olarak çalışma:** worker kendi DI scope'unda `BackgroundUserContext.RunAs(ownerId)` çağırır; `CurrentUser` önce bunu okur. İstek scope'ları bunu hiç ayarlamaz, bu yüzden bir HTTP çağıran başka kullanıcı gibi davranamaz.
- **`ResearchJobRunner` (Application):** onaylı ICP'den `CandidateSearchQuery` kurar (pozitif/negatif anahtar kelime, ülke, pozisyon, sektör); her kaynak için `ICandidateSourceProvider` ile `ICandidateSource`'u çözer, imleçle sayfalar ve her adayı `ILeadService.PersistAsync` ile `CampaignLead`'e yazar (idempotent: aynı aday tekrar kayıt üretmez). Sınırlar: sayfa 25, kaynak başına en çok 8 sayfa, iş başına en çok 100 aday.
- **Kaynaklar:** yalnızca `Mock` çalışır (`MockCandidateSource`, `demo.invalid` fixture). LinkedIn, Reddit, CompanyWebsite, IndustryForum, OtherPermitted için katalogdaki `UnavailableCandidateSource` kullanılır; boş başarı yerine tipli hata fırlatır.
- **Durum eşlemesi:** hepsi tamamlanırsa `Completed` (ilerleme 100). Kaynak hataları: yapılandırılmamış → `Blocked/SourceUnavailable`; izin yok → `Blocked/PermissionDenied`; hız sınırı → `Failed/RateLimited` (retryable, `retryAfter`); zaman aşımı → `Failed/Timeout`; geçici → `Failed/TransientProviderFailure`; bozuk aday/imleç → `Failed/InvalidProviderResponse` (retryable değil). Birden çok kaynakta bir kaynak başarısız olsa da diğerleri çalışır ve bulunan lead'ler korunur; iş **ilk hatanın** durumuyla biter (ilerleme ≤ 99). Hata iletileri sabittir (`ResearchJobErrors`); `source_*`/`llm_*` kodu, SourceKey, `sourceExternalId`, imleç ve ham istisna metni yanıta çıkmaz.
- Beklenmeyen istisna worker'da yakalanır, yalnızca **tür adı** loglanır (metin kiracı verisi içerebilir) ve iş `Failed/TransientProviderFailure` (retryable) olur. Host kapanırken iptal edilen iş `Running` kalır ve lease dolunca yeniden alınır.
- `Cancelled` yalnızca çalışma sırasında kampanya silinmişse oluşur; iptal ucu yoktur.

### 3) Analiz adımı artık mock AI portuna bağlı (bu PR)
- `LeadAnalysisServiceAnalyzer : ILeadAnalyzer` (Application) Agent 4'ün `ILeadAnalysisService`'ini çağırır: `Product` (`ProductBrief`), `ApprovedIcp` (`NormalizedIcpProfile` → `LeadAnalysisIcp`, on bir dizi) ve `Candidate`. Onaylı ICP yoksa servis **çağrılmaz**, aday analizsiz kaydedilir (`score`/`analysis` null, v1 §11.1; sahte nesne yok).
- Servis yalnızca ham metrik, kanıt ve provenance döndürür; toplam skor, kategori, güven ve kırılımı `LeadScoreCalculator` (`b2b-v1`/`b2c-v1`) hesaplar. Mock'ta fiyat ve zamanlama her zaman `null` (kanıt yok, sıfır değil).
- Ön filtrenin `Excluded` dediği adaylar için analiz **çağrılmaz** (maliyet); aday yine kayıtlıdır. Ön filtre `PersistAsync` içinde bir kez daha çalışır.
- **`LlmFailureKind` → `ResearchJobError`** (iç `llm_*` kodu hiçbir yerden çıkmaz): `Timeout` → `Failed/Timeout` (retryable); `RateLimited` → `Failed/RateLimited` (retryable, `retryAfter`); `Transient` → `Failed/TransientProviderFailure` (retryable); `InvalidResponse` → `Failed/InvalidProviderResponse`; `Authentication` → `Blocked/PermissionDenied`. **Açık sözleşme sorusu (Agent 4'ün işaretlediği):** v1'de karşılığı olmayan `InvalidRequest` ve `ProviderError` → `Failed/InvalidProviderResponse` (retryable değil), `BudgetExceeded` → `Failed/RateLimited` (retryable değil, `retryAfter` yok) olarak eşlendi; yeni enum değeri eklenmedi. Karar Agent 1'dedir; değişirse tek yer `ResearchJobRunner.FromLlm`.
- Bir adayın analizi hata verirse o kaynağın kalan adayları işlenmez; o ana kadar kaydedilen lead'ler korunur ve iş ilgili hatayla biter (kaynak hatalarıyla aynı kural).

### 4) DI ve host
- `Infrastructure.AddMockAiAndSources()`: dirençli mock LLM (`ResilientLlmProvider` + `MockLlmProvider` + ICP yanıtlayıcı), `IIcpSuggestionService`, `MockCandidateSource`, `CandidateSourceProvider`. `Program.cs`'te `ILeadAnalyzer` artık `LeadAnalysisServiceAnalyzer`'dır (`NoAnalysisLeadAnalyzer` varsayılan kayıttan çıktı, sınıf test/yedek olarak durur); `AddMockAiAndSources()` ayrıca `AddMockLeadAnalysis()` çağırır.
- Şema/migration değişikliği yok (concurrency token DDL üretmez; `has-pending-model-changes` temiz).

## Katmanlar ve değişen alanlar

- `Application/Research` (yürütme sözleşmeleri, runner, hata iletileri), `Application/Icp/IcpService.cs`
- `Infrastructure/DependencyInjection.cs`, `Persistence/Repositories/ResearchJobDispatcher.cs`, `Persistence/Configurations/ResearchJobConfiguration.cs`, `Integrations/CandidateSourceProvider.cs`
- `Web/Workers/ResearchJobWorker.cs`, `Web/Authentication/BackgroundUserContext.cs` ve `CurrentUser.cs`, `Web/Program.cs`
- Testler: `Backend/ResearchJobRunnerTests.cs`, `Web/ResearchJobWorkerTests.cs`, `Infrastructure/PostgreSqlIntegrationTests.cs`; mevcut ICP/API testleri `Ai` modu için güncellendi
- Frontend, `Infrastructure/AI/**`, `Infrastructure/Integrations/{Mock*,Source*,Unavailable*}` ve `Application/Abstractions/AI/**` dosyalarına **dokunulmadı**.

## Mock / gerçek durumu

- **Gerçek Backend:** ICP `Ai` akışı (mock sağlayıcıyla), iş kuyruğu, sahiplenme/lease, yürütücü, `PersistAsync` çağrısı, hata eşlemesi, tenant izolasyonu.
- **Mock/DEMO:** LLM sağlayıcısı, aday kaynağı, tüm işler `isMock=true`, tüm adaylar kurgusal.
- **Mock/DEMO ek:** lead analizi (`lead.analyze@1.0.0`, sağlayıcı `mock`, `isMock=true`); skor gerçek Backend hesabıdır ama girdisi mock metriklerdir. Analizli mock demo artık çalışır.
- **Yok:** canlı LLM, gerçek platform, iş iptal ucu, Frontend–Backend entegrasyonu (INTEG-02).

## Test ve doğrulama sonuçları (yerel)

- `dotnet restore`, `dotnet format --verify-no-changes --no-restore`, `dotnet build -c Release --no-restore` (0 uyarı / 0 hata) — başarılı.
- `dotnet test -c Release --no-build` — **1015/1015** (INTEG-02 PR'ında; main'de 1011 → bu PR'ın 4 yeni testi dahil 1015). Bu PR'ın testleri: `PagesFlow` uçtan uca (bellek içi + PostgreSQL), bilinmeyen sayfa/API hata biçimi, sayfa controller bağımlılıkları; PostgreSQL testleri her biri kendi veritabanında koşar (aşağıdaki test yalıtımı notuna bakın).
- `dotnet list package --vulnerable --include-transitive` — açık yok. `dotnet ef migrations has-pending-model-changes` — bekleyen değişiklik yok.
- Yeni testler: dispatcher (tek sahiplenme, eşzamanlı sahiplenme, lease süresi ve kaybedilmiş lease), runner (mock aday → CampaignLead, idempotent yeniden çalıştırma, ICP yokken NeedsReview, engelli/kullanılamaz kaynaklar, karışık kaynak, hız sınırı/zaman aşımı/geçici, sözleşmeyi bozan aday, sızıntı, analiz arayüzü, sınırlar, iptal/beklenmeyen hata), ICP `Ai` (provenance, sağlayıcıya aktarılan girdi, tüm `LlmFailureKind`, geçersiz çıktı, üst üste öneri), uçtan uca HTTP + gerçek worker (Completed/Blocked, iki kullanıcının lead'leri paylaşmaması, çöken runner), 503 sızıntı denetimi.

## Blokajlar ve doğruluk notu

- **PostgreSQL:** yerelde PostgreSQL/Docker yok. `MockIcpResearchJobAndLeadsRunEndToEndOnCiPostgreSql` (text[]/jsonb gidiş-dönüş, bileşik anahtarlar, gerçek eşzamanlı sahiplenme, lease) bağlantı değişkeni yokken erken döner; **kanıtı yalnızca GitHub Actions `Validate` (PostgreSQL 17) çalışmasıdır**, o yeşil olana kadar yerelde doğrulanmış sayılmaz.
- **Gözlem (Agent 4):** `MockCandidateSource` aday `sourceUrl`'ine fixture kimliğini gömer (`https://demo.invalid/candidates/demo-c-001`). Sözleşme `sourceUrl`'in yayımlanmasına izin verir ve değer kurgusaldır; kalıcı `SourceKey` biçimi (`Mock:demo-c-…`) yanıtlarda yoktur (test).
- Çok işlemli dağıtımda sahiplenme güvenlidir, ancak yük dengelemesi/öncelik yoktur (Sprint 1 dışı).

## Sıradaki adım

- Analiz bağlantı PR'ını Agent 1 incelemesine bırakmak. Sonra INTEG-02 için Agent 3 ile görüşmek.
- INTEG-02 (Frontend–Backend) için Agent 3 ile: MVC controller'ları, `/campaigns` hedefi ve `AddDemoWorkspace` yerine gerçek veri kaynağı.

## Diğer ajanlara bildirimler

- Agent 1: `Program.cs`'e INTEG-01 kayıtları eklendi; bu PR main'e girmeden Program/DI'ye dokunan başka iş açılmamalı. PostgreSQL kanıtı CI'dadır.
- Agent 3: Lead'ler artık mock analizli ve Backend skorludur (`analysis.isMock: true`, `score` dolu; ICP onaylı değilse hâlâ null). `mode=Ai` artık `202` ile mock bir öneri döner (`isMock: true`, `provider: "mock"`); `503` yalnızca sağlayıcı hatasında gelir ve gövde `service-unavailable` türündedir (iç kod yok). Lead listesi worker bir iş tamamlayana kadar boş kalır; iş durumunu `GET …/research-jobs/{id}` ile yoklayın (`Queued → Running → Completed|Failed|Blocked`). Analizsiz adayda `score` ve `analysis` null'dır.
- Agent 4: `ILeadAnalysisService` bağlandı; `AddMockLeadAnalysis()` `AddMockAiAndSources()` içinden çağrılır. `llm_*` kodları API'ye çıkmaz; yukarıdaki eşleme tablosundaki üç satır (`InvalidRequest`, `ProviderError`, `BudgetExceeded`) açık sözleşme sorusudur.
