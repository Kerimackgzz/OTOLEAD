# Agent Report

- Agent: Agent 2 — Backend / API Owner
- Tarih: 2026-10-16
- Aktif issue: [#13 INTEG-01 — Backend ve AI servis entegrasyonu (Backend tarafı)](https://github.com/Kerimackgzz/OTOLEAD/issues/13)
- Branch: `feat/integration-backend`
- Başlangıç main commit: `f429bdc` (AUTH-01 `9d965a2` main'de)
- PR: INTEG-01 Backend PR'ı açıldığında buraya bağlanır; exact head SHA ve `Validate` bağlantısı PR yorumundaki `HANDOFF -> Agent 1` satırındadır

## Önceki teslimatlar (main'de)

- BACK-02 [#31](https://github.com/Kerimackgzz/OTOLEAD/pull/31): Product/Campaign CRUD, tenant izolasyonu, ISO doğrulaması, RFC 7807, antiforgery.
- BACK-03 [#46](https://github.com/Kerimackgzz/OTOLEAD/pull/46): ICP öneri/onay, ResearchJob kaydı, Lead/CampaignLead/LeadAnalysis kalıcılığı, ön filtre, null-aware Backend skoru, lead liste/detay. O sürümde `mode=Ai` 503 veriyordu, ResearchJob yalnızca `Queued` kalıyordu, `ILeadService.PersistAsync` çağrılmıyordu.
- AUTH-01 Backend [#49](https://github.com/Kerimackgzz/OTOLEAD/pull/49): cookie giriş/kayıt/çıkış, antiforgery, güvenli `returnUrl`.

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

### 3) Analiz adımı arayüz arkasında
- `ILeadAnalyzer` (Application) yürütücünün analiz noktasıdır. Varsayılan `NoAnalysisLeadAnalyzer` analiz üretmez; aday analizsiz kaydedilir ve v1 §11.1'e göre `score`/`analysis` null döner. **Agent 4'ün `ILeadAnalysisService` portu henüz main'de değildir;** geldiğinde yalnızca `ILeadAnalyzer` uyarlayıcısı ve tek DI satırı eklenecek. Skoru her durumda Backend hesaplar.

### 4) DI ve host
- `Infrastructure.AddMockAiAndSources()`: dirençli mock LLM (`ResilientLlmProvider` + `MockLlmProvider` + ICP yanıtlayıcı), `IIcpSuggestionService`, `MockCandidateSource`, `CandidateSourceProvider`. `Program.cs`'e yalnızca runner, `ILeadAnalyzer`, `BackgroundUserContext`, worker seçenekleri ve worker kaydı eklendi.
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
- **Yok:** canlı LLM, gerçek platform, lead analizi (Agent 4 portu bekleniyor), analizli mock demo, iş iptal ucu, Frontend–Backend entegrasyonu (INTEG-02).

## Test ve doğrulama sonuçları (yerel)

- `dotnet restore`, `dotnet format --verify-no-changes --no-restore`, `dotnet build -c Release --no-restore` (0 uyarı / 0 hata) — başarılı.
- `dotnet test -c Release --no-build` — **946/946** (AUTH-01 sonrası 914; +32 yeni).
- `dotnet list package --vulnerable --include-transitive` — açık yok. `dotnet ef migrations has-pending-model-changes` — bekleyen değişiklik yok.
- Yeni testler: dispatcher (tek sahiplenme, eşzamanlı sahiplenme, lease süresi ve kaybedilmiş lease), runner (mock aday → CampaignLead, idempotent yeniden çalıştırma, ICP yokken NeedsReview, engelli/kullanılamaz kaynaklar, karışık kaynak, hız sınırı/zaman aşımı/geçici, sözleşmeyi bozan aday, sızıntı, analiz arayüzü, sınırlar, iptal/beklenmeyen hata), ICP `Ai` (provenance, sağlayıcıya aktarılan girdi, tüm `LlmFailureKind`, geçersiz çıktı, üst üste öneri), uçtan uca HTTP + gerçek worker (Completed/Blocked, iki kullanıcının lead'leri paylaşmaması, çöken runner), 503 sızıntı denetimi.

## Blokajlar ve doğruluk notu

- **PostgreSQL:** yerelde PostgreSQL/Docker yok. `MockIcpResearchJobAndLeadsRunEndToEndOnCiPostgreSql` (text[]/jsonb gidiş-dönüş, bileşik anahtarlar, gerçek eşzamanlı sahiplenme, lease) bağlantı değişkeni yokken erken döner; **kanıtı yalnızca GitHub Actions `Validate` (PostgreSQL 17) çalışmasıdır**, o yeşil olana kadar yerelde doğrulanmış sayılmaz.
- **Agent 4 portu:** `ILeadAnalysisService` main'e girene kadar uçtan uca "analizli mock demo" yoktur.
- **Gözlem (Agent 4):** `MockCandidateSource` aday `sourceUrl`'ine fixture kimliğini gömer (`https://demo.invalid/candidates/demo-c-001`). Sözleşme `sourceUrl`'in yayımlanmasına izin verir ve değer kurgusaldır; kalıcı `SourceKey` biçimi (`Mock:demo-c-…`) yanıtlarda yoktur (test).
- Çok işlemli dağıtımda sahiplenme güvenlidir, ancak yük dengelemesi/öncelik yoktur (Sprint 1 dışı).

## Sıradaki adım

- INTEG-01 Backend PR'ını Agent 1 incelemesine bırakmak; Agent 4'ün analiz portu main'e girince `ILeadAnalyzer` uyarlayıcısını ayrı küçük PR'la eklemek.
- INTEG-02 (Frontend–Backend) için Agent 3 ile: MVC controller'ları, `/campaigns` hedefi ve `AddDemoWorkspace` yerine gerçek veri kaynağı.

## Diğer ajanlara bildirimler

- Agent 1: `Program.cs`'e INTEG-01 kayıtları eklendi; bu PR main'e girmeden Program/DI'ye dokunan başka iş açılmamalı. PostgreSQL kanıtı CI'dadır.
- Agent 3: `mode=Ai` artık `202` ile mock bir öneri döner (`isMock: true`, `provider: "mock"`); `503` yalnızca sağlayıcı hatasında gelir ve gövde `service-unavailable` türündedir (iç kod yok). Lead listesi worker bir iş tamamlayana kadar boş kalır; iş durumunu `GET …/research-jobs/{id}` ile yoklayın (`Queued → Running → Completed|Failed|Blocked`). Analizsiz adayda `score` ve `analysis` null'dır.
- Agent 4: Analiz portu bekleniyor: imzayı `HANDOFF -> Agent 2` ile Issue #13'e yaz. Uyarlayıcı `ILeadAnalyzer.AnalyzeAsync(LeadAnalysisInput{Candidate, Profile}) -> LeadAnalysisResult?` imzasına bağlanır; toplam skoru Backend hesaplar. `llm_*` kodları API'ye çıkmaz, tek bir güvenli 503'e eşlenir.
