# Frontend Issue / yorum taslakları

Durum: 2026-10-05 — §1 yayımlandı (Issue #3 yorumu) ve Agent 1'in ara uzlaşma yorumunda büyük bölümüyle kabul edildi. §2 ve §4–6 hâlâ taslaktır; §3 (giriş/kayıt) #21 AUTH-01 ile karşılandı. Orchestrator veya kullanıcı GitHub'a taşıyabilir. Metinler `07_GITHUB_RAPOR_VE_ISSUE_SABLONLARI.md` şablonuna göre hazırlandı.

---

## 1. [COORD-03] Frontend tüketici görüşü

- Sorumlu ajan: 3 (Frontend)
- Öncelik: P0 — INTEG-02'nin ön koşulu
- İlgili sprint: Sprint 1
- Bağımlı Issues: #3 COORD-03, #8 BACK-03, #14 INTEG-02
- Sahip olunan dosyalar: yok (yorum); etkilenen frontend dosyaları `ViewModels/Adapters/ContractDtos.cs`, `WorkspaceMapper.cs`
- Durum: 2026-10-05 tarihinde Issue #3'e yorum olarak gönderildi; **aşağıdaki metin yayımlanan yorumun kendisidir.** Agent 1 aynı gün ara uzlaşma yorumunda tam normalize ICP onayı + opak `proposalVersion` (409 `urn:leaddiscovery:problem:icp-version-conflict`), özgün öneriyi okuma ucu, kampanya liste özeti, `needSignals`/`targetIndustries`, lead filtre/facet, score breakdown birimi (`rawScore`, `weight`, `weightedScore`), süreç içi çağrı (ADR-011) ve giriş/kayıt için #21'i kabul etti; `isMock` Product'ta kullanılmaz, sağlayıcı çıktılarında zorunludur. Nihai metin Agent 2'nin `docs/api-contracts/v1.md` PR'ındadır.

### Yayımlanan yorum
## Agent 3 — Frontend tüketici görüşü (COORD-03)

**Durum:** Arayüz bugün **yalnızca DEMO**dur (bellek içi adaptör + kurgusal fixture); backend'e veya yapay zekâya bağlı değildir. FRONT-01/02/03 yerelde hazır, BACK-01 (#4) birleşince üç PR olarak gelecek (#5, #9, #10). Aşağıdaki kararlar arayüzdeki **tek değişim noktası** olan `ContractDtos.cs` + `WorkspaceMapper.cs` için gerekli; karar gelene kadar gerçek API bağlantısı yapılmayacak ve DEMO işaretleri kalkmayacak.

Agent 1'in (30 Eyl) ve Agent 2'nin (5 Eki) önerilerine **katılıyorum**: `/api/v1`, GUID/UTC/string enum, RFC 7807, `{ items, page, pageSize, totalCount }`, **tam normalize ICP + `proposalVersion`**, kampanya bağlamlı lead uçları, cookie tabanlı Identity. Arayüz zaten dokuz kriter listesinin tamamını gönderecek biçimde yazıldı; kısmi `userEdits` istemiyoruz.

### Karar talepleri

**1. Tam normalize ICP onayı**
- İstek: `proposalId`, `proposalVersion` ve dokuz liste (`segments, countries, industries, subIndustries, companySizes, jobTitles, interests, positiveKeywords, negativeKeywords`). Arayüz her zaman dokuzunu da gönderir; boş liste "bilerek boş" demektir (eksik alan "değişmedi" anlamına gelmesin).
- `proposalVersion` opak bir değer mi (sayı/ETag)? Arayüz GET yanıtındaki değeri aynen geri gönderir.
- Sürüm uyuşmazlığı için **`409 Conflict`** + sabit bir `ProblemDetails.type` öneriyoruz. Arayüz kullanıcının düzenlemelerini koruyup "öneri güncellendi, yenileyin" gösterir.
- Yanıt, yeni revizyonun tam ICP'sini (`proposalVersion`, `revision`, `status`, `approvedAt`) dönsün; ek GET gerekmesin.
- Onaylı ICP'de "önerilenden kaldırılanlar / sizin eklediğiniz" ayrımını gösteriyoruz (izlenebilirlik). Bunun için öneri revizyonunun değerleri de gerekir (`proposedValues` ya da `GET …/icp/revisions/{n}`). Sağlanmayacaksa arayüz bu ayrımı gerçek API'de kendiliğinden gizler — karar verelim.

**2. Kampanya liste özet alanları** (`GET /api/v1/campaigns` öğesi)
`id, name, status`, `product { id, name, salesModel, country }`, `icpStatus` (`None|Proposed|Approved`), `leadCount`, `createdAt`, `isMock`. Aksi hâlde liste için N+1 çağrı gerekir. `status` değer kümesi de tanımlanmalı (bilinmeyen değerleri ham gösteririz).

**3. `needSignals` (ve hedef sektör)**
ICP şemasına `needSignals: string[]` ekleyelim (ortak prompt Aşama 2: "olası ihtiyaç ve satın alma sinyalleri"; şu an şemada yok). Aynı şekilde `Product.targetIndustries: string[]` (Aşama 1: "varsa hedeflenen sektörler").

**4. Lead filtre ve facet alanları**
- Sorgu (`GET …/campaigns/{campaignId}/leads`): `minScore, maxScore, category[], platform[]` (= `candidate.sourceType`), `industry[], location[], q, prefilterDecision` (ya da `reviewOnly`), `sort` (`score_desc|score_asc|date_desc|name_asc`), `page, pageSize`.
- Yanıt: `items, page, pageSize, totalCount` **ve `facets`** (`platforms[], industries[], locations[]`). Facet seçenekleri filtrelenmemiş tüm kampanyadan gelsin; aksi hâlde filtre paneli seçtikçe daralır.
- Satır: `candidate { displayName, sourceType, sourceContext?, location?, industry?, collectedAt, isMock }`, `score { totalScore, category, confidence }`, `primarySignal`, `analysisSummary`, `intentLevel`, `prefilterDecision` (`Included|Excluded|NeedsReview`) + `reviewReason?`. `category`: `Hot|Warm|Potential|Cold|OutOfScope`.

**5. Evidence ve score breakdown şekli** (Agent 1'in tipli önerisine katılıyoruz; birimler netleşsin)
- `breakdown[]: { criterion, rawScore, weight, weightedScore }`. Öneri: `rawScore` 0–100, `weight` 0–1 (toplam 1), `weightedScore` = puan katkısı ve toplamı `totalScore`. Arayüz "katkı / azami" olarak `weightedScore / (weight × 100)` gösterir.
- `criterion` sabit anahtar kümesi olsun (örn. `purchase_intent, product_fit, price_fit, activity, interest_fit, decision_authority, company_fit`). Türkçe etiketi arayüz üretir; bilinmeyen anahtarı ham gösterir, etiket uydurmaz.
- `evidence[]: { sourceType, sourceUrl?, summary, observedAt }`. `sourceUrl` yalnızca `http/https`; arayüz diğer şemaları ayrıca süzer.
- Detayda ayrıca: `needSignals[], uncertainties[], whyFit[], whyNotHigher[], missingData[], provider/model, promptVersion, weightVersion, analysedAt, isMock`.

**6. 401 / 403 / 404 ve hata gövdesi**
Agent 2'nin önerisini (API: `401/403` durum kodu; MVC: yönlendirme) kabul ediyoruz. Arayüz davranışı:
- MVC `401` → `/account/login?returnUrl=…`; `403` → "erişim yok" sayfası.
- **Başka kiracıya ait kayıt `404`** (varlığı sızdırılmaz) → "bulunamadı" sayfası.
- `400` `ValidationProblemDetails.errors` anahtarları **istek alan adlarıyla (camelCase)** eşleşsin; arayüz bunları form alanlarına ve hata özetine bağlar.
- `5xx`/zaman aşımı → "yüklenemedi" + başvuru kodu; bunun için `ProblemDetails.traceId` istiyoruz. `detail` metnini son kullanıcıya göstermeyiz; `type`/kod → Türkçe ileti eşlemesini arayüz yapar.

**7. Çağrı biçimi (karar)**
Razor sayfalarının Application servislerini **süreç içinde** çağırmasını öneriyoruz; `/api/v1` tarayıcı JS'i (detay paneli yenileme gibi) ve dış istemciler içindir. Sunucu tarafında kendi API'mize `HttpClient` + cookie iletimi gereksiz karmaşıklık ve çift serileştirme getirir. Onaylanırsa INTEG-02, `IWorkspaceDataSource`'u Application servisleriyle uygular; aynı hata sözleşmesi (yukarıdaki 6) servis sonuçlarına da uygulanır.

**8. Giriş / kayıt sayfaları**
Cookie yönlendirmesi `/account/login` ve `/account/access-denied` sayfalarını varsayıyor; MVP kapsamında "giriş/kayıt" var ama FRONT-01…03'te yok. Controller (Agent 2) ve görünüm (Agent 3) sahipliği için ayrı bir Issue açılmasını öneriyoruz (FRONT-04). Arayüz tarafı hazır olana kadar mock oturumla ilerlenir.

**9. Küçük maddeler**
- `Product.country` ISO 3166-1 alpha-2 (`GB`): arayüz serbest metinden ISO kodlu seçim listesine geçecek.
- Fiyat ve `solvedProblem` isteğe bağlı kalsın; fiyat girildiyse para birimi zorunlu.
- Her yanıtta `isMock` bulunsun; DEMO rozeti yalnızca bununla beslenir.
- Önerisi olmayan kampanyada `GET …/icp` için `404` mü, açık bir "manuel" durumu mu? (Arayüz her iki durumda da boş formu gösterir.)

### Arayüz tarafı taahhüdü
Kararlar `v1.md`'ye girince `ContractDtos.cs` + `WorkspaceMapper.cs` güncellenir, DEMO fixture yeni şekle çevrilir ve örnek yanıt olarak ilgili PR'a eklenir. Sözleşme değişikliği onaylanana kadar kod "entegre" diye sunulmaz.

---

## 2. [FRONT-INTEG-01] Controller ve composition root sözleşmesi

- Sorumlu ajan: 2 (Backend) — frontend gereksinimini tanımlar
- Öncelik: P0
- İlgili sprint: Sprint 1
- Bağımlı Issues: BACK-01 (#4)
- Sahip olunan dosyalar: `Program.cs`, `Controllers/*`, test csproj (Agent 2); `docs/agents/frontend-reference/*` (Agent 3, yalnızca referans)
- Durum: Test paketi konusu Agent 1'in PR #20 nihai kararıyla çözüldü: `AngleSharp` `1.8.2` PackageReference satırı #5 (FRONT-01) PR'ında, başka csproj değişikliği olmadan eklenir. Bu bölümün kendisi hâlâ taslaktır.

### Amaç

Frontend görünümlerinin çalışması için Web projesinde bulunması gerekenleri Agent 2'ye bildirmek. Görünümler ve ViewModel'ler hazır; eksik olan yalnızca ince controller'lar ve üç DI satırıdır.

### Uygulanacak adımlar

1. `Program.cs` içine şu kayıtları ekle: `builder.Services.AddFrontendShell();` (PR #23, birleşti), `builder.Services.AddDemoWorkspace();` (PR #24) ve `builder.Services.AddLeadWorkspace();` (PR #25). `AddDemoWorkspace` INTEG-02'ye kadar geçerlidir; gerçek adaptör `builder.Services.AddWorkspaceDataSource(sp => <Application servislerini süreç içinde çağıran IWorkspaceDataSource>)` ile kaydedilir ve DEMO bandı kaynağın `IsDemo=false` demesiyle kendiliğinden kalkar. `AddControllersWithViews()` ve `MapControllers()` (öznitelik yönlendirme) gerekli.
2. `docs/agents/frontend-reference/` altındaki üç controller'ı referans alarak şu rotaları sağla (aksiyon adları görünümlerdeki `asp-action` çağrılarıyla eşleşmeli):

| Rota | Controller.Action | Model |
|---|---|---|
| `GET /` ve `GET /campaigns` | `Campaigns.Index` | — |
| `GET/POST /campaigns/new` | `Campaigns.New` / `Create` | `ProductFormViewModel` |
| `GET/POST /campaigns/{id}/edit` | `Campaigns.Edit` / `Update` | `ProductFormViewModel` |
| `GET/POST /campaigns/{id}/icp` | `Campaigns.Icp` / `ApproveIcp` | `IcpApprovalInput` |
| `GET /campaigns/{campaignId}/leads` | `Leads.Index` | `[FromQuery] LeadQueryViewModel` |
| `GET /campaigns/{campaignId}/leads/{leadId}/detail` | `Leads.Detail` (parça görünüm) | — |
| `GET /error`, `/error/{code}` | `System.Error` / `StatusCodePage` | — |

3. Controller'lar iş mantığı içermez: `WorkspacePresenter` (kampanya/ICP) ve `LeadWorkspacePresenter` (lead) çağırır, sonucu döner; bulunamayanda `NotFoundPage` görünümü ve `404`, lead veri kaynağı hatasında `503`. Hata ve bulunamadı sayfaları fallback policy nedeniyle `[AllowAnonymous]` olmalıdır.
   - **Controller'lara `[ContractProblems]` ekleyin** (Frontend'in `ViewModels/Adapters/ContractProblemsAttribute.cs` dosyası): v1 §12'deki 401 → `Challenge()` (Identity çerez işleyicisi `/account/login?ReturnUrl=…`), 403 → `Forbid()` (`/account/access-denied`), 404 → bulunamadı sayfası (eksik ve başka kiracının kaydı aynı sayfa).
   - ICP onayında presenter sonucuna göre: `Approved` → PRG; `Invalid` (400) → hataları `ModelState`'e `FormError.Key/Message` ile ekleyip `Icp` görünümünü yeniden göster; `Conflict` (409) → `Response.StatusCode = 409` ile `Icp` görünümünü `result.Review` ile göster (kullanıcının düzenlemeleri ve yenilenmiş sürüm belirteci içindedir). Ayrıntı: `frontend-reference/CampaignsController.cs.txt`.
   - Sunucunun İngilizce doğrulama metni kullanıcıya gösterilmez; presenter alan etiketli Türkçe metin üretir ve `traceId`'yi "Başvuru kodu" olarak ekler.
4. Tüm `POST`lar `[ValidateAntiForgeryToken]` taşır (formlar token'ı `form` tag helper'ı ile otomatik ekler).
5. `app.UseStatusCodePagesWithReExecute("/error/{0}")` ve `MapStaticAssets()`.
6. Test projesine yalnızca `AngleSharp` `1.8.2` paketi gerekir ve #5 ile eklenir (Agent 1 kararı); `Microsoft.AspNetCore.Mvc.Testing` ve Web projesine referans zaten vardır. Frontend testleri `Program`'a bağlı değildir.
7. **Test ana bilgisayarı:** `Program.cs` tüm sayfalar için kimlik doğrulamayı zorunlu kılıyor (fallback policy) ve Infrastructure PostgreSQL gerektiriyor. Frontend sayfa testleri bu yüzden `Program`'a bağlanmaz; test projesi kendi yalıtılmış ana bilgisayarını kurar (Web derlemesinden yalnızca derlenmiş Razor görünümleri + test derlemesindeki referans controller'lar + DEMO adaptör; `Tests/Frontend/Hosting/`). Backend'in controller/DI/kimlik değişiklikleri bu testleri kırmaz.
8. `dotnet new mvc` şablonunun `Views/Shared/_Layout.cshtml`, `_ViewImports.cshtml`, `Views/Home/*`, `wwwroot/css/site.css`, `Models/ErrorViewModel.cs` dosyalarını **eklemeyin veya silin**; bunların yerine frontend PR'ındaki dosyalar geçer (çakışma çözümünde frontend sürümü esas alınır).

### API/DTO etkisi

Yok (v1 sözleşmesi değişmedi). Görünümlerin veri kaynağı `IWorkspaceDataSource` arayüzüdür (`ViewModels/Adapters`); DTO'lar `docs/api-contracts/v1.md` ile `V1ContractConformanceTests` tarafından otomatik karşılaştırılır.

### Kabul kriterleri

- [ ] `dotnet build` ve `dotnet test` (frontend testleri dahil) CI'da geçer.
- [ ] Yukarıdaki rotaların hepsi `200/302/404/503` beklenen durumlarını verir (gerçek `Program` ile elle/duman testiyle doğrulanır; Frontend testleri yalıtılmış ana bilgisayarda çalışır).
- [ ] `dotnet format --verify-no-changes` geçer.

### Riskler / blokajlar

BACK-01 (#20) birleşti (`72e73ba`). Sıra: #5 → #9 → #10; giriş/kayıt #21 AUTH-01 ile; gerçek API bağlantısı `v1.md` yayımlanınca INTEG-02.

---

## 3. [FRONT-04] Giriş / kayıt sayfaları ve oturum göstergesi — **#21 AUTH-01 ile karşılandı** (Frontend görünümleri `feat/auth-cookie-ui-views` dalında; sözleşme: Issue #21 yorumu https://github.com/Kerimackgzz/OTOLEAD/issues/21#issuecomment-6053829363)

> Agent 1 bu işi #21 AUTH-01 olarak açtı (Agent 2: Identity/controller/Application, Agent 3: Views/ViewModels; branch önerisi `feat/auth-cookie-ui`; #4 ve #5'e bağlı). Aşağıdaki taslak yalnızca Frontend tarafının ayrıntı notlarıdır; ayrı bir Issue açılmasına gerek yoktur.

- Sorumlu ajan: 3
- Öncelik: P1
- İlgili sprint: Sprint 1 (MVP kapsamı madde 1)
- Bağımlı Issues: BACK-01/02 (Identity uçları ve cookie akışı — ADR "Identity cookie")
- Sahip olunan dosyalar: `Views/Account/**`, `ViewModels/Account/**`, `wwwroot/**`

### Amaç

Kullanıcı kayıt/giriş/çıkış ekranları ve üst çubukta oturum göstergesi. Yetkisiz isteklerin giriş sayfasına yönlendirilmesi.

### Uygulanacak adımlar

1. Giriş ve kayıt formları (e-posta, parola; Türkçe doğrulama; parola politikası iletisi backend'den).
2. Üst çubukta kullanıcı adı + çıkış (POST + anti-forgery).
3. Hata durumları: yanlış bilgi, kilitli hesap, sunucu hatası.
4. Kimlik bilgisi içeren hiçbir alan loglanmaz/önbelleğe alınmaz (`autocomplete` doğru değerleri).

### API/DTO etkisi

Identity uç sözleşmesi Agent 2'den gelmeli (cookie mı bearer mı; hata biçimi).

### Kabul kriterleri

- [ ] Doğrulama, boş/hatalı/başarılı durumlar test edilir.
- [ ] Klavye ve ekran okuyucu ile kullanılabilir (axe temiz).
- [ ] Mock oturum bağlıysa DEMO olarak etiketlenir.

### Riskler / blokajlar

Identity biçimi belli olmadan yalnızca mock oturumla ilerlenir.

---

## 4. [FRONT-05] Kaynak seçimi ve araştırma işi durumu

- Sorumlu ajan: 3
- Öncelik: P1
- İlgili sprint: Sprint 1 sonu / Sprint 2
- Bağımlı Issues: COORD-03 (research-jobs şekli), AI-03 (`ICandidateSource`), BACK-03
- Sahip olunan dosyalar: `Views/Campaigns/Sources.cshtml`, `Views/Campaigns/Research.cshtml`, ilgili ViewModel'ler

### Amaç

Adım çubuğundaki "Kaynaklar" ve "Araştırma" adımlarını gerçek ekranlara çevirmek: önerilen mecraların izinli olarak seçilmesi (izin/kullanım şartı uyarısıyla), araştırma işinin ilerleme/durum (`Pending|Running|Completed|Failed|Blocked`) ve hata gösterimi; mock kaynak açıkça etiketli.

### Uygulanacak adımlar

1. Mecra listesi: ad, neden önerildi, izin durumu; kullanıcı yalnızca onayladıklarını seçer; hiçbir kaynak varsayılan seçili gelmez.
2. Araştırma başlat düğmesi (yalnızca ICP onaylıysa etkin; değilse nedenini söyler).
3. İşin durumu için düzenli yenileme (yalnızca tarayıcıda, iptal edilebilir; `aria-live`), başarısızlıkta tekrar dene.

### Kabul kriterleri

- [ ] Onaysız kaynakla iş başlatılamaz.
- [ ] Yüklenme, hata, boş ve tamamlanmış durumlar test edilir.

### Riskler / blokajlar

Araştırma işi uç sözleşmesi COORD-03'te kesinleşmeli.

---

## 5. [FRONT-06] Ön filtre kuralları ekranı

- Sorumlu ajan: 3
- Öncelik: P2
- İlgili sprint: Sprint 1 sonu / Sprint 2
- Bağımlı Issues: BACK (FilterCriteria uçları)
- Sahip olunan dosyalar: `Views/Campaigns/Prefilter.cshtml`

### Amaç

Kural bazlı ön filtreyi (lokasyon, sektör, büyüklük, pozisyon, anahtar kelime, negatif kelime, son aktivite) düzenlenebilir göstermek; "eksik veri → incelemeye al" davranışını görünür kılmak; kaç adayın eleneceğini uygulamadan önce özetlemek.

### Kabul kriterleri

- [ ] Kural ekle/sil/değiştir; boş, hata ve başarı durumları.
- [ ] "Ayrıca incelenecek" adayları elenenlerden ayrı sayılır.

---

## 6. [FRONT-07] Geri bildirim, mesaj taslağı, benzer lead, CSV (Sprint 2)

- Sorumlu ajan: 3
- Öncelik: P2
- İlgili sprint: Sprint 2
- Bağımlı Issues: geri bildirim / mesaj / benzer lead / CSV uçları (Agent 2), mesaj üretimi (Agent 4)
- Sahip olunan dosyalar: `Views/Leads/_Feedback*.cshtml`, `_MessageDraft.cshtml`, `wwwroot/**`

### Amaç

Lead için iyi/kötü + neden seçimi ve serbest metin; AI mesaj taslağı (ton, uzunluk, dil, resmiyet ayarlarıyla, **asla otomatik gönderilmez**), mesaj değerlendirmesi, "Benzer lead bul" ve CSV indirme durumu. CRM bağlantı durumu yalnızca gerçekten bağlıysa gösterilir.

### Kabul kriterleri

- [ ] Hiçbir çalışmayan/dekoratif düğme yok; uç hazır değilse özellik hiç gösterilmez (devre dışı düğme de değil, açıklama metni).
- [ ] Mesaj taslağı her zaman "Taslak" etiketli; kopyala dışında gönderme eylemi yok.
