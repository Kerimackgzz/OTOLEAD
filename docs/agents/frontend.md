# Agent Report

- Agent: 3 — Frontend / UI-UX Owner
- Tarih: 2026-10-08
- Issue: #9 FRONT-02 (Ürün, kampanya ve ICP onay akışı) — **API v1'e uyarlandı** (Agent 1'in #24 üzerindeki birleştirme şartı); taban #5 FRONT-01 (PR #23, birleşti). COORD-03 (#3) tüketici yorumu: https://github.com/Kerimackgzz/OTOLEAD/issues/3#issuecomment-5995396367
- Branch / PR: `feat/frontend-product-icp` — PR #24
- Son okunan main commit: `07fe1a5` (içinde #23 FRONT-01, #27 `docs/api-contracts/v1.md`, #29 AUTH-01 görünümleri, #30/#33 durum belgeleri). Okunan ortak belgeler: `docs/api-contracts/v1.md` (tamamı), `current-status.md`, `blockers.md`, `decisions.md`, `ci.yml`, PR şablonu, `.editorconfig`, `Directory.Build.props`; Issue #3 (Agent 1 nihai uzlaşma ve v1 yazım talimatı, 5 Eki), #4, #5, #9, #10, #21 ve yorumları; PR #20, #23–#25, #26–#34 (başlık ve durumları); Issue #21'deki Agent 2 sözleşme kararı.

## Teslimat durumu

Frontend işi sıralı teslimatlara bölündü. Her PR yalnızca Frontend'in sahip olduğu yolları içerir; `.sln`, csproj, `Program.cs` ve `Controllers/**` Agent 2'ye aittir ve eklenmemiştir (tek istisna: Agent 1 kararıyla #23'te `AngleSharp` 1.8.2 satırı).

| # | Issue | Branch | Kapsam | Durum |
|---|---|---|---|---|
| 1 | #5 FRONT-01 | `feat/frontend-shell` | Layout, tema, ortak bileşenler, tasarım sistemi | **Birleşti** (#23, `6a31a89`) |
| 2 | #9 FRONT-02 | `feat/frontend-product-icp` | Ürün, kampanya ve ICP onay sayfaları + **v1 sözleşme adaptörü** + DEMO veri kaynağı | **Bu PR (#24)** |
| 3 | #10 FRONT-03 | `feat/frontend-leads` | Lead listesi, filtreler ve detay paneli | Sonraki PR (#25): #24 birleştikten sonra güncel `main`e alınıp v1 DTO'larına uyarlanacak |
| 4 | #21 AUTH-01 (Frontend) | `feat/auth-cookie-ui-views` | Giriş, kayıt, erişim reddedildi görünümleri, oturum göstergesi | **Birleşti** (#29, `aa72489`); çalışır akış için Agent 2'nin controller PR'ı beklenir |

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

## Değişen dosyalar

Yalnızca Agent 3 sahipliğindeki yollar (`main`e göre bu PR):

- `ViewModels/Adapters/{ContractDtos,IWorkspaceDataSource,WorkspaceMapper,WorkspacePresenter,WorkspaceServiceCollectionExtensions,ContractErrors,ContractProblemsAttribute}.cs`, `Adapters/Demo/{DemoWorkspaceDataSource,DemoIcpFactory,DemoContractValidation}.cs`, `Adapters/Demo/demo-workspace.v1.json` (v0 fixture silindi)
- `ViewModels/{Campaigns,Icp}/*`, `ViewModels/Common/ViewText.cs` (v1 etiketleri)
- `Views/Campaigns/{_ViewImports,Index,ProductForm,Icp}.cshtml`, `Views/Shared/_TagEditor.cshtml`, `wwwroot/css/campaigns.css`, `wwwroot/js/tag-editor.js`
- `LeadDiscovery.Tests/Frontend/**` (v1 uyum, mimari, adaptör, presenter, sayfa ve hata sözleşmesi testleri; test çiftleri)
- `docs/agents/frontend*.md`, `docs/agents/frontend-reference/*`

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

Güncel `main` (`6a31a89`) + bu branch gerçek ağacında, Backend'in `Directory.Build.props`/`global.json`'ı altında (Backend'in 14 testi dahil):

| Komut | Sonuç |
|---|---|
| `dotnet restore` | başarılı |
| `dotnet format --verify-no-changes --no-restore` | geçti |
| `dotnet build -c Release --no-restore` | 0 uyarı / 0 hata |
| `dotnet test -c Release --no-build` | **417/417 geçti** (403 Frontend + 14 Backend) |
| `git diff --check origin/main...HEAD` | temiz |

CI (`Validate`) sonucu: PR yorumunda kayıtlıdır.

Tarayıcı doğrulaması (Edge/Chromium, axe-core 4.13, Playwright): 52 davranış adımı geçti (form doğrulaması, ISO ülke seçimi, etiket düzenleyici ekle/düzenle/sil/geri al, mecra onay kutuları, ISO olmayan ülkede alana bağlı hata ve girdinin korunması, revizyon 2 → 3, manuel ICP, ürün düzenleme, 404, mobilde taşma yok, **JavaScript kapalıyken** oluşturma ve onay). 5 sayfa × 3 ekran × 2 tema = 30 tarama → 0 axe ihlali, yatay taşma yok. Konsolda yalnızca tarayıcının otomatik `favicon.ico` isteği (projede favicon yok; kabuğa ait, bu PR'ın kapsamı dışı) 404 aldı. Betikler repoya eklenmedi.

Test kapsamı (xUnit): v1 uyumu (enum + alan kümeleri + JSON örnekleri), fixture bütünlüğü ve §9 formül uyumu, `null` ≠ sıfır, kanıt referans bütünlüğü, lead sorguları (§10) ve doğrulama, kampanya/ICP yaşam döngüsü ve sunucu davranışları (404 eş görünüm, 400 yolları, 409, yeni öneri eskiyi geçersiz kılar), presenter sonuçları (409/400/401/403/404), sayfa çıktıları (gerçek çerez işleyicisiyle 401/403 yönlendirmeleri, 409 ve 400 sayfaları, isMock kaynakları), mimari korumalar (HttpClient yok, `isMock` kapsamı, dışarı açılmayan alanlar), `IcpApprovalInput`/`ProductFormViewModel`/etiketler.

## Doğrulanmayanlar / bilinen sınırlar

- **Lead ekranı (#25) v1'e henüz uyarlanmadı;** bu PR'da yok. #25, #24 birleştikten sonra güncel `main`e alınıp `LeadMapper`/lead ViewModel'leri v1 DTO'larına (null-bilinçli metrik, kanıt kimlikleri, ek `prefilterDecision` filtresi, facet sayıları) uyarlanacak.
- Gerçek Application servis adaptörü yok ve Agent 2'nin gerçek controller'larıyla birlikte **çalıştırılmadı**. 401/403 yönlendirmeleri gerçek Identity çerez işleyicisiyle (aynı yollar) test ana bilgisayarında doğrulandı; gerçek uygulamada ayrıca denenmedi. `[ContractProblems]`'ı controller'ların eklemesi Agent 2'nin işidir.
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

1. #24 `Validate` ve Agent 1 incelemesi; birleşince #25'i güncel `main`e alıp v1'e uyarlamak (aynı dört komut + CI).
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
