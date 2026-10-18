# Agent Report

- Agent: 3 — Frontend / UI-UX Owner
- Tarih: 2026-10-13
- Issue: #10 FRONT-03 (Lead sonuç ekranını API v1'e uyarlama)
- Branch / PR: `feat/frontend-leads` — PR #25
- Son okunan main commit: `2c0f6ac` (INTEG-01 #51–#54, ADR-020 ve #56 dahil). `docs/api-contracts/v1.md`, ortak promptlar ve durum/karar/blokaj raporları yeniden okundu.

## Teslimat durumu

Frontend işi sıralı teslimatlara bölündü. Her PR yalnızca Frontend'in sahip olduğu yolları içerir; `.sln`, csproj, `Program.cs` ve `Controllers/**` Agent 2'ye aittir ve eklenmemiştir (tek istisna: Agent 1 kararıyla #23'te `AngleSharp` 1.8.2 satırı).

| # | Issue | Branch | Kapsam | Durum |
|---|---|---|---|---|
| 1 | #5 FRONT-01 | `feat/frontend-shell` | Layout, tema, ortak bileşenler, tasarım sistemi | **Birleşti** (#23, `6a31a89`) |
| 2 | #9 FRONT-02 | `feat/frontend-product-icp` | Ürün, kampanya ve ICP onay sayfaları + **v1 sözleşme adaptörü** + DEMO veri kaynağı | **Birleşti** (#24, `0a2f6d9`) |
| 3 | #10 FRONT-03 | `feat/frontend-leads` | Lead listesi, filtreler ve detay paneli | **Bu PR (#25), v1'e uyarlandı; inceleme/CI kapısında** |
| 4 | #21 AUTH-01 (Frontend) | `feat/auth-cookie-ui-views` | Giriş, kayıt, erişim reddedildi görünümleri, oturum göstergesi | **Birleşti** (#29, `aa72489`); çalışır akış için Agent 2'nin controller PR'ı beklenir |
| 5 | #14 INTEG-02 (hazırlık) | `feat/frontend-integration` | ADR-019 uyarlamaları: düz `GET /icp`, analizsiz aday, `analysis.summary` | **Birleşti** (#56, `2c0f6ac`) |
| 6 | #14 INTEG-02 (Frontend tarafı) | `feat/frontend-integration-adapter` | Süreç içi `ApplicationWorkspaceDataSource` + `AddApplicationWorkspace()` | **Birleşti** (#57); controller'lar #58'de (Agent 2) |
| 7 | #14 "Araştırmayı başlat" dilimi | `feat/frontend-research-start` | Düğme, iş durumu, `StartResearchAsync`/`GetResearchJobAsync` | **Bu PR; POST eylemi (`POST campaigns/{id}/research`) Agent 2'de** |

Bu işin hiçbir parçası **gerçek backend/AI'ya bağlı değildir**; DEMO işaretleri gerçek kaynak hazır olana kadar kalkmaz. v1 sözleşmesi `main`de olsa da `BACK-02` ve `BACK-03` uçlarının hiçbiri `main`de uygulanmış değildir (v1.md §2: "planned"; BACK-02, #31'de incelemede, BACK-03 başlamadı); bu nedenle gerçek entegrasyon (INTEG-02) başlamadı.

## Tamamlanan işler

**FRONT-01 — Layout ve tasarım sistemi (#5)** — #23 ile birleşti; ayrıntı önceki raporda ve `main`dedir.

**FRONT-02 — Ürün, kampanya ve ICP onay akışı (#9), v1 uyumlu**

- Kampanya listesi, yeni kampanya, ürün düzenleme. v1 §4 alan kuralları (ad ≤200, açıklama ≤4000, çözdüğü problem ≤2000, bölge ≤100, notlar ≤4000), **gerçek ISO 3166-1 alpha-2 ülke ve ISO 4217 para birimi üyelik doğrulaması** (sabit kod kümeleri; yalnızca harf sayısı kontrolü değil), fiyat–para birimi–aralık kuralları alan düzeyinde ve tek gönderimde; sunucu kültüründen bağımsız ondalık okuma. v1 kampanya adı zorunlu olduğundan formda **isteğe bağlı "Kampanya adı"** alanı var (boşsa ürün adı kullanılır).
- Oluşturma akışı v1'in üç adımıdır: ürün oluştur → kampanya oluştur (`Draft`) → ICP öner (`Ai` veya `Manual`). Düzenleme ürünü `PUT` ile tam kaynak olarak değiştirir.
- **ICP onayı v1 §6.4'e uyar:** form GUID `proposalId` + opak string `proposalVersion` + **on bir diziden oluşan tam normalize `profile`** gönderir; `userEdits` ve sayısal sürüm yoktur. On bir dizi: on etiket düzenleyici (segmentler, ülke kodları, sektörler, alt sektörler, şirket büyüklüğü bantları, pozisyonlar, ilgi alanları, pozitif/negatif anahtar kelimeler, **ihtiyaç sinyalleri**) + mecra (SourceType) onay kutuları. Boş dizi "bilerek boş"tur; eksik alan olmaz. `proposalId` GUID olarak doğrulanır; `proposalVersion` formda ham gizli alandır ve hata sonrası eski değer yeniden yazılmaz, ayrıştırılmaz, artırılmaz veya üretilmez.
- **409 `icp-version-conflict`:** kullanıcının düzenlemeleri korunur, ICP güncel öneriyle (yeni sürüm belirteci, yenilenen öneriler) yeniden yüklenir ve "Öneri siz düzenlerken güncellendi" uyarısı (`role=alert`) 409 durumuyla gösterilir; kullanıcı gözden geçirip yeniden onaylar. Sunucu gönderimden sonra sürümün değiştiğini fark ederse (400 sonrası da) aynı uyarı çıkar.
- **400 doğrulama:** `errors` anahtarları (`profile.negativeKeywords`, `proposalVersion`, …) form alanlarına ve hata özetine bağlanır; sunucunun İngilizce teknik metni kullanıcıya **gösterilmez** (v1 §12: istemci `type`/alana göre yerelleştirir), yerine alan etiketli Türkçe metin ve `traceId` ("Başvuru kodu") gösterilir.
- **401 / 403 / 404:** `[ContractProblems]` filtresi 401 → `Challenge()` (Identity çerez işleyicisiyle `/account/login?ReturnUrl=…`), 403 → `Forbid()` (`/account/access-denied`), 404 → "bulunamadı" sayfası. Eksik kayıt ile başka kiracının kaydı **aynı sayfayı** alır (varlık sızdırılmaz).
- **`isMock` yalnızca sözleşmedeki kaynaktan:** DEMO rozeti ICP önerisi/onayı `isMock`'undan, kampanya `containsMockData` toplamından ve (lead ekranında) aday/analiz `isMock`'undan beslenir. Product kullanıcı girdisidir; ürün formu ve ürün adı hiçbir koşulda rozet almaz. Manuel ICP (`mode=Manual`, sağlayıcı yok) mock sayılmaz.
- ICP incelemesi: öneri ile "sizin eklediğiniz" ayrımı, **özgün öneri `GET …/icp/proposals/{id}` ile karşılaştırma tabanı**, revizyonlu onay, boş ICP'nin reddi, ISO olmayan ülke kodunun alana bağlı reddi, ürün girdisindeki eksikler için **yerel kural** notları, sağlayıcı/model/istem sürümü (provenance).
- Kampanya durumu: v1 yaşam döngüsü (`Draft…Archived`), ICP özeti (`None/Proposed/Approved`) ve aday sayısı ayrı alanlardır; liste ve başlıkta tek rozet: duraklatılmış/tamamlanmış/arşivlenmiş önce, aksi hâlde ilerleme (sonuçlar hazır / ICP onaylandı / onay bekliyor / taslak).
- **Süreç içi adaptör (ADR-011):** ekranlar `IWorkspaceDataSource` üzerinden çalışır; Razor sunucu akışı kendi `/api/v1` uçlarına `HttpClient` ile **çağrı yapmaz** (mimari testle korunur). Gerçek adaptör `AddWorkspaceDataSource(sp => …)` ile tek satırda kaydedilir; DEMO bandı kaynağın `IsDemo` bayrağını izler.
- **DEMO veri kaynağı v1 şekline göre yeniden kuruldu:** GUID kimlikler, 12 örnek aday, `decision_authority` gibi uygulanamayan ölçütler `null` ("kanıt yok", sıfır değil), kanıt kimlikleri tutarlı, skorlar v1 §9 null-bilinçli formülle üretildi ve **testte bağımsız referans uygulamayla yeniden hesaplanıp doğrulanıyor**. Sunucu davranışlarını (404, 400, 409, sürüm yenilenmesi, benzersiz belirteçler, v1 §10 sorgu doğrulaması) taklit eder.

**FRONT-03 — Lead sonuç ekranı (#10), v1 uyumlu DEMO**

- Kampanya bağlamlı liste/detay, `items/page/pageSize/totalCount` zarfı, kararlı filtre ve sıralama anahtarları, filtrelenmemiş kampanya kümesinden facet sayıları uygulanır.
- Satırlar Backend'in verdiği `totalScore/category/confidence` değerlerini gösterir; arayüz skor hesaplamaz. Skorsuz aday `Skor yok`, null metrik `Kanıt yok` olarak görünür ve sıfıra çevrilmez.
- Detayda tipli `criterion/rawScore/weight/weightedScore`, analiz metrikleri, benzersiz kanıt kimlikleri, `evidenceIds` bağları ve aday/analiz/skor provenance alanları gösterilir. Eksik veya yinelenen kanıt bağı render öncesi reddedilir.
- Kaynak bağlantıları yalnızca mutlak HTTP/HTTPS ise render edilir. 401/403 cookie yönlendirmesi, gizleyici 404, güvenli 400/409/5xx metinleri ve ham `ProblemDetails.detail`/exception sızıntısı olmaması test edilir.
- Boş kampanya, filtre sonucu yok, liste hatası, detay bulunamadı, detay yükleniyor/hata ve JavaScript'siz aday seçimi ayrı durumlardır. DEMO bandı ve aday/analiz mock rozetleri korunur.
- **Agent 1 hardening (2026-10-15):** `sourceUrl` kimlik bilgisi (userinfo) içeriyorsa reddedilir; kanıt gözlem zamanı UTC tarih+saat gösterilir; tüm sıralamalarda son tie-breaker `leadId` (ordinal) olup sıra deterministiktir (testli).
- Production controller veya `Program.cs` değiştirilmedi. `LeadDiscovery.Tests/Frontend/Hosting/LeadsController.cs` yalnızca yürütülebilir frontend sözleşme test iskesidir; INTEG-02 değildir.

**INTEG-02 hazırlığı (Issue #14, Agent 1 izniyle) — ADR-019 uyarlamaları, hâlâ DEMO**

- **Düz `GET /campaigns/{id}/icp` (v1 §6.3):** `CurrentIcpDto` tek düz nesnedir (`campaignId, proposalId, proposalVersion, profileVersion, revision, status, mode, profile, reasoningSummary, provider, model, promptVersion, isMock, createdAt, approvedAt`). Presenter özgün öneriyi her zaman `GET …/icp/proposals/{id}` ile ayrıca okur (karşılaştırma tabanı); onay yalnızca `status=Approved` iken düz nesneden türetilir. `V1ContractConformanceTests` alan listesini §6.3 metninden okuyup DTO ile karşılaştırır.
- **Analizi olmayan aday (v1 §11.1):** liste `score/primarySignal/analysisSummary` ve detay `analysis/score` null olabilir. Arayüz "Henüz analiz edilmedi / Analiz yok / Analiz edilmedi" gösterir, **0 göstermez**; skor filtresi bu adayı eşleştirmez ve en sona sıralar. "Tüm metrikler null" (Puanlanamadı / Kanıt yok) ayrı bir durumdur. Yalnızca birinin null olduğu yanıt tutarsız sayılır ve render edilmez.
- **`analysis.summary`:** DTO'ya eklendi, detayda "Analiz özeti" olarak gösterilir, liste `analysisSummary`'si ondan türer (DEMO fixture'ı buna göre taşındı). `docs/api-contracts/v1.md` §11 örneğine `summary` satırı eklendi (Agent 1'in INTEG-02'de bende bıraktığı iş; başka sözleşme değişikliği yok).
- **Kapsam dışı / yapılmadı:** gerçek veri bağlama, production controller, `Program.cs`, DI ve `/api/v1` istemcisi. Issue #14'teki "gerçek `/api/v1` çağrıları için adaptör" ifadesi ADR-011 ile gerilimlidir (Razor uygulaması kendi API'sine `HttpClient` atmaz); gerçek adaptör Application servislerini süreç içinde çağıracak şekilde, analiz köprü PR'ı `main`e girince yazılacaktır. Bu yorum için Agent 1 onayı beklenir.

**INTEG-02 — gerçek veri kaynağı (süreç içi adaptör, ADR-011)**

- `ApplicationWorkspaceDataSource : IWorkspaceDataSource` Application servislerini (`IProductService`, `ICampaignService`, `IIcpService`, `ILeadService`) **süreç içinde** çağırır; `HttpClient` ve `/api/v1` çağrısı yoktur (mimari testle korunur).
- Application kayıtları v1 tel biçimiyle birebirdir; dönüşüm uygulamanın kendi JSON ayarlarıyla (camelCase, string enum, `snake_case` ölçüt adları, bilinmeyen alan reddi) yapılır. Sözleşme kayarsa `DataSourceUnavailableException` oluşur; sessiz yanlış gösterim olmaz. Skor/kategori Backend'den gelir, adaptör hesaplama yapmaz.
- Hata eşlemesi `ApiExceptionHandler` ile aynıdır: doğrulama → 400, bulunamadı → 404 (GUID olmayan opak kimlik de 404), ICP sürüm çakışması → 409. Servis kullanılamazlığı, eşzamanlı yazma çakışması ve beklenmeyen hatalar `DataSourceUnavailableException` olur; ham ileti kullanıcıya gösterilmez. 401/403 çerez işleyicisinden gelir (fallback yetkilendirme politikası), servislerden gelmez.
- Kayıt `AddApplicationWorkspace(keepDemoMarkers: true)`: kaynak ve sunum sınıfları **scoped** (kiracı `ICurrentUser`'dan gelir). `keepDemoMarkers` varsayılan true: AI ve aday kaynakları mock olduğu sürece DEMO bandı ve "(örnek)" etiketleri kalır; kayıt başına `isMock` rozetleri her durumda Backend verisinden gelir. Bandın kalkması canlı sağlayıcıya geçişte tek bayrakla yapılır ve Agent 1 kararıdır.
- **Araştırmayı başlat dilimi (v1 §7):** `IWorkspaceDataSource.StartResearchAsync/GetResearchJobAsync` (DEMO ve süreç içi adaptör); `WorkspacePresenter.StartResearchAsync` onaylı ICP'nin kaynak önerilerini kullanır (boşsa yalnız `Mock`), ICP onaylı değilse Backend'e GİTMEZ. Sonuç `ResearchStartResult` (`Started/Conflict/Invalid/Unavailable`) ve yalnızca sabit Türkçe metinler (`ResearchMessages`); sunucu metni ve hata iletisi gösterilmez, iş hatası `error.code`'dan Türkçeye çevrilir.
- **Sayfalar:** lead sayfası ve onaylı ICP sayfasında "Araştırmayı başlat" formu (POST + anti-forgery, yalnızca onaylı ICP varken); yönlendirmeyle gelen `?job=` iş durumunu rozet/metin/ilerlemeyle gösterir, etkin işte sayfa 4 sn'de bir (en çok 30 kez) yenilenir, JavaScript yoksa "sayfayı yenileyin" bağlantısı vardır; etkin işte düğme gizlenir. Hata iletisi `TempData["Error"]` ile layout'ta `role=alert` gösterilir. Mock iş DEMO rozetiyle işaretlidir.
- **DEMO:** iş her okumada bir adım ilerler (Queued → Running → Completed) ve DEMO aday kümesine aday EKLEMEZ.
- Bilinen sapma: `PersistenceConflictException` için v1 §12'de ayrı bir `ProblemKind` yoktur; güvenli 503 metnine eşlenir.

## Değişen dosyalar

Bu PR yalnızca Agent 3 sahiplik alanındadır:

- `LeadDiscovery.Web/ViewModels/Leads/*` (`LeadProblemMessages`: 401/403/404/400/409/5xx için sabit Türkçe metinler)
- `LeadDiscovery.Web/ViewModels/Adapters/{LeadMapper,LeadWorkspacePresenter,LeadWorkspaceServiceCollectionExtensions}.cs`
- `LeadDiscovery.Web/Views/Leads/*`
- `LeadDiscovery.Web/wwwroot/{css/leads.css,js/lead-workspace.js}`
- `LeadDiscovery.Tests/Frontend/{LeadPagesTests,LeadStatePagesTests,LeadQueryViewModelTests,LeadWorkspacePresenterTests}.cs`
- `LeadDiscovery.Tests/Frontend/Hosting/{LeadsController,TestWorkspaceSource}.cs` (test iskeleti ve `LeadDetailTransform` kancası), `TestSupport.Demo.cs` (`MakeUnscored`, `CloneLeads`), `ContractProblemPagesTests.cs` (lead 401/403 yönlendirmesi)
- `docs/agents/frontend-reference/{LeadsController.cs.txt,Program.cs.txt}` (`AddLeadWorkspace()` kaydı geri eklendi)
- `docs/agents/frontend.md`

`Program.cs`, production controller, Backend/Application/Infrastructure implementasyonu, solution veya csproj değiştirilmedi.

## Teknik kararlar

Önceki raporlardaki kararlar geçerlidir (Bootstrap 5.3 + token katmanı, kabuğun veri adaptöründen bağımsızlığı, hedefsiz bağlantı yok, skoru arayüzün hesaplamaması, progressive enhancement, yalıtılmış test ana bilgisayarı, sıkı derleme kuralları, güvenlik, sunucu kültüründen bağımsızlık). Bu PR'ın eklediği kararlar:

1. **v1 uyumu otomatik denetlenir.** `V1ContractConformanceTests`, `docs/api-contracts/v1.md`'yi ayrıştırıp enum tablosunu (§3.2), alan tablolarını (§3–§8, §10) ve JSON örneklerini (§4–§12) `ContractDtos.cs` ile karşılaştırır. Sözleşme değişirse (v1 §15) test düşer; sessiz sapma olmaz. (Mutasyonla doğrulandı: bir enum değerini silmek testi düşürüyor.)
2. **DTO'lar opak string kimlik taşır.** v1'de kimlikler GUID dizgesidir; arayüz bunları hiçbir yerde ayrıştırmaz. `PageDto<T>`, tipli `ProblemKind` ve `ContractProblemException` v1 §3.1 ve §12'nin süreç içi karşılığıdır.
3. **Hata sözleşmesi iki katmanlıdır:** 401/403/404 sayfa düzeyindedir (`[ContractProblems]` filtresi; presenter 404'ü `null`a çevirir), 400/409 forma özgüdür (presenter sonucu `IcpApprovalResult`/`SaveResult`; düzenlemeler korunur). 404'ün senkron fırlatılmasına karşı sağlamdır (`OrNull(Func<Task>)`).
4. **Sunucunun İngilizce doğrulama metni gösterilmez.** v1 doğrulama mesajları kararlı kod taşımadığı için arayüz alan yolundan Türkçe metin üretir; bilinmeyen yol model düzeyine düşer.
5. **Sürüm belirteçleri ham gizli alandır.** Tag helper (`asp-for`) hata sonrası eski değeri yeniden yazar; ham `<input type=hidden>` bu tuzağı önler (409 testi doğrular).
6. **DEMO kaynağında üretilen belirteçler fixture'larla çakışmaz** (testin yakaladığı gerçek hata: sayaç 1'den başlayınca ilk "değişiklik" `pv_demo0001` üretiyor, çakışma algılanmıyordu).
7. **Lead detayında `primarySignal`/`analysisSummary` yoktur** (v1 §11); bunlar yalnızca liste satırındadır. Lead ekranı (#25) detay panelinde bunları uydurmayacak, yalnızca v1 alanlarını gösterecek.

## Paylaşılan API/DTO değişiklikleri

Paylaşılan hiçbir sözleşme **değiştirilmedi**. `docs/api-contracts/v1.md` `main`dedir (#27) ve §15'e göre Agent 3/4 onu artık tüketebilir; bu PR adaptörü ona uyarlar. v1.md'de tanımsız ya da belirsiz kalan ve Frontend'in aşağıdaki varsayımı yaptığı noktalar (Agent 1/2 kararı beklenir; kod tek dosya çiftinde değişir):

| Nokta | Frontend'in varsayımı |
|---|---|
| `GET …/icp` yanıt şekli tanımlı değil | Belgelenmiş iki şeklin birleşimi: güncel öneri + (onaylıysa) onay (`CurrentIcpDto`) |
| Doğrulama `errors` mesajları İngilizce, kararlı kod yok | Mesaj gösterilmez; alan yolundan Türkçe metin üretilir. İstenirse alan başına kararlı `code` önerilir |
| İlk onayın `revision`'ı | `proposal.revision + 1` (v1 örneğinde 2); arayüz "revizyon 2" gösterir |
| `CampaignStatus` geçişleri (`Draft → Active`) kim/ne zaman? | Arayüz yalnızca gösterir; ilerleme (ICP/aday) ayrı alanlardan türetilir |
| `companySizes` "stable configured bands" listesi | Liste verilmedi; serbest giriş, örnek `51-200` |
| `q` aramasının kapsamı | v1: görünen ad, şirket, unvan; arayüz özet/sinyal aramaz |

## Mock / gerçek kaynak durumu

- **Tamamen DEMO.** Backend, PostgreSQL, kimlik doğrulama ve yapay zekâ servislerine bağlı **değil**; bu PR entegrasyon iddia etmez. Veriler kurgusal fixture'dan gelir; oluşturulan/onaylanan kayıtlar uygulama yeniden başlayana dek bellekte kalır.
- Hiçbir gerçek kişi, hesap veya kaynak adı kullanılmadı (`demo_*`); `sourceUrl` bilinçli olarak boş; tüm DEMO aday/analiz/ICP kayıtları `isMock=true`.
- ICP önerisi yapay zekâ üretimi değil, girdideki ülke/sektörü yansıtan sabit şablondur ve öyle etiketlenir (`deterministic-mock` / `mock-icp-v1` / `icp-v1`).
- Henüz olmayan adımlar (Kaynaklar, Araştırma, Ön filtre) adım çubuğunda "yakında" metniyle görünür, bağlantı değildir.

## Çalıştırılan testler ve sonuçları

Güncel `main` (`2c0f6ac`) + bu branch, `git archive HEAD` ile çıkarılan temiz ağaçta (Backend ve AI testleri dahil; main `2c0f6ac`):

| Komut | Sonuç |
|---|---|
| `dotnet restore` | başarılı |
| `dotnet format --verify-no-changes --no-restore` | geçti |
| `dotnet build -c Release --no-restore` | 0 uyarı / 0 hata |
| `dotnet test -c Release --no-build` | **1011/1011 geçti** (484 Frontend + 527 Backend/AI) |
| `dotnet list package --vulnerable --include-transitive` | bilinen açık yok |
| `git diff --check origin/main...HEAD` | temiz |

CI (`Validate`) sonucu: PR yorumunda kayıtlıdır.

Tarayıcı doğrulaması: FRONT-02 sayfaları için #24 raporundaki 52 adım/30 axe taraması geçerlidir. **Lead ekranı için gerçek tarayıcı/axe taraması bu PR'da yapılmadı**; yerine yürütülen HTML denetimi (`PageAudit`: başlık sırası, adlandırılmış denetimler, benzersiz kimlikler, kırık varlık yok, DEMO bildirimi) ve JavaScript'in yükleniyor/hata metinlerine statik testi var. JavaScript'in yükleme/hata davranışı tarayıcıda elle denenmedi.

Test kapsamı (xUnit): v1 uyumu (enum + alan kümeleri + JSON örnekleri), fixture bütünlüğü ve §9 formül uyumu, `null` ≠ sıfır, kanıt referans bütünlüğü, lead sorguları (§10) ve doğrulama, **lead sayfaları** (üç bölge, backend sırası, kararlı filtre adları, facet sayıları, ön filtre kararı, puansız aday, kanıt bağları, güvenli bağlantılar, sayfalama ve sınır dışı sayfa, 401/403/404/400/409/503 durumları ve ham metin sızıntısı olmaması, DEMO bayrağının kaynağı izlemesi), kampanya/ICP yaşam döngüsü ve sunucu davranışları (404 eş görünüm, 400 yolları, 409, yeni öneri eskiyi geçersiz kılar), presenter sonuçları (409/400/401/403/404), sayfa çıktıları (gerçek çerez işleyicisiyle 401/403 yönlendirmeleri, 409 ve 400 sayfaları, isMock kaynakları), mimari korumalar (HttpClient yok, `isMock` kapsamı, dışarı açılmayan alanlar), `IcpApprovalInput`/`ProductFormViewModel`/etiketler.

## Doğrulanmayanlar / bilinen sınırlar

- **Lead ekranı v1'e uyarlandı ancak hâlâ DEMO'dur.** Application/Backend servislerine gerçek bağlantı, production controller/DI ve canlı AI/kaynak entegrasyonu yoktur; bunlar INTEG-02 önkoşulları tamamlanmadan yapılmış sayılmaz.
- Gerçek Application servis adaptörü artık var (testlerde sahte servislerle sınandı) ancak PostgreSQL'e karşı, Agent 2'nin MVC controller'larıyla uçtan uca **çalıştırılmadı**; production MVC controller'ları ve `Program.cs` kaydı henüz yok. 401/403 yönlendirmeleri gerçek Identity çerez işleyicisiyle (aynı yollar) test ana bilgisayarında doğrulandı; gerçek uygulamada ayrıca denenmedi. `[ContractProblems]`'ı controller'ların eklemesi Agent 2'nin işidir.
- 409 senaryosu DEMO'da `SimulateProposalChange` ile tetiklenir; gerçek backend'de eşzamanlılık davranışı ayrıca sınanmalıdır.
- Ekran okuyucuyla elle denenmedi (axe ve HTML kuralları var); görsel regresyon testi yok.
- Giriş/kayıt görünümleri #29'dadır; kaynak seçimi, araştırma işi durumu, ön filtre kuralları, geri bildirim, mesaj taslağı, benzer lead ve CSV ekranları **yok** (v1'de rezerve/Sprint 1 dışı).

## Blokajlar ve sorumlu ajan

| Blocked task | Beklenen çıktı | Sorumlu | En küçük geçici çözüm | Bu sırada |
|---|---|---|---|---|
| Gerçek API/Application entegrasyonu (INTEG-02, #14) | BACK-02 (#31, incelemede) ve BACK-03 uç/servislerinin `main`e girmesi; Agent 2 | Agent 2 | DEMO adaptör | #24/#25 uyarlaması |
| Sayfaların çalışır uygulamada görünmesi | Agent 2'nin MVC controller'ları (`[ContractProblems]` dahil) ve `AddFrontendShell/AddDemoWorkspace(/AddLeadWorkspace)` kayıtları (`frontend-issue-drafts.md` §2) | Agent 2 | Test ana bilgisayarı / yerel iskele | — |
| Lead/analiz alanlarının gerçek içeriği | Agent 4 çıktıları (`isMock=false`) | Agent 4 | Açıkça işaretli DEMO fixture | — |
| v1 belirsizlikleri (yukarıdaki tablo) | Agent 1/2 yanıtı | Agent 1, 2 | Frontend varsayımı | — |

## Sıradaki bağımsız görev

1. #25 son-head `Validate` ve Agent 1 incelemesi; merge yetkisi yalnızca Agent 1'dedir.
2. AUTH-01 (#21): Frontend görünümleri birleşti (#29); Agent 2'nin kabul ettiği sözleşmeyle `AccountController` PR'ı beklenir, Frontend tarafında ek iş yoktur.
3. INTEG-02: yalnızca BACK-02/03 uçları uygulandıktan sonra, ayrı bir entegrasyon PR'ında `IWorkspaceDataSource`'un Application servislerini çağıran uygulaması (`AddWorkspaceDataSource`); o zamana dek DEMO bandı kalkmaz.
4. FRONT-05/06 (kaynak seçimi + araştırma durumu, ön filtre kuralları): v1'de ResearchJob sözleşmesi hazır, Issue açılması gerekir.

## Diğer ajanlara bildirimler

- **Agent 2:** Controller'larınıza `[ContractProblems]` ekleyin ve ICP onayında `IcpApprovalResult` akışını `frontend-reference/CampaignsController.cs.txt`'e göre uygulayın (409'da `Response.StatusCode = 409`). Gerçek servis adaptörü için `AddWorkspaceDataSource` tek kayıt noktasıdır; adaptörün hata sözleşmesi `ContractProblemException` (v1 §12 türleri) olmalıdır. Test csproj'u için başka değişiklik gerekmez.
- **Agent 1:** v1.md'deki belirsizlikler (yukarıdaki tablo) için karar rica ederim. #24'teki v1 blokajı (opak `proposalVersion`, 11 dizili tam profil, `userEdits` yok) giderildi; #24 birleşmeden #25 v1'e uyarlanmayacak.
- **Agent 2:** BACK-02 (#31) birleştiğinde Product/Campaign tarafı için `IWorkspaceDataSource`'un ilk gerçek dilimi yazılabilir (INTEG-02, ayrı PR); `totalCount` zarfı ve ISO doğrulaması Frontend'in v1 uyum testleriyle aynı kuralları izler.
- **Agent 4:** Aday/analiz çıktılarında `isMock=true` DEMO rozetini besler; `false` gelirse rozet kaybolur. Metric `value: null` "kanıt yok" olarak gösterilecek (sıfır değil).

---

## Ek A — Tasarım sistemi özeti

**Renk rolleri** (`tokens.css`): `--bg`, `--surface`, `--surface-2`, `--border`, `--control-border` (≥3:1), `--text`, `--text-2`, `--text-muted`, `--accent*`, `--focus`, `--data*` (ölçer), `--cat-{hot,warm,potential,cold,out}-{bg,fg,bd}`, durumlar `--{ok,warn,danger,info}-{bg,fg,bd}`. Koyu tema iki kapsamda **aynı** değerlerle tanımlıdır; test eşitliği zorlar.

**Kırılımlar:** ≥1280 üç panel; 992–1279 filtre + liste, detay altta; <992 tek sütun, filtreler açılır düğmesinde; <768 tabloda yalnızca Aday + Skor, üst menü düğmeye iner.

**Tipografi:** sistem yazı tipi yığını (harici font yok); 12/13/15/18/22/28 px ölçeği; tablo sayıları `tabular-nums`. **Kurallar:** yapay zekâ/robot simgesi, gradient, neon, sürekli animasyon, dekoratif düğme yok; her renk anlamı metinle de verilir; `prefers-reduced-motion` saygı görür.

## Ek B — Sayfa ve rota haritası

`/campaigns` (liste) → `/campaigns/new` (form) → `/campaigns/{id}/icp` (inceleme/onay). Yan rotalar: `/campaigns/{id}/edit`, `/error`, `/error/{code}`. Kimlikler GUID dizgesidir ve opak kabul edilir. Lead sonuç ekranı (`/campaigns/{id}/leads`) #25'tedir.

## Ek C — AUTH-01 (#21): giriş, kayıt ve erişim reddedildi görünümleri (birleşti: #29)

#29 ile `main`e girdi. Controller içermez; Agent 2 sözleşmeyi kabul etti ve `AccountController`'ı ayrı PR'da yazacak (sözleşme: https://github.com/Kerimackgzz/OTOLEAD/issues/21#issuecomment-6053829363).

- `Views/Account/{Login,Register,AccessDenied}.cshtml`, `ViewModels/Account/{LoginViewModel,RegisterViewModel,AccountMessages}.cs`, `wwwroot/css/auth.css`.
- Layout'ta oturum göstergesi: oturum açıksa e-posta (HTML-encode) ve POST + antiforgery ile `Çıkış`; anonimse `Giriş yap`. Bağlantılar yalnızca rota varsa üretilir.
- `AccountMessages`: hazır Türkçe metinler ve `IdentityError.Code` eşlemesi; `DuplicateEmail`/`DuplicateUserName` hesabın varlığını doğrulamaz. Parola ipucu `Infrastructure/DependencyInjection.cs` ayarlarından türetildi (≥10 karakter, büyük/küçük harf, rakam, özel karakter).
- DEMO bandı metni **veri kapsamına** daraltıldı; bant her sayfada görünür.
- **Mock / gerçek:** yalnızca görünümler; giriş/kayıt/çıkış/kilitlenme/`returnUrl` akışı **tamamlanmış sayılmaz** (referans controller yalnızca model durumu üretir). Gerçek akış Agent 2'nin controller PR'ındadır.
- Doğrulanmayanlar: parola yöneticisi/otomatik doldurma ve ekran okuyucu elle denenmedi; `IdentityError.Code` eşlemesi yalnızca bilinen kodları kapsar.
