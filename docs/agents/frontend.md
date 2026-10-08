# Agent Report

- Agent: 3 — Frontend / UI-UX Owner
- Tarih: 2026-10-05
- Issue: #21 AUTH-01 (Frontend: görünümler ve oturum göstergesi); önceki teslimatlar #5, #9, #10 (PR #23, #24, #25)
- Branch / PR: `feat/auth-cookie-ui-views` (PR numarası açıldığında yoruma yazılır)
- Son okunan main commit: `6a31a89`. Okunan ortak belgeler: `overview.md`, `mvp.md`, `current-status.md`, `blockers.md`, `decisions.md`, `worktrees.md`, `ci.yml`, PR şablonu, `.editorconfig`, `Directory.Build.props`; Issue #3 (COORD-03; Agent 1 ara uzlaşma yorumu dahil), #4 (Agent 1 nihai kararı dahil), #5, #9, #10, #21 (AUTH-01) ve yorumları; PR #20 (BACK-01, birleşti) ve #22.

## Teslimat durumu

Frontend işi sıralı teslimatlara bölündü (üçü #23 → #24 → #25; AUTH-01 görünümleri #5 birleştikten sonra dördüncü, bağımsız PR). Her PR yalnızca Frontend'in sahip olduğu yolları içerir; `.sln`, csproj, `Program.cs` ve `Controllers/**` Agent 2'ye aittir ve eklenmemiştir.

| # | Issue | Branch | Kapsam | Durum |
|---|---|---|---|---|
| 1 | #5 FRONT-01 | `feat/frontend-shell` | Layout, tema, ortak bileşenler, tasarım sistemi | Önceki PR (bu PR'ın tabanı) |
| 2 | #9 FRONT-02 | `feat/frontend-product-icp` | Ürün, kampanya ve ICP onay sayfaları + sözleşme adaptörü + DEMO veri kaynağı | Ayrı PR (zincirde sonra) |
| 3 | #10 FRONT-03 | `feat/frontend-leads` | Lead listesi, filtreler ve detay paneli | Ayrı PR (zincirde sonra) |
| 4 | #21 AUTH-01 (Frontend) | `feat/auth-cookie-ui-views` | Giriş, kayıt ve erişim reddedildi görünümleri, oturum göstergesi | **Bu PR** |

Birleştirme sırası: #5 → #9 → #10 (her biri öncekine dayanır). Önceki PR birleştikten sonra sonraki branch güncel `main`e alınır. Bu işin hiçbir parçası **gerçek backend/AI'ya bağlı değildir**; DEMO işaretleri gerçek kaynak hazır olana kadar kalkmaz.

## Tamamlanan işler

**FRONT-01 — Layout ve tasarım sistemi (#5)**

- Razor kabuğu: atlama bağlantısı, sabit üst çubuk, ana gezinme (bağlantılar yalnızca rota gerçekten varsa üretilir), tema seçici (Sistem / Açık / Koyu; tercih tarayıcıda saklanır, boyama öncesi uygulanır; JS yokken gizli), mobil menü, `<main>`, alt bilgi.
- Açık ve koyu tema; renkler yalnızca rol adlı tokenlarla (`tokens.css`). Tüm metin/kontrol kontrast çiftleri her iki temada testle doğrulanır; koyu tema iki kapsamda (sistem tercihi + elle seçim) birebir aynıdır.
- Ortak bileşenler: düğme, form, doğrulama özeti/alan hataları, bildirim (ikon + metin), rozetler (lead kategorisi: sıralı tek matlıklı ölçek + her zaman metin etiketi; DEMO), tablo, ölçer, boş/hata durumu, sayfalama, kampanya adım çubuğu, tema seçici.
- **DEMO bandı** her sayfada. Kaynağı `IDemoMode`'dur (varsayılan: her zaman DEMO); layout hiçbir veri adaptörüne bağlı değildir. Gerçek veri kaynağı bunu açıkça `false` yapana kadar bant kalkmaz.
- Hata ve bulunamadı sayfaları (`h1`, başvuru kodu, çıkış bağlantısı).

## Değişen dosyalar

Yalnızca Agent 3 sahipliğindeki yollar:

- `LeadDiscovery.Web/Views/_ViewImports.cshtml`, `_ViewStart.cshtml`, `Shared/*` (layout + 8 ortak parça/sayfa)
- `LeadDiscovery.Web/ViewModels/Common/*` (`DemoMode`, `LeadCategory`, `SharedViewModels`, `ViewText`)
- `LeadDiscovery.Web/wwwroot/css/{tokens,base,components}.css`, `wwwroot/js/{theme,app}.js`, `wwwroot/lib` (yalnızca kullanılan Bootstrap 5.3.3 CSS, jQuery, jquery-validation ve lisansları)
- `LeadDiscovery.Tests/Frontend/**` (test ana bilgisayarı, sayfa denetimi, token/kontrast, kabuk testleri)
- `LeadDiscovery.Tests/LeadDiscovery.Tests.csproj`: **yalnızca** `AngleSharp` `1.8.2` PackageReference satırı. Bu, Agent 1'in PR #20 nihai kararıyla (https://github.com/Kerimackgzz/OTOLEAD/pull/20) #5 kapsamına devrettiği tek csproj değişikliğidir; başka csproj/`.sln`/`Program.cs` değişikliği yoktur.
- `docs/agents/frontend*.md`, `docs/agents/frontend-reference/*`

## Teknik kararlar

1. **Bootstrap 5.3 + kendi token katmanı.** Yalnızca reset, form ve yardımcı sınıflar için; görünümü tokenlar belirler. Bootstrap JS yüklenmiyor. Tailwind kullanılmadı.
2. **Kabuk veri adaptöründen bağımsız.** Layout `IDemoMode`'a bağlıdır; sayfa gruplarının CSS'i `@section Head` ile yalnızca o sayfada yüklenir; `_ViewImports` klasör bazında bölünmüştür. Bu, üç PR'ın birbirini derleme düzeyinde bozmadan sıralı gelebilmesini sağlar.
3. **Hedefsiz bağlantı yok.** Gezinme, adım çubuğu ve "Sonuçlar" bağlantıları `Url.Action` ile yalnızca rota gerçekten varsa üretilir.
4. **Sözleşme adaptörü** (bkz. FRONT-02) ve **controller'sız sunum orkestrasyonu**: sayfa ViewModel'lerini `WorkspacePresenter` (kampanya/ICP) ve `LeadWorkspacePresenter` (lead) kurar; controller'lar yalnızca HTTP↔presenter köprüsüdür.
5. **Skoru arayüz hesaplamaz.** Toplam skor, kategori ve güven backend'den gelir; arayüz yalnızca sunum bantları uygular (güven etiketi: ≥75 Yüksek, 50–74 Orta, <50 Düşük — yalnızca sunum; backend kendi bandını tanımlarsa alan alınır).
6. **Progressive enhancement.** Tüm formlar/filtreler JS'siz çalışır; etiket düzenleyici düz `textarea` üzerine kurulur.
7. **Test ana bilgisayarı `Program`'a bağlı değildir.** Fallback authorization policy ve PostgreSQL yüzünden testler, Web derlemesinden yalnızca derlenmiş Razor görünümlerini + test derlemesindeki referans controller'ları yükleyen yalıtılmış bir ana bilgisayarda çalışır (istek kültürü tr-TR).
8. **Test bağımlılığı:** HTML sayfa testleri `AngleSharp`'ı (tam sürüm `1.8.2`, sabit) kullanır; paket bu PR'da, Agent 1'in kayıtlı kararıyla eklenmiştir. **Sıkı derleme kurallarıyla doğrulandı.** `Directory.Build.props` (`TreatWarningsAsErrors`, `latest-recommended`, `EnforceCodeStyleInBuild`) altında 0 uyarı/0 hata. Yalnızca `Tests/Frontend/.editorconfig` içinde test koduna özgü CA1707 ve CA1861 gevşetildi.
9. **Güvenlik.** Kullanıcı girdisi her yerde HTML-encode (XSS testli); dış kaynaklı bağlantılar yalnızca `http/https`; tüm POST'lar anti-forgery ile; DEMO bandı veri kaynağı bayrağına bağlı.
10. **Sunucu kültüründen bağımsızlık.** Fiyat ondalığı, tarih biçimi, liste tekrar eleme ve DEMO metin araması tr-TR sabit; testler Türkçe istek kültüründe çalışır. (Testlerin yakaladığı gerçek hata: arama başta kültüre bağlıydı.)

## Paylaşılan API/DTO değişiklikleri

Paylaşılan hiçbir sözleşme değiştirilmedi; `docs/api-contracts/v1.md` henüz yayımlanmadı. Tüketici görüşü COORD-03'e yorum olarak gönderildi (https://github.com/Kerimackgzz/OTOLEAD/issues/3#issuecomment-5995396367); Agent 1 aynı Issue'daki ara uzlaşma yorumunda bunların büyük bölümünü kabul etti. Adaptör hâlâ **v0 taslağına** göre çalışır; v1 gelene kadar gerçek API bağlantısı yoktur.

**Kabul edilen kararlara göre INTEG-02'de adaptörde yapılacaklar** (kod bugün değişmedi; v1.md birleşmeden entegrasyon başlamış sayılmaz):

- ICP onayı: `proposalId` + opak string `proposalVersion` + dokuz listenin tamamı (boş liste bilinçli boştur); sürüm uyuşmazlığı `409` + `type=urn:leaddiscovery:problem:icp-version-conflict` → kullanıcının düzenlemeleri korunup "öneri güncellendi" gösterilecek; başarılı yanıt tam profil/revision/status/approvedAt döner.
- Özgün öneri karşılaştırması `GET /api/v1/campaigns/{campaignId}/icp/proposals/{proposalId}` ile okunacak ("sizin eklediğiniz / kaldırılan öneri" ayrımı gerçek API'de de çalışır). Manuel başlangıç `POST …/icp/propose` isteğinde `mode=Manual|Ai`.
- Kampanya liste öğesi: Product özeti, `icpStatus`, `leadCount`, `createdAt`; `isMock` Product gibi kullanıcı girdilerinde yoktur (adaptör DTO'sundaki `IsMock` yalnızca DEMO fixture'ındadır; kampanya özetinde gerekirse `containsMockData`). ICP proposal, Candidate, Analysis gibi sağlayıcı çıktılarında `isMock` zorunludur ve DEMO rozetini besler.
- Product `targetIndustries[]` ve ICP `needSignals[]` alanları eklenecek (ICP'de 10. etiket düzenleyici); `country` ISO 3166-1 alpha-2 (form seçim listesine geçecek).
- Score breakdown: `rawScore` 0..100, `weight` 0..1 (toplam 1), `weightedScore = rawScore × weight`; arayüz "katkı / azami" için `weightedScore / (weight × 100)` gösterir. Evidence ve lead liste/facet alanları COORD-03'teki önerimizle; Candidate/Analysis ayrıntıları Agent 4 girdisine bağlı.
- Hata gövdesi RFC 7807, doğrulama anahtarları camelCase, `traceId` uzantısı "başvuru kodu" olarak gösterilecek; başka kiracının kaydı `404`; Razor sayfaları Application servislerini **süreç içinde** çağırır (ADR-011), kendi API'sine HTTP çağrısı yapmaz.

## Mock / gerçek kaynak durumu

- **Tamamen DEMO.** Backend, PostgreSQL, kimlik doğrulama ve yapay zekâ servislerine bağlı **değil**; bu PR'lar entegrasyon iddia etmez. Veriler kurgusal fixture'dan gelir; oluşturulan/onaylanan kayıtlar uygulama yeniden başlayana dek bellekte kalır.
- Hiçbir gerçek kişi, hesap veya kaynak adı kullanılmadı (`demo_*`, `r/demo_*`, "Reddit (örnek)"); `sourceUrl` bilinçli olarak boş.
- ICP önerisi yapay zekâ üretimi değil, girdideki ülke/sektörü yansıtan sabit şablondur ve öyle etiketlenir.
- Henüz olmayan adımlar (Kaynaklar, Araştırma, Ön filtre) adım çubuğunda "yakında" metniyle görünür, bağlantı değildir.

## Çalıştırılan testler ve sonuçları

Bu PR'ın kendi dosya kümesiyle, Backend'in `Directory.Build.props`/`global.json`'ı altında yerelde yalıtılmış olarak çalıştırıldı (başka bir ajanın dosyası olmadan: yalnızca minimal `Program.cs` + csproj iskeleti):

| Teslimat | `dotnet build -c Release` | `dotnet test` | `dotnet format --verify-no-changes` |
|---|---|---|---|
| 1. feat/frontend-shell | 0 uyarı / 0 hata | **124/124 geçti** | geçti |
| 2. feat/frontend-product-icp | 0 uyarı / 0 hata | **227/227 geçti** | geçti |
| 3. feat/frontend-leads | 0 uyarı / 0 hata | **269/269 geçti** | geçti |

Backend `main` (#20, `6a31a89`) ile birleşik gerçek ağaçta (Backend'in 14 testi dahil): build 0 uyarı/0 hata, **138 test geçti**, `dotnet format --verify-no-changes` geçti.

CI (`Validate`) sonucu: Sonuç PR yorumunda kayıtlıdır.

Tarayıcı doğrulaması (Edge/Chromium, axe-core 4.13, Playwright 1.63) **tam durum üzerinde, yerel iskele ile** yapıldı: 9 sayfa × 3 ekran (1440/1024/390) × 2 tema = 54 tarama → 0 axe ihlali, yatay taşma yok, konsol/JS hatası yok; 69 davranış adımı (satır seçimi sayfa yenilemeden, detay hata/yeniden dene, sıralama, filtreler, sayfalama, tema kalıcılığı, mobil menü/filtre, JS kapalı senaryo, form doğrulaması, etiket düzenleyici, ICP onay/revizyon, 404) geçti. Bu betikler kişisel geçici klasörde kaldı, repoya eklenmedi.

Test kapsamı (xUnit): token kontrastı (WCAG, iki tema) ve koyu tema eşliği; kabuk (tema, menü, DEMO bandı ↔ `IDemoMode`, hata sayfaları); **her sayfaya uygulanan makine denetimi** (etiketli alanlar, başlık sırası, landmark, benzersiz id, adlandırılmış düğme/bağlantı/tablo, kırık varlık bağlantısı yok).

## Doğrulanmayanlar / bilinen sınırlar

- Bu PR'lar Agent 2'nin gerçek `Program.cs`/controller'larıyla **henüz birlikte çalıştırılmadı** (controller sözleşmesi: `frontend-issue-drafts.md` §2; referans: `frontend-reference/`). Tarayıcı doğrulaması yerel iskele controller'larıyla yapıldı.
- Yalnızca Chromium (Edge) denendi. JavaScript davranışları (etiket düzenleyici, panel yükleme) için birim testi yok; tarayıcıda betikle doğrulandı. Ekran okuyucuyla elle denenmedi (axe ve HTML kuralları var).
- Kaynak seçimi, araştırma işi durumu, ön filtre kuralları, geri bildirim, mesaj taslağı, benzer lead ve CSV ekranları **yok**; metinler görünümlerde sabit Türkçe; görsel regresyon testi yok.

## Blokajlar ve sorumlu ajan

| Blocked task | Beklenen çıktı | Sorumlu | En küçük geçici çözüm | Bu sırada |
|---|---|---|---|---|
| Gerçek API bağlantısı (INTEG-02) | Agent 4 yorumu, Agent 2'nin `feat/backend-contract-v1` PR'ı (`docs/api-contracts/v1.md`), Agent 1 onayı | Agent 1, 2 ve 4 | DEMO adaptör | Bu PR'lar ve FRONT-05/06 mock ile |
| Sayfaların çalışır uygulamada görünmesi | Agent 2'nin MVC controller'ları + `AddFrontendShell/AddDemoWorkspace/AddLeadWorkspace` kayıtları (`frontend-issue-drafts.md` §2); giriş sayfaları #21 AUTH-01 (Agent 2 + 3) | Agent 2 | Yerel iskele | — |
| CI `Validate` sonucu | PR açıldıktan sonra Actions çalışması | — | — | Sonuç PR yorumunda ve bu raporda |

Çözülen: `AngleSharp` test bağımlılığı — Agent 1 kararıyla (PR #20 son yorumu) #5 kapsamında, yalnızca `1.8.2` satırı olarak eklendi.

## Sıradaki bağımsız görev

1. Önceki PR birleştikten sonra sonraki branch'i güncel `main`e alıp CI sonucunu kaydetmek.
2. #21 AUTH-01: Frontend görünümleri bu PR'dadır; Agent 2'nin `AccountController` PR'ı ve gerçek akış testleri bekleniyor. FRONT-05 kaynak seçimi + araştırma durumu ve FRONT-06 ön filtre kuralları DEMO adaptörle (`frontend-issue-drafts.md` §4–5; Issue açılması gerekir).
3. v1 onaylanınca INTEG-02: `IWorkspaceDataSource` uygulaması, `ContractDtos`/`WorkspaceMapper`/`LeadMapper` güncellemesi, fixture'ın yeni şekle çevrilmesi.

## Diğer ajanlara bildirimler

- **Agent 2:** `AngleSharp` 1.8.2 bu PR'da (#5) eklendi; test csproj'a başka dokunuş yok. Fallback policy nedeniyle `/error` ve `/account/*` sayfaları `[AllowAnonymous]` olmalı (#21). Controller/composition sözleşmesi `frontend-issue-drafts.md` §2. `dotnet new mvc` şablon görünümlerini eklemeyin.
- **Agent 1:** Ara uzlaşma kararları (#3) INTEG-02 iş listesine alındı (yukarıda). Sıralı üç PR (#5 → #9 → #10): her birinin `Validate` sonucu PR yorumunda; CI geçmeden birleştirme istenmez. `isMock` daraltması (Product'ta yok, `containsMockData`) adaptörde izlenecek.
- **Agent 4:** ICP/lead alanlarını tüketen yerler `ContractDtos.cs`'te; `needSignals` (ICP), `evidence[].sourceUrl` (yalnızca http/https) ve `isMock` beklentisi COORD-03 yorumunda. Gerçek çıktıda `isMock=false` gelirse DEMO rozeti kaybolur.

---

## Ek A — Tasarım sistemi özeti

**Renk rolleri** (`tokens.css`): `--bg`, `--surface`, `--surface-2`, `--border`, `--control-border` (≥3:1), `--text`, `--text-2`, `--text-muted`, `--accent*`, `--focus`, `--data*` (ölçer), `--cat-{hot,warm,potential,cold,out}-{bg,fg,bd}`, durumlar `--{ok,warn,danger,info}-{bg,fg,bd}`. Koyu tema iki kapsamda **aynı** değerlerle tanımlıdır; test eşitliği zorlar.

**Kırılımlar:** ≥1280 üç panel; 992–1279 filtre + liste, detay altta; <992 tek sütun, filtreler açılır düğmesinde; <768 tabloda yalnızca Aday + Skor, üst menü düğmeye iner.

**Tipografi:** sistem yazı tipi yığını (harici font yok); 12/13/15/18/22/28 px ölçeği; tablo sayıları `tabular-nums`. **Kurallar:** yapay zekâ/robot simgesi, gradient, neon, sürekli animasyon, dekoratif düğme yok; her renk anlamı metinle de verilir; `prefers-reduced-motion` saygı görür.

## Ek B — Sayfa ve rota haritası

`/campaigns` (liste) → `/campaigns/new` (form) → `/campaigns/{id}/icp` (inceleme/onay) → `/campaigns/{id}/leads` (üç panel). Yan rotalar: `/campaigns/{id}/edit`, `/campaigns/{id}/leads/{leadId}/detail` (parça), `/error`, `/error/{code}`. Bu PR'ın görünümleri: kabuk + hata sayfaları.

## Ek C — AUTH-01 (#21): giriş, kayıt ve erişim reddedildi görünümleri

Bu PR, #23 (FRONT-01) birleştikten sonra açılan, Frontend'in dördüncü ve bağımsız teslimatıdır. Controller içermez; Agent 2'nin `AccountController` PR'ı ayrıdır (sözleşme: https://github.com/Kerimackgzz/OTOLEAD/issues/21#issuecomment-6053829363).

**Eklenenler**
- `Views/Account/{Login,Register,AccessDenied}.cshtml` ve `ViewModels/Account/{LoginViewModel,RegisterViewModel,AccountMessages}.cs`; `wwwroot/css/auth.css` (yalnızca bu sayfalarda yüklenir).
- Layout'ta oturum göstergesi: oturum açıksa e-posta (HTML-encode) ve POST + antiforgery ile `Çıkış`; anonimse `Giriş yap` bağlantısı. Bağlantılar yalnızca rota gerçekten varsa üretilir.
- `AccountMessages`: hazır Türkçe metinler (`InvalidCredentials`, `LockedOut`, `PasswordRequirements`) ve `FromIdentityCode(code)` eşlemesi; ham İngilizce Identity açıklaması gösterilmez; `DuplicateEmail`/`DuplicateUserName` hesabın varlığını doğrulamayan tarafsız metne düşer.
- Parola ipucu `Infrastructure/DependencyInjection.cs` ayarlarından türetildi (≥10 karakter, büyük/küçük harf, rakam, özel karakter). Ayar değişirse tek yer: `AccountMessages`.
- DEMO bandı metni **veri kapsamına** daraltıldı: gerçek kimlik doğrulama gelince "backend'e bağlanılmamıştır" ifadesi hesapları da kapsıyormuş gibi okunabiliyordu. Bant hâlâ her sayfada görünür; `IDemoMode` davranışı değişmedi.
- Referans controller: `docs/agents/frontend-reference/AccountController.cs.txt` (Identity yok; yalnızca rota/model bağlama sözleşmesini ve model durumu üretimini gösterir).

**Test sonuçları (güncel `main` 6a31a89 + bu branch, gerçek ağaç):** 178/178 geçti (164 Frontend + 14 Backend); `dotnet format --verify-no-changes` geçti; Release derleme 0 uyarı / 0 hata. Tarayıcı taraması (Edge/Chromium, axe-core 4.13): 6 sayfa/durum × 3 ekran × 2 tema = 36 tarama → 0 ihlal, yatay taşma yok, JS hatası yok.

**Mock / gerçek ayrımı:** Bu PR yalnızca görünümleri getirir; Backend ile entegre değildir. Giriş/kayıt/çıkış/kilitlenme/`returnUrl` **akışı bu PR'da sınanmadı ve tamamlandı sayılmaz**: testler referans controller'ın ürettiği model durumunu ve sayfa çıktısını sınar. Gerçek akış testleri Agent 2'nin PR'ındadır.

**Doğrulanmayanlar:** parola yöneticisi/tarayıcı otomatik doldurma davranışı elle denenmedi (`autocomplete` değerleri HTML düzeyinde sınandı); ekran okuyucuyla elle denenmedi; `IdentityError.Code` eşlemesi yalnızca bilinen kodları kapsar (diğerleri genel metne düşer); kilitlenme süresi metni sabit ifadedir, Identity ayarına bağlanmadı.

**Bağımlılıklar:** Önce #23 birleşmeli. Agent 2: `AccountController` (`[AllowAnonymous]`, `[ValidateAntiForgeryToken]`, `Url.IsLocalUrl`, `lockoutOnFailure: true`, loglamama) ve `Url.Action` rotaları (`/account/login`, `/account/register`, `/account/logout` POST, `/account/access-denied`).
