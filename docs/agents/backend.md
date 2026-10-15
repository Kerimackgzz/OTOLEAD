# Agent Report

- Agent: Agent 2 — Backend / API Owner
- Tarih: 2026-10-15
- Aktif issue: [#8 BACK-03 — ICP, lead kayıtları, ön filtre ve skor servisleri](https://github.com/Kerimackgzz/OTOLEAD/issues/8)
- Branch: `feat/backend-lead-scoring`
- Başlangıç main commit: `0e3303b` (BACK-02 `a124fbd` main'de)
- PR: BACK-03 PR'ı açıldığında buraya bağlanır (yerel doğrulama aşağıda; GitHub `Validate` sonucu PR yorumunda)

## Önceki teslimat

- BACK-02 / [#31](https://github.com/Kerimackgzz/OTOLEAD/pull/31) `a124fbd` olarak main'e birleşti (Product/Campaign CRUD, tenant izolasyonu, ISO doğrulaması, RFC 7807, antiforgery). Ayrıntı PR #31 ve `docs/progress/current-status.md` içindedir.

## BACK-03 — yapılanlar

- **ICP akışı:** `POST …/icp/propose` (202 + `Location`), `GET …/icp`, `GET …/icp/proposals/{proposalId}`, `PUT …/icp/approve`.
  - `Manual` mod sürümlü, on bir dizisi de mevcut boş profil üretir. Revision 1'den başlar; onay `proposal.Revision + 1` alır, sonraki öneri `max(öneri, onay) + 1` alır.
  - Onay `proposalId` + opak `proposalVersion` + tam normalize on bir dizili `profile` ister; `userEdits` bilinmeyen alan olarak 400 döner. Eksik diziler `profile.<alan>` anahtarıyla ve sözleşmedeki mesajla 400'e düşer.
  - Eski/yenilenmiş `proposalVersion`, geçerli (en yüksek revision) olmayan öneri, zaten onaylanmış öneri veya eşzamanlı onay `409 urn:leaddiscovery:problem:icp-version-conflict` döner; yanıt güncel sürümü yazmaz.
  - Ülke kodları ISO 3166-1 alpha-2 izin listesine karşı doğrulanır ve büyük harfe normalize edilir; `platformSuggestions` tanımlı `SourceType` olmalıdır; dizi başına en çok 100 öğe, öğe başına 200 karakter.
  - Orijinal öneri onaydan sonra değişmez (`GET …/proposals/{id}` hâlâ `Proposed`).
- **`Ai` mod kapalı (fail-closed):** `mode=Ai` `503 urn:leaddiscovery:problem:service-unavailable` döner. Backend'e henüz hiçbir AI sağlayıcısı bağlı değildir; bu INTEG-01 işidir. Sahte AI önerisi üretilmez.
- **ResearchJob:** `POST …/research-jobs` (202 + `Location`), `GET …/research-jobs/{jobId}`. İş yalnızca `Queued` olarak kalıcılaşır; **çalıştıran bir yürütücü yoktur** (INTEG-01). Gerçek kaynak adaptörü bağlı olmadığı için her iş `isMock=true` işaretlenir. Geçersiz/boş `sources` 400.
- **Lead modeli ve kalıcılık:** `Lead` (kullanıcı başına `SourceKey` tekilleştirme), `LeadSignal`, `CampaignLead` (bileşik PK `CampaignId+LeadId`), `LeadAnalysis` (metrik/kanıt/gerekçe JSON'u, provider/model/promptVersion/analysedAt/isMock, Backend skoru). Aynı lead farklı kampanyalarda ayrı `CampaignLead` ve ayrı analiz/skor ile kullanılır.
- **Kampanya bağlamlı uçlar:** `GET …/leads` (filtre: `minScore`, `maxScore`, tekrarlı `category`/`platform`/`industry`/`location`, `q`, `prefilterDecision`; sıralama `score_desc|score_asc|date_desc|name_asc`, her sıra `leadId` ile kırılır; facet'ler filtre öncesi tüm kampanya kümesinden) ve `GET …/leads/{leadId}`. Zarf yalnızca `items/page/pageSize/totalCount` (+ sözleşmedeki `facets`).
- **Ön filtre:** `LeadPrefilter` onaylı ICP'ye göre `Included/Excluded/NeedsReview`; eksik veri `NeedsReview` olarak korunur, olumsuz anahtar kelime ve profil dışı alanlar `Excluded`. Onaylı ICP yoksa `NeedsReview`.
- **Skor:** `LeadScoreCalculator` sözleşme §9 formülünü uygular (null metrik çıkarılır, kalan ağırlıklar yeniden normalize edilir; güven yalnızca kanıtlı metriklerin ağırlığıdır). B2B 9 kriter, B2C 5 kriter; `b2b-v1`/`b2c-v1`. Kategori eşikleri kapsayıcıdır. AI toplam skor, kategori veya güven üretmez; yalnızca metrik verir. Evidence ID bütünlüğü (tekil, dangling yok, null metrik kanıt göstermez, değer 0..100) hesaplamadan önce doğrulanır ve ihlal 400 olur.
- **`ILeadService.PersistAsync`:** AI-03 `SourceCandidate` + AI-02 `LeadAnalysisResult` kabul eden uygulama servisidir. **Henüz hiçbir HTTP ucu veya arka plan işi bunu çağırmaz**; INTEG-01 bağlayacaktır. `SourceKey`/`sourceExternalId` yalnızca kalıcılıktadır, hiçbir DTO'da yoktur (testle doğrulanır). `sourceUrl` yalnızca kimlik bilgisi içermeyen mutlak http/https olabilir.
- **Kampanya özeti:** `icpStatus` (en yüksek revision'lı önerinin durumu), `leadCount` ve `containsMockData` artık veriden hesaplanır (BACK-02'deki sabit `None/0/false` kaldırıldı).
- **Hata modeli:** `409 icp-version-conflict`, `409 conflict` (benzersizlik/eşzamanlılık), `503 service-unavailable` eklendi; hepsi `application/problem+json` ve `traceId` taşır. Başka kullanıcıya ait kayıt ile bilinmeyen kayıt aynı 404'ü döner.
- **Migration `LeadScoringIcp`:** `Campaigns(Id, OwnerUserId)` alternatif anahtarı; `IcpProposals`, `IcpApprovals`, `ResearchJobs`, `Leads`, `LeadSignals`, `CampaignLeads`, `LeadAnalyses`. Tüm tenant alt kayıtları bileşik FK ile aynı kullanıcıya bağlıdır. Tekil indeksler: öneri `(CampaignId, Revision)`, onay `ProposalId` ve `(CampaignId, Revision)`, lead `(OwnerUserId, SourceKey)`, analiz `(CampaignId, LeadId)`. CHECK: skor/güven aralığı, kategorinin yalnızca skorla birlikte bulunması, ilerleme aralığı.

## `GET …/icp` yanıt şekli (sözleşme açıklığı)

§6.3 "en son öneri veya onaylı profil" der. Uygulama tek düz nesne döner: `campaignId, proposalId, proposalVersion, profileVersion?, revision, status (Proposed|Approved), mode, profile, reasoningSummary, provider?, model?, promptVersion?, isMock, createdAt, approvedAt?`. `Approved` iken `profile` onaylı profildir ve `profileVersion`/`approvedAt` doludur. Bu mevcut alanların üst kümesidir; kırıcı sözleşme değişikliği değil, açıklamadır. Agent 1/3 onayı beklenir.

## Katmanlar ve değişen alanlar

- `LeadDiscovery.Domain/Icp`, `Leads`, `Research`
- `LeadDiscovery.Application/Icp`, `Leads`, `Research`, `Campaigns`, `Common`
- `LeadDiscovery.Infrastructure/Persistence` (konfigürasyonlar, repository'ler, migration, `AppDbContext`), `DependencyInjection.cs`
- `LeadDiscovery.Web/Controllers/Api` (`IcpController`, `ResearchJobsController`, `CampaignLeadsController`), `Errors/ApiExceptionHandler.cs`, `Program.cs` (yalnızca servis kaydı)
- `LeadDiscovery.Tests/Backend`, `Web/IcpResearchLeadApiTests.cs`, `Infrastructure/PostgreSqlMigrationTests.cs`
- Frontend (`Views/`, `ViewModels/`, `wwwroot/`, `Tests/Frontend`), AI (`Abstractions/AI`, `Infrastructure/AI`, `Infrastructure/Integrations`) ve `docs/progress` dosyalarına dokunulmadı.

## Güvenlik ve tenant izolasyonu

- `OwnerUserId` yalnızca kimliği doğrulanmış kullanıcının claim'inden gelir; tüm sorgular owner filtresi içerir; yabancı ve bilinmeyen kayıt ayrımı yapılmaz.
- Controller'lar yalnızca Application servis arayüzlerine bağlıdır (test: `ControllersOnlyDelegateToApplicationServices`).
- Mutating çağrılar antiforgery ister; eksik token 400 `csrf-validation-failed` (test edildi). `/api/v1` yönlendirme üretmez.
- Ham provider/istisna metni, `SourceKey`, `sourceExternalId` ve cursor hiçbir yanıtta yoktur.

## Mock / gerçek kaynak durumu

- **Gerçek (Backend):** ICP öneri/onay akışı (`Manual`), ResearchJob kaydı (yalnızca `Queued`), lead kalıcılığı, ön filtre, skor hesabı, liste/detay uçları.
- **Mock/DEMO:** Research işleri `isMock=true`; lead verisi API'ye yalnızca INTEG-01 ile girecek ve mock kaynaktan geldiğinde `isMock=true` taşıyacaktır. Şu an HTTP üzerinden lead oluşturmanın yolu yoktur.
- **Yok:** canlı LLM, gerçek platform kaynağı, Backend–AI entegrasyonu (INTEG-01), Frontend–Backend entegrasyonu (INTEG-02), Identity register/login (AUTH Backend).

## Test ve doğrulama sonuçları (yerel)

- `dotnet restore LeadDiscovery.sln` — başarılı.
- `dotnet format LeadDiscovery.sln --verify-no-changes --no-restore` — başarılı.
- `dotnet build LeadDiscovery.sln -c Release --no-restore` — 0 uyarı / 0 hata.
- `dotnet test LeadDiscovery.sln -c Release --no-build` — **842/842** (BACK-02 sonrası 764; +78 yeni test).
- `dotnet list package --vulnerable --include-transitive` — açık yok.
- `dotnet ef migrations has-pending-model-changes` — bekleyen değişiklik yok.
- `dotnet ef migrations script` ile üretilen SQL gözden geçirildi (bileşik FK, tekil indeksler, CHECK'ler beklendiği gibi).
- Yeni testler: skor hesabı (sözleşme formülü, null yeniden normalizasyonu, güven, eşikler, evidence bütünlüğü), ön filtre, ICP servis (revision, 409 senaryoları, tenant), ResearchJob, LeadService (paylaşılan lead, tenant, filtre/sıralama/facet, güvenli URL, sızıntı), API (401, CSRF 400, 202/409/503/404/400 gövdeleri, zarf alan kümesi, kampanya özeti).

## Blokajlar ve doğruluk notu

- **PostgreSQL:** Yerelde PostgreSQL/Docker yoktur. Yeni `LeadScoringMigrationEnforcesTenantAndIntegrityConstraintsOnCiPostgreSql` testi (bileşik FK, tekil indeks, CHECK) bağlantı değişkeni yokken erken döner. **Gerçek PostgreSQL doğrulaması yalnızca GitHub Actions `Validate` çalışmasıyla kanıtlanır;** o çalışma yeşile dönene kadar bu kısım yerelde doğrulanmış sayılmaz.
- INTEG-01 (AI öneri sağlayıcısı, araştırma yürütücüsü, `PersistAsync` çağrısı) Agent 1 görev verene kadar başlamaz.

## Sıradaki adım

- BACK-03 PR'ını Agent 1 incelemesine bırakmak; `Validate` hatası olursa aynı dalda düzeltmek.
- BACK-03 main'e girince AUTH Backend (Identity + cookie, register/login/logout) ayrı branch/PR.

## Diğer ajanlara bildirimler

- Agent 1: `GET …/icp` düz yanıt şeklini ve `mode=Ai` için 503 davranışını onaylamalı; PostgreSQL kısıt testi yalnızca CI'da koşar.
- Agent 3: `GET …/icp` yanıtı `status`'e göre `Proposed|Approved` döner; `409 icp-version-conflict` gövdesi sürüm içermez (yeniden yükle). `403`/`404`/`409`/`503` hepsi `application/problem+json`'dur. Lead uçları henüz veri döndürmez (INTEG-01).
- Agent 4: `ILeadService.PersistAsync(LeadIngestionRequest)` sizin `SourceCandidate` ve `LeadAnalysisResult` tiplerinizi kabul eder; skoru Backend hesaplar. `mode=Ai` sağlayıcı bağlantısı INTEG-01'dedir.
